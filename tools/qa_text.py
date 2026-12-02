#!/usr/bin/env python3
"""Consistency checks on the English text (workspace/text/strings_*.tsv). Run from the repository folder.

  python3 tools/qa_text.py                 report the five checks, lists in staged/qa/
  python3 tools/qa_text.py --apply-ellipsis  capitalise after every ellipsis (rule 3), then report
  python3 tools/qa_text.py --apply-starts    capitalise the first word of every line and choice (rule 5), then report

1. check-choices   Choices that differ only in their check, "...（判定：力道9）", must read the same up to
                   "(Check: Strength 9)", and the same as the plain sentence when that exists too.
2. numbers         Texts that differ only in their numbers must read the same apart from the numbers.
3. ellipsis        The first word after an ellipsis starts with a capital, everywhere: "This... This is too unfair.",
                   "In that case... Coming to see you was a trap." (the owner's rule, GitHub issues 6 and 27; until
                   0.1.3 only an opener such as "Hm..." or "Young Lord..." was held to it).
4. result tags     A check result reads one way: (Check passed), (Check failed), (Perception succeeded), (Agility failed),
                   in round and in square brackets.
5. line starts     A line of talk and a choice start with a capital, also when the sentence began in the line before
                   ("...have you seen a, uh..." / "A handsome, dashing young hero named Wolf?"). The game shows each
                   entry of a conversation in a box or a row of its own, so a small first letter reads as a mistake
                   (GitHub issue 41). Held for every text the dialogue scan knows as an entry; a stage direction in
                   round brackets at the start, "(softly) So...", stays as it is and the word after it is checked.
The rules came from the owner's issue reports (GitHub issues 6, 7, 27 and 41); rule 4 from the context review of 2026-11-30.
"""
import glob, json, os, re, sys, collections

FILES = sorted(glob.glob('workspace/text/strings_run_*.tsv')) + ['workspace/text/strings_proof.tsv', 'workspace/text/strings_hand.tsv']
SUF = re.compile(r'[（(]\s*(?:判定|检定)[:：][^（）()]*[）)]\s*$')
ENS = re.compile(r'\s*\(Check:[^()]*\)\s*$')
TAG = r'(?:\[/?[a-z]+\d*(?:=[^\]\n]*)?\]|<[^>\n]{1,40}>)'
ELL = re.compile(r'\.\.\.|…')
SKIP = re.compile(r'(?:\s+|\\n|' + TAG + r'|["“‘\'(（\[])+')

def rows():
    for f in FILES:
        for i, l in enumerate(open(f, encoding='utf-8', newline='').read().split('\n')):
            if l.startswith('#'): continue
            p = l.split('\t')
            if len(p) > 1: yield f, i, p[0], p[1]

def fix_ellipsis(e):
    """Returns the text with rule 3 applied and the list of (words before, word) it changed."""
    at = []
    for m in ELL.finditer(e):
        i = m.end()
        n = SKIP.match(e, i)
        if n: i = n.end()
        # a small letter that starts a word; "s%" and the like are placeholders of the game, not words
        if i < len(e) and 'a' <= e[i] <= 'z' and not re.match(r'[a-z]%', e[i:]): at.append((m.start(), i))
    if not at: return e, []
    out = list(e); done = []
    for st, i in at:
        out[i] = out[i].upper()
        done.append((e[max(0, st - 14):st].strip(), re.match(r"[a-z'-]+", e[i:]).group(0)))
    return ''.join(out), done

OPEN = re.compile(r'(?:\s+|\\n|' + TAG + r'|["“‘\'\[【「『~—–-]|\.\.\.|…|\([^()]*\))+')

def entries():
    """Every text a conversation shows on its own: the Dialogue Text and the Menu Text of the entries."""
    out = set()
    for l in open('base_ref/scan/dialogue.jsonl', encoding='utf-8'):
        d = json.loads(l)
        if d['kind'] != 'entry': continue
        for k in ('Dialogue Text', 'Menu Text'):
            t = d['fields'].get(k)
            if t: out.add(t.replace('\n', '\\n'))
    return out

def fix_start(e):
    """Returns the text with rule 5 applied, and the word it changed or None."""
    m = OPEN.match(e); i = m.end() if m else 0
    if i < len(e) and 'a' <= e[i] <= 'z' and not re.match(r'[a-z]%', e[i:]):
        return e[:i] + e[i].upper() + e[i + 1:], re.match(r"[a-z'-]+", e[i:]).group(0)
    return e, None

def main():
    apply = '--apply-ellipsis' in sys.argv
    os.makedirs('staged/qa', exist_ok=True)
    ENT = entries()
    if '--apply-starts' in sys.argv:
        log = []
        for f in FILES:
            lines = open(f, encoding='utf-8', newline='').read().split('\n'); ch = False
            for i, l in enumerate(lines):
                if l.startswith('#'): continue
                p = l.split('\t')
                if len(p) < 2 or p[0].rstrip('\r') not in ENT: continue
                e, w = fix_start(p[1])
                if w:
                    log.append('%s\t%d\t%s\t%s' % (os.path.basename(f), i + 1, w, e.rstrip('\r')[:80]))
                    p[1] = e; lines[i] = '\t'.join(p); ch = True
            if ch: open(f, 'w', encoding='utf-8', newline='').write('\n'.join(lines))
        open('staged/qa/starts_applied.tsv', 'w', encoding='utf-8').write('\n'.join(log) + '\n')
        print('line starts: capitalised', len(log), 'texts')
    if apply:
        n = 0; log = []
        for f in FILES:
            lines = open(f, encoding='utf-8', newline='').read().split('\n'); ch = False
            for i, l in enumerate(lines):
                if l.startswith('#'): continue
                p = l.split('\t')
                if len(p) < 2: continue
                e, done = fix_ellipsis(p[1])
                if done:
                    n += len(done); log.append('%s\t%d\t%s' % (os.path.basename(f), i + 1, '; '.join('%s... %s' % d for d in done)))
                    p[1] = e; lines[i] = '\t'.join(p); ch = True
            if ch: open(f, 'w', encoding='utf-8', newline='').write('\n'.join(lines))
        open('staged/qa/ellipsis_applied.tsv', 'w', encoding='utf-8').write('\n'.join(log) + '\n')
        print('ellipsis: capitalised', n, 'places in', len(log), 'texts')
    R = list(rows())
    # 1
    g = collections.defaultdict(list); base = {}
    for f, i, z, e in R:
        base[z] = e
        if SUF.search(z): g[SUF.sub('', z)].append((f, i, z, e))
    bad1 = []
    for k, v in g.items():
        es = {ENS.sub('', e) for _, _, _, e in v}
        if len(es) > 1 or (k in base and base[k] not in es): bad1.append((k, v))
    # 2
    d = collections.defaultdict(list)
    for f, i, z, e in R:
        if len(z) < 200 and re.search(r'\d', z): d[re.sub(r'\d+', '#', z)].append((f, i, z, e))
    def shape(e):  # numbers as #, number words as #, singular and plural alike
        e = re.sub(r'\b(one|two|three|four|five|six|seven|eight|nine|ten)\b', '#', re.sub(r'\d+', '#', e), flags=re.I)
        return re.sub(r'(ies|y|s)\b', '', e).lower()
    bad2 = [(k, v) for k, v in d.items() if len({shape(e) for *_, e in v}) > 1]
    # 3
    bad3 = []
    for f, i, z, e in R:
        _, done = fix_ellipsis(e)
        if done: bad3.append((f, i, done))
    # 4: a check result tag reads one way: (Check passed) / (Check failed), (Stat succeeded) / (Stat failed)
    bad4 = []
    for f, i, z, e in R:
        for m in re.finditer(r'[（【]([^（）【】]{0,6})(成功|失败)[）】]', z):
            want = (r'[(\[]Check passed[)\]]' if m.group(2) == '成功' else r'[(\[]Check failed[)\]]') if m.group(1) in ('判定', '判断', '检定', '') else (r'[(\[][A-Z][A-Za-z\' -]* succeeded[)\]]' if m.group(2) == '成功' else r'[(\[][A-Z][A-Za-z\' -]* failed[)\]]')
            if not re.search(want, e): bad4.append((f, i, z, e)); break
    # 5: a line of talk and a choice start with a capital
    bad5 = [(f, i, z, e) for f, i, z, e in R if z in ENT and fix_start(e)[1]]
    with open('staged/qa/report.tsv', 'w', encoding='utf-8') as o:
        for k, v in bad1:
            for f, i, z, e in v: o.write('check-choices\t%s\t%d\t%s\t%s\n' % (os.path.basename(f), i + 1, z, e))
        for k, v in bad2:
            for f, i, z, e in v: o.write('numbers\t%s\t%d\t%s\t%s\n' % (os.path.basename(f), i + 1, z, e))
        for f, i, done in bad3: o.write('ellipsis\t%s\t%d\t%s\n' % (os.path.basename(f), i + 1, '; '.join('%s... %s' % x for x in done)))
        for f, i, z, e in bad4: o.write('result-tags\t%s\t%d\t%s\t%s\n' % (os.path.basename(f), i + 1, z, e))
        for f, i, z, e in bad5: o.write('line-starts\t%s\t%d\t%s\t%s\n' % (os.path.basename(f), i + 1, z, e))
    print('texts', len(R), '| check-choices: groups that differ', len(bad1), '| numbers: groups that differ', len(bad2),
          '| ellipsis: texts with a small letter after an ellipsis', len(bad3), '(%d places)' % sum(len(x[2]) for x in bad3),
          '| result tags in another form', len(bad4), '| lines and choices that start small', len(bad5))
    print('list: staged/qa/report.tsv')
    return 1 if (bad1 or bad3 or bad4 or bad5) else 0

if __name__ == '__main__': sys.exit(main())
