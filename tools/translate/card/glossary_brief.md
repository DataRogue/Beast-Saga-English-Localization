# Glossary proposals for the Beast Saga (灵兽江湖) English edition

You propose the English for names and terms of a Chinese wuxia role-playing game whose people are all animal-folk. Read
`tools/translate/card/translator_card.md` first: its "Names and terms" section is the rule book (people are family name first; the family
name is the animal kind and is written as the English animal word, the given name in pinyin with syllables joined; roles and titles in English;
place kinds in English; rulings carried over from an earlier project are binding).

Standing instruction from the owner: use the established Western wuxia nomenclature that readers of translated wuxia novels and
players of localized wuxia games already know. Prefer the recognised term over a literal calque; prefer English over pinyin
except for what is conventionally left in pinyin (Jianghu, Wulin, Qinggong, Qi, names of people, and the name part of places
and sects).

For each row of your input file decide:
- `en`: the English to use. Verify the pinyin reading of every character yourself (the pinyin_auto column is a machine guess and
  is wrong for polyphonic characters and surnames, e.g. 藏 as a surname is Zang, 单 Shan, 曾 Zeng, 解 Xie, 乐 Yue, 朴 Piao).
- `category`: person | role (an unnamed speaker such as 捕快) | place | org | art | term | title | not_a_term (ordinary words,
  fragments, or mined noise).
- `gender`: he | she | ? (people and roles only; read it from the sample lines, the script note and the name).
- `confidence`: high | medium | low.
- `question`: empty, or one short sentence when the owner should decide (two defensible renderings, a name that is a pun, a
  reading you cannot verify). Do not ask about things the rule book already settles.
- `note`: a few words of rationale, the meaning of a meaningful name, or an alternative.

Write the result as a tab-separated file with the header
`zh	en	category	gender	confidence	question	note`
one row per input row, same order, no row skipped, no tabs or line breaks inside a cell. Then reply with one line: how many rows
you wrote and how many carry a question. Do not paste the table into your reply.
