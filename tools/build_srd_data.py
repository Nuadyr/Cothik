#!/usr/bin/env python3
"""Builds data/progression.json, data/equipment.json and the spell hints in data/spells.json.

Source: the free SRD 5.2 (Creative Commons) as published in the 5e-bits/5e-database repository
(src/2024/en). Only numbers and names are taken. No rules text is copied.

Usage:  python3 tools/build_srd_data.py /path/to/5e-database
"""
import json
import re
import sys
from pathlib import Path

SRD = Path(sys.argv[1] if len(sys.argv) > 1 else "5e-database") / "src/2024/en"
DATA = Path(__file__).resolve().parent.parent / "data"


def load(name):
    return json.loads((SRD / name).read_text(encoding="utf-8"))


def build_progression():
    rows = {}
    for lv in load("5e-SRD-Levels.json"):
        if "subclass" in lv:
            continue
        cls = lv["class"]["name"]
        sc = lv.get("spellcasting") or {}
        extra = {}
        for k, v in (lv.get("class_specific") or {}).items():
            if isinstance(v, dict):
                if k == "sneak_attack":
                    extra["sneak_attack_dice"] = v["dice_count"]
            else:
                extra[k] = v
        rows.setdefault(cls, {})[lv["level"]] = {
            "cantrips": sc.get("cantrips_known", 0),
            "prepared": sc.get("prepared_spells", 0),
            "slots": [sc.get(f"spell_slots_level_{i}", 0) for i in range(1, 10)],
            "extra": extra,
        }
    out = {}
    for cls, by in rows.items():
        out[cls] = [by[i] for i in range(1, 21)]
    # Fighter uses that the SRD level table does not carry.
    for i, row in enumerate(out["Fighter"], start=1):
        row["extra"]["action_surge_uses"] = 0 if i < 2 else (2 if i >= 17 else 1)
        row["extra"]["indomitable_uses"] = 0 if i < 9 else (3 if i >= 17 else (2 if i >= 13 else 1))
    # Third casters (Eldritch Knight, Arcane Trickster). Not in the SRD: typed from the Player's Handbook subclass tables and checked against them.
    slots = {3: [2], 4: [3], 7: [4, 2], 10: [4, 3], 13: [4, 3, 2], 16: [4, 3, 3], 19: [4, 3, 3, 1]}
    cantrips = {3: 2, 10: 3}
    prepared = {3: 3, 4: 4, 7: 5, 8: 6, 10: 7, 11: 8, 13: 9, 14: 10, 16: 11, 19: 12, 20: 13}
    third = []
    cur_s, cur_c, cur_p = [], 0, 0
    for lvl in range(1, 21):
        cur_s = slots.get(lvl, cur_s)
        cur_c = cantrips.get(lvl, cur_c)
        cur_p = prepared.get(lvl, cur_p)
        if lvl < 3:
            cur_s, cur_c, cur_p = [], 0, 0
        third.append({"cantrips": cur_c, "prepared": cur_p, "slots": (cur_s + [0] * 9)[:9], "extra": {}})
    out["Eldritch Knight"] = third
    out["Arcane Trickster"] = third
    (DATA / "progression.json").write_text(json.dumps(out, indent=1), encoding="utf-8")
    print("progression:", len(out), "classes")


def build_equipment():
    eq = load("5e-SRD-Equipment.json")
    old = {w["name"]: w for w in json.loads((DATA / "equipment.json").read_text())["weapons"]} if (DATA / "equipment.json").exists() else {}
    app_dice = {  # damage dice already audited against the printed book in Rules.WeaponList
        "Trident": "1d8",
    }
    weapons = []
    for e in eq:
        cats = [c["index"] for c in e["equipment_categories"]]
        if "weapons" not in cats or e["name"] in ("Musket", "Pistol"):
            continue
        dice = app_dice.get(e["name"], e["damage"]["damage_dice"])
        versatile = (e.get("two_handed_damage") or {}).get("damage_dice")
        if e["name"] == "Trident":
            versatile = "1d10"
        weapons.append({
            "name": e["name"],
            "martial": "martial-weapons" in cats,
            "ranged": "ranged-weapons" in cats,
            "dice": dice,
            "damage_type": e["damage"]["damage_type"]["name"],
            "properties": [p["name"] for p in e.get("properties", [])],
            "mastery": e["mastery"]["name"],
            "versatile_dice": versatile,
            "range": (e.get("range") or {}).get("normal"),
            "long_range": (e.get("range") or {}).get("long"),
            "throw_range": (e.get("throw_range") or {}).get("normal"),
            "throw_long_range": (e.get("throw_range") or {}).get("long"),
        })
    armor = []
    for e in eq:
        cats = [c["index"] for c in e["equipment_categories"]]
        if "armor" not in cats:
            continue
        ac = e["armor_class"]
        kind = "Shield" if "shields" in cats else ("Light" if "light-armor" in cats else "Medium" if "medium-armor" in cats else "Heavy")
        armor.append({
            "name": "Half Plate Armor" if e["name"] == "Half-Plate Armor" else e["name"],  # the 2024 Player's Handbook spelling
            "category": kind,
            "base_ac": ac["base"],
            "dex_bonus": bool(ac.get("dex_bonus")),
            "max_dex_bonus": ac.get("max_bonus") if ac.get("dex_bonus") else None,
            "strength_minimum": e.get("str_minimum") or 0,
            "stealth_disadvantage": bool(e.get("stealth_disadvantage")),
        })
    tools = sorted(e["name"] for e in eq if "tools" in [c["index"] for c in e["equipment_categories"]])
    langs = [l["name"] for l in load("5e-SRD-Languages.json")]
    out = {
        "weapons": weapons,
        "armor": armor,
        "tools": tools,
        "standard_languages": langs[:10],
        "rare_languages": langs[10:],
    }
    (DATA / "equipment.json").write_text(json.dumps(out, indent=1), encoding="utf-8")
    print("equipment:", len(weapons), "weapons,", len(armor), "armour,", len(tools), "tools")


HEAL_PATTERNS = [
    re.compile(r"regains? (?:a number of )?Hit Points equal to (\d+d\d+) plus your spellcasting (?:ability )?modifier", re.I),
    re.compile(r"regains? (\d+d\d+ \+ \d+) Hit Points", re.I),
    re.compile(r"regain (\d+d\d+) Hit Points", re.I),
    re.compile(r"restoring (\d+) Hit Points", re.I),
    re.compile(r"restore up to (\d+) Hit Points", re.I),
]
UPCAST = re.compile(r"increases? by (\d+(?:d\d+)?) for each (?:spell )?slot level above (\d+)", re.I)
NOT_HEALERS = {"Conjure Celestial", "Vampiric Touch", "Simulacrum", "Resurrection", "True Resurrection", "Wish", "Chill Touch", "Beacon of Hope", "Aura of Life"}


def enrich_spells():
    spells = json.loads((DATA / "spells.json").read_text(encoding="utf-8"))
    srd = {s["name"].lower(): s for s in load("5e-SRD-Spells.json")}
    stats = {"healing": 0, "upcast": 0, "cantrip_scaling": 0, "matched": 0}
    for sp in spells:
        for k in ("healing", "upcast", "cantrip_scaling", "beams"):
            sp.pop(k, None)
        s = srd.get(sp["name"].lower())
        if not s:
            continue
        stats["matched"] += 1
        desc = (s.get("description") or "").replace("\n", " ")
        higher = (s.get("higher_level") or "").replace("\n", " ")
        if sp["name"] not in NOT_HEALERS:
            for pat in HEAL_PATTERNS:
                m = pat.search(desc)
                if m:
                    sp["healing"] = m.group(1) + (" + spellcasting modifier" if "d" in m.group(1) and "+" not in m.group(1) and "spellcasting" in m.group(0) else "")
                    stats["healing"] += 1
                    break
        up = UPCAST.search(higher) or (UPCAST.search(desc) if "Higher-Level Spell Slot" in desc else None)
        if up:
            sp["upcast"] = f"+{up.group(1)} for each slot level above {up.group(2)}"
            stats["upcast"] += 1
        elif higher:
            sp["upcast"] = "Gets stronger with a higher slot. See the page for how."
            stats["upcast"] += 1
        elif "Higher-Level Spell Slot" in desc:
            sp["upcast"] = "Gets stronger with a higher slot. See the page for how."
            stats["upcast"] += 1
        if s["level"] == 0 and "Cantrip Upgrade" in desc and "damage increases" in desc:
            sp["cantrip_scaling"] = True
            stats["cantrip_scaling"] += 1
    # Spells whose main effect is damage but whose text the first extraction missed. Names are checked by hand;
    # spells that only mention damage in passing (Geas, Teleport, Wish and so on) are left out on purpose.
    add_damage = {"Fire Bolt", "Hex", "Dissonant Whispers", "Flame Strike", "Cloudkill", "Heat Metal", "Harm", "Contagion",
                  "Bestow Curse", "Sunbeam", "Fire Storm", "Meteor Swarm", "Wall of Fire", "Vitriolic Sphere", "Befuddlement", "Weird"}
    for sp in spells:
        s = srd.get(sp["name"].lower())
        if sp["name"] in add_damage and s and not sp.get("damage") and s.get("damage"):
            lowest = sorted(s["damage"]["damage_at_slot_level"].items(), key=lambda kv: int(kv[0]))[0][1]
            sp["damage"] = f"{lowest} {s['damage']['damage_type']['name']}"
    for sp in spells:
        # Every damaging cantrip upgrades at levels 5, 11 and 17 (confirmed in the SRD for the ones it contains).
        if sp["level"] == 0 and sp.get("damage") and sp["name"] != "Eldritch Blast":
            sp["cantrip_scaling"] = True
        if sp["name"] == "Eldritch Blast":
            sp["beams"] = True
            sp.pop("cantrip_scaling", None)
    (DATA / "spells.json").write_text(json.dumps(spells, indent=1, ensure_ascii=False), encoding="utf-8")
    print("spells:", stats)


if __name__ == "__main__":
    build_progression()
    build_equipment()
    enrich_spells()
