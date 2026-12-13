# Data notes

Everything in `data/` is structured mechanics only: names, numbers and short fields.
**No rules prose is copied.** Page numbers are the printed page numbers of the 2024 Player's Handbook.

| File | Contents | Known gaps |
|---|---|---|
| `classes.json` | Core traits per class, `asi_levels`, `subclass_level`, 4 subclass names per class, `features` (level, name, page). | `features[].summary` is empty (to be written in our own words). Recurring entries (Ability Score Improvement, Epic Boon, the subclass pick) are not listed in `features`; they come from `asi_levels` and `subclass_level`. Subclass features are not listed yet. |
| `spells.json` | All 391 spells: level, school, classes, casting time, range, components, duration, concentration/ritual flags, page. | `spell_attack`, `save` and `damage` are pattern-matched roll hints and can be missing. Confirm the actual effect on the printed page. |
| `backgrounds.json` | 16 backgrounds: three ability scores, Origin feat, two skills, tool, starting equipment option A (items and GP) and the 50 GP option. | Item names for "same as above" entries are kept as written. |
| `feats.json` | 76 feats: category, prerequisite, page. | Feat benefits are not stored. |
| `species.json` | 10 species: size, speed, Darkvision range, trait names, and the named choices (lineages, ancestries, legacies). | Trait effects are not stored. |

`asi_levels` and `subclass_level` were checked against each class's features table.
Formulas in `core/Rules.cs` cite the printed page they were checked against.

Run `python3 tools/validate_data.py` after any change to these files.

Not in the data yet: spell slots and spells known per level, subclass features, feat benefits.
