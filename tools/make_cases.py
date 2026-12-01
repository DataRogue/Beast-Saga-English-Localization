#!/usr/bin/env python3
"""Texts as the game shows them at run time, made up from its tables: the input of the plugin's self-test.

    python3 tools/make_cases.py            writes <game>/BepInEx/plugins/BS_UI_EN/selftest_in.txt
    python3 tools/make_cases.py --read     reads selftest_out.tsv back and says what the plugin left Chinese

The plugin finds a whole text in its tables. Many texts never reach it whole: the game writes numbers into
them first, or glues a value, a colour and an explanation together. check_coverage.py cannot see those,
and each one used to be found only when a player met it. This makes the filled-in forms up for every text
that has a blank, and the dev command "selftest" (game running, Dev Commands on) asks the plugin's own
lookup for each one. Run it after any change to the tables or to TextStore.cs; release.py expects
selftest_out.tsv to list nothing under "none".

Cases:
  slot     a row with letter slots (N, K, T, M): whole numbers, a decimal, a negative number
  var      a quest step or line with [var=...]: a number in its place
  code     a template of the game's code ({0}, {1}): a number in the blanks
  tip      an attribute explanation behind its value, in the four ways the game writes it
           (plain, coloured value, value with a bonus, value with a penalty), brackets of either width
  talent   a skill talent's tip: the game glues "需要<life skill>等级  <level>" and the talent's effect line
           with a line break (GitHub issue 24); every effect line of the skill data, every life skill
  float    the float tip when a slot kind is full, "<slot kind>槽位不足" (GitHub issue 21)
"""
import glob
import json
import os
import re
import sys

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TEXT = os.path.join(REPO, 'workspace', 'text')
PLUGIN = os.path.join(os.path.dirname(REPO), 'BepInEx', 'plugins', 'BS_UI_EN')
HAN = re.compile(r'[㐀-䶿一-鿿]')
SLOT = re.compile(r'(?<![A-Za-z])[NKTM](?![A-Za-z])')
VAR = re.compile(r'\[var=[^\]]*\]')
BLANK = re.compile(r'\{(\d)\}')
DEBUG = ('失败', '出错', '丢失', '不存在', '并未存在', '重复', 'ECS', 'UI对象', 'GUID', '恢复值', '减少值',
         '减血值', '完成{', '时间{', '地图{', '信息{', '发现{', '文件', '请求', '线程', '参数', '注册', '监控',
         '道具为', '提供护甲', '山海录伤害', 'InfoFormat', '步骤', '任务控制', '自动化任务')


def rows():
    en = {}
    for f in sorted(glob.glob(os.path.join(TEXT, 'strings*.tsv'))):
        for line in open(f, encoding='utf-8'):
            if line.startswith('#') or '\t' not in line:
                continue
            k, v = line.rstrip('\n').split('\t', 1)
            if v:
                en[k] = v
    return en


def source():
    out = []
    with open(os.path.join(REPO, 'base_ref', 'game_source.tsv'), encoding='utf-8', errors='replace') as f:
        next(f)
        for line in f:
            p = line.rstrip('\n').split('\t')
            if len(p) >= 6:
                out.append((p[0], p[1], p[4], p[5]))
    return out


def fill(text, values):
    return SLOT.sub(lambda m: values[m.group(0)], text)


def make():
    en = rows()
    cases = []          # (kind, text) with the text escaped as the tables hold it
    for zh, e in en.items():
        if not (SLOT.search(zh) and HAN.search(zh) and SLOT.search(e)):
            continue
        if re.search(r'_[A-Za-z0-9]{3,}', zh):          # an internal name (a test character), never shown
            continue
        cases.append(('slot', fill(zh, {'N': '7', 'K': '25', 'T': '3', 'M': '2'})))
        cases.append(('slot', fill(zh, {'N': '12.5', 'K': '7.5', 'T': '1', 'M': '10'})))
        # a negative value, where the row does not write a sign itself
        neg = re.sub(r'(?<![+\-－A-Za-z])N(?![A-Za-z])', '-7', zh)
        if neg != zh:
            cases.append(('slot', fill(neg, {'N': '7', 'K': '25', 'T': '3', 'M': '2'})))
    src = source()
    for kind, status, key, text in src:
        if '[var=' in text and status == 'shown':
            cases.append(('var', VAR.sub('3', text)))
        if kind == 'code' and BLANK.search(text) and HAN.search(text) and text in en and not any(d in text for d in DEBUG):
            cases.append(('code', BLANK.sub('5', text)))
    for kind, status, key, text in src:
        if 'paraphrase' in key and HAN.search(text) and text in en:
            cases.append(('tip', '10 (%s)' % text))
            cases.append(('tip', '10（%s）' % text))
            cases.append(('tip', '[color=#4a90e2]10[/color]（%s）' % text))
            cases.append(('tip', '[color=#4a90e2]10[/color](%s)' % text))
            cases.append(('tip', '10 [color=#00ff00]+2[/color]（%s）' % text))
            cases.append(('tip', '10[color=#ff0000]-3[/color](%s)' % text))
    scan = os.path.join(REPO, 'base_ref', 'scan', 'strings.jsonl')
    if os.path.exists(scan):
        effects = []
        for line in open(scan, encoding='utf-8'):
            if '"SkillDataSet"' in line and '"DesUI"' in line:
                t = json.loads(line)['text']
                if t and HAN.search(t) and t not in effects:
                    effects.append(t)
        for t in effects:
            cases.append(('talent', '需要说服等级  35\\n' + fill(t, {'N': '7', 'K': '5', 'T': '3', 'M': '2'})))
        for skill in ('说服', '医术', '开锁', '巧艺', '铁匠', '织锦', '厨艺'):
            cases.append(('talent', '需要%s等级  20\\n买卖价格优化 5%%' % skill))
    for slot in ('武学', '大周天', '小周天'):
        cases.append(('float', slot + '槽位不足'))
    seen, lines = set(), []
    for kind, text in cases:
        if text in seen:
            continue
        seen.add(text)
        lines.append(text)
    os.makedirs(PLUGIN, exist_ok=True)
    with open(os.path.join(PLUGIN, 'selftest_in.txt'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(lines) + '\n')
    with open(os.path.join(REPO, 'staged', 'selftest_kinds.json'), 'w', encoding='utf-8') as f:
        json.dump({t: k for k, t in cases}, f, ensure_ascii=False)
    count = {}
    for k, t in cases:
        count[k] = count.get(k, 0) + 1
    print('%d texts written to selftest_in.txt: %s' % (len(lines), ', '.join('%s %d' % kv for kv in sorted(count.items()))))


def read(show):
    kinds = {}
    try:
        kinds = json.load(open(os.path.join(REPO, 'staged', 'selftest_kinds.json'), encoding='utf-8'))
    except OSError:
        pass
    none, pieces, partial = [], [], []
    with open(os.path.join(PLUGIN, 'selftest_out.tsv'), encoding='utf-8') as f:
        next(f)
        for line in f:
            p = line.rstrip('\n').split('\t')
            if len(p) < 3:
                continue
            (none if p[0] == 'none' else pieces if p[0] == 'pieces' else partial).append(p)
    print('without English: %d; put together from pieces: %d; English with Chinese left in it: %d' % (len(none), len(pieces), len(partial)))
    # the result for tools/release.py, which packages only after a clean self test newer than the text tables
    os.makedirs(os.path.join(REPO, 'staged', 'qa'), exist_ok=True)
    with open(os.path.join(REPO, 'staged', 'qa', 'selftest.txt'), 'w', encoding='utf-8') as o:
        o.write('none %d partial %d pieces %d texts %d\n' % (len(none), len(partial), len(pieces), len(none) + len(partial) + len(pieces)))
    for name, group in (('none', none), ('partial', partial), ('pieces', pieces)):
        for p in group[:show]:
            print('%s\t%s\t%s\t%s' % (name, kinds.get(p[1], '?'), p[1], p[2]))
    return 1 if none or partial else 0


if __name__ == '__main__':
    if '--read' in sys.argv:
        n = [a for a in sys.argv[1:] if a.isdigit()]
        sys.exit(read(int(n[0]) if n else 40))
    make()
