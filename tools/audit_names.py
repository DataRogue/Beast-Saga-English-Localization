"""Find things the English names in more than one way (round 21).

Every short Chinese text that has a short English text of its own (3 to 7 characters, no
sentence marks) is taken as a name. For each name the tool counts the longer lines that hold
the Chinese name and those whose English does not hold the English one, and prints the names
with the most such lines, each with one example. Most hits are harmless (a phrase that is also
a name, a plural, "the Tower" for a place named before); the real ones show as two different
names for one thing ("Ice Cavern" and "Ice Melt Cave").

    python tools/audit_names.py [how many to print, default 40]
"""
import collections
import glob
import re
import sys
from pathlib import Path

rows=[]
for f in sorted(glob.glob(str(Path(__file__).resolve().parent.parent / 'workspace' / 'text' / 'strings_run_*.tsv'))):
    for l in open(f,encoding='utf-8'):
        a=l.rstrip('\n').split('\t')
        if len(a)>=2 and a[0] and a[1]: rows.append((a[0],a[1]))
names={}
for zh,en in rows:
    if 3<=len(zh)<=7 and re.fullmatch(r'[一-鿿]+',zh) and len(en)<=40 and not re.search(r'[.!?,]',en):
        names.setdefault(zh,en)
big='\n'.join(z for z,_ in rows)
def norm(s): return re.sub(r"[^a-z0-9 ]","",s.lower().replace('-',' ').replace("'s",""))
out=[]
for zh,en in names.items():
    if big.count(zh)<4: continue
    key=norm(en)
    # drop a leading "the"
    key=re.sub(r'^the ','',key)
    tot=miss=0; ex=None
    for z,e in rows:
        if zh in z and z!=zh and len(z)>len(zh)+2:
            tot+=1
            if key not in norm(e):
                miss+=1
                if ex is None: ex=(z[:36],e[:100])
    if tot>=4 and miss>=3: out.append((miss,tot,zh,en,ex))
out.sort(reverse=True)
for m,t,zh,en,ex in out[:int(sys.argv[1]) if len(sys.argv)>1 else 40]:
    print(f"{m}/{t}\t{zh}\t{en}\t| {ex[0]} => {ex[1]}")
print(len(out))
