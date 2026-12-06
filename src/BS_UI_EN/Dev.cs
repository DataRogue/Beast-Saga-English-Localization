using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using FairyGUI;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;

namespace BeastSagaEN
{
    /// <summary>
    /// A check aid for the people who make the mod, off unless the config says [Dev] Commands = true.
    /// It reads one line from dev_command.txt beside the DLL, removes the file, does what the line says and
    /// writes what it found to dev_out.txt. So a screen deep in the game can be looked at without playing up
    /// to it, and without the game window being in front.
    ///   lua &lt;code&gt;                    a line of the game's story script (AwardKongFu("1江湖棍法"))
    ///   battle &lt;argument&gt;             start a story battle, the argument as the game's own scenes write it
    ///   send &lt;method&gt; &lt;argument&gt;      any other message the game's scenes send to its dialogue helper
    ///   conv &lt;title&gt; [entry]          start a conversation, at an entry if given;  stopconv;  continue
    ///   state                         loaded scenes, conversation, battle manager
    ///   find &lt;part of a name&gt;         game objects by name, loaded or not shown
    ///   comps &lt;name&gt;                  the components on an object and its children
    ///   get &lt;Type&gt; &lt;member or *&gt;      read a property of the game's one object of that type
    ///   call &lt;Type&gt; &lt;method&gt; [args]   call a method on it (text, numbers, true/false, null, object names)
    ///   pos &lt;name&gt;;  move &lt;name&gt; &lt;to name&gt; [dx dy];  parent &lt;name&gt; &lt;new parent&gt;;  active &lt;name&gt; true|false
    ///   ui [part]                     the buttons on screen, with their paths
    ///   uiclick &lt;title or path end&gt;   press one
    ///   uitext [part]                 the texts on screen with their size, box and scale
    ///   uiset &lt;path end&gt; = &lt;text&gt;    write a text into the boxes on screen whose path ends so (to try a layout)
    ///   sizes                         the groups of like text boxes that share one size (SizeMatch)
    ///   probe watch &lt;Type&gt; &lt;Method&gt;;  probe;  probe off   note the calls of a game method and their text arguments
    ///   probe block &lt;Type&gt; &lt;Method&gt;   the method is not run until "probe off" (a screen that closes itself)
    ///   uishow [path end]             hidden parts of the screen; with a path end, show them
    ///   near &lt;name&gt;                   put the Player in the middle of an object's trigger
    ///   open gu [n] | open gamble [coins] | open beetle [n]   gu catching, gambling and the beetle battle, with data that is in memory
    /// </summary>
    public class DevCommands : MonoBehaviour
    {
        public DevCommands(IntPtr ptr) : base(ptr) { }

        static string _file, _out;
        static readonly StringBuilder Out = new StringBuilder();
        int _tick;

        internal static void Begin(Plugin plugin)
        {
            _file = Path.Combine(Plugin.Dir, "dev_command.txt");
            _out = Path.Combine(Plugin.Dir, "dev_out.txt");
            plugin.AddComponent<DevCommands>();
            Plugin.L.LogInfo("Dev commands on: " + _file);
        }

        static void Say(string s) { Out.AppendLine(s); }

        void Update()
        {
            long __t = Perf.Start();
            try { Step(); } finally { Perf.Stop(Perf.Dev, __t); }
        }

        void Step()
        {
            HoverStep();
            if (++_tick % 20 != 0) return;
            string line;
            try
            {
                if (!File.Exists(_file)) return;
                line = File.ReadAllText(_file).Trim();
                File.Delete(_file);
            }
            catch (Exception e) { Plugin.L.LogWarning("dev command file: " + e.Message); return; }
            if (line.Length == 0) return;
            Out.Clear();
            Say("> " + line);
            Plugin.L.LogInfo("dev command: " + line);
            try { Run(line); }
            catch (Exception e) { Say("FAILED: " + e); Plugin.L.LogWarning("dev command failed: " + e.Message); }
            try { File.WriteAllText(_out, Out.ToString()); } catch { }
        }

        // ---------- selftest: texts made up outside the game (tools/make_cases.py), asked of the text layer as the game would ----------
        // selftest_in.txt in the plugin folder, one text per line (\n, \t and \\ escaped); selftest_out.tsv gets every
        // text without English ("none") and every text put together from its pieces ("pieces"), with the English.
        // "selftest full" writes every text with its English, to compare two builds of the tables line by line.

        static void SelfTest(bool full = false)
        {
            string fin = Path.Combine(Plugin.Dir, "selftest_in.txt"), fout = Path.Combine(Plugin.Dir, "selftest_out.tsv");
            if (!File.Exists(fin)) { Say("no " + fin); return; }
            int n = 0, none = 0, pieces = 0;
            TextStore.Quiet = true;
            try
            {
                using (var w = new StreamWriter(fout, false, new UTF8Encoding(false)))
                {
                    w.WriteLine("how\ttext\tenglish");
                    foreach (var raw in File.ReadLines(fin, Encoding.UTF8))
                    {
                        if (raw.Length == 0 || raw[0] == '#') continue;
                        string text = raw.Replace("\\n", "\n").Replace("\\t", "\t");
                        n++;
                        string how = TextStore.Explain(text, out var en);
                        if (how == "none") none++; else if (how == "pieces") pieces++; else if (!full && !TextStore.HasHan(en)) continue;
                        w.WriteLine(how + "\t" + raw + "\t" + en.Replace("\n", "\\n"));
                    }
                }
            }
            finally { TextStore.Quiet = false; }
            Say("selftest: " + n + " texts, " + none + " without English, " + pieces + " from pieces; see selftest_out.tsv");
        }

        // ---------- hoverall: the pointer over everything on screen that answers to it, one after the other ----------
        // The tips the game writes for them pass the text hooks, so the logs (untranslated, glued, overflow) fill
        // without a hand on the mouse. "hoverall [path part]"; the last line of dev_out says when it is done.

        static readonly List<GObject> Hover = new List<GObject>();
        static int _hoverAt = -1, _hoverWait, _hoverDone;
        static GObject _hoverOn;

        static void HoverAll(string part)
        {
            Hover.Clear();
            foreach (var o in Overflow.OnScreen())
            {
                if (!o.touchable) continue;
                var l = o._onRollOver;
                bool tip = !string.IsNullOrEmpty(o._tooltips);
                if (!tip && (l == null || l.isEmpty)) continue;
                if (part.Length > 0 && Hooks.PathOf(o).IndexOf(part, StringComparison.OrdinalIgnoreCase) < 0) continue;
                Hover.Add(o);
            }
            _hoverAt = 0; _hoverWait = 0; _hoverDone = 0; _hoverOn = null;
            Say("hovering " + Hover.Count + " things");
        }

        static void Fire(GObject o, bool over)
        {
            try
            {
                if (o == null || o.Pointer == IntPtr.Zero || o.displayObject == null) return;
                var l = over ? o.onRollOver : o.onRollOut;
                l.Call();
            }
            catch (Exception e) { Plugin.L.LogWarning("hoverall: " + e.Message); }
        }

        static void HoverStep()
        {
            if (_hoverAt < 0 || ++_hoverWait < 9) return;
            _hoverWait = 0;
            if (_hoverOn != null) { Fire(_hoverOn, false); _hoverOn = null; }
            if (_hoverAt >= Hover.Count)
            {
                _hoverAt = -1;
                try { Overflow.Scan(); } catch { }
                try { File.AppendAllText(_out, "hoverall done: " + _hoverDone + " of " + Hover.Count + "\n"); } catch { }
                Hover.Clear();
                return;
            }
            var o = Hover[_hoverAt++];
            if (_hoverAt % 4 == 0) { try { Overflow.Scan(); } catch { } }
            Fire(o, true);
            _hoverOn = o;
            _hoverDone++;
        }

        static void Split(string s, out string head, out string rest)
        {
            int sp = s.IndexOf(' ');
            head = sp < 0 ? s : s.Substring(0, sp);
            rest = sp < 0 ? "" : s.Substring(sp + 1).Trim();
        }

        static void Run(string line)
        {
            Split(line, out var cmd, out var arg);
            switch (cmd)
            {
                case "lua": PixelCrushers.DialogueSystem.Lua.Run(arg); Say("ran"); return;
                case "state": State(); return;
                case "find": Find(arg); return;
                case "uikids":
                {
                    // The boxes inside the first panel on screen whose path ends with the argument: name, kind, place, size.
                    foreach (var o in OnScreen())
                    {
                        var c = o.TryCast<GComponent>();
                        if (c == null || !Hooks.PathOf(o).EndsWith(arg.Trim(), StringComparison.Ordinal)) continue;
                        Say(Hooks.PathOf(o) + " " + c.width + "x" + c.height);
                        if (c.scrollPane != null) Say("  scrolls: at " + c.scrollPane.posY + " of " + c.scrollPane.contentHeight + ", view " + c.scrollPane.viewHeight);
                        for (int i = 0; i < c.numChildren; i++)
                        {
                            var k = c.GetChildAt(i);
                            bool shown = k.visible && k.displayObject != null && k.displayObject.parent != null;
                            Say("  " + k.name + " " + k.GetIl2CppType().Name + " at " + k.x + "," + k.y + " " + k.width + "x" + k.height + (shown ? "" : " (hidden)"));
                        }
                        return;
                    }
                    Say("none");
                    return;
                }
                case "uiprop":
                {
                    // uiprop <path end of a panel> | <child name, or . for the panel> | x=1 y=2 w=3 h=4 rot=-90 pivot=0.5:0.5 scale=1
                    // A layout trial on what is on screen now, before it becomes a rule or code.
                    var parts = arg.Split('|');
                    if (parts.Length != 3) { Say("uiprop <path end> | <child or .> | x= y= w= h= rot= pivot=a:b scale= vis=0/1"); return; }
                    string end = parts[0].Trim(), kid = parts[1].Trim();
                    var inv = System.Globalization.CultureInfo.InvariantCulture;
                    int n = 0;
                    foreach (var o in OnScreen())
                    {
                        var c = o.TryCast<GComponent>();
                        if (c == null || !Hooks.PathOf(o).EndsWith(end, StringComparison.Ordinal)) continue;
                        GObject t = kid == "." ? o : c.GetChild(kid);
                        if (t == null) continue;
                        foreach (var kv in parts[2].Trim().Split(' '))
                        {
                            var q = kv.Split('=');
                            if (q.Length != 2) continue;
                            switch (q[0])
                            {
                                case "x": t.x = float.Parse(q[1], inv); break;
                                case "y": t.y = float.Parse(q[1], inv); break;
                                case "w": t.SetSize(float.Parse(q[1], inv), t.height); break;
                                case "h": t.SetSize(t.width, float.Parse(q[1], inv)); break;
                                case "rot": t.rotation = float.Parse(q[1], inv); break;
                                case "vis": t.visible = q[1] == "1"; break;
                                case "scale": { var f = float.Parse(q[1], inv); t.SetScale(f, f); break; }
                                case "pivot": { var ab = q[1].Split(':'); t.SetPivot(float.Parse(ab[0], inv), float.Parse(ab[1], inv), false); break; }
                            }
                        }
                        n++;
                        Say("set on " + Hooks.PathOf(t) + ": at " + t.x + "," + t.y + " " + t.width + "x" + t.height + " rot " + t.rotation);
                    }
                    Say(n + " boxes");
                    return;
                }
                case "tr": { TextStore.Quiet = true; try { Say(TextStore.Explain(arg.Replace("\\n", "\n"), out var e) + ": " + e); } finally { TextStore.Quiet = false; } return; }
                case "selftest": SelfTest(arg == "full"); return;
                case "pieces": Say("texts put together from their pieces: " + TextStore.PiecesDone + "; last: " + TextStore.PiecesLast); return;
                case "overflow":
                {
                    int more = Overflow.Scan();
                    Say("texts that do not fit: " + Overflow.Found + " (" + more + " new in this look)");
                    foreach (var l in Overflow.Last) Say("  " + l);
                    return;
                }
                case "hoverall": HoverAll(arg); return;
                case "arranged": Say("arrangements made " + Arrange.Done + " times; " + Arrange.Last); Say("drop-downs widened " + Arrange.Dropped + " times; " + Arrange.DropLast); Say("attack list " + Arrange.AttackDone + " times; " + Arrange.AttackLast); Say("companion page " + Arrange.CompanionDone + " times; " + Arrange.CompanionLast); return;
                case "fontkill": Say(Fonts.Kill()); return;
                case "texkill":
                    // "texkill [native] [hold]": dispose of the mod's pictures as the game does (native: destroy only the
                    // Unity texture under them); hold: nothing is made again for 6 s, so the broken state can be seen
                    if (arg.Contains("hold")) Badge.HoldUntil = UnityEngine.Time.realtimeSinceStartup + 6f;
                    Say(Badge.Kill(arg.Contains("native")) + "\n" + ArtSwap.Kill(arg.Contains("native")));
                    return;
                case "pics":
                {
                    // dev: pictures on screen whose texture, shader or materials are gone (GitHub issue 48: one such picture
                    // stops FairyGUI's drawing pass for everything after it), and every component that clips with a mask
                    int all = 0, bad = 0;
                    foreach (var o in OnScreen())
                    {
                        var c = o.TryCast<GComponent>();
                        if (c != null && c.mask != null)
                        {
                            var g = c.mask.graphics; NTexture mt = null; try { mt = g?.texture; } catch { }
                            if (arg.Length == 0 || Hooks.PathOf(o).Contains(arg)) Say("mask " + Hooks.PathOf(o) + " reversed " + c.reversedMask + " texture " + (mt == null ? "none" : (Pictures.Broken(mt) ? "BROKEN" : "ok")));
                        }
                        var img = o.TryCast<GImage>();
                        if (img == null) continue;
                        all++;
                        NTexture t = null; try { t = img.texture; } catch { }
                        if (t == null || !Pictures.Broken(t)) continue;
                        bad++;
                        if (bad <= 60) Say("BROKEN " + Hooks.PathOf(o) + " " + (img.packageItem == null ? "" : img.packageItem.owner?.name + "/" + img.packageItem.name));
                    }
                    Say(all + " pictures, " + bad + " broken");
                    return;
                }
                case "tex": Say("badge pictures made again " + Badge.Rebuilt + " times, swapped pictures " + ArtSwap.Rebuilt + " times"); return;
                case "font": Say("latin font loaded again " + Fonts.Revived + " times"); return;
                case "fit": Say("listFit changed a list " + Layout.Fitted + " times; " + Layout.FitLast); return;
                case "convs":
                {
                    var db = PixelCrushers.DialogueSystem.DialogueManager.masterDatabase;
                    int n = 0;
                    var cs = db.conversations;
                    for (int i = 0; i < cs.Count; i++)
                    {
                        var c = cs[i];
                        if (c == null) continue;
                        var t = c.Title ?? "";
                        if (arg.Length > 0 && !t.Contains(arg) && c.id.ToString() != arg) continue;
                        Say(c.id + " | " + t + " | " + c.dialogueEntries.Count + " entries");
                        if (++n >= 80) break;
                    }
                    Say(n + " conversations");
                    return;
                }
                case "ended": Say("layout rules with endBefore changed a width " + Layout.Ended + " times"); return;
                case "shanhai": Say("element rows and small panels arranged " + Shanhai.Done + " times; " + Shanhai.Last + "; " + Shanhai.Sizes()); return;
                case "detail": Say("detail-panel grew a panel " + DetailPanel.Grown + " times; " + DetailPanel.Last); return;
                case "perf": Say(Perf.Report()); return;
                case "renew": ArtSwap.OldRenew = arg == "old"; Say("pictures made again " + (ArtSwap.OldRenew ? "all at each change (old)" : "only when broken")); return;
                case "talk": Say("talk-scroll moved the box " + TalkScroll.Followed + " times; " + TalkScroll.Last); return;
                case "comps": Comps(arg); return;
                case "get": Get(arg); return;
                case "call": Call(arg); return;
                case "ui": Ui(arg); return;
                case "uiclick": UiClick(arg); return;
                case "uitext": UiText(arg); return;
                case "uishow": UiShow(arg); return;
                case "baselines": Baselines(arg); return;
                case "menu": Say("mod menu: " + Menu.State); return;
                // for checking the feature switches: "break shop-tools" acts as if that feature had failed at run time
                case "break": Compat.Break(arg.Trim(), new InvalidOperationException("switched off by the dev command break")); Say("broken: " + arg.Trim()); return;
                case "health":
                    foreach (var f in Compat.Features) Say($"{f.Name}: {(f.Ok ? "ok" : f.Broken ? "BROKEN" : f.Tried ? "OFF" : "not tried")}, {f.Errors} errors {f.Why}");
                    Say("corner: " + Corner.State);
                    return;
                case "shop": Say(Shop.Dump()); return;
                case "kinds": Say(Shop.Kinds()); return;
                case "buyall": Shop.BuyAll(); Say(Shop.Last); return;
                case "doors": Say(Doors.Dump(arg.Trim())); return;
                case "relay": Say(Relay.Dump(arg.Trim())); return;
                case "crush": if (arg.Trim() == "click") Crush.Toggle(); Say(Crush.Dump()); return;
                case "lifelv": Say(LifeLevel.Dev(arg)); return;
                case "loadobj": Say(Relay.LoadObjs(arg.Trim())); return;
                case "stacks":
                    Application.SetStackTraceLogType(LogType.Exception, StackTraceLogType.Full);
                    Application.SetStackTraceLogType(LogType.Error, StackTraceLogType.Full);
                    Say("stack traces on for errors and exceptions"); return;
                case "relaymap": Say(Relay.MapDump()); return;
                case "relaywake": Say(Relay.Wake()); return;
                case "relayre": Relay.Reset(); Say("travel markers made again"); return;
                case "doorsre": Doors.Reset(); Say("arrows made again"); return;
                case "tips": Say("badges with a name: " + Tip.Count + "; shown " + Tip.Shown + " times; last: " + Tip.Last + "; badges with a picture: " + Badge.Count + " (" + Badge.Files + " files); last: " + Badge.Last); return;
                case "sizes": Say(SizeMatch.Dump(arg != "all")); Say("line ends moved by word-wrap: " + Rewrap.Fixed); foreach (var w in Rewrap.Last) Say("  " + w); return;
                case "probe": Say(Probe.Run(arg)); return;
                case "uiset":
                {
                    int eq = arg.IndexOf(" = ", StringComparison.Ordinal);
                    if (eq < 0) { Say("uiset <path end> = <text>"); return; }
                    string where = arg.Substring(0, eq).Trim(), words = arg.Substring(eq + 3);
                    int n = 0;
                    foreach (var o in OnScreen())
                    {
                        var t = o.TryCast<GTextField>();
                        if (t == null || !Hooks.PathOf(o).EndsWith(where, StringComparison.Ordinal)) continue;
                        t.text = words.Replace("\\n", "\n");
                        n++;
                    }
                    Say("set on " + n + " boxes");
                    return;
                }
                case "pos":
                {
                    var g = ObjectNamed(arg);
                    Say(g == null ? "none" : PathOf(g.transform) + " at " + g.transform.position.ToString() + (g.activeInHierarchy ? "" : " (off)"));
                    return;
                }
                case "move":
                {
                    var p = arg.Split(' ');
                    GameObject what = ObjectNamed(p[0]), to = ObjectNamed(p[1]);
                    if (what == null || to == null) { Say("no such object"); return; }
                    var at = to.transform.position;
                    if (p.Length > 2) at.x += float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture);
                    if (p.Length > 3) at.y += float.Parse(p[3], System.Globalization.CultureInfo.InvariantCulture);
                    what.transform.position = at;
                    Say(PathOf(what.transform) + " now at " + at.ToString());
                    return;
                }
                case "open":
                {
                    // Opens a minigame screen whose data objects "call" cannot build:
                    //   open gu [n]          gu catching, with the first n kinds of gu insect that are in memory (3)
                    //   open gamble [coins]  gambling, at the first gambling table that is in memory (1000)
                    //   open beetle [n]      a beetle battle against the n-th kind of gu insect that is in memory (0)
                    var ui = UnityEngine.Object.FindObjectOfType<OpenUIManager>();
                    if (ui == null) { Say("no OpenUIManager"); return; }
                    var p = arg.Split(' ');
                    int num = p.Length > 1 && int.TryParse(p[1], out var parsed) ? parsed : -1;
                    if (p[0] == "gu")
                    {
                        var kinds = Resources.FindObjectsOfTypeAll<ChongDataSet>();
                        var pro = new Il2CppSystem.Collections.Generic.Dictionary<ChongDataSet, float>();
                        foreach (var kind in kinds) { if (pro.Count >= (num > 0 ? num : 3)) break; pro[kind] = 1f; }
                        if (pro.Count == 0) { Say("no gu insect data in memory"); return; }
                        var place = UnityEngine.Object.FindObjectOfType<CatchChongPlace>();
                        ui.OpenBeetleCatch(true, false, pro, place != null ? place.gameObject : ui.gameObject);
                        Say("gu catching opened with " + pro.Count + " of " + kinds.Length + " kinds");
                        return;
                    }
                    if (p[0] == "gamble")
                    {
                        var tables = Resources.FindObjectsOfTypeAll<SaveGambleData>();
                        if (tables == null || tables.Length == 0) { Say("no gambling table in memory: go to a map that has one first"); return; }
                        ui.OpenGamble(true, false, tables[0]._DataSet, num > 0 ? num : 1000, tables[0].gameObject);
                        Say("gambling opened at " + tables[0].name);
                        return;
                    }
                    if (p[0] == "beetle")
                    {
                        // the enemy is the n-th kind of gu insect in memory; the player's own come from the jars
                        var kinds = Resources.FindObjectsOfTypeAll<ChongDataSet>();
                        if (kinds == null || kinds.Length == 0) { Say("no gu insect data in memory"); return; }
                        var enemy = kinds[num > 0 && num < kinds.Length ? num : 0];
                        ui.OpenBeetleBattle(true, false, enemy, "", "", 0, "", "", 0);
                        Say("beetle battle opened against " + enemy.name + " (" + kinds.Length + " kinds)");
                        return;
                    }
                    Say("open gu [n] | open gamble [coins] | open beetle [n]");
                    return;
                }
                case "sprites":
                {
                    // Pictures shown on the map whose texture name holds the given part, with the place of each:
                    // finds the signs a swapped texture is on. `goto x y` then puts the Player there.
                    int n = 0;
                    var once = new System.Collections.Generic.HashSet<string>();
                    foreach (var sr in Resources.FindObjectsOfTypeAll<SpriteRenderer>())
                    {
                        if (sr == null || sr.sprite == null || sr.sprite.texture == null || !sr.gameObject.activeInHierarchy) continue;
                        var tn = sr.sprite.texture.name;
                        if (tn == null || tn.IndexOf(arg.Trim(), StringComparison.OrdinalIgnoreCase) < 0) continue;
                        if (!once.Add(tn)) continue;        // each picture once, at the first place it is shown
                        if (++n > 600) continue;
                        var at = sr.transform.position; var sc = sr.transform.lossyScale;
                        Say(tn + " at " + at.x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " " + at.y.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " scale " + sc.x.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " on " + sr.gameObject.name);
                    }
                    Say(n + " found");
                    return;
                }
                case "tiles":
                {
                    // The same for pictures that are tiles of a tile map (most signs of the towns are): each picture
                    // whose texture name holds the part, at the first cell it is on.
                    int n = 0;
                    var once = new System.Collections.Generic.HashSet<string>();
                    var inv = System.Globalization.CultureInfo.InvariantCulture;
                    foreach (var tm in Resources.FindObjectsOfTypeAll<UnityEngine.Tilemaps.Tilemap>())
                    {
                        if (tm == null || !tm.gameObject.activeInHierarchy) continue;
                        var b = tm.cellBounds;
                        for (int z = b.zMin; z < b.zMax; z++)
                        for (int y = b.yMin; y < b.yMax; y++)
                        for (int x = b.xMin; x < b.xMax; x++)
                        {
                            var cell = new Vector3Int(x, y, z);
                            var sp = tm.GetSprite(cell);
                            if (sp == null || sp.texture == null) continue;
                            var tn = sp.texture.name;
                            if (tn == null || tn.IndexOf(arg.Trim(), StringComparison.OrdinalIgnoreCase) < 0 || !once.Add(tn)) continue;
                            if (++n > 600) continue;
                            var at = tm.GetCellCenterWorld(cell);
                            Say(tn + " at " + at.x.ToString("0.0", inv) + " " + at.y.ToString("0.0", inv) + " on " + tm.gameObject.name);
                        }
                    }
                    Say(n + " found");
                    return;
                }
                case "goto":
                {
                    var p = arg.Trim().Split(' ');
                    var player = ObjectNamed("Player");
                    if (player == null || p.Length < 2) { Say("goto x y"); return; }
                    var at = player.transform.position;
                    at.x = float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture);
                    at.y = float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture);
                    player.transform.position = at;
                    Say("Player now at " + at.ToString());
                    return;
                }
                case "near":
                {
                    // Puts the Player in the middle of an object's trigger (its transform is often far from it),
                    // so that the game sees the Player inside: a pond, a gu place, a gambling table.
                    GameObject what = ObjectNamed(arg.Trim()), player = ObjectNamed("Player");
                    if (what == null || player == null) { Say("no such object"); return; }
                    var at = what.transform.position;
                    var cols = what.GetComponents<Collider2D>();
                    if (cols != null && cols.Length > 0) { var c = cols[0].bounds.center; at.x = c.x; at.y = c.y; }
                    at.z = player.transform.position.z;
                    player.transform.position = at;
                    Say("Player now at " + at.ToString() + " (" + (cols == null ? 0 : cols.Length) + " triggers on " + what.name + ")");
                    return;
                }
                case "parent":
                {
                    var p = arg.Split(' ');
                    GameObject what = ObjectNamed(p[0]), to = ObjectNamed(p[1]);
                    if (what == null || to == null) { Say("no such object"); return; }
                    what.transform.SetParent(to.transform, true);
                    Say(PathOf(what.transform) + (what.activeInHierarchy ? "" : " (off)"));
                    return;
                }
                case "active":
                {
                    var p = arg.Split(' ');
                    var what = ObjectNamed(p[0]);
                    if (what == null) { Say("no such object"); return; }
                    what.SetActive(bool.Parse(p[1]));
                    Say(PathOf(what.transform) + (what.activeInHierarchy ? " on" : " off"));
                    return;
                }
                case "stopconv": PixelCrushers.DialogueSystem.DialogueManager.StopConversation(); Say("stopped"); return;
                case "continue":
                {
                    var dm = PixelCrushers.DialogueSystem.DialogueManager.instance;
                    if (dm == null) { Say("no dialogue manager"); return; }
                    dm.gameObject.BroadcastMessage("OnConversationContinueAll", SendMessageOptions.DontRequireReceiver);
                    Say("continued");
                    return;
                }
                case "conv":
                {
                    Split(arg, out var title, out var entry);
                    if (entry.Length > 0) PixelCrushers.DialogueSystem.DialogueManager.StartConversation(title, null, null, int.Parse(entry));
                    else PixelCrushers.DialogueSystem.DialogueManager.StartConversation(title);
                    Say("conversation active: " + PixelCrushers.DialogueSystem.DialogueManager.isConversationActive);
                    return;
                }
            }
            var helper = UnityEngine.Object.FindObjectOfType<GameDialogueHelper>();
            if (helper == null) { Say("no GameDialogueHelper in the scene (start or load a game first)"); return; }
            if (cmd == "battle") { helper.EnterBattleFullCreate(arg); Say("called"); }
            else if (cmd == "send")
            {
                Split(arg, out var method, out var value);
                helper.gameObject.SendMessage(method, (Il2CppSystem.String)value);
                Say("sent");
            }
            else Say("unknown command " + cmd);
        }

        // ---------- looking at the game ----------

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            int guard = 0;
            while (t != null && guard++ < 12) { parts.Add(t.name); t = t.parent; }
            parts.Reverse();
            return string.Join("/", parts);
        }

        static void State()
        {
            int n = UnityEngine.SceneManagement.SceneManager.sceneCount;
            for (int i = 0; i < n; i++)
            {
                var s = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                Say("scene " + s.name + " loaded=" + s.isLoaded + " roots=" + s.rootCount);
            }
            Say("conversation active: " + PixelCrushers.DialogueSystem.DialogueManager.isConversationActive);
            Say("time scale: " + Time.timeScale);
            Get("BattleManager *");
        }

        static void Find(string part)
        {
            int n = 0;
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (go == null) continue;
                var name = go.name;
                if (name == null || name.IndexOf(part, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (++n > 80) continue;
                Say((go.activeInHierarchy ? "on  " : "off ") + "scene='" + go.scene.name + "' " + PathOf(go.transform));
            }
            Say(n + " found");
        }

        static void Comps(string name)
        {
            int n = 0;
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (go == null || go.name != name) continue;
                Say("-- scene='" + go.scene.name + "' " + PathOf(go.transform));
                Describe(go, 0, 3);
                if (++n >= 3) break;
            }
            if (n == 0) Say("none");
        }

        static void Describe(GameObject go, int depth, int max)
        {
            var names = new List<string>();
            foreach (var c in go.GetComponents<Component>()) if (c != null) names.Add(c.GetIl2CppType().Name);
            Say(new string(' ', depth * 2) + (go.activeSelf ? "" : "(off) ") + go.name + " [" + string.Join(", ", names) + "]");
            if (depth >= max) return;
            var t = go.transform;
            for (int i = 0; i < t.childCount && i < 40; i++) Describe(t.GetChild(i).gameObject, depth + 1, max);
        }

        // ---------- the game's own objects, by type name ----------

        static Type TypeOf(string name)
        {
            var t = typeof(GameDialogueHelper).Assembly.GetType(name);
            if (t != null) return t;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = a.GetTypes(); } catch { continue; }
                foreach (var x in types) if (x.Name == name || x.FullName == name) return x;
            }
            return null;
        }

        static object InstanceOf(Type t)
        {
            foreach (var n in new[] { "_Instance", "Instance", "instance", "inst" })
            {
                var p = t.GetProperty(n, BindingFlags.Public | BindingFlags.Static);
                if (p == null) continue;
                try { var v = p.GetValue(null); if (v != null) return v; } catch { }
            }
            if (!typeof(UnityEngine.Object).IsAssignableFrom(t)) return null;
            var found = UnityEngine.Object.FindObjectOfType(Il2CppType.From(t));
            if (found == null)
            {
                var all = Resources.FindObjectsOfTypeAll(Il2CppType.From(t));
                if (all != null && all.Length > 0) found = all[0];
            }
            if (found == null) return null;
            return typeof(Il2CppObjectBase).GetMethod("Cast").MakeGenericMethod(t).Invoke(found, null);
        }

        static string Show(object v)
        {
            if (v == null) return "null";
            if (v is string s) return "\"" + s + "\"";
            if (v is GameObject g) return "GameObject " + PathOf(g.transform) + (g.activeInHierarchy ? "" : " (off)");
            if (v is Component c) return c.GetIl2CppType().Name + " on " + PathOf(c.transform);
            var t = v.GetType();
            var count = t.GetProperty("Count");
            if (count != null)
            {
                try
                {
                    int n = (int)count.GetValue(v);
                    var item = t.GetProperty("Item");
                    var sb = new StringBuilder(t.Name + " Count=" + n);
                    if (item != null && item.GetIndexParameters().Length == 1 && item.GetIndexParameters()[0].ParameterType == typeof(int))
                        for (int i = 0; i < n && i < 8; i++) sb.Append("\n      [" + i + "] " + Show(item.GetValue(v, new object[] { i })));
                    return sb.ToString();
                }
                catch { }
            }
            return v.ToString();
        }

        static bool Plain(Type t)
        {
            return t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(GameObject) || t == typeof(Vector2) || t == typeof(Vector3);
        }

        static void Get(string arg)
        {
            Split(arg, out var typeName, out var member);
            var t = TypeOf(typeName);
            if (t == null) { Say("no type " + typeName); return; }
            var inst = InstanceOf(t);
            Say(typeName + ": " + (inst == null ? "no object" : "found"));
            if (member == "*")
            {
                foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
                {
                    if (!Plain(p.PropertyType) || p.GetIndexParameters().Length > 0 || p.GetGetMethod() == null) continue;
                    if (!p.GetGetMethod().IsStatic && inst == null) continue;
                    try { Say("  " + p.Name + " = " + Show(p.GetValue(p.GetGetMethod().IsStatic ? null : inst))); }
                    catch (Exception e) { Say("  " + p.Name + " ! " + (e.InnerException ?? e).GetType().Name); }
                }
                return;
            }
            var one = t.GetProperty(member, BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static);
            if (one == null) { Say("no property " + member); return; }
            Say("  " + member + " = " + Show(one.GetValue(one.GetGetMethod().IsStatic ? null : inst)));
        }

        static GameObject ObjectNamed(string name)
        {
            var active = GameObject.Find(name);
            if (active != null) return active;
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
                if (go != null && go.name == name) return go;
            return null;
        }

        static bool Convert(ParameterInfo[] ps, string[] raw, out object[] args)
        {
            args = new object[raw.Length];
            for (int i = 0; i < raw.Length; i++)
            {
                var pt = ps[i].ParameterType;
                string r = raw[i];
                try
                {
                    if (r == "null" && !pt.IsValueType) args[i] = null;
                    else if (pt == typeof(string)) args[i] = r;
                    else if (pt == typeof(int)) args[i] = int.Parse(r);
                    else if (pt == typeof(bool)) args[i] = bool.Parse(r);
                    else if (pt == typeof(float)) args[i] = float.Parse(r, System.Globalization.CultureInfo.InvariantCulture);
                    else if (pt.IsEnum) args[i] = Enum.Parse(pt, r);
                    else if (pt == typeof(GameObject)) { args[i] = ObjectNamed(r); if (args[i] == null) return false; }
                    else if (pt == typeof(Transform)) { var g = ObjectNamed(r); if (g == null) return false; args[i] = g.transform; }
                    else return false;
                }
                catch { return false; }
            }
            return true;
        }

        static void Call(string arg)
        {
            var parts = arg.Split(' ');
            if (parts.Length < 2) { Say("call <Type> <method> [arguments]"); return; }
            var t = TypeOf(parts[0]);
            if (t == null) { Say("no type " + parts[0]); return; }
            var raw = parts.Skip(2).ToArray();
            foreach (var mi in t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            {
                if (mi.Name != parts[1] || mi.GetParameters().Length != raw.Length) continue;
                if (!Convert(mi.GetParameters(), raw, out var args)) continue;
                // A type that is no Unity component (a screen's logic class) is reached through "probe":
                // the object whose watched or blocked method ran last.
                object inst = mi.IsStatic ? null : (InstanceOf(t) ?? Probe.LastOf(t));
                if (!mi.IsStatic && inst == null) { Say("no object of type " + parts[0] + " (for a class that is no component: probe watch one of its methods first)"); return; }
                var r = mi.Invoke(inst, args);
                if (r is Il2CppSystem.Collections.IEnumerator routine && inst is MonoBehaviour mb) { mb.StartCoroutine(routine); Say("routine started"); }
                else Say("returned " + (mi.ReturnType == typeof(void) ? "(nothing)" : Show(r)));
                return;
            }
            Say("no method " + parts[1] + " that takes these " + raw.Length + " arguments");
            // what it does take, and (for a method name that is not there) the names that hold the word
            foreach (var mi in t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
                if (mi.Name == parts[1])
                    Say("  " + mi.Name + "(" + string.Join(", ", mi.GetParameters().Select(x => x.ParameterType.Name + " " + x.Name)) + ")");
        }

        // ---------- the screen ----------

        static void Walk(GObject o, List<GObject> hits, int depth)
        {
            if (o == null || !o.visible || depth > 16) return;
            hits.Add(o);
            var c = o.TryCast<GComponent>();
            if (c == null) return;
            int n = c.numChildren;
            for (int i = 0; i < n; i++) Walk(c.GetChildAt(i), hits, depth + 1);
        }

        static List<GObject> OnScreen()
        {
            var hits = new List<GObject>();
            Walk(GRoot.inst, hits, 0);
            foreach (var panel in UnityEngine.Object.FindObjectsOfType<UIPanel>())
                if (panel != null) Walk(panel.ui, hits, 0);
            return hits;
        }

        static void Ui(string part)
        {
            int n = 0;
            foreach (var o in OnScreen())
            {
                var b = o.TryCast<GButton>();
                if (b == null) continue;
                string path = Hooks.PathOf(o), title = b.title ?? "";
                if (part.Length > 0 && path.IndexOf(part, StringComparison.OrdinalIgnoreCase) < 0 && title.IndexOf(part, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (++n > 150) continue;
                Say((o.touchable ? "" : "(no touch) ") + path + " | " + title.Replace("\n", " "));
            }
            Say(n + " buttons");
        }

        static void UiText(string part)
        {
            int n = 0;
            foreach (var o in OnScreen())
            {
                var t = o.TryCast<GTextField>();
                if (t == null) continue;
                string path = Hooks.PathOf(o), text = t.text ?? "";
                if (text.Length == 0) continue;
                if (part.Length > 0 && path.IndexOf(part, StringComparison.OrdinalIgnoreCase) < 0 && text.IndexOf(part, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (++n > 120) continue;
                float scale = 1f;
                for (GObject a = o; a != null; a = a.parent) scale *= a.scaleX;
                Say(path + " | size " + t.textFormat.size + " box " + t.width.ToString("0") + "x" + t.height.ToString("0") + " at " + t.x.ToString("0") + "," + t.y.ToString("0") + (t.parent != null ? " in " + t.parent.width.ToString("0") + "x" + t.parent.height.ToString("0") : "") + " text " + t.textWidth.ToString("0") + "x" + t.textHeight.ToString("0")
                    + " " + t.autoSize + (t.singleLine ? " 1line" : "") + " font " + (string.IsNullOrEmpty(t.textFormat.font) ? "-" : t.textFormat.font) + " scale " + scale.ToString("0.00") + " | " + text.Replace("\n", " "));
            }
            Say(n + " texts");
        }

        // Rows of text whose baselines differ: two one-line texts beside each other (same panel or one level apart)
        // that overlap in height and stand 1 to 9 px apart at their baselines. With a path part: every text whose
        // path holds it, with its baseline on the screen and in its parent.
        static void Baselines(string part)
        {
            var root = GRoot.inst;
            var rows = new List<(GTextField t, string path, float x0, float x1, float top, float bottom, float b, float local)>();
            foreach (var o in OnScreen())
            {
                var t = o.TryCast<GTextField>();
                if (t == null || string.IsNullOrEmpty(t.text) || t.parent == null) continue;
                var tf = t._textField;
                if (tf == null) continue;
                float w = tf.textWidth;
                var lines = tf.lines;
                if (lines == null || lines.Count != 1) continue;
                if (!Layout.Baseline(t, out var by)) continue;
                var a = t.LocalToRoot(new Vector2(0f, 0f), root);
                var c = t.LocalToRoot(new Vector2(t.width, t.height), root);
                var b = t.LocalToRoot(new Vector2(0f, by), root);
                rows.Add((t, Hooks.PathOf(o), a.x, c.x, a.y, c.y, b.y, t.y + by));
            }
            int n = 0;
            if (part.Length > 0)
            {
                foreach (var r in rows)
                    if (r.path.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0 && ++n <= 80)
                        Say(r.path + " | size " + r.t.textFormat.size + " baseline " + r.b.ToString("0.0") + " on screen, " + r.local.ToString("0.0") + " in its parent | " + (r.t.text ?? "").Replace("\n", " "));
                Say(n + " texts");
                return;
            }
            for (int i = 0; i < rows.Count; i++)
                for (int j = i + 1; j < rows.Count; j++)
                {
                    var p = rows[i]; var q = rows[j];
                    var pp = p.t.parent; var qp = q.t.parent;
                    bool near = pp.Pointer == qp.Pointer
                        || (pp.parent != null && pp.parent.Pointer == qp.Pointer) || (qp.parent != null && qp.parent.Pointer == pp.Pointer)
                        || (pp.parent != null && qp.parent != null && pp.parent.Pointer == qp.parent.Pointer);
                    if (!near) continue;
                    float over = Math.Min(p.bottom, q.bottom) - Math.Max(p.top, q.top);
                    if (over < 0.5f * Math.Min(p.bottom - p.top, q.bottom - q.top)) continue;
                    float gap = Math.Max(p.x0, q.x0) - Math.Min(p.x1, q.x1);
                    if (gap > 260f || gap < -4f) continue;
                    float d = Math.Abs(p.b - q.b);
                    if (d < 1f || d > 9f) continue;
                    if (++n > 60) continue;
                    Say(d.ToString("0.0") + " px | " + p.t.textFormat.size + " at " + p.b.ToString("0") + " | " + q.t.textFormat.size + " at " + q.b.ToString("0") + " | " + p.path + " | " + q.path);
                }
            Say(n + " pairs; rules moved a text onto a baseline " + Layout.Based + " times");
        }

        // Lists the hidden children of what is on screen, or shows those whose path ends with the given text.
        // For a state the game only shows under a condition that is hard to reach (the Retreat button of a battle).
        static void UiShow(string what)
        {
            int n = 0;
            foreach (var o in OnScreen())
            {
                var c = o.TryCast<GComponent>();
                if (c == null) continue;
                int kids = c.numChildren;
                for (int i = 0; i < kids; i++)
                {
                    var k = c.GetChildAt(i);
                    if (k == null || k.visible) continue;
                    string path = Hooks.PathOf(k);
                    if (what.Length == 0) { if (++n <= 150) Say("hidden: " + path); continue; }
                    if (!path.EndsWith(what, StringComparison.Ordinal)) continue;
                    k.visible = true;
                    n++;
                    Say("shown: " + path);
                }
            }
            Say(n + (what.Length == 0 ? " hidden" : " shown"));
        }

        static void UiClick(string what)
        {
            GObject pick = null;
            var all = OnScreen();
            foreach (var o in all) { var b = o.TryCast<GButton>(); if (b != null && (b.title ?? "") == what) pick = o; }
            if (pick == null) foreach (var o in all) if (Hooks.PathOf(o).EndsWith(what, StringComparison.Ordinal)) pick = o;
            if (pick == null) { Say("nothing on screen matches"); return; }
            Say("pressing " + Hooks.PathOf(pick));
            var button = pick.TryCast<GButton>();
            if (button != null) { button.FireClick(true, true); return; }
            var listener = pick.onClick;
            listener.GetType().GetMethod("Call", Type.EmptyTypes).Invoke(listener, null);
        }
    }

    /// <summary>
    /// Dev only: notes every call of a game method with its text arguments, to learn what a screen does
    /// (which method filters a list when a text is typed into its Search box, and with what).
    ///   probe watch Type Method   start noting;   probe   what was noted since the last look;   probe off
    ///   probe block Type Method   as watch, and the method (one that returns nothing) is not run until "probe off"
    /// </summary>
    internal static class Probe
    {
        static HarmonyLib.Harmony _h;
        static readonly Dictionary<string, int> Calls = new Dictionary<string, int>();
        static int _watched;

        public static string Run(string arg)
        {
            if (arg == "off") { var r = Report(); if (_h != null) _h.UnpatchSelf(); _h = null; Seen.Clear(); return r + "\nprobe off"; }
            if (arg.StartsWith("watch ", StringComparison.Ordinal)) return Watch(arg.Substring(6).Trim(), false);
            if (arg.StartsWith("block ", StringComparison.Ordinal)) return Watch(arg.Substring(6).Trim(), true);
            return Report();
        }

        static string Watch(string arg, bool block)
        {
            var p = arg.Split(' ');
            if (p.Length < 2) return "probe watch|block <Type> <Method>";
            var t = typeof(GameDialogueHelper).Assembly.GetType(p[0]);
            if (t == null) return "no type " + p[0];
            if (_h == null) _h = new HarmonyLib.Harmony("bs_ui_en.probe");
            var pre = new HarmonyLib.HarmonyMethod(typeof(Probe).GetMethod(block ? nameof(BlockPre) : nameof(WatchPre), BindingFlags.Static | BindingFlags.NonPublic));
            var sb = new StringBuilder();
            foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                if (m.Name != p[1]) continue;
                if (block && m.ReturnType != typeof(void)) { sb.AppendLine("not blocked (it returns a value): " + m.Name); continue; }
                try { _h.Patch(m, prefix: pre); sb.AppendLine((block ? "blocking " : "watching ") + t.Name + "." + m.Name + "/" + m.GetParameters().Length); }
                catch (Exception e) { sb.AppendLine("could not watch " + m.Name + ": " + (e.InnerException ?? e).Message); }
            }
            return sb.Length == 0 ? "no method " + p[1] : sb.ToString();
        }

        static readonly Dictionary<Type, object> Seen = new Dictionary<Type, object>();

        public static object LastOf(Type t) => Seen.TryGetValue(t, out var o) ? o : null;

        static void WatchPre(MethodBase __originalMethod, object[] __args, object __instance)
        {
            _watched++;
            if (__instance != null) Seen[__originalMethod.DeclaringType] = __instance;
            var sb = new StringBuilder(__originalMethod.DeclaringType.Name + "." + __originalMethod.Name + "(");
            if (__args != null)
                for (int i = 0; i < __args.Length; i++)
                    sb.Append(i > 0 ? ", " : "").Append(__args[i] == null ? "null" : __args[i] is string s ? "\"" + s + "\"" : __args[i].GetType().Name);
            string key = sb.Append(')').ToString();
            if (Calls.TryGetValue(key, out var n)) Calls[key] = n + 1;
            else if (Calls.Count < 80) Calls[key] = 1;
        }

        // The game's method is not run at all: for a screen that closes itself when the Player is not where
        // the game expects (the fishing screen away from its pond). Until "probe off".
        static bool BlockPre(MethodBase __originalMethod, object[] __args, object __instance)
        {
            WatchPre(__originalMethod, __args, __instance);
            return false;
        }

        static string Report()
        {
            var sb = new StringBuilder();
            sb.AppendLine(_watched + " watched calls");
            foreach (var c in Calls) sb.AppendLine("  " + c.Value + " x " + c.Key);
            _watched = 0;
            Calls.Clear();
            return sb.ToString();
        }
    }
}
