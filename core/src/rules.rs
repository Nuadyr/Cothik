//! Numbers and formulas taken from the 2024 Player's Handbook (printed page refs in comments).
use crate::data;
use crate::model::{Ability, Character};

/// Ability Modifiers table, p.10: score 10-11 = +0, each 2 points up/down moves it by 1.
pub fn ability_mod(score: i32) -> i32 { (score - 10).div_euclid(2) }

/// Proficiency Bonus table (p.13, Character Advancement p.41): +2 at levels 1-4, +3 at 5-8, ... +6 at 17-20.
pub fn proficiency_bonus(level: u8) -> i32 { 2 + (i32::from(level.clamp(1, 20)) - 1) / 4 }

/// Character Advancement table, p.41: XP needed to reach each level 1..=20.
pub const XP_FOR_LEVEL: [u32; 20] = [0, 300, 900, 2_700, 6_500, 14_000, 23_000, 34_000, 48_000, 64_000,
    85_000, 100_000, 120_000, 140_000, 165_000, 195_000, 225_000, 265_000, 305_000, 355_000];

pub fn level_for_xp(xp: u32) -> u8 { XP_FOR_LEVEL.iter().rposition(|&t| xp >= t).map_or(1, |i| i as u8 + 1) }

/// Skill list with governing abilities, p.14.
pub const SKILLS: [(&str, Ability); 18] = [
    ("Acrobatics", Ability::Dex), ("Animal Handling", Ability::Wis), ("Arcana", Ability::Int),
    ("Athletics", Ability::Str), ("Deception", Ability::Cha), ("History", Ability::Int),
    ("Insight", Ability::Wis), ("Intimidation", Ability::Cha), ("Investigation", Ability::Int),
    ("Medicine", Ability::Wis), ("Nature", Ability::Int), ("Perception", Ability::Wis),
    ("Performance", Ability::Cha), ("Persuasion", Ability::Cha), ("Religion", Ability::Int),
    ("Sleight of Hand", Ability::Dex), ("Stealth", Ability::Dex), ("Survival", Ability::Wis),
];

pub fn skill_ability(skill: &str) -> Option<Ability> {
    SKILLS.iter().find(|(n, _)| n.eq_ignore_ascii_case(skill)).map(|(_, a)| *a)
}

/// Fixed Hit Points by Class table, p.42: half the Hit Point Die rounded up, i.e. die/2 + 1 (+ Con modifier).
pub fn fixed_hp_per_level(hit_die: i32) -> i32 { hit_die / 2 + 1 }

/// Level 1 Hit Points by Class table, p.40: the die's maximum + Con modifier. Later levels: the physical roll
/// the player entered, or the fixed value, plus Con modifier.
pub fn max_hp(c: &Character) -> i32 {
    let die = data::class(&c.class_name).map_or(8, |k| k.hit_die);
    let con = ability_mod(c.abilities.get(Ability::Con));
    let mut hp = die + con;
    for lvl in 2..=i32::from(c.level) {
        let gain = c.hp_rolls.get((lvl - 2) as usize).copied().unwrap_or_else(|| fixed_hp_per_level(die));
        hp += gain + con;
    }
    hp
}

pub fn ability_bonus(c: &Character, a: Ability) -> i32 { ability_mod(c.abilities.get(a)) }

pub fn save_bonus(c: &Character, a: Ability) -> i32 {
    let prof = data::class(&c.class_name).map_or(false, |k| k.saving_throws.iter().any(|s| Ability::from_name(s) == Some(a)));
    ability_bonus(c, a) + if prof { proficiency_bonus(c.level) } else { 0 }
}

pub fn skill_bonus(c: &Character, skill: &str) -> i32 {
    let base = skill_ability(skill).map_or(0, |a| ability_bonus(c, a));
    let prof = c.skill_proficiencies.iter().any(|s| s.eq_ignore_ascii_case(skill));
    base + if prof { proficiency_bonus(c.level) } else { 0 }
}

/// Initiative is a Dexterity check (p.23).
pub fn initiative_bonus(c: &Character) -> i32 { ability_bonus(c, Ability::Dex) }

/// Passive Perception = 10 + the character's Perception bonus (App. C, p.372).
pub fn passive_perception(c: &Character) -> i32 { 10 + skill_bonus(c, "Perception") }

pub fn spellcasting_ability(c: &Character) -> Option<Ability> {
    data::class(&c.class_name)?.spellcasting_ability.as_deref().and_then(Ability::from_name)
}

/// Spell save DC = 8 + spellcasting modifier + Proficiency Bonus (p.238).
pub fn spell_save_dc(c: &Character) -> Option<i32> {
    spellcasting_ability(c).map(|a| 8 + ability_bonus(c, a) + proficiency_bonus(c.level))
}

/// Spell attack modifier = spellcasting modifier + Proficiency Bonus (p.238).
pub fn spell_attack_bonus(c: &Character) -> Option<i32> {
    spellcasting_ability(c).map(|a| ability_bonus(c, a) + proficiency_bonus(c.level))
}

/// Concentration (App. C, p.363): Con save, DC 10 or half the damage (rounded down), whichever is higher, max 30.
pub fn concentration_dc(damage: i32) -> i32 { (damage / 2).max(10).min(30) }

pub fn signed(n: i32) -> String { if n >= 0 { format!("+{n}") } else { n.to_string() } }

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn modifiers_match_table() {
        assert_eq!(ability_mod(1), -5); assert_eq!(ability_mod(8), -1); assert_eq!(ability_mod(10), 0);
        assert_eq!(ability_mod(11), 0); assert_eq!(ability_mod(16), 3); assert_eq!(ability_mod(30), 10);
    }
    #[test]
    fn proficiency_and_xp() {
        assert_eq!([1, 4, 5, 8, 9, 12, 13, 16, 17, 20].map(proficiency_bonus), [2, 2, 3, 3, 4, 4, 5, 5, 6, 6]);
        assert_eq!(level_for_xp(0), 1); assert_eq!(level_for_xp(299), 1); assert_eq!(level_for_xp(300), 2);
        assert_eq!(level_for_xp(355_000), 20);
    }
    #[test]
    fn hit_points() {
        let mut c = Character::default(); c.class_name = "Wizard".into(); c.abilities.set(Ability::Con, 14);
        assert_eq!(max_hp(&c), 6 + 2);
        c.level = 3; assert_eq!(max_hp(&c), 8 + 2 * (4 + 2));      // fixed value for Wizard is 4
        c.hp_rolls = vec![6, 1]; assert_eq!(max_hp(&c), 8 + (6 + 2) + (1 + 2));
        assert_eq!([12, 10, 8, 6].map(fixed_hp_per_level), [7, 6, 5, 4]);
    }
    #[test]
    fn concentration() { assert_eq!(concentration_dc(4), 10); assert_eq!(concentration_dc(30), 15); assert_eq!(concentration_dc(200), 30); }
}
