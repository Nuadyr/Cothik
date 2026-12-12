//! Turns a character + a situation into "grab these physical dice, add this number".
use crate::data::{self, SpellInfo};
use crate::model::{Ability, Character, Weapon};
use crate::rules::{self, signed};

#[derive(Clone, Debug, PartialEq)]
pub enum Situation {
    SkillCheck(String),
    AbilityCheck(Ability),
    SavingThrow(Ability),
    Initiative,
    DeathSave,
    ConcentrationCheck { damage: i32 },
    WeaponAttack { weapon_index: usize },
    ShortRestHitDie,
    PassivePerception,
}

#[derive(Clone, Debug, Default, PartialEq)]
pub struct RollPrompt {
    pub title: String,
    /// e.g. "Roll one d20" - physical dice only, the app never rolls.
    pub roll: String,
    /// Plain-language math the player does after rolling.
    pub then: String,
    pub breakdown: String,
    pub tips: Vec<String>,
    pub reference: String,
}

const ADV_TIP: &str = "Advantage: roll two d20s and use the higher. Disadvantage: roll two and use the lower (p.13).";

pub fn advise(c: &Character, s: &Situation) -> RollPrompt {
    match s {
        Situation::SkillCheck(skill) => {
            let a = rules::skill_ability(skill).unwrap_or(Ability::Str);
            let prof = c.skill_proficiencies.iter().any(|x| x.eq_ignore_ascii_case(skill));
            let total = rules::skill_bonus(c, skill);
            RollPrompt { title: format!("{} ({}) check", skill, a.name()),
                roll: "Roll one d20".into(), then: format!("Add {} to the result and tell the DM the total.", signed(total)),
                breakdown: format!("{} {}{}", a.short(), signed(rules::ability_bonus(c, a)),
                    if prof { format!(" + proficiency {}", signed(rules::proficiency_bonus(c.level))) } else { " (not proficient)".into() }),
                tips: vec![ADV_TIP.into()], reference: "Ability Checks, p.10-14".into() }
        }
        Situation::AbilityCheck(a) => RollPrompt { title: format!("{} check", a.name()), roll: "Roll one d20".into(),
            then: format!("Add {}.", signed(rules::ability_bonus(c, *a))), breakdown: format!("{} modifier only", a.short()),
            tips: vec![ADV_TIP.into()], reference: "Ability Checks, p.10".into() },
        Situation::SavingThrow(a) => {
            let b = rules::save_bonus(c, *a);
            RollPrompt { title: format!("{} saving throw", a.name()), roll: "Roll one d20".into(),
                then: format!("Add {}. The DM compares it to the DC.", signed(b)),
                breakdown: format!("{} {}{}", a.short(), signed(rules::ability_bonus(c, *a)),
                    if b != rules::ability_bonus(c, *a) { format!(" + proficiency {}", signed(rules::proficiency_bonus(c.level))) } else { String::new() }),
                tips: vec![ADV_TIP.into()], reference: "Saving Throws, p.11".into() }
        }
        Situation::Initiative => RollPrompt { title: "Initiative".into(), roll: "Roll one d20".into(),
            then: format!("Add {} (Dexterity check) and tell the DM.", signed(rules::initiative_bonus(c))),
            breakdown: format!("DEX {}", signed(rules::initiative_bonus(c))), tips: vec![], reference: "Initiative, p.23".into() },
        Situation::DeathSave => RollPrompt { title: "Death Saving Throw".into(), roll: "Roll one d20 - no modifier".into(),
            then: "10 or higher = 1 success; 9 or lower = 1 failure. Three of either decides it.".into(),
            breakdown: "No bonuses apply by default".into(),
            tips: vec!["Natural 1 = two failures. Natural 20 = you regain 1 Hit Point (p.28-29).".into(),
                "Taking damage at 0 HP is a failure; a Critical Hit counts as two.".into()], reference: "Death Saving Throws, p.28".into() },
        Situation::ConcentrationCheck { damage } => {
            let dc = rules::concentration_dc(*damage); let b = rules::save_bonus(c, Ability::Con);
            RollPrompt { title: "Concentration check".into(), roll: "Roll one d20 (Constitution save)".into(),
                then: format!("Add {}. You keep concentrating if the total is {} or more.", signed(b), dc),
                breakdown: format!("DC = higher of 10 or half of {} damage, max 30", damage), tips: vec![ADV_TIP.into()],
                reference: "Concentration, p.363".into() }
        }
        Situation::WeaponAttack { weapon_index } => match c.weapons.get(*weapon_index) { Some(w) => weapon_prompt(c, w),
            None => RollPrompt { title: "Weapon attack".into(), roll: "Add a weapon in the Character tab first".into(), ..Default::default() } },
        Situation::ShortRestHitDie => {
            let die = data::class(&c.class_name).map_or(8, |k| k.hit_die);
            RollPrompt { title: "Spend a Hit Point Die".into(), roll: format!("Roll one d{die}"),
                then: format!("Add your Constitution modifier ({}) and gain that many Hit Points.", signed(rules::ability_bonus(c, Ability::Con))),
                breakdown: format!("{} uses a d{die}", c.class_name), tips: vec!["You can spend up to as many Hit Point Dice as your level has, and only on a Short Rest.".into()],
                reference: "Short Rest, App. C".into() }
        }
        Situation::PassivePerception => RollPrompt { title: "Passive Perception".into(), roll: "No roll needed".into(),
            then: format!("Your score is {}.", rules::passive_perception(c)), breakdown: format!("10 + Perception {}", signed(rules::skill_bonus(c, "Perception"))),
            tips: vec![], reference: "Passive Perception, p.372".into() },
    }
}

fn weapon_prompt(c: &Character, w: &Weapon) -> RollPrompt {
    let a = if w.uses_dex { Ability::Dex } else { Ability::Str };
    let m = rules::ability_bonus(c, a); let pb = if w.proficient { rules::proficiency_bonus(c.level) } else { 0 };
    RollPrompt { title: format!("Attack with {}", w.name), roll: "Roll one d20".into(),
        then: format!("Add {} to hit. If you hit, roll {} and add {}.", signed(m + pb), if w.damage_dice.is_empty() { "the weapon's damage dice".into() } else { w.damage_dice.clone() }, signed(m)),
        breakdown: format!("{} {}{}", a.short(), signed(m), if pb > 0 { format!(" + proficiency {}", signed(pb)) } else { " (not proficient)".into() }),
        tips: vec![ADV_TIP.into(), "A natural 20 is a Critical Hit: roll the damage dice twice (p.27).".into()], reference: "Attack Rolls, p.12; Damage Rolls, p.27".into() }
}

pub fn spell_prompt(c: &Character, s: &SpellInfo) -> RollPrompt {
    let mut tips = vec![]; let mut roll = String::new(); let mut then = String::new();
    if let Some(kind) = &s.spell_attack {
        roll = "Roll one d20 for the spell attack".into();
        then = match rules::spell_attack_bonus(c) { Some(b) => format!("Add {} to hit ({kind} attack).", signed(b)), None => "Your class has no spellcasting ability set.".into() };
    } else if let Some(save) = &s.save {
        roll = "You roll no d20: your targets roll".into();
        then = match rules::spell_save_dc(c) { Some(dc) => format!("Targets make a {save} saving throw against DC {dc}."), None => format!("Targets make a {save} saving throw.") };
    }
    if let Some(d) = &s.damage { tips.push(format!("Damage dice spotted in the text: {d}. Roll them yourself; check the page for what happens on a successful save.")); }
    if s.concentration { tips.push("Concentration: casting another Concentration spell ends this one.".into()); }
    if s.ritual { tips.push("Can be cast as a Ritual (takes 10 extra minutes, no slot).".into()); }
    if roll.is_empty() { roll = "No dice for the spell itself".into(); then = "Read the spell on the page for its effect.".into(); }
    tips.push("Roll hints are generated automatically from the book text - confirm on the printed page.".into());
    RollPrompt { title: format!("{} ({})", s.name, if s.level == 0 { "cantrip".into() } else { format!("level {}", s.level) }), roll, then,
        breakdown: format!("{} | {} | {} | {}", s.casting_time, s.range, s.components, s.duration), tips, reference: format!("Spell description, p.{}", s.page) }
}

#[cfg(test)]
mod tests {
    use super::*;
    fn fighter() -> Character {
        let mut c = Character::default(); c.class_name = "Fighter".into();
        c.abilities.set(Ability::Str, 16); c.abilities.set(Ability::Dex, 14); c.skill_proficiencies = vec!["Athletics".into()];
        c.weapons = vec![Weapon { name: "Longsword".into(), damage_dice: "1d8".into(), uses_dex: false, proficient: true }]; c
    }
    #[test]
    fn athletics_check() {
        let p = advise(&fighter(), &Situation::SkillCheck("Athletics".into()));
        assert!(p.then.contains("+5")); assert_eq!(p.roll, "Roll one d20");
    }
    #[test]
    fn fighter_saves_use_proficiency() {
        let c = fighter();
        assert_eq!(rules::save_bonus(&c, Ability::Str), 5); assert_eq!(rules::save_bonus(&c, Ability::Dex), 2);
    }
    #[test]
    fn weapon_attack_text() {
        let p = advise(&fighter(), &Situation::WeaponAttack { weapon_index: 0 });
        assert!(p.then.contains("+5 to hit") && p.then.contains("1d8") && p.then.contains("+3"));
    }
    #[test]
    fn spell_data_loads_and_prompts() {
        assert_eq!(data::classes().len(), 12); assert!(data::spells().len() > 300);
        let fb = data::spell("Fireball").expect("Fireball"); assert_eq!(fb.level, 3); assert_eq!(fb.save.as_deref(), Some("Dexterity"));
        let mut w = Character::default(); w.class_name = "Wizard".into(); w.abilities.set(Ability::Int, 16); // DC = 8+3+2
        assert!(spell_prompt(&w, fb).then.contains("DC 13"));
        assert_eq!(data::search_spells(Some("Wizard"), Some(0), "").is_empty(), false);
    }
}
