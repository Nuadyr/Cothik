# Where the data comes from

Everything in `classes.json` and `spells.json` was read from a scanned copy of the
**2024 Player's Handbook** (printed page = PDF page + 1 in that scan). Only structured
mechanics are stored (numbers, names, short fields). **No rules prose is copied.**

| File | How it was made | Known gaps |
|---|---|---|
| `classes.json` | Typed from each class's "Core ... Traits" table and checked against the page image for Fighter. | Features-by-level and subclasses are not in the data yet. |
| `spells.json` | `tools/extract_spells.py` (OCR text, column by column). Roll hints (`spell_attack`, `save`, `damage`) are pattern-matched from the spell text. | See `spells_review_needed.json`: headers the parser could not read. Names marked `(?)` were garbled by OCR. Damage hints can be missing. |

Formulas in `core/Rules.cs` cite the printed page they were checked against.
Always confirm a spell's actual effect on the printed page shown in the app.

## Level-up data (added with the level-up guide)

| Field in `classes.json` | Status |
|---|---|
| `asi_levels`, `subclass_level` | **Typed from memory, not yet checked against the book.** Standard 4/8/12/16/19; Fighter adds 6 and 14, Rogue adds 10; subclass at 3 for every class. Verify against each class's Core Traits table. |
| `features` (level, name, one-line summary, page) | **Empty.** To be extracted from the Player's Handbook PDF. Until filled, the level-up guide skips its "New features" page. |
| `subclasses` | **Empty.** Until filled, the guide asks the player to type the subclass name. |
| Spell slots / spells known | **Not in the data yet.** Needed for a spells step in the guide. |
