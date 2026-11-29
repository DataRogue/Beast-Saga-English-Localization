"""The twelve old hours in English, as clock times: 7 AM, noon, midnight.

    python tools/fix_hours.py [--check]

Owner's rulings of 2026-11-29: "Hours should be in English", then, on the card that asked how they should read,
"Clock times: 11 PM, noon" (the other choice was animal hours, Hour of the Rat).

How an hour becomes a time. The game's table WeatherTime numbers the hours by the clock hour they start at
(丑时 is 1, 卯时 is 5, 子时 is 23), so:
  - an hour named as a moment is the time it starts: 辰时 "at 7 AM", 卯时 "rest until 5 AM";
  - 子时 is "midnight" and 午时 is "noon", the middle of their two hours, as English says it;
  - 初 is the start (戌初 7 PM), 正 the middle (酉正 6 PM), 午时三刻 is "high noon";
  - a quest goal that the player has to meet inside the hour gives the two hours: "between 7 and 9 AM";
  - the twelve names on their own (the table's labels) are the start as well: the pass-time screen
    writes "Wait until <label>" and waits until the hour starts ("Wait until 11 AM").
  - a count of old hours in a game rule ("lasts 12 hours" of the old kind) is twice as many clock hours;
    such rows are in the table too, and the counts the screens show ("1时辰") are in strings_hand.tsv.
    Old hours as a loose span of time in talk ("half an hour") were left as the run wrote them.
The clock pictures show the middle of each hour (12, 2, 4 ...), see tools/build_art.py.

It works in two steps, on every row of workspace/text/strings*.tsv whose Chinese names one of the hours, in place:
  1. the run wrote most hours in pinyin (Zi Hour, the Mao Hour): bring them to one form, "Hour of the Rat";
  2. replace that form by the clock time, row by row, from the table below. The wording depends on the sentence,
     so the table is made by hand. A row is found by the SHA-1 of its Chinese (the game's text is not in git);
     each entry is a phrase of the English and what it becomes.
Running it twice changes nothing. --check only lists what would change. A row that names an hour and still says
"Hour of the ..." after both steps is reported: it needs an entry.
"""
import glob
import hashlib
import re
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
BRANCH = "子丑寅卯辰巳午未申酉戌亥"
PINYIN = ["Zi", "Chou", "Yin", "Mao", "Chen", "Si", "Wu", "Wei", "Shen", "You", "Xu", "Hai"]
ANIMAL = ["Rat", "Ox", "Tiger", "Rabbit", "Dragon", "Snake", "Horse", "Goat", "Monkey", "Rooster", "Dog", "Pig"]
HOUR = dict(zip(PINYIN, ANIMAL), **{a: a for a in ANIMAL})      # "Rooster hour" becomes "Hour of the Rooster" too
# 戍 and 戊 are how the game sometimes writes 戌; 初 and 正 are the start and the middle of an hour
SOURCE = re.compile("[%s戍戊][时初正]" % BRANCH)
PIN = re.compile(r"(?:(?P<lead>\b[A-Za-z]+) )?\b(?P<p>%s)[ -][Hh]our\b" % "|".join(PINYIN + ANIMAL))
LOWER = re.compile(r"\bhour of the (?=%s\b)" % "|".join(ANIMAL))
LEFT = re.compile(r"\b[Hh]our of (?:the )?(?:%s)\b" % "|".join(PINYIN + ANIMAL), re.I)
NEEDS_ARTICLE = {"at", "until", "by", "before", "after", "around", "from", "till", "past", "about", "to"}

# SHA-1 of the Chinese (first 12 hex digits) -> phrases of the English and what they become
CLOCK = {'0cafeb6b1bd8': [['The Hour of the Rat has come.', 'The midnight hour has come.']],
 '9aa21c231fea': [['at the Hour of the Rabbit tomorrow', 'at 5 AM tomorrow']],
 'c58072096ebe': [['At midnight, in the Hour of the Rat, go to', 'At midnight (11 PM to 1 AM), go to']],
 'f1d92f83efee': [['Head to West Lake Ferry before the Hour of the Dragon and', 'Head to West Lake Ferry between 7 and 9 AM and']],
 '1e824f71b0b7': [['around the Hour of the Rooster', 'around 5 PM']],
 '08eb86f066e6': [['at the Hour of the Dragon to poison', 'between 7 and 9 AM to poison']],
 'ab056c004a28': [['at the Hour of the Dragon', 'at 7 AM']],
 '6f02c270b2a5': [['At the Hour of the Tiger the Immortal', 'At 3 AM the Immortal'],
                  ['originally set the Hour of the Rat, so why does it say the Hour of the Ox now?',
                   'originally set midnight, so why does it say 1 AM now?'],
                  ['so for now we follow the Hour of the Ox', 'so for now we keep to 1 AM']],
 '25b61da99a96': [['Hour of the Tiger:', '3 AM:'],
                  ['Hour of the Rabbit:', '5 AM:'],
                  ['Hour of the Dragon:', '7 AM:'],
                  ['Hour of the Snake:', '9 AM:'],
                  ['Hour of the Horse:', '11 AM:'],
                  ['Hour of the Goat:', '1 PM:'],
                  ['Hour of the Monkey:', '3 PM:'],
                  ['Hour of the Rooster:', '5 PM:'],
                  ['Hour of the Dog:', '7 PM:']],
 'bb2a8c0cdb67': [['At the Hour of the Rat tonight', 'At midnight tonight']],
 'dff855f90fe2': [['after the Hour of the Rat', 'after midnight']],
 'da358a531fa5': [['Hour of the Ox', '1 AM']],
 '7da20a1e2269': [['Hour of the Horse', '11 AM']],
 'd7478ac0c405': [['Hour of the Goat', '1 PM']],
 '77b34ab3a174': [['Hour of the Monkey', '3 PM']],
 '034f45412102': [['Hour of the Rooster', '5 PM']],
 '28d69e28cb3e': [['Hour of the Dog', '7 PM']],
 'fe71e186245c': [['Hour of the Pig', '9 PM']],
 'af10149aedf2': [['Hour of the Rat', '11 PM']],
 'b711b381e017': [['Hour of the Tiger', '3 AM']],
 '380433ed6847': [['Hour of the Rabbit', '5 AM']],
 '5a9b62fdb3c5': [['Hour of the Dragon', '7 AM']],
 '5ca949bbb6eb': [['Hour of the Snake', '9 AM']],
 'c40fbf7cf5af': [['until the Hour of the Rabbit', 'until 5 AM']],
 '3577df6427ad': [['until the Hour of the Rabbit', 'until 5 AM']],
 '4537cb45d47f': [['until the Hour of the Rabbit', 'until 5 AM']],
 '492203fd9731': [['until the Hour of the Rabbit', 'until 5 AM']],
 '8bc065e5ac02': [['Until the Hour of the Rabbit', 'Until 5 AM']],
 'ae3b340b5f0e': [["The Hour of the Horse's third quarter hasn't come.", "It isn't high noon yet."]],
 '8f3c08450aa1': [["the Hour of the Horse's third quarter has arrived", 'high noon has arrived']],
 '69f4e69c10e0': [['gets up every Hour of the Tiger, to practice this move', 'gets up at 3 AM every day, to practice this move']],
 '139d1ee2e12b': [['At the Hour of the Rat tonight', 'At midnight tonight']],
 '29709ea849e3': [['at the Hour of the Dragon tomorrow', 'at 7 AM tomorrow']],
 '26fb1e21130a': [['at the Hour of the Monkey on', 'at 3 PM on']],
 'f3d05aaad652': [["the third quarter of noon hasn't come", "it isn't high noon yet"]],
 '291df633167b': [['The third quarter of the noon hour has come.', 'High noon has come.']],
 'ed8c6489030f': [['after the bell of the Hour of the Rooster rang', 'after the 5 PM bell rang']],
 '045dc79c0865': [['at the Hour of the Dog', 'at 7 PM'], ['at the Hour of the Pig sharp', 'at 9 PM sharp']],
 'a6a24f1e1021': [['Tonight at the Hour of the Rat', 'Tonight at midnight']],
 '43fd45bd708c': [['Hour of the Rat. Dark', 'Midnight. Dark']],
 '2c95e513e1c7': [['at the Hour of the Rabbit tomorrow', 'at 5 AM tomorrow']],
 '14cb8cd46297': [['the Hour of the Dog had come', 'it was past 7 PM']],
 'd42df1f9e405': [['about the Hour of the Rat', 'about midnight']],
 '9b97be0646e3': [["The Hour of the Rat?—We're getting up at the Hour of the Rat?", "Midnight?—We're getting up at midnight?"]],
 '12078fcbcaac': [['the end of the Hour of the Tiger', '5 AM']],
 '9022efa9e3cf': [["it's the Hour of the Rat now, and we still have two or three hours", "it's midnight now, and we still have four or five hours"]],
 'eb76580871a9': [['At the third quarter of the noon hour', 'At high noon']],
 'fac1a2b1c73b': [['the Hour of the Rat Frost-Dew Ginseng', 'the Midnight Frost-Dew Ginseng']],
 '75725d370b20': [['around the Hour of the Rat', 'around midnight']],
 '9977e0252ab9': [['at the Hour of the Rat', 'at midnight']],
 'd7b1cbffc305': [['Tomorrow at the Hour of the Dragon', 'Tomorrow at 7 AM']],
 '47fa6d9f9be3': [['the start of the Hour of the Dog', '7 PM']],
 '7a44876d3603': [['it is already halfway through the early Hour of the Dog', 'it is already past half past seven']],
 '45d265bf3093': [['the early Hour of the Dog', '7 PM']],
 'a28f3e0f8a5e': [['at the early Hour of the Dog', 'at 7 PM']],
 '763754a7acec': [['Tomorrow at the Hour of the Dragon', 'Tomorrow at 7 AM']],
 'a0813e0dd27d': [['the start of the Hour of the Dragon', '7 AM']],
 '12b9a922cb61': [['at the Hour of the Dragon today', 'at 7 AM today']],
 '85df9fc88501': [['Midway through the Hour of the Rooster', 'At 6 PM']],
 '38840ff45f2f': [['at the start of the hour of xu', 'at 7 PM']],
 'efe2becb5163': [['The Hour of the Dog begins soon', 'It is almost 7 PM']],
 '42dc47e66c8a': [['Hour of the Rat', 'Midnight']],
 'a281ad3adb28': [['Hour of the Ox', '1 AM']],
 '523de02cfa92': [['Hour of the Snake', '9 AM']],
 'd09f7c77ef6a': [['At the Hour of the Monkey', 'At 3 PM']],
 'ae8a35a2ce88': [['at the Hour of the Dragon tomorrow', 'at 7 AM tomorrow']],
 '5f0a4d36881e': [['At the third quarter of the Hour of the Rat', 'At a quarter to midnight']],
 '4e973b954806': [["Noon's Third Quarter", 'High Noon']],
 # a rule that counts old hours: twelve of them are a full day on the clock
 '3cf24cedf4f0': [['for 12 hours', 'for 24 hours']]}


def one_form(en):
    """Step 1: every way the run wrote an hour becomes "Hour of the <animal>"."""
    def one(m):
        lead, hour = m.group("lead"), "Hour of the " + HOUR[m.group("p")]
        if not lead:
            return hour
        if lead.lower() in NEEDS_ARTICLE:
            return f"{lead} the {hour}"
        return f"{lead} {hour}"
    # a line break is written as backslash-n in the files: keep it from gluing onto the next word
    en = en.replace("\\n", "\n")
    return LOWER.sub("Hour of the ", PIN.sub(one, en)).replace("\n", "\\n")


def clock(zh, en):
    """Step 2: the row's phrases from the table."""
    for old, new in CLOCK.get(hashlib.sha1(zh.encode("utf-8")).hexdigest()[:12], ()):
        en = en.replace(old, new)
    return en


def main(argv):
    check = "--check" in argv
    total, left = 0, 0
    for f in sorted(glob.glob(str(REPO / "workspace" / "text" / "strings*.tsv"))):
        lines = open(f, encoding="utf-8", newline="").read().split("\n")
        changed = 0
        for i, l in enumerate(lines):
            if not l or l[0] == "#" or "\t" not in l:
                continue
            zh, en = l.split("\t", 1)
            if not SOURCE.search(zh) and hashlib.sha1(zh.encode("utf-8")).hexdigest()[:12] not in CLOCK:
                continue
            new = clock(zh, one_form(en))
            if LEFT.search(new):
                left += 1
                print(f"{Path(f).name}:{i + 1}: still an old hour, add it to the table: {new[:90]}")
            if new != en:
                changed += 1
                if check:
                    print(f"{Path(f).name}: {en[:90]}\n    -> {new[:90]}")
                lines[i] = zh + "\t" + new
        if changed and not check:
            open(f, "w", encoding="utf-8", newline="").write("\n".join(lines))
        total += changed
        if changed:
            print(f"{Path(f).name}: {changed} rows")
    print(f"{total} rows {'would change' if check else 'changed'}, {left} still name an old hour")
    return 1 if left else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
