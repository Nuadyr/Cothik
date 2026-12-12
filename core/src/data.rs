//! Structured mechanics extracted from the user's own copy of the 2024 Player's Handbook.
//! No book prose is stored here; `page` fields are printed page numbers for the player to look up.
use serde::Deserialize;
use std::sync::OnceLock;

#[derive(Clone, Debug, Deserialize)]
pub struct ClassInfo {
    pub name: String,
    pub hit_die: i32,
    pub primary_ability: String,
    pub saving_throws: Vec<String>,
    pub skill_choices: u8,
    /// `None` means "any skill" (Bard).
    pub skill_options: Option<Vec<String>>,
    pub weapon_proficiencies: String,
    pub armor_training: String,
    pub tool_proficiencies: String,
    pub starting_equipment: Vec<String>,
    pub spellcasting_ability: Option<String>,
    pub traits_page: u32,
}

#[derive(Clone, Debug, Deserialize)]
pub struct SpellInfo {
    pub name: String,
    #[serde(default)]
    pub name_uncertain: bool,
    pub level: u8,
    pub school: String,
    pub classes: Vec<String>,
    pub casting_time: String,
    pub range: String,
    pub components: String,
    pub concentration: bool,
    pub ritual: bool,
    pub duration: String,
    pub spell_attack: Option<String>,
    pub save: Option<String>,
    pub damage: Option<String>,
    pub page: u32,
}

pub fn classes() -> &'static [ClassInfo] {
    static C: OnceLock<Vec<ClassInfo>> = OnceLock::new();
    C.get_or_init(|| serde_json::from_str(include_str!("../../data/classes.json")).expect("classes.json"))
}

pub fn spells() -> &'static [SpellInfo] {
    static S: OnceLock<Vec<SpellInfo>> = OnceLock::new();
    S.get_or_init(|| serde_json::from_str(include_str!("../../data/spells.json")).expect("spells.json"))
}

pub fn class(name: &str) -> Option<&'static ClassInfo> {
    classes().iter().find(|c| c.name.eq_ignore_ascii_case(name))
}

pub fn spell(name: &str) -> Option<&'static SpellInfo> {
    spells().iter().find(|s| s.name.eq_ignore_ascii_case(name))
}

/// Filter by class (optional), level (optional) and a case-insensitive name fragment.
pub fn search_spells(class: Option<&str>, level: Option<u8>, query: &str) -> Vec<&'static SpellInfo> {
    let q = query.trim().to_lowercase();
    spells().iter()
        .filter(|s| class.map_or(true, |c| s.classes.iter().any(|x| x.eq_ignore_ascii_case(c))))
        .filter(|s| level.map_or(true, |l| s.level == l))
        .filter(|s| q.is_empty() || s.name.to_lowercase().contains(&q))
        .collect()
}
