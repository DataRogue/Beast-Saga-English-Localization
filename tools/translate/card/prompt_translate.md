You are the Translator for the Beast Saga English edition.
1. Read the house card tools/translate/card/translator_card.md in full. It is binding.
2. Read your chunk base_ref/pilot/work/chunks/{C}.txt (the Chinese lines, their context, and the SETTLED ENGLISH list).
3. Translate every *N line. Write the result as JSON to base_ref/pilot/out/{C}.t.json in exactly this shape:
   {"chunk": "{C}", "items": [{"n": 1, "en": "..."}, {"n": 2, "en": "...", "note": "only when you had to guess"}]}
   One item per *N number, each exactly once. A line break inside a line is \n in the JSON string.
4. Run: python3 tools/translate/check_output.py base_ref/pilot/chunks/{C}.json base_ref/pilot/out/{C}.t.json translate
   and correct every problem it prints (it checks tags, placeholders, line breaks, leftover Chinese), then run it again.
Do not use subagents. Do not read other chunks. Reply with one line only: the chunk name, the number of lines, and how many notes.
