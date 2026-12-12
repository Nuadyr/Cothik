//! UI glue: owns the Character, persists it as JSON, and feeds results to the Slint window.
use companion_core::advisor::{self, RollPrompt, Situation};
use companion_core::data;
use companion_core::model::{Ability, Character, Weapon};
use companion_core::rules::{self, signed};
use slint::{ComponentHandle, ModelRc, SharedString, VecModel};
use std::cell::RefCell;
use std::path::PathBuf;
use std::rc::Rc;

slint::include_modules!();

struct State {
    c: Character,
    file: Option<PathBuf>,
    spell_hits: Vec<&'static data::SpellInfo>,
}

fn s(x: impl Into<String>) -> SharedString { SharedString::from(x.into()) }
fn model<T: Clone + 'static>(v: Vec<T>) -> ModelRc<T> { ModelRc::new(VecModel::from(v)) }

fn card(p: &RollPrompt) -> RollCard {
    RollCard { title: s(&p.title), roll: s(&p.roll), then: s(&p.then), breakdown: s(&p.breakdown), tips: s(p.tips.join("\n")), reference: s(&p.reference) }
}

fn save(st: &State) {
    if let Some(f) = &st.file { let _ = std::fs::write(f, st.c.to_json()); }
}

fn class_guide(c: &Character) -> String {
    let Some(k) = data::class(&c.class_name) else { return String::new() };
    let skills = match &k.skill_options { Some(v) => format!("choose {} from {}", k.skill_choices, v.join(", ")), None => format!("choose any {}", k.skill_choices) };
    let mut out = format!("{}: Hit Point Die d{}. Primary ability: {}.\nSaving throws: {}.\nSkills: {}.\nWeapons: {}. Armor: {}.",
        k.name, k.hit_die, k.primary_ability, k.saving_throws.join(" and "), skills, k.weapon_proficiencies, k.armor_training);
    if !k.tool_proficiencies.is_empty() { out.push_str(&format!("\nTools: {}.", k.tool_proficiencies)); }
    out.push_str("\nStarting equipment (pick one):\n");
    out.push_str(&k.starting_equipment.join("\n"));
    if let Some(a) = &k.spellcasting_ability { out.push_str(&format!("\nSpellcasting ability: {a}.")); }
    out.push_str(&format!("\n(Book: Core {} Traits, p.{})", k.name, k.traits_page));
    out
}

fn refresh(w: &MainWindow, st: &State) {
    let c = &st.c;
    w.set_char_name(s(&c.name)); w.set_species(s(&c.species)); w.set_background_name(s(&c.background));
    w.set_class_name(s(&c.class_name)); w.set_level(i32::from(c.level)); w.set_notes(s(&c.notes));
    let sc = |a: Ability| c.abilities.get(a);
    w.set_str_score(sc(Ability::Str)); w.set_dex_score(sc(Ability::Dex)); w.set_con_score(sc(Ability::Con));
    w.set_int_score(sc(Ability::Int)); w.set_wis_score(sc(Ability::Wis)); w.set_cha_score(sc(Ability::Cha));
    w.set_class_guide(s(class_guide(c)));
    let max = rules::max_hp(c);
    w.set_hp_line(s(format!("Hit Points {} / {}", c.current_hp, max)));
    let mut d = vec![
        LabelValue { label: s("Proficiency Bonus"), value: s(signed(rules::proficiency_bonus(c.level))) },
        LabelValue { label: s("Initiative"), value: s(signed(rules::initiative_bonus(c))) },
        LabelValue { label: s("Passive Perception"), value: s(rules::passive_perception(c).to_string()) },
    ];
    if let (Some(dc), Some(atk)) = (rules::spell_save_dc(c), rules::spell_attack_bonus(c)) {
        d.push(LabelValue { label: s("Spell save DC"), value: s(dc.to_string()) });
        d.push(LabelValue { label: s("Spell attack"), value: s(signed(atk)) });
    }
    w.set_derived(model(d));
    w.set_saves(model(Ability::ALL.iter().map(|a| LabelValue { label: s(format!("{} save", a.name())), value: s(signed(rules::save_bonus(c, *a))) }).collect()));
    w.set_skills(model(rules::SKILLS.iter().map(|(n, a)| SkillRow { name: s(*n), ability: s(a.short()),
        bonus: s(signed(rules::skill_bonus(c, n))), proficient: c.skill_proficiencies.iter().any(|x| x == n) }).collect()));
    w.set_weapons(model(c.weapons.iter().map(|x| WeaponRow { name: s(&x.name), dice: s(&x.damage_dice), dex: x.uses_dex, proficient: x.proficient }).collect()));
    w.set_weapon_names(model(c.weapons.iter().map(|x| s(&x.name)).collect()));
}

fn show_spells(w: &MainWindow, st: &mut State, class: &str, level: i32, q: &str) {
    let cl = if class == "All" || class.is_empty() { None } else { Some(class) };
    let lv = if level < 0 { None } else { Some(level as u8) };
    st.spell_hits = data::search_spells(cl, lv, q);
    let rows: Vec<SpellRow> = st.spell_hits.iter().take(200).map(|x| SpellRow {
        title: s(format!("{}{}", x.name, if x.name_uncertain { " (?)" } else { "" })),
        detail: s(format!("{} | {} | {}{} | p.{}", if x.level == 0 { "Cantrip".to_string() } else { format!("Level {}", x.level) }, x.school,
            x.casting_time, if x.concentration { " | Concentration" } else { "" }, x.page)) }).collect();
    w.set_spell_count(s(format!("{} spells{}", st.spell_hits.len(), if st.spell_hits.len() > 200 { " (showing 200 - narrow the filter)" } else { "" })));
    w.set_spell_rows(model(rows));
}

pub fn run(dir: Option<PathBuf>) {
    let file = dir.map(|d| { let _ = std::fs::create_dir_all(&d); d.join("character.json") });
    let loaded = file.as_ref().and_then(|f| std::fs::read_to_string(f).ok()).and_then(|t| Character::from_json(&t).ok());
    let is_new = loaded.is_none();
    let c = loaded.unwrap_or_default();
    let st = Rc::new(RefCell::new(State { c, file, spell_hits: vec![] }));
    let w = MainWindow::new().expect("window");
    w.set_class_names(model(data::classes().iter().map(|k| s(&k.name)).collect()));
    w.set_skill_names(model(rules::SKILLS.iter().map(|(n, _)| s(*n)).collect()));
    {
        let mut b = st.borrow_mut();
        let max = rules::max_hp(&b.c);
        if is_new { b.c.current_hp = max; }
        b.c.current_hp = b.c.current_hp.clamp(0, max.max(1));
        refresh(&w, &b);
        show_spells(&w, &mut b, "All", -1, "");
    }
    // A tiny helper so every edit follows the same pattern: mutate, keep HP sane, save, redraw.
    fn apply(st: &Rc<RefCell<State>>, wk: &slint::Weak<MainWindow>, f: impl FnOnce(&mut State)) {
        let mut b = st.borrow_mut(); f(&mut b);
        let max = rules::max_hp(&b.c); b.c.current_hp = b.c.current_hp.clamp(0, max.max(1));
        save(&b);
        if let Some(w) = wk.upgrade() { refresh(&w, &b); }
    }
    let wk = w.as_weak();
    { let (st, wk) = (st.clone(), wk.clone()); w.on_text_edited(move |field, v| apply(&st, &wk, |b| match field.as_str() {
        "name" => b.c.name = v.to_string(), "species" => b.c.species = v.to_string(),
        "background" => b.c.background = v.to_string(), "notes" => b.c.notes = v.to_string(), _ => {} })); }
    { let (st, wk) = (st.clone(), wk.clone()); w.on_class_picked(move |v| apply(&st, &wk, |b| { b.c.class_name = v.to_string(); let m = rules::max_hp(&b.c); b.c.current_hp = m; })); }
    { let (st, wk) = (st.clone(), wk.clone()); w.on_level_changed(move |v| apply(&st, &wk, |b| { b.c.level = v.clamp(1, 20) as u8; })); }
    { let (st, wk) = (st.clone(), wk.clone()); w.on_score_changed(move |i, v| apply(&st, &wk, |b| { if let Some(a) = Ability::ALL.get(i as usize) { b.c.abilities.set(*a, v); } })); }
    { let (st, wk) = (st.clone(), wk.clone()); w.on_skill_toggled(move |n, on| apply(&st, &wk, |b| {
        b.c.skill_proficiencies.retain(|x| x != n.as_str()); if on { b.c.skill_proficiencies.push(n.to_string()); } })); }
    { let (st, wk) = (st.clone(), wk.clone()); w.on_add_weapon(move |n, d, dex, prof| apply(&st, &wk, |b| {
        if !n.trim().is_empty() { b.c.weapons.push(Weapon { name: n.trim().to_string(), damage_dice: d.trim().to_string(), uses_dex: dex, proficient: prof }); } })); }
    { let (st, wk) = (st.clone(), wk.clone()); w.on_remove_weapon(move |i| apply(&st, &wk, |b| { if (i as usize) < b.c.weapons.len() { b.c.weapons.remove(i as usize); } })); }
    { let (st, wk) = (st.clone(), wk.clone()); w.on_hp_adjust(move |d| apply(&st, &wk, |b| { b.c.current_hp += d; })); }
    { let (st, wk) = (st.clone(), wk.clone()); w.on_hp_full(move || apply(&st, &wk, |b| { b.c.current_hp = rules::max_hp(&b.c); })); }

    let show = |st: &Rc<RefCell<State>>, wk: &slint::Weak<MainWindow>, sit: Situation| {
        if let Some(w) = wk.upgrade() { w.set_roll_card(card(&advisor::advise(&st.borrow().c, &sit))); }
    };
    { let (st, wk) = (st.clone(), wk.clone()); w.on_roll_skill(move |n| show(&st, &wk, Situation::SkillCheck(n.to_string()))); }
    { let (st, wk) = (st.clone(), wk.clone()); w.on_roll_save(move |i| show(&st, &wk, Situation::SavingThrow(Ability::ALL[(i as usize).min(5)]))); }
    { let (st, wk) = (st.clone(), wk.clone()); w.on_roll_simple(move |k| show(&st, &wk, match k.as_str() {
        "initiative" => Situation::Initiative, "death" => Situation::DeathSave, "hitdie" => Situation::ShortRestHitDie, _ => Situation::PassivePerception })); }
    { let (st, wk) = (st.clone(), wk.clone()); w.on_roll_concentration(move |d| show(&st, &wk, Situation::ConcentrationCheck { damage: d })); }
    { let (st, wk) = (st.clone(), wk.clone()); w.on_roll_weapon(move |i| show(&st, &wk, Situation::WeaponAttack { weapon_index: i as usize })); }
    { let (st, wk) = (st.clone(), wk.clone()); w.on_spell_search(move |cl, lv, q| {
        if let Some(w) = wk.upgrade() { let mut b = st.borrow_mut(); show_spells(&w, &mut b, cl.as_str(), lv, q.as_str()); } }); }
    { let (st, wk) = (st.clone(), wk.clone()); w.on_spell_pick(move |i| {
        if let Some(w) = wk.upgrade() { let b = st.borrow(); if let Some(sp) = b.spell_hits.get(i as usize) { w.set_spell_card(card(&advisor::spell_prompt(&b.c, sp))); } } }); }
    w.run().expect("run");
}

pub fn run_desktop() { run(Some(std::env::current_dir().unwrap_or_default().join(".companion"))); }

#[cfg(target_os = "android")]
#[unsafe(no_mangle)]
fn android_main(app: slint::android::AndroidApp) {
    let dir = app.internal_data_path();
    slint::android::init(app).unwrap();
    run(dir);
}
