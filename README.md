# Cothik

By Nuadyr. An Android app for first-time and regular players of the **2024 Player's Handbook** rules.
It never rolls dice. It looks at your character and says things like *"Roll one d20, add +5"* so you use your own physical dice.

**What works now**
- Character tab: a short list (Who are you, What can you do, How good are you, What are you trained in, What do you carry, Notes, All my numbers). A new character is walked through the five steps one page at a time with Back / Next; afterwards each row opens its page. Name, species, background, class (dropdowns), level, ability scores, skill proficiencies, weapons (picked from the Player's Handbook weapon list, with damage dice and Dexterity filled in for you), class guide. Saved automatically on the device.
- Play tab: "What's happening?" with five situations. Attacks, skill checks (your trained skills first), saving throws, concentration checks, initiative, death saves, short-rest Hit Dice, passive Perception. Hit Points sit under the situations, where they change during play.
- Spells tab: search by name (class and level filters under "Show all spells"); tap a spell to see your spell save DC / attack bonus and which dice to roll.
- If the app ever crashes, the next launch shows the error text on screen so it can be reported.

## UX rules (keep new features inside these)
- Beginners are the core audience, regular players are the ceiling: the default view is the smallest useful one, and everything else is one tap away.
- One thing on screen at a time. A tab opens on a short list; a row opens one page with Back at the top. A roll result replaces the list instead of sitting above it.
- Detail is collapsed by default ("How this is worked out", "More about <class>", "Show all skills"). The only exception is anything safety-critical to a beginner (death save rules), flagged with `RollPrompt.ExpandDetails`.
- Tapping the tab you are already on returns it to its list.

**Not built yet:** species and background features, class features by level, level-up wizard, spell slots, inventory, subclass choices.

## Layout
- `core/` - C# rules and advice engine (`Cothik.Core`, no UI, unit tested)
- `app/` - C# Android app (.NET 10 for Android, native views)
- `tests/` - xUnit tests for the engine
- `data/` - structured mechanics built from the book (see `data/PROVENANCE.md`)
- `tools/` - Python: `validate_data.py` checks the data files, `extract_spells.py` rebuilds `spells.json` from *your own* PDF

## Build
- CI: push to GitHub; the **Build APK** workflow tests, builds and uploads one signed `Cothik.apk`. Tag `v0.1.0` to attach it to a release.
- Signing: add repo secrets `ANDROID_KEYSTORE_BASE64` and `ANDROID_KEYSTORE_PASSWORD` (optional `ANDROID_KEY_ALIAS`), otherwise a throwaway key is used (updates will not install over older builds).
- Local: `scripts/build-apk.sh` (needs the .NET 10 SDK and a JDK).
- Tests only: `dotnet test tests/Cothik.Core.Tests/Cothik.Core.Tests.csproj`
- Android package id: `com.nuadyr.cothik`

## Rights
The Player's Handbook is copyrighted by Wizards of the Coast. This repo contains **no book text and no PDF**
(`*.pdf` is git-ignored) - only numbers and short field values, plus page references so you can read the rules in your own copy.
Not affiliated with or endorsed by Wizards of the Coast.
