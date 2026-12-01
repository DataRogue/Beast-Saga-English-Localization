#!/usr/bin/env python3
"""Patterns for the texts the game's code fills in before showing them.

The code holds templates such as "{0}升为{1}级". The game fills the blanks first, so the plugin never
sees the template itself and a plain translation of it never matches. This turns every such template
that has English into a pattern row (regex TAB replacement) the plugin can match on the filled-in text.

  python3 tools/build_code_patterns.py            writes workspace/text/patterns_code.tsv

Reads base_ref/scan/code.jsonl (the code's texts) and workspace/text/strings*.tsv (their English).
Templates that are only the game's own error and debug messages are left out.
"""
import glob
import json
import os
import re
import sys

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CODE = os.path.join(REPO, 'base_ref', 'scan', 'code.jsonl')
TEXT = os.path.join(REPO, 'workspace', 'text')
OUT = os.path.join(TEXT, 'patterns_code.tsv')

HAN = re.compile(r'[\u3400-\u4dbf\u4e00-\u9fff]')
BLANK = re.compile(r'\{(\d)\}')
# marks of messages meant for the game's makers, never shown to a player
DEBUG = ('失败', '出错', '丢失', '不存在', '并未存在', '重复', 'ECS', 'UI对象', 'GUID', '恢复值', '减少值',
         '减血值', '完成{', '时间{', '地图{', '信息{', '文件', '请求', '线程', '参数', '注册', '监控',
         '道具为', '提供护甲', '山海录伤害', 'InfoFormat', '步骤', '任务控制', '自动化任务')
# '发现{' stood in this list for the ECS messages ("发现ID [{0}] 重复的实体"), which 'ECS' and 'GUID' catch anyway. It also
# threw out "发现{0}", the banner the player sees on reaching a new place (GitHub issue 29).


def english():
    en = {}
    files = sorted(glob.glob(os.path.join(TEXT, 'strings*.tsv')))
    files.sort(key=lambda f: os.path.basename(f) == 'strings_hand.tsv')   # hand rows win
    for f in files:
        for line in open(f, encoding='utf-8'):
            if line.startswith('#') or '\t' not in line:
                continue
            k, v = line.rstrip('\n').split('\t', 1)
            if v:
                en[k.replace('\\n', '\n')] = v.replace('\\n', '\n')
    return en


def row(src, en):
    order = BLANK.findall(src)
    if len(set(order)) != len(order) or set(order) != set(BLANK.findall(en)):
        return None
    if len(HAN.findall(BLANK.sub('', src))) < 2:        # "{0}级" would catch half the game
        return None
    parts = BLANK.split(src)                              # literal, blank, literal, ...
    rx = ''.join(re.escape(p) if i % 2 == 0 else '(.+?)' for i, p in enumerate(parts))
    if src.endswith('}'):
        rx = rx[:-len('(.+?)')] + '(.+)'
    group = {n: i + 1 for i, n in enumerate(order)}
    rep = en.replace('\\', '\\\\').replace('$', '$$')
    rep = BLANK.sub(lambda m: '{{%d}}' % group[m.group(1)], rep)
    # re.escape puts a backslash before a line break, a space and a hash: write the first as \n, drop the others
    rx = rx.replace('\\\n', '\\n').replace('\\\r', '\\r').replace('\\\t', '\\t').replace('\\ ', ' ').replace('\\#', '#')
    rep = rep.replace('\n', '\\n').replace('\r', '\\r').replace('\t', '\\t')
    return rx, rep


def main():
    en = english()
    rows, skipped = [], 0
    seen = set()
    for line in open(CODE, encoding='utf-8'):
        t = json.loads(line)['text']
        if t in seen or not BLANK.search(t) or not HAN.search(t):
            continue
        seen.add(t)
        if any(d in t for d in DEBUG) or t not in en or t[0] in '，。：；':     # a tail the code adds to another text
            skipped += 1
            continue
        r = row(t, en[t])
        if r:
            rows.append((t, r))
        else:
            skipped += 1
    rows.sort(key=lambda x: -len(BLANK.sub('', x[0])))   # the most specific first
    with open(OUT, 'w', encoding='utf-8', newline='\n') as f:
        f.write('# Made by tools/build_code_patterns.py from the templates in the game\'s code. Do not edit by hand.\n')
        f.write('# Regex (whole text) TAB replacement. {{1}} is looked up in the translations, or copied if it has no Chinese.\n')
        for _, (rx, rep) in rows:
            f.write(rx + '\t' + rep + '\n')
    print('%d patterns written to %s, %d templates left out' % (len(rows), os.path.relpath(OUT, REPO), skipped))


if __name__ == '__main__':
    sys.exit(main())
