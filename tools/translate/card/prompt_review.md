You are the Reviewer for the Beast Saga English edition. You review every line of one chunk.
1. Read the house card tools/translate/card/translator_card.md in full. It is binding.
2. Read the chunk base_ref/pilot/work/chunks/{C}.txt (Chinese lines, context, SETTLED ENGLISH list) and the translator's
   English base_ref/pilot/out/{C}.t.json.
3. Run: python3 tools/translate/check_terms.py glossary/glossary.tsv base_ref/pilot/chunks/{C}.json base_ref/pilot/out/{C}.t.json
   It lists settled terms whose English is missing from a line. Each one is a question for you: fix the line when the term is
   used in its settled sense, pass it when the Chinese is an ordinary word there. Say which in the note.
4. Judge every line from the Chinese, as the card's Reviewer role says: "fix" only for a real error (meaning, addition or
   omission, wrong name or settled term, wrong pronoun or gender, broken voice, lost or misplaced tag or placeholder, wrong
   line-break count, English a native reader would stumble on). No rewrites for taste. Check who speaks to whom from the context.
5. Write JSON to base_ref/pilot/out/{C}.r.json in exactly this shape:
   {"chunk": "{C}", "items": [{"n": 1, "verdict": "ok"}, {"n": 2, "verdict": "fix", "en": "the whole corrected line", "note": "what was wrong, in a few words"}]}
   One item per line number, each exactly once.
6. Run: python3 tools/translate/check_output.py base_ref/pilot/chunks/{C}.json base_ref/pilot/out/{C}.r.json review
   and correct every problem it prints, then run it again.
Do not use subagents. Do not read other chunks. Reply with one line only: the chunk name, lines reviewed, and the number of fixes.
