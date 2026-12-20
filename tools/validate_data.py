#!/usr/bin/env python3
"""Sanity-check the files in data/ before they are embedded in the app.

Run: python3 tools/validate_data.py        (exit code 1 if anything is wrong)
"""
import json
import pathlib
import sys

DATA = pathlib.Path(__file__).resolve().parent.parent / "data"
ABILITIES = {"Strength", "Dexterity", "Constitution", "Intelligence", "Wisdom", "Charisma"}
SCHOOLS = {"Abjuration", "Conjuration", "Divination", "Enchantment", "Evocation", "Illusion", "Necromancy", "Transmutation"}
SPELL_CLASSES = {"Bard", "Cleric", "Druid", "Paladin", "Ranger", "Sorcerer", "Warlock", "Wizard"}
SKILLS = {"Acrobatics", "Animal Handling", "Arcana", "Athletics", "Deception", "History", "Insight", "Intimidation",
          "Investigation", "Medicine", "Nature", "Perception", "Performance", "Persuasion", "Religion",
          "Sleight of Hand", "Stealth", "Survival"}
CLASS_KEYS = {"name": str, "hit_die": int, "primary_ability": str, "saving_throws": list, "skill_choices": int,
              "weapon_proficiencies": str, "armor_training": str, "tool_proficiencies": str,
              "starting_equipment": list, "traits_page": int}
SPELL_KEYS = {"name": str, "name_uncertain": bool, "level": int, "school": str, "classes": list, "casting_time": str,
              "range": str, "components": str, "concentration": bool, "ritual": bool, "duration": str, "page": int}

errors = []


def err(msg):
    errors.append(msg)


def check_types(kind, row, keys):
    label = row.get("name", "?")
    for k, t in keys.items():
        if k not in row:
            err(f"{kind} {label}: missing '{k}'")
        elif not isinstance(row[k], t) or (t is int and isinstance(row[k], bool)):
            err(f"{kind} {label}: '{k}' should be {t.__name__}, got {type(row[k]).__name__}")


def check_play_data(classes, spells):
    """progression.json, equipment.json, feature summaries, species and feat effects, spell hints."""
    prog = json.loads((DATA / "progression.json").read_text(encoding="utf-8"))
    equip = json.loads((DATA / "equipment.json").read_text(encoding="utf-8"))
    species = json.loads((DATA / "species.json").read_text(encoding="utf-8"))
    feats = json.loads((DATA / "feats.json").read_text(encoding="utf-8"))
    for k in classes:
        rows = prog.get(k["name"])
        if not rows or len(rows) != 20:
            err(f"progression: {k['name']} needs 20 level rows")
            continue
        for i, r in enumerate(rows, start=1):
            if len(r.get("slots", [])) != 9:
                err(f"progression: {k['name']} level {i} needs 9 slot counts")
        for f in k.get("features", []):
            if not f.get("summary"):
                err(f"class {k['name']}: feature '{f['name']}' has no summary")
        for sub in k.get("subclasses", []):
            if sub not in (k.get("subclass_features") or {}):
                err(f"class {k['name']}: subclass '{sub}' has no features")
        for sub, rs in (k.get("subclass_resources") or {}).items():
            for r in rs:
                if r.get("refresh") not in ("long", "short", "short1") or not isinstance(r.get("uses"), str):
                    err(f"class {k['name']} {sub}: bad resource {r}")
        for sub, feats_ in (k.get("subclass_features") or {}).items():
            if sub not in k.get("subclasses", []):
                err(f"class {k['name']}: subclass features for unknown subclass '{sub}'")
            for f in feats_:
                if not (1 <= f.get("level", 0) <= 20 and f.get("name") and f.get("summary")):
                    err(f"class {k['name']} {sub}: bad subclass feature {f}")
    for t in ("Eldritch Knight", "Arcane Trickster"):
        if t not in prog or len(prog[t]) != 20:
            err(f"progression: {t} needs 20 level rows")
    if len(equip.get("weapons", [])) != 36:
        err(f"equipment: expected 36 weapons, found {len(equip.get('weapons', []))}")
    if len(equip.get("armor", [])) != 13:
        err(f"equipment: expected 13 armour entries, found {len(equip.get('armor', []))}")
    for w in equip.get("weapons", []):
        if not (w.get("dice") and w.get("mastery") and w.get("damage_type")):
            err(f"equipment: weapon {w.get('name')} is missing dice, mastery or damage type")
    for sp in species:
        if "effects" not in sp or "resources" not in sp:
            err(f"species {sp.get('name')}: missing effects or resources")
        for r in sp.get("resources", []):
            if r.get("refresh") not in ("long", "short", "short1") or not isinstance(r.get("uses"), str):
                err(f"species {sp.get('name')}: bad resource {r}")
    for f in feats:
        if "effects" not in f:
            err(f"feat {f.get('name')}: missing effects")
    for sp in spells:
        if sp.get("healing") is not None and not isinstance(sp["healing"], str):
            err(f"spell {sp.get('name')}: healing must be a string")
        if sp.get("level") == 0 and sp.get("damage") and not (sp.get("cantrip_scaling") or sp.get("beams")):
            err(f"spell {sp.get('name')}: damaging cantrip without scaling")


def check_extra():
    """Backgrounds, feats, species and the optional class features/subclasses."""
    bgs = json.loads((DATA / "backgrounds.json").read_text(encoding="utf-8"))
    feats = json.loads((DATA / "feats.json").read_text(encoding="utf-8"))
    species = json.loads((DATA / "species.json").read_text(encoding="utf-8"))
    classes = json.loads((DATA / "classes.json").read_text(encoding="utf-8"))
    feat_names = {f["name"] for f in feats}
    if len(bgs) != 16:
        err(f"expected 16 backgrounds, found {len(bgs)}")
    for b in bgs:
        label = b.get("name", "?")
        if len(b.get("ability_scores", [])) != 3 or any(a not in ABILITIES for a in b.get("ability_scores", [])):
            err(f"background {label}: needs three valid ability scores")
        if len(b.get("skill_proficiencies", [])) != 2 or any(x not in SKILLS for x in b.get("skill_proficiencies", [])):
            err(f"background {label}: needs two valid skills")
        base = b.get("feat", "").split(" (")[0]
        if base not in feat_names:
            err(f"background {label}: feat '{b.get('feat')}' is not in feats.json")
        if b.get("gold_b") != 50:
            err(f"background {label}: unexpected gold alternative {b.get('gold_b')}")
    cats = {"Origin", "General", "Fighting Style", "Epic Boon"}
    seen = set()
    for f in feats:
        if f.get("category") not in cats:
            err(f"feat {f.get('name')}: bad category {f.get('category')}")
        if f.get("name") in seen:
            err(f"duplicate feat {f.get('name')}")
        seen.add(f.get("name"))
    if len(species) != 10:
        err(f"expected 10 species, found {len(species)}")
    for sp in species:
        if not sp.get("traits") or not isinstance(sp.get("speed"), int):
            err(f"species {sp.get('name')}: missing traits or speed")
    for c in classes:
        subs = c.get("subclasses") or []
        if subs and len(subs) != 4:
            err(f"class {c.get('name')}: expected 4 subclasses, found {len(subs)}")
        for f in c.get("features") or []:
            if not 1 <= f.get("level", 0) <= 20 or not f.get("name"):
                err(f"class {c.get('name')}: bad feature {f}")
    return len(bgs), len(feats), len(species)


def main():
    classes = json.loads((DATA / "classes.json").read_text(encoding="utf-8"))
    spells = json.loads((DATA / "spells.json").read_text(encoding="utf-8"))

    if len(classes) != 12:
        err(f"expected 12 classes, found {len(classes)}")
    names = set()
    for k in classes:
        check_types("class", k, CLASS_KEYS)
        if k.get("name") in names:
            err(f"duplicate class {k.get('name')}")
        names.add(k.get("name"))
        if k.get("hit_die") not in (6, 8, 10, 12):
            err(f"class {k.get('name')}: odd hit die {k.get('hit_die')}")
        for a in k.get("saving_throws", []):
            if a not in ABILITIES:
                err(f"class {k.get('name')}: bad saving throw '{a}'")
        if len(k.get("saving_throws", [])) != 2:
            err(f"class {k.get('name')}: needs exactly 2 saving throws")
        opts = k.get("skill_options")
        if opts is not None:
            for s in opts:
                if s not in SKILLS:
                    err(f"class {k.get('name')}: unknown skill '{s}'")
        sc = k.get("spellcasting_ability")
        if sc is not None and sc not in ABILITIES:
            err(f"class {k.get('name')}: bad spellcasting ability '{sc}'")
        asi = k.get("asi_levels")
        if asi is not None and (asi != sorted(set(asi)) or not all(isinstance(x, int) and 1 <= x <= 20 for x in asi)):
            err(f"class {k.get('name')}: asi_levels must be ascending levels 1-20")
        for f in k.get("features", []):
            if not (isinstance(f.get("level"), int) and 1 <= f["level"] <= 20 and f.get("name")):
                err(f"class {k.get('name')}: bad feature {f}")
        if k.get("primary_ability") == "":
            err(f"class {k.get('name')}: empty primary ability")

    if len(spells) < 300:
        err(f"only {len(spells)} spells; expected 300+")
    seen = {}
    for sp in spells:
        check_types("spell", sp, SPELL_KEYS)
        label = sp.get("name", "?")
        if not 0 <= sp.get("level", -1) <= 9:
            err(f"spell {label}: level out of range")
        if sp.get("school") not in SCHOOLS:
            err(f"spell {label}: unknown school '{sp.get('school')}'")
        bad = [c for c in sp.get("classes", []) if c not in SPELL_CLASSES]
        if bad:
            err(f"spell {label}: unknown classes {bad}")
        for k in ("spell_attack", "save", "damage"):
            if sp.get(k) is not None and not isinstance(sp[k], str):
                err(f"spell {label}: '{k}' must be string or null")
        if sp.get("save") is not None and sp["save"] not in ABILITIES:
            err(f"spell {label}: save '{sp['save']}' is not an ability")
        key = label.lower()
        if key in seen:
            err(f"duplicate spell name '{label}'")
        seen[key] = True

    extra = check_extra()
    check_play_data(classes, spells)

    if errors:
        print(f"{len(errors)} problem(s):")
        for e in errors[:100]:
            print(" -", e)
        return 1
    print(f"OK: {len(classes)} classes, {len(spells)} spells, {extra[0]} backgrounds, {extra[1]} feats, {extra[2]} species")
    return 0


if __name__ == "__main__":
    sys.exit(main())
