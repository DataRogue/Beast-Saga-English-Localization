"""Merge every scan into base_ref/game_source.tsv: one row per distinct text and kind.

Columns: kind, status, uses, han, example_key, text (line breaks written as \\n, tabs as \\t).
  status  shown     a player reads it (by the field it comes from)
          unsure    might be shown; the in-game log of untranslated text will settle it
          internal  variable names, conditions, designer notes, asset names: never translated
Also prints the counts the plan needs.

Sources: scan/dialogue.jsonl (dump_dialogue.py), scan/strings.jsonl (scan_assets.py),
scan/tables.jsonl (dump_tables.py), scan/code.jsonl (dump_code_strings.py),
gamedata/language*.xml (the game's own FairyGUI string files) and scan/fgui.jsonl (fgui.py).
"""
import json
import re
import sys
from collections import Counter, defaultdict

import bs_paths as P

HAN = re.compile(r"[\u3400-\u9fff\uf900-\ufaff]")
INDEX = re.compile(r"\[\d+\]")

# Dialogue System fields.
DIALOGUE = {
    ("entry", "Dialogue Text"): ("line", "shown"),
    ("entry", "Menu Text"): ("choice", "shown"),
    ("actor", "Display Name"): ("name", "shown"),
    ("actor", "Name"): ("name", "shown"),          # the speaker name when there is no Display Name
    ("item", "Display Name"): ("quest", "shown"),
    ("item", "Name"): ("quest", "unsure"),         # a quest's key; shown only without a Display Name
    ("item", "Description"): ("quest", "shown"),
    ("item", "Success Description"): ("quest", "shown"),
    ("item", "Failure Description"): ("quest", "shown"),
    ("item", "Group"): ("quest", "shown"),
}

# Asset fields: (class, field) -> (kind, status). Anything not listed is "unsure",
# unless its field name matches INTERNAL_FIELD.
ASSET = {}
for cls in ("ItemDataSet", "EquipDataSet", "ChongDataSet", "FriendDefaultData", "BattleUnitData"):
    ASSET[(cls, "_Name")] = ("name", "shown")
for cls in ("KangFuDataSet", "InKangFuDataSet", "SkillDataSet", "UniqueSkillDataSet", "SkillComDataSet",
            "ShanHaiLuDataSet"):
    ASSET[(cls, "Name")] = ("name", "shown")
ASSET.update({
    ("ItemDataSet", "_ItemDes"): ("description", "shown"),
    ("ItemDataSet", "_OutPutDes"): ("description", "shown"),
    ("ItemDataSet", "_EquipChildType"): ("ui", "shown"),
    ("ItemDataSet", "_FishUnit"): ("ui", "shown"),
    ("EquipDataSet", "_Des"): ("description", "shown"),
    ("KangFuDataSet", "Describe"): ("description", "shown"),
    ("InKangFuDataSet", "Describe"): ("description", "shown"),
    ("UniqueSkillDataSet", "Describe"): ("description", "shown"),
    ("SkillComDataSet", "Describe"): ("description", "shown"),
    ("SkillDataSet", "DesUI"): ("description", "shown"),
    ("SkillDataSet", "FuDesUI"): ("description", "shown"),
    ("SkillDataSet", "DesFunction"): ("description", "unsure"),
    ("SkillDataSet", "Explain"): ("description", "shown"),
    ("SkillDataSet", "Explain2"): ("description", "shown"),
    ("SkillDataSet", "QiName"): ("name", "shown"),
    ("ShanHaiLuDataSet", "Explain"): ("description", "shown"),
    ("BookContentDataSet", "_Contant"): ("book", "shown"),
    ("DSBattleInfo", "Des"): ("description", "shown"),
    ("MapInfo", "MapName"): ("name", "shown"),
    ("MiniMapPointActive", "_Pointname"): ("name", "shown"),
    ("NPCNamePanel", "_UseName"): ("name", "shown"),
    ("Usable", "overrideName"): ("name", "shown"),
    ("Usable", "overrideUseMessage"): ("ui", "shown"),
    ("CommonPara", "text_attribute_paraphrase[]"): ("description", "shown"),
    ("CommonPara", "text_hp_paraphrase[]"): ("description", "shown"),
    ("GuideTalkPara", "_Info.Title[]"): ("line", "shown"),
    ("TapPerformance", "_PreformanceInfo[].tip"): ("ui", "shown"),
    ("Text", "m_Text"): ("ui", "shown"),
    ("TipTextArea", "_Tip"): ("description", "unsure"),
})
INTERNAL_FIELD = re.compile(
    r"(^m_Name$|Guid|luaCode|luaConditions|comment|commont|^conversation$|^variable$|^actor$|\.id$|"
    r"\.custom$|dataset$|^m_Script$|_ID$|AnimName|SpineName|ImgName|IconName|^_HurtEffectAnim$)")
INTERNAL_CLASS = {"ShowStepManager", "BattleAIDataSet", "BattleAISmartDataSet", "UnitPropertyDataSet",
                  "ConditionObserver", "IncrementOnDestroy", "TextAsset", "TrapOutMapState", "TrapCondition1",
                  "TrapCondition2", "PondDataSet", "LightColorPara", "WeatherSoundPara", "TeTreeManager",
                  "DialogueActor", "GambleDataSet", "MapTileFoot"}

TABLE = {
    ("KFTable", "name"): ("name", "shown"), ("KFTypeTable", "name"): ("ui", "shown"),
    ("KFTypeTable", "name2"): ("ui", "shown"), ("KFRankTable", "name"): ("ui", "shown"),
    ("KFCostTable", "name"): ("ui", "shown"), ("FiveTable", "name"): ("ui", "shown"),
    ("SchoolTable", "name"): ("name", "shown"), ("SchoolTable", "name2"): ("name", "shown"),
    ("SchoolTable", "name3"): ("name", "shown"), ("MapJumpTable", "name2"): ("name", "shown"),
    ("MissionPoint", "name"): ("name", "shown"), ("FriendLoveTable", "showname"): ("name", "shown"),
    ("FriendLoveTable", "name"): ("name", "unsure"), ("JoyButton", "name1"): ("ui", "shown"),
    ("JoyButton", "name2"): ("ui", "shown"), ("Pet", "text"): ("ui", "shown"), ("Pet", "skill"): ("ui", "shown"),
    ("ScreenTable", "name"): ("ui", "shown"), ("WeatherTime", "name"): ("ui", "shown"),
    ("WeatherType", "Type"): ("ui", "unsure"), ("Thanks", "name"): ("credits", "shown"),
    ("Thanks2", "name"): ("credits", "shown"),
}


def han(text):
    return len(HAN.findall(text))


def main():
    rows = {}          # (kind, text) -> [status, uses, example key]
    rank = {"shown": 0, "unsure": 1, "internal": 2}

    def add(kind, status, key, text):
        if not text or not HAN.search(text):
            return
        k = (kind, text)
        if k in rows:
            r = rows[k]
            r[1] += 1
            if rank[status] < rank[r[0]]:
                r[0] = status
        else:
            rows[k] = [status, 1, key]

    for line in open(P.SCAN / "dialogue.jsonl", encoding="utf-8"):
        r = json.loads(line)
        base = f"dlg/{r['db']}/{r.get('conv', '')}/{r['id']}" if r["kind"] == "entry" else f"dlg/{r['db']}/{r['kind']}/{r['id']}"
        for title, value in r["fields"].items():
            t = title.split("#")[0]
            spec = DIALOGUE.get((r["kind"], t))
            if spec is None and r["kind"] == "item" and t.startswith("Entry "):
                spec = ("quest", "shown")
            if spec is None:
                spec = ("dialogue_internal", "internal")
            add(spec[0], spec[1], f"{base}/{t}", value)

    for line in open(P.SCAN / "strings.jsonl", encoding="utf-8"):
        r = json.loads(line)
        field = INDEX.sub("[]", r["field"])
        key = f"asset/{r['file']}/{r['id']}/{r['field']}"
        spec = ASSET.get((r["cls"], field))
        if spec is None:
            if r["cls"] in INTERNAL_CLASS or INTERNAL_FIELD.search(field):
                spec = ("asset_internal", "internal")
            else:
                spec = ("asset_other", "unsure")
        add(spec[0], spec[1], key, r["text"])

    for line in open(P.SCAN / "tables.jsonl", encoding="utf-8"):
        r = json.loads(line)
        field = INDEX.sub("", r["field"])
        spec = TABLE.get((r["table"], field), ("table_internal", "internal"))
        add(spec[0], spec[1], f"table/{r['table']}/{r['row']}/{r['field']}", r["text"])

    for line in open(P.SCAN / "code.jsonl", encoding="utf-8"):
        r = json.loads(line)
        add("code", "unsure", f"code/{r['i']}", r["text"])

    # The game's own FairyGUI string files: the Traditional file has every key.
    for name in ("languageCH", "languageCHT"):
        path = P.REPO / "gamedata" / f"{name}.xml"
        if path.exists():
            xml = path.read_text(encoding="utf-8")
            for key, value in re.findall(r'<string name="([^"]+)"[^>]*>(.*?)</string>', xml, re.S):
                if name == "languageCH":
                    add("ui", "shown", f"fgui/{key}", value)
    for line in open(P.SCAN / "fgui.jsonl", encoding="utf-8"):
        r = json.loads(line)
        add("ui", "shown", f"fguipkg/{r['pkg']}/{r['comp']}/{r.get('name')}", r.get("text") or "")

    def esc(s):
        return s.replace("\\", "\\\\").replace("\r", "").replace("\n", "\\n").replace("\t", "\\t")

    P.BASE_REF.mkdir(parents=True, exist_ok=True)
    order = sorted(rows.items(), key=lambda kv: (rank[kv[1][0]], kv[0][0], kv[1][2]))
    with open(P.SOURCE_TSV, "w", encoding="utf-8", newline="\n") as out:
        out.write("kind\tstatus\tuses\than\texample_key\ttext\n")
        for (kind, text), (status, uses, key) in order:
            out.write(f"{kind}\t{status}\t{uses}\t{han(text)}\t{key}\t{esc(text)}\n")

    stats = defaultdict(lambda: [0, 0, 0])
    for (kind, text), (status, uses, key) in rows.items():
        s = stats[(status, kind)]
        s[0] += 1
        s[1] += han(text)
        s[2] += uses
    totals = Counter()
    hans = Counter()
    print(f"{'status':9s} {'kind':18s} {'texts':>8s} {'han':>9s} {'uses':>8s}")
    for (status, kind), (n, h, u) in sorted(stats.items(), key=lambda kv: (rank[kv[0][0]], -kv[1][1])):
        print(f"{status:9s} {kind:18s} {n:8d} {h:9d} {u:8d}")
        totals[status] += n
        hans[status] += h
    for status in ("shown", "unsure", "internal"):
        print(f"TOTAL {status:9s} {totals[status]:8d} texts {hans[status]:9d} han")
    json.dump({f"{s}/{k}": v for (s, k), v in stats.items()}, open(P.BASE_REF / "source_stats.json", "w"), indent=1)


if __name__ == "__main__":
    sys.exit(main())
