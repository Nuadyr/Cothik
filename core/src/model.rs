use serde::{Deserialize, Serialize};

#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash, Serialize, Deserialize)]
pub enum Ability { Str, Dex, Con, Int, Wis, Cha }

impl Ability {
    pub const ALL: [Ability; 6] = [Ability::Str, Ability::Dex, Ability::Con, Ability::Int, Ability::Wis, Ability::Cha];
    pub fn name(self) -> &'static str {
        match self { Ability::Str => "Strength", Ability::Dex => "Dexterity", Ability::Con => "Constitution",
            Ability::Int => "Intelligence", Ability::Wis => "Wisdom", Ability::Cha => "Charisma" }
    }
    pub fn short(self) -> &'static str {
        match self { Ability::Str => "STR", Ability::Dex => "DEX", Ability::Con => "CON",
            Ability::Int => "INT", Ability::Wis => "WIS", Ability::Cha => "CHA" }
    }
    pub fn from_name(s: &str) -> Option<Ability> {
        Ability::ALL.into_iter().find(|a| a.name().eq_ignore_ascii_case(s.trim()) || a.short().eq_ignore_ascii_case(s.trim()))
    }
}

#[derive(Clone, Debug, PartialEq, Eq, Serialize, Deserialize)]
pub struct AbilityScores { pub scores: [i32; 6] }

impl Default for AbilityScores { fn default() -> Self { Self { scores: [10; 6] } } }

impl AbilityScores {
    pub fn get(&self, a: Ability) -> i32 { self.scores[a as usize] }
    pub fn set(&mut self, a: Ability, v: i32) { self.scores[a as usize] = v.clamp(1, 30); }
}

#[derive(Clone, Debug, Default, PartialEq, Serialize, Deserialize)]
pub struct Weapon {
    pub name: String,
    /// Dice the player rolls on a hit, written by the player (e.g. "1d8"); the app never rolls it.
    pub damage_dice: String,
    pub uses_dex: bool,
    pub proficient: bool,
}

#[derive(Clone, Debug, PartialEq, Serialize, Deserialize)]
#[serde(default)]
pub struct Character {
    pub name: String,
    pub species: String,
    pub background: String,
    pub class_name: String,
    pub level: u8,
    pub abilities: AbilityScores,
    pub skill_proficiencies: Vec<String>,
    /// Hit Points the player actually rolled with their physical die for levels 2.. (empty = use the fixed value).
    pub hp_rolls: Vec<i32>,
    pub current_hp: i32,
    pub temp_hp: i32,
    pub xp: u32,
    pub weapons: Vec<Weapon>,
    pub prepared_spells: Vec<String>,
    pub notes: String,
}

impl Default for Character {
    fn default() -> Self {
        Self { name: String::new(), species: String::new(), background: String::new(), class_name: "Fighter".into(), level: 1,
            abilities: AbilityScores::default(), skill_proficiencies: vec![], hp_rolls: vec![], current_hp: 0, temp_hp: 0, xp: 0,
            weapons: vec![], prepared_spells: vec![], notes: String::new() }
    }
}

impl Character {
    pub fn to_json(&self) -> String { serde_json::to_string_pretty(self).unwrap_or_default() }
    pub fn from_json(s: &str) -> Result<Self, serde_json::Error> { serde_json::from_str(s) }
}
