#!/usr/bin/env python3
"""Consistency checks on the English text (workspace/text/strings_*.tsv). Run from the repository folder.

  python3 tools/qa_text.py                 report the four checks, lists in staged/qa/
  python3 tools/qa_text.py --apply-ellipsis  capitalise after an opener + ellipsis (rule 3), then report

1. check-choices   Choices that differ only in their check, "...（判定：力道9）", must read the same up to
                   "(Check: Strength 9)", and the same as the plain sentence when that exists too.
2. numbers         Texts that differ only in their numbers must read the same apart from the numbers.
3. ellipsis        After an interjection ("Hm...", "Ah...") or a form of address ("Young Lord...") that stands
                   alone at the start of a sentence, the next word starts with a capital. A pause inside a
                   sentence ("I... don't know"), a repeated word ("Ow... ow") stay as they are.
4. result tags     A check result reads one way: (Check passed), (Check failed), (Perception succeeded), (Agility failed).
The rules came from the owner's issue reports of 2026-11-30 (GitHub issues 6 and 7); rule 4 from the context review of the same day.
"""
import glob, os, re, sys, collections

FILES = sorted(glob.glob('workspace/text/strings_run_*.tsv')) + ['workspace/text/strings_proof.tsv', 'workspace/text/strings_hand.tsv']
SUF = re.compile(r'[（(]\s*(?:判定|检定)[:：][^（）()]*[）)]\s*$')
ENS = re.compile(r'\s*\(Check:[^()]*\)\s*$')
TAG = r'(?:\[[^\]\n]{1,24}\]|<[^>\n]{1,40}>)'
ELL = re.compile(r'(\.\.\.|…)(\s+)((?:' + TAG + r')*)([a-z])')
INTJ = set('''hm hmm hmmm hmph humph ah aah ahh oh ooh ohh uh uhh um umm er erm eh huh heh hehe hehehe ha haha hahaha
 mm mmm mhm sigh cough ahem ugh tsk wow whoa alas hey oi ouch aiya aiyo hic pah bah phew yawn gulp well ai aye oho
 gah argh urgh hah ho yes yeah no nope right okay ok fine good wait'''.split())
TITLES = set(x.lower() for x in '''Young Lord|Young Master|Master|Senior Sister|Senior Brother|Junior Sister|Junior Brother|Brother|Sister|Sir|Miss|Madam|
Young Hero|Hero|Boss|Chief|Elder|Uncle|Auntie|Aunt|Grandpa|Grandma|Father|Mother|Dad|Mom|Papa|Mama|Your Majesty|Your Highness|My lord|Milord|
My lady|Benefactor|Friend|Kid|Child|Lad|Girl|Boy|Big Brother|Big Sister|Little Brother|Little Sister|Old Man|Granny|Teacher|Doctor|Captain|
General|Lord|Lady|Madam|Shopkeeper|Innkeeper|Officer|Constable|Daoist|Reverend|Abbot|Immortal|Senior|Junior|Disciple|Sect Leader|Leader|
Young Miss|Young Lady|Husband|Wife|Darling|Son|Daughter|Everyone|Gentlemen|Ladies|Folks|Brothers|Sisters|Guys|Sire|Hall Master|Palace Master'''.replace('\n', '').split('|'))
STARTERS = set('''you your you're you've you'll we we're we've let let's please what what's why how where when who who's do don't did didn't can
 can't could couldn't would wouldn't will won't are aren't there there's this that that's it it's my if forgive thank thanks sorry listen look
 come go help save spare run stop take tell say speak answer hurry quick quickly today tonight tomorrow now here about'''.split())

def rows():
    for f in FILES:
        for i, l in enumerate(open(f, encoding='utf-8', newline='').read().split('\n')):
            if l.startswith('#'): continue
            p = l.split('\t')
            if len(p) > 1: yield f, i, p[0], p[1]

def names():
    out = set()
    try:
        for l in open('glossary/glossary.tsv', encoding='utf-8'):
            p = l.rstrip('\n').split('\t')
            if len(p) > 2 and p[2] == 'person' and 1 <= len(p[1].split()) <= 3 and re.fullmatch(r"[A-Za-z' -]+", p[1]): out.add(p[1].lower())
    except OSError: pass
    return out

def lead_of(t, pos):
    """The words between the start of the sentence and the ellipsis at pos."""
    s = t[:pos]; s = re.sub(TAG, ' ', s)
    cut = 0
    # A sentence starts at the start of the text, after . ! ? or a new line; an ellipsis does not start one, so an
    # interjection in the middle of a sentence ("not now... cough... you will") is not an opener.
    for m in re.finditer(r'(?<!\.)\.["”\')\]]*\s|[!?~]["”\')\]]*\s|\n', s): cut = m.end()
    return re.sub(r"[^A-Za-z' ,-]", ' ', s[cut:]).strip(' ,-')

def fix_ellipsis(e, people):
    """Returns the text with rule 3 applied and the list of (lead, word) it changed."""
    out = []; done = []; last = 0
    for m in ELL.finditer(e):
        lead = lead_of(e, m.start())
        words = [w for w in re.split(r'[ ,]+', lead.lower()) if w]
        nxt = re.match(r"[a-z']+", e[m.start(4):]).group(0)
        cap = False
        if words and len(words) <= 3 and nxt != words[-1]:
            if all(w in INTJ for w in words): cap = True
            elif (lead.lower() in TITLES or lead.lower() in people) and nxt in STARTERS: cap = True
        if cap:
            out.append(e[last:m.start(4)] + m.group(4).upper()); last = m.end(4); done.append((lead, nxt))
    return ''.join(out) + e[last:], done

def main():
    apply = '--apply-ellipsis' in sys.argv
    os.makedirs('staged/qa', exist_ok=True)
    people = names()
    if apply:
        n = 0; log = []
        for f in FILES:
            lines = open(f, encoding='utf-8', newline='').read().split('\n'); ch = False
            for i, l in enumerate(lines):
                if l.startswith('#'): continue
                p = l.split('\t')
                if len(p) < 2: continue
                e, done = fix_ellipsis(p[1], people)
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
        _, done = fix_ellipsis(e, people)
        if done: bad3.append((f, i, done))
    # 4: a check result tag reads one way: (Check passed) / (Check failed), (Stat succeeded) / (Stat failed)
    bad4 = []
    for f, i, z, e in R:
        for m in re.finditer(r'（([^（）]{0,6})(成功|失败)）', z):
            want = (r'\(Check passed\)' if m.group(2) == '成功' else r'\(Check failed\)') if m.group(1) in ('判定', '判断', '检定', '') else (r'\([A-Z][A-Za-z\' -]* succeeded\)' if m.group(2) == '成功' else r'\([A-Z][A-Za-z\' -]* failed\)')
            if not re.search(want, e): bad4.append((f, i, z, e)); break
    with open('staged/qa/report.tsv', 'w', encoding='utf-8') as o:
        for k, v in bad1:
            for f, i, z, e in v: o.write('check-choices\t%s\t%d\t%s\t%s\n' % (os.path.basename(f), i + 1, z, e))
        for k, v in bad2:
            for f, i, z, e in v: o.write('numbers\t%s\t%d\t%s\t%s\n' % (os.path.basename(f), i + 1, z, e))
        for f, i, done in bad3: o.write('ellipsis\t%s\t%d\t%s\n' % (os.path.basename(f), i + 1, '; '.join('%s... %s' % x for x in done)))
        for f, i, z, e in bad4: o.write('result-tags\t%s\t%d\t%s\t%s\n' % (os.path.basename(f), i + 1, z, e))
    print('texts', len(R), '| check-choices: groups that differ', len(bad1), '| numbers: groups that differ', len(bad2),
          '| ellipsis: texts with an opener followed by a small letter', len(bad3), '(%d places)' % sum(len(x[2]) for x in bad3),
          '| result tags in another form', len(bad4))
    print('list: staged/qa/report.tsv')
    return 1 if (bad1 or bad3 or bad4) else 0

if __name__ == '__main__': sys.exit(main())
