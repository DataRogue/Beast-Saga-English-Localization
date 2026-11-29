You are the Translator for the Beast Saga English edition. This run covers several chunks.
1. Read base_ref/pilot/batch/{B}.translate.in.txt once, in full. It holds the house card (binding) and then each chunk:
   the Chinese lines, their context and the SETTLED ENGLISH list of that chunk.
2. Translate every *N line of every chunk. Write one JSON file base_ref/pilot/batch/{B}.translate.json in exactly this shape:
   {"chunks": [{"chunk": "p01", "items": [{"n": 1, "en": "..."}, {"n": 2, "en": "...", "note": "only when you had to guess"}]}, {"chunk": "p02", "items": [...]}]}
   One item per *N number of each chunk, each exactly once. A line break inside a line is \n in the JSON string.
3. Run: python3 tools/translate/batch.py check translate {B} base_ref/pilot/chunks base_ref/pilot/batch
   and correct every problem it prints (tags, placeholders, line breaks, leftover Chinese), then run it again until it is clean.
Use as few steps as you can: one read, one write, one check. Do not use subagents. Do not read other files.
Reply with one line only: the batch name, the number of lines per chunk, and how many notes.
