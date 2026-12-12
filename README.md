# Cothik (Rust / Android)

By Nuadyr.

An Android app for first-time and regular players of the **2024 Player's Handbook** rules.
It never rolls dice. It looks at your character and says things like
*"Roll one d20, add +5"* so you use your own physical dice.

**What works now**
- Character tab: name, class, level, ability scores, skill proficiencies, weapons, HP tracker, class guide (hit die, saves, skill picks, starting equipment). Saved automatically on the device.
- Play tab: skill checks, saving throws, initiative, death saves, concentration checks, weapon attacks, short-rest Hit Dice, passive Perception.
- Spells tab: filter by class, level and name; shows your spell save DC / attack bonus and which dice to roll.

**Not built yet:** species and background pickers, class features by level, level-up wizard, spell slots, inventory/encumbrance, subclass choices.

## Layout
- `core/` - rules and advice engine (pure Rust, unit tested, no UI)
- `app/` - Slint UI + Android entry point (`android_main`)
- `data/` - structured mechanics built from the book (see `data/PROVENANCE.md`)
- `tools/extract_spells.py` - rebuilds `spells.json` from *your own* PDF

## Build
- CI: push to GitHub; the **Build APK** workflow builds and uploads the APK. Tag `v0.1.0` to attach it to a release.
- Signing: add repo secrets `ANDROID_KEYSTORE_BASE64` and `ANDROID_KEYSTORE_PASSWORD`, otherwise a throwaway key is used (updates will not install over older builds).
- Local APK: `scripts/build-apk.sh` (needs Rust, JDK 17+, Android SDK/NDK; see the header of the script)
- Local desktop preview: `cargo run -p companion_app --bin companion`
- Tests: `cargo test -p companion_core`
- Android package id: `com.nuadyr.cothik` (set in `app/Cargo.toml`).

## Rights
The Player's Handbook is copyrighted by Wizards of the Coast. This repo contains **no book text and no PDF**
(`*.pdf` is git-ignored) - only numbers and short field values, plus page references so you can read the rules in your own copy.
Not affiliated with or endorsed by Wizards of the Coast. App code is GPL-3.0-only (Slint is used under its GPL option).
