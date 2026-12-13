# Cothik

By Nuadyr. An Android app for first-time and regular players of the **2024 Player's Handbook** rules.
It never rolls dice. It looks at your character and says things like *"Roll one d20, add +5"* so you use your own physical dice.

**What works now**
- Character tab: a short list (Who are you, What can you do, How good are you, What are you trained in, What do you carry, Notes, All my numbers). A new character is walked through the five steps one page at a time with Back / Next; afterwards each row opens its page. Name, species, background, class (dropdowns), level, ability scores, skill proficiencies, weapons (picked from the Player's Handbook weapon list, with damage dice and Dexterity filled in for you), class guide. Saved automatically on the device.
- Play tab: one flat screen for use mid-session, no menus. Hit Points on top, then one-tap buttons that already show your number: weapon attacks, initiative, death save, short-rest Hit Die, the six saving throws, a concentration check, your trained skills ("Show all skills" for the rest) and passive Perception. The answer pins above the tab bar, so the buttons never move; tapping another button replaces it.
- Level up: the Character tab has an XP counter (Add XP) and a **Level up** button for milestone tables; the Play tab shows a banner when XP is enough. The guide is one short screen per decision, each opening on a suggestion worked out from your own class, scores and Hit Die: Hit Points (average pre-selected, or enter your own roll), new features (once the data is filled), Ability Score Improvement (suggested scores, or choose your own, or record a feat), subclass. Undo is offered afterwards.
- Spells tab: search by name (class and level filters under "Show all spells"); tap a spell to see your spell save DC / attack bonus and which dice to roll.
- If the app ever crashes, the next launch shows the error text on screen so it can be reported.

## UX rules (keep new features inside these)
- Beginners are the core audience, regular players are the ceiling: the default view is the smallest useful one, and everything else is one tap away.
- **Play tab is the exception to "short list, then a page":** it is used with a table waiting, so every roll must be reachable in ONE tap from the screen it opens on. No menus, no Back, no choosing what to press before choosing the roll. Never ask for input before giving the roll (work out anything that depends on the DM's numbers after the roll). Put the number on the button. New rolls go on that screen as buttons, never behind a new page.
- Character and Spells tabs: one thing on screen at a time. A tab opens on a short list; a row opens one page with Back at the top.
- Detail is collapsed by default ("How this is worked out", "More about <class>", "Show all skills"). The only exception is anything safety-critical to a beginner (death save rules), flagged with `RollPrompt.ExpandDetails`.
- Tapping the tab you are already on returns it to its start (Play: closes the result).

**Not built yet:** species and background features, class features by level (the guide is ready for the data), spells step in the level-up guide, spell slots, inventory.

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
