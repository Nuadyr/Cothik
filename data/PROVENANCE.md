# Data notes

Everything in `data/` is structured mechanics only: names, numbers and short fields.
**No rules prose is copied.** Page numbers are the printed page numbers of the 2024 Player's Handbook.
Short feature and trait summaries are written in our own words.

| File | Contents | Known gaps |
|---|---|---|
| `classes.json` | Core traits per class, `asi_levels`, `subclass_level`, 4 subclass names per class, `features` (level, name, page, one-line summary), `subclass_features` for all 48 subclasses, `subclass_resources` (limited-use counters of subclasses) and `unverified_subclasses`. | Recurring entries (Ability Score Improvement, Epic Boon, the subclass pick) are not listed in `features`; they come from `asi_levels` and `subclass_level`. Subclass features are short summaries: spell lists, tables and full wording are in the book. 12 subclasses were checked against the free SRD 5.2, and 28 against a copy of the 2024 rules text. **8 were written from memory and are flagged in the app:** Path of the Zealot, Circle of the Stars, Psi Warrior, Warrior of Mercy, Soulknife, Fey Wanderer, Aberrant Sorcery and Clockwork Sorcery. |
| `spells.json` | All 391 spells: level, school, classes, casting time, range, components, duration, concentration/ritual flags, page. Plus `healing`, `upcast` and `cantrip_scaling`/`beams` hints. | `spell_attack`, `save` and `damage` are pattern-matched roll hints and can be missing. `healing` and `upcast` exist only for the 322 spells that are also in the SRD. `spells_review_needed.json` lists stat blocks the first extraction could not name; they have not been checked against the book. |
| `progression.json` | Per class and level: cantrips known, spells prepared, spell slots 1-9, and class numbers (Rage uses and damage, Martial Arts die, Focus Points, Sneak Attack dice, Channel Divinity, Wild Shape, Sorcery Points, Weapon Mastery count, Unarmored Movement). | Built from the SRD 5.2 by `tools/build_srd_data.py`. Eldritch Knight and Arcane Trickster tables are typed from the Player's Handbook tables (not in the SRD) and match them. Fighter Action Surge and Indomitable uses are added by the script from the feature text. |
| `equipment.json` | 36 weapons (dice, type, properties, mastery, versatile die, range) and 13 armour entries (AC, Dex cap, Strength, stealth), tools, languages. | From the SRD 5.2. Trident is kept at the printed book's 1d8 (versatile 1d10), which differs from the SRD copy of the data. Musket and Pistol are left out (not in the Player's Handbook list). |
| `backgrounds.json` | 16 backgrounds: three ability scores, Origin feat, two skills, tool, starting equipment option A (items and GP) and the 50 GP option. | Item names for "same as above" entries are kept as written. |
| `feats.json` | 76 feats: category, prerequisite, page, and `effects`: the numbers we apply (Alert, Tough, Speedy, Archery, Defense, Dueling, Thrown Weapon Fighting, Lucky, Skilled, Resilient) and a one-line tip for a few more. | Which abilities each General feat may raise is not stored: the level-up guide lets the player pick any and says to check the feat. Other feat benefits are not applied. |
| `species.json` | 10 species: size, speed, Darkvision range, trait names, `effects` (Dwarven Toughness HP, resistances, skill picks, Human extras), `choice` (lineage, ancestry or legacy with speed, Darkvision and resistance), and limited-use `resources`. | Spells and other lineage extras are not modelled. |

`asi_levels` and `subclass_level` were checked against each class's features table.
Formulas in `core/Rules.cs` cite the printed page they were checked against. Newer rules (rests, conditions, Exhaustion,
Hit Dice, Epic Boon, capstones) were written from the rules text and the SRD and carry no page reference yet.

Run `python3 tools/validate_data.py` after any change to these files.
Rebuild the SRD-based files with `python3 tools/build_srd_data.py /path/to/5e-database` (a clone of github.com/5e-bits/5e-database).

Source of the SRD numbers: the System Reference Document 5.2, published by Wizards of the Coast under Creative Commons Attribution 4.0 (CC-BY-4.0).
This project uses numbers and names from it, and short summaries written by us.

## Still to check against the printed book
- The 8 flagged subclasses above (wording, levels and numbers).
- Subclass limited-use counters: Psionic dice (Psi Warrior, Soulknife) and Primal Companion are not tracked.
- Every `healing`, `upcast` and `cantrip_scaling` hint for spells outside the SRD (Mind Sliver, Thorn Whip, Thunderclap, Toll the Dead, Word of Radiance scale the same way as the rest, but are not in the SRD).
- Long Rest returns all spent Hit Point Dice (2024 rule; not in the SRD data).
- Expertise counts for Bard (levels 2 and 9) and Ranger (level 9) and Rogue (levels 1 and 6).
- The 21 unresolved stat blocks in `spells_review_needed.json`.
