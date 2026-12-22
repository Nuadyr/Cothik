# Cothik

By Nuadyr. An Android app for first-time and regular players of the **2024 Player's Handbook** rules.
It never rolls dice. It looks at your character and says things like *"Roll one d20, add +5"* so you use your own physical dice.

**What works now**
- Character tab: a short list (Who are you, What can you do, How good are you, What are you trained in, What do you carry; then Armour, items and coins, Features and traits, Feats and picks, Languages and tools, Notes, All my numbers, Characters and backup). A new character is walked through the five steps one page at a time with Back / Next; afterwards each row opens its page. Ability scores come from the standard set, point buy, or numbers you type, and an item can set a score. Saved automatically on the device.
- Several characters, with back up to a file and restore from a file (Characters and backup).
- Play tab: one flat screen for use mid-session. Hit Points with damage, heal and temporary HP, Armor Class, Speed, death saves with a tally, Heroic Inspiration, Exhaustion, conditions, concentration, Short and Long Rest (with Undo), limited-use features (Rage, Second Wind, Focus Points, Channel Divinity and so on) as counters, then one-tap buttons that show your number: weapon attacks (magic bonus, versatile, Weapon Mastery, Extra Attack, Sneak Attack, Rage and Martial Arts reminders), initiative, death save, concentration, six saving throws, six ability checks, your skills (Expertise and Jack of All Trades included) and passive Perception. The answer pins above the tab bar.
- Battle (Play tab, Start a battle): rounds and turns, movement, action (with Extra Attack and Action Surge), bonus action, reaction, spells and effects on you, with Undo.
- About you: alignment, size, deity, appearance, personality. Species spells appear on the Spells tab with their free casts.
- Level up: one short screen per decision: Hit Points, features (class and subclass), Ability Score Improvement or a feat from the list (Epic Boon at level 19, up to 30), subclass, and the new spell counts. Level 20 applies Primal Champion and Body and Mind. Undo is offered afterwards.
- Spells tab: My spells (slots you tap down, prepared spells and cantrips, Cast at a chosen level with scaled damage and healing) and Browse all (search, filters, add to my spells).
- If the app ever crashes, the next launch shows the error text on screen so it can be reported.

## UX rules (keep new features inside these)
- Beginners are the core audience, regular players are the ceiling: the default view is the smallest useful one, and everything else is one tap away.
- **Play tab is the exception to "short list, then a page":** it is used with a table waiting, so every roll must be reachable in ONE tap from the screen it opens on. No menus, no Back, no choosing what to press before choosing the roll. Never ask for input before giving the roll (work out anything that depends on the DM's numbers after the roll). Put the number on the button. New rolls go on that screen as buttons, never behind a new page.
- Character and Spells tabs: one thing on screen at a time. A tab opens on a short list; a row opens one page with Back at the top.
- Detail is collapsed by default ("How this is worked out", "More about <class>", "Show all skills"). The only exception is anything safety-critical to a beginner (death save rules), flagged with `RollPrompt.ExpandDetails`.
- Tapping the tab you are already on returns it to its start (Play: closes the result).

**Not built yet:** multiclassing; features of the 36 subclasses that are not in the free SRD; spell descriptions (by design, the book has them); healing and scaling hints for spells outside the SRD; feat benefits other than the ones listed in `data/PROVENANCE.md`.

## Layout
- `core/` - C# rules and advice engine (`Cothik.Core`, no UI, unit tested)
- `app/` - C# Android app (.NET 10 for Android, native views)
- `tests/` - xUnit tests for the engine
- `data/` - structured mechanics: classes, spells, backgrounds, feats, species (see `data/PROVENANCE.md`)
- `tools/` - Python: `validate_data.py` checks the data files; `build_srd_data.py` rebuilds the SRD-based files

## Build
- CI: push to GitHub; the **Build APK** workflow tests, builds and uploads one signed `Cothik.apk`. Tag `v0.1.0` to attach it to a release.
- Signing: add repo secrets `ANDROID_KEYSTORE_BASE64` and `ANDROID_KEYSTORE_PASSWORD` (optional `ANDROID_KEY_ALIAS`), otherwise a throwaway key is used (updates will not install over older builds, and Android removes the saved characters when you uninstall to install one). **Back up your characters first** (Characters and backup), or set the secrets once so updates install over the top. To make a key: `keytool -genkeypair -keystore release.jks -alias release -keyalg RSA -keysize 2048 -validity 10000`, then `base64 -w0 release.jks` for the secret.
- Local: `scripts/build-apk.sh` (needs the .NET 10 SDK and a JDK).
- Tests only: `dotnet test tests/Cothik.Core.Tests/Cothik.Core.Tests.csproj`
- Android package id: `com.nuadyr.cothik`

## Rights
The Player's Handbook is copyrighted by Wizards of the Coast. This repo contains **no book text** -
only numbers and short field values, plus page references so you can read the rules in your own copy of the book.
Not affiliated with or endorsed by Wizards of the Coast.
