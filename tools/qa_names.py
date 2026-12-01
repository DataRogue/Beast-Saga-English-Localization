"""One thing, one English name: checks over all text tables for names that belong together but were
translated apart (two halves of one manual with different words, a place with two names).

    python3 tools/qa_names.py            counts; exit 1 when something new is found
    python3 tools/qa_names.py --list     the findings
    python3 tools/qa_names.py --accept   writes every finding of the twin check to the accepted list

1. Sets: names that differ only in a part mark (上/下, 其一/其二, 第N章 ...) must have one English shape.
   Never accepted: fix the rows.
2. Twins: short names that differ in one character must share their English words but for at most two.
   Many twins are honest (two different things); those stand in glossary/qa_names_accepted.tsv, so the
   check fails only for a group that is new or whose English changed.
3. Kinds: a short name that ends in a weapon word (剑 刀 匕首 枪 棍 鞭 弓 斧 锤 戟) must say that kind of weapon in
   English (无用短剑 was a "Dagger" while 短剑 is a short sword everywhere else: GitHub issue 25). A person's name
   that ends in such a character and a free rendering that was looked at stand in the accepted list as "kind ...".
"""
import glob, re, collections, sys, os

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ACCEPTED = os.path.join(REPO, 'glossary', 'qa_names_accepted.tsv')
MARK = re.compile(r'[（(]([上中下一二三四五六七八九十]{1,2}|\d{1,2})[）)]|(?<=[·之卷篇章其])([上中下一二三四五六七八九十])(?=$|[篇卷册章）)])'
                  r'|([上中下])(?=[篇卷册部]$)|(?<=第)([一二三四五六七八九十\d]{1,2})(?=[篇卷册章部式重层])')
EN = re.compile(r'\b(Upper|Middle|Lower|Top|Bottom|First|Second|Third|Fourth|Fifth|One|Two|Three|Four|Five|Six|Seven|Eight|Nine|Ten'
                r'|I{1,3}|IV|V|VI{0,3}|IX|X|Part|Vol\.?|Volume|Book|Scroll|Chapter|Half|\d+)\b', re.I)
HAN = re.compile(r'^[一-鿿（）()·\d]+$')


def rows():
    r = {}
    for f in sorted(glob.glob(os.path.join(REPO, 'workspace', 'text', 'strings*.tsv'))):
        for line in open(f, encoding='utf-8'):
            if line.startswith('#') or '\t' not in line: continue
            k, v = line.rstrip('\r\n').split('\t', 1)
            if v: r[k] = v
    return r


def sets(r):
    groups = collections.defaultdict(list)
    for zh, en in r.items():
        if len(zh) > 24 or '\\n' in zh or not MARK.search(zh): continue
        groups[MARK.sub('#', zh)].append((zh, en))
    bad = []
    for key, mem in sorted(groups.items()):
        if len(mem) < 2: continue
        shapes = collections.defaultdict(list)
        for zh, en in mem:
            s = re.sub(r'[\s()\-:,.]+', ' ', EN.sub('#', en)).strip().lower()
            shapes[re.sub(r'(# ?)+', '# ', s).strip()].append((zh, en))
        if len(shapes) > 1: bad.append((key, mem))
    return bad


def twins(r):
    names = {}
    for k, v in r.items():
        if 3 <= len(k) <= 14 and HAN.match(k) and len(v) < 60:
            names.setdefault(re.sub(r'\d+', '0', k), re.sub(r'\d+', '0', v))
    g = collections.defaultdict(list)
    for k in names:
        if len(k) < 4: continue
        for i in range(len(k)):
            if k[i] not in '0（）()': g[k[:i] + '#' + k[i + 1:]].append(k)
    def words(s): return re.findall(r"[A-Za-z0-9']+", s.lower())
    def split(a, b):
        i = 0
        while i < len(a) and i < len(b) and a[i] == b[i]: i += 1
        j = 0
        while j < len(a) - i and j < len(b) - i and a[-1 - j] == b[-1 - j]: j += 1
        return a[i:len(a) - j], b[i:len(b) - j], i + j
    bad, seen = [], set()
    for kk, mem in g.items():
        if len(mem) < 2 or len(mem) > 12: continue
        flag = False
        for x in range(len(mem)):
            for y in range(x + 1, len(mem)):
                ma, mb, common = split(words(names[mem[x]]), words(names[mem[y]]))
                if common == 0 or len(ma) != len(mb) or len(ma) > 2: flag = True
        key = tuple(sorted(mem))
        if flag and key not in seen:
            seen.add(key); bad.append(' | '.join('%s = %s' % (m, names[m]) for m in key))
    return sorted(bad)


KINDS = {'匕首': ['dagger'], '剑': ['sword'], '刀': ['saber', 'blade', 'knife', 'cleaver', 'broadsword', 'machete', 'scalpel', 'razor'],
         '枪': ['spear', 'lance'], '棍': ['staff', 'rod', 'cudgel', 'stick', 'club'], '鞭': ['whip', 'lash'], '弓': ['bow'],
         '斧': ['axe'], '锤': ['hammer', 'mallet', 'mace'], '戟': ['halberd']}


def kinds(r):
    out = []
    for zh, en in sorted(r.items()):
        if not (2 <= len(zh) <= 7 and re.match(r'^[一-鿿]+$', zh)): continue
        for h in sorted(KINDS, key=len, reverse=True):
            if zh.endswith(h):
                if not any(w in en.lower() for w in KINDS[h]): out.append('kind %s = %s' % (zh, en))
                break
    return out


def main():
    r = rows()
    s, t = sets(r), twins(r)
    t += kinds(r)
    if '--accept' in sys.argv:
        with open(ACCEPTED, 'w', encoding='utf-8', newline='\n') as o:
            o.write('# Twin names looked at and found to be right (tools/qa_names.py --accept writes this file).\n')
            o.write('# One group per line; a group that changes or a new one makes the check fail until it is fixed or accepted.\n')
            for line in t: o.write(line + '\n')
        print('accepted', len(t), 'twin groups')
        t_new = []
    else:
        known = set()
        if os.path.exists(ACCEPTED):
            known = {l.rstrip('\r\n') for l in open(ACCEPTED, encoding='utf-8') if not l.startswith('#')}
        t_new = [x for x in t if x not in known]
    print('names: sets with more than one English shape %d | twin names: %d looked at before, %d new' % (len(s), len(t) - len(t_new), len(t_new)))
    if '--list' in sys.argv or s or t_new:
        for key, mem in s:
            print('set ' + key)
            for zh, en in mem: print('    %s\t%s' % (zh, en))
        for x in t_new[:60]: print('twin ' + x)
    return 1 if (s or t_new) else 0


if __name__ == '__main__': sys.exit(main())
