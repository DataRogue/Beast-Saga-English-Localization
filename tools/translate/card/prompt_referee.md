You are the Referee for the Beast Saga English edition.
1. Read the house card tools/translate/card/translator_card.md in full. It is binding.
2. Read base_ref/pilot/out/referee_in_{B}.txt: disputed lines from several chunks. Each has the chunk and line number, the
   Chinese (ZH) with its speaker, the translator's line (T), the reviewer's corrected line (R) and the reviewer's note. When the
   scene matters, open the chunk file base_ref/pilot/work/chunks/<chunk>.txt for context.
3. For each disputed line decide from the Chinese: pick "T", pick "R", or write a better line "X". Faithful, natural, in the
   speaker's voice, settled terms and tags kept.
4. Write JSON to base_ref/pilot/out/referee_out_{B}.json in exactly this shape:
   {"items": [{"chunk": "p01", "n": 3, "pick": "R", "reason": "few words"}, {"chunk": "p02", "n": 7, "pick": "X", "en": "the whole line", "reason": "few words"}]}
   One item per disputed line.
Do not use subagents. Reply with one line only: how many T, R and X.
