using System;
using System.Collections.Generic;
using System.Linq;
using Android.Content;
using Android.Widget;
using Cothik.Core;

namespace Cothik.App;

public partial class MainActivity
{
    const int SpellRowLimit = 60, TopSpellLevel = 9, PactTopLevel = 5;
    bool _adding, _allSpells;

    // Slots per spell level 1-9, one string per full caster level (2024 Player's Handbook).
    static readonly string[] SlotRows =
    {
        "2", "3", "42", "43", "432", "433", "4331", "4332", "43331", "43332",
        "433321", "433321", "4333211", "4333211", "43332111", "43332111", "433321111", "433331111", "433332111", "433332211",
    };

    // Prepared spells by level 1-20.
    static readonly int[] PreparedStandard = { 4, 5, 6, 7, 9, 10, 11, 12, 14, 15, 16, 16, 17, 17, 18, 18, 19, 20, 21, 22 };
    static readonly int[] PreparedSorcerer = { 2, 4, 6, 7, 9, 10, 11, 12, 14, 15, 16, 16, 17, 17, 18, 18, 19, 20, 21, 22 };
    static readonly int[] PreparedWizard = { 4, 5, 6, 7, 9, 10, 11, 12, 14, 15, 16, 16, 17, 18, 19, 21, 22, 23, 24, 25 };
    static readonly int[] PreparedWarlock = { 2, 3, 4, 5, 6, 7, 8, 9, 10, 10, 11, 11, 12, 12, 13, 13, 14, 14, 15, 15 };
    static readonly int[] PreparedHalf = { 2, 3, 4, 5, 6, 6, 7, 7, 9, 9, 10, 10, 11, 11, 12, 12, 14, 14, 15, 15 };
    static readonly int[] PreparedThird = { 0, 0, 3, 4, 4, 4, 5, 6, 6, 7, 8, 8, 9, 10, 10, 11, 11, 11, 12, 13 };

    /// <summary>Spellbook and battle state belong to one character: the first one keeps the original store, the rest get their own.</summary>
    string BookName => _charId.Length == 0 || _charId == _legacyId ? "spellbook" : "spellbook_" + _charId;

    ISharedPreferences Book => GetSharedPreferences(BookName, FileCreationMode.Private)!;

    List<string> Stored(string key) => (Book.GetString(key, "") ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();

    void Store(string key, IEnumerable<string> values)
    {
        var edit = Book.Edit()!;
        edit.PutString(key, string.Join("\n", values));
        edit.Apply();
    }

    int[] Slots()
    {
        var slots = new int[TopSpellLevel + 1];
        if (Rules.SpellSaveDc(_c) == null) return slots;
        int level = _c.Level;
        if (_c.ClassName == "Warlock")
        {
            const int twoAt = 2, threeAt = 11, fourAt = 17, firstArcanum = 6;
            slots[Math.Min(PactTopLevel, (level + 1) / 2)] = level >= fourAt ? 4 : level >= threeAt ? 3 : level >= twoAt ? 2 : 1;
            for (int s = firstArcanum; s <= TopSpellLevel; s++)
                if (level >= 2 * s - 1) slots[s] = 1; // Mystic Arcanum
            return slots;
        }
        bool half = _c.ClassName is "Paladin" or "Ranger";
        int row = CharacterBuild.IsThirdCaster(_c) ? (level + 2) / 3 : half ? (level + 1) / 2 : level;
        var text = SlotRows[Math.Clamp(row, 1, SlotRows.Length) - 1];
        for (int i = 0; i < text.Length; i++) slots[i + 1] = text[i] - '0';
        return slots;
    }

    int[] Used()
    {
        var saved = Stored("used");
        return Enumerable.Range(0, TopSpellLevel + 1).Select(i => i < saved.Count && int.TryParse(saved[i], out var n) ? n : 0).ToArray();
    }

    (int Cantrips, int Spells) SpellLimits()
    {
        if (Rules.SpellSaveDc(_c) == null) return (0, 0);
        int i = Math.Clamp(_c.Level, 1, PreparedStandard.Length) - 1;
        bool third = CharacterBuild.IsThirdCaster(_c);
        int cantrips = third ? (_c.ClassName == "Rogue" ? 3 : 2) : _c.ClassName switch
        {
            "Bard" or "Druid" or "Warlock" => 2,
            "Cleric" or "Wizard" => 3,
            "Sorcerer" => 4,
            _ => 0,
        };
        if (cantrips > 0)
        {
            if (!third && _c.Level >= 4) cantrips++;
            if (_c.Level >= 10) cantrips++;
        }
        var table = third ? PreparedThird : _c.ClassName switch
        {
            "Sorcerer" => PreparedSorcerer,
            "Wizard" => PreparedWizard,
            "Warlock" => PreparedWarlock,
            "Paladin" or "Ranger" => PreparedHalf,
            _ => PreparedStandard,
        };
        return (cantrips, table[i]);
    }

    List<SpellInfo> Known()
    {
        var names = Stored("mine").Concat(Cothik.Core.Effects.Granted(_c)).ToList();
        return GameData.SearchSpells("All", null, "").Where(s => names.Contains(s.Name))
            .OrderBy(s => s.Level).ThenBy(s => s.Name).ToList();
    }

    void BuildSpellbook(LinearLayout col)
    {
        Heading(col, "Spells", Tokens.TextHeadline);
        var mine = Known();
        var tabs = Row();
        AddW(tabs, Chip($"My spells ({mine.Count})", () => { _adding = false; _selectedSpell = null; Later(Refresh); }, !_adding));
        AddW(tabs, Chip("Add spells", () => { _adding = true; _selectedSpell = null; Later(Refresh); }, _adding));
        AddTo(col, tabs, Tokens.SpaceS);
        if (_adding) BuildAddSpells(col);
        else BuildMySpells(col, mine);
    }

    void BuildMySpells(LinearLayout col, List<SpellInfo> mine)
    {
        var slots = Slots();
        var used = Used();
        var focus = Stored("focus").FirstOrDefault();
        if (focus != null)
        {
            var card = Card(col);
            AddTo(card, Tx($"Concentrating on {focus}", Tokens.TextTitle, null, true), 0);
            AddTo(card, Tx("Only one of these at a time. Taking damage can break it.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
            var row = Row();
            AddW(row, Chip("I took damage", () => { _tab = PlayTab; Later(Render); }));
            AddW(row, Chip("Stop", () => SpendSlot(0, null, "Stopped concentrating.")));
            AddTo(card, row, Tokens.SpaceS);
        }

        if (slots.Any(n => n > 0))
        {
            var card = Card(col);
            AddTo(card, Tx("Spell slots: your fuel for levelled spells", Tokens.TextBody, null, true), 0);
            for (int level = 1; level <= TopSpellLevel; level++)
            {
                if (slots[level] == 0) continue;
                int left = Math.Max(0, slots[level] - used[level]);
                var t = Tx($"Level {level}  {new string('●', left)}{new string('○', slots[level] - left)}  {left} of {slots[level]} left");
                t.ContentDescription = $"Level {level} slots: {left} of {slots[level]} left";
                AddTo(card, t, Tokens.SpaceXs);
            }
            var rest = Row();
            AddW(rest, Chip("Long rest", () => Restore(TopSpellLevel)));
            if (_c.ClassName == "Warlock") AddW(rest, Chip("Short rest", () => Restore(PactTopLevel)));
            AddTo(card, rest, Tokens.SpaceS);
        }

        if (mine.Count == 0)
        {
            var (cantrips, spells) = SpellLimits();
            AddTo(col, Tx(cantrips + spells > 0
                ? $"Start here: choose {cantrips} cantrips (free to cast) and {spells} levelled spells."
                : "Your class has no spells of its own. You can still add ones from a species, feat or subclass.", Tokens.TextBody, Dim), Tokens.SpaceM);
            AddTo(col, Chip("Choose my spells", () => { _adding = true; Later(Refresh); }), Tokens.SpaceM);
            return;
        }

        int shown = -1;
        foreach (var spell in mine)
        {
            if (spell.Level != shown)
            {
                shown = spell.Level;
                Heading(col, shown == 0 ? "Cantrips: free, any time" : $"Level {shown}: uses a slot");
            }
            var card = SpellHeader(col, spell);
            if (_selectedSpell?.Name != spell.Name) continue;
            AddResult(card, Advisor.SpellPrompt(_c, spell));
            bool given = Cothik.Core.Effects.Granted(_c).Contains(spell.Name);
            if (given && Abilities.All.Any(a => a.Name() == Value("sp_ability")))
            {
                int bonus = Rules.ProficiencyBonus(_c.Level) + Rules.AbilityMod(_c.Get(Abilities.All.First(a => a.Name() == Value("sp_ability"))));
                AddTo(card, Tx($"As species magic: save DC {8 + bonus}, spell attack {Rules.Signed(bonus)}."), Tokens.SpaceXs);
            }
            if (Cothik.Core.Effects.Untrained(_c)) AddTo(card, Tx("You can't cast while wearing armour you aren't trained in."), Tokens.SpaceS);
            else if (spell.Level == 0)
            {
                if (spell.Concentration) AddTo(card, Chip("Cast and concentrate", () => SpendSlot(0, spell, $"Cast {spell.Name}.")), Tokens.SpaceS);
            }
            else
            {
                bool any = false;
                if (given && spell.Name != "Speak with Animals" && Value("free:" + spell.Name) != "1")
                    AddTo(card, Chip("Cast free (once per long rest)", () => { Put("free:" + spell.Name, "1"); SpendSlot(0, spell, $"Cast {spell.Name} for free."); }), Tokens.SpaceS);
                for (int level = spell.Level; level <= TopSpellLevel; level++)
                {
                    int at = level;
                    if (slots[at] <= used[at]) continue;
                    any = true;
                    AddTo(card, Chip($"Cast using a level {at} slot", () => SpendSlot(at, spell, $"Cast {spell.Name}. Level {at} slot used.")), Tokens.SpaceS);
                }
                if (!any) AddTo(card, Tx("No slot left for this. A long rest restores them.", Tokens.TextBody), Tokens.SpaceS);
                if (spell.Ritual) AddTo(card, Tx("Ritual: can also be cast without a slot by taking 10 extra minutes.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
            }
            if (!given) AddTo(card, Chip("Remove from my spells", () => Forget(spell.Name)), Tokens.SpaceS);
        }
    }

    LinearLayout SpellHeader(LinearLayout parent, SpellInfo spell)
    {
        var card = Card(parent);
        bool open = _selectedSpell?.Name == spell.Name;
        var tags = new List<string> { spell.Level == 0 ? "Cantrip" : $"Level {spell.Level}", spell.CastingTime };
        if (spell.Concentration) tags.Add("concentration");
        if (Stored("extra").Contains(spell.Name)) tags.Add("extra");
        var header = Chip($"{spell.Name}  {(open ? "▴" : "▾")}\n{string.Join(" · ", tags)}", () => { _selectedSpell = open ? null : spell; Later(Refresh); });
        header.ContentDescription = $"{spell.Name}, {string.Join(", ", tags)}, {(open ? "expanded" : "collapsed")}";
        AddTo(card, header, 0);
        return card;
    }

    /// <summary>Uses a slot (0 = none) and updates concentration, with Undo.</summary>
    void SpendSlot(int level, SpellInfo? spell, string message)
    {
        var oldUsed = Stored("used");
        var oldFocus = Stored("focus");
        var used = Used();
        if (level > 0) used[level]++;
        Store("used", used.Select(n => n.ToString()));
        if (spell == null) Store("focus", Array.Empty<string>());
        else if (spell.Concentration)
        {
            if (oldFocus.Count > 0) message += $" Concentration on {oldFocus[0]} ended.";
            Store("focus", new[] { spell.Name });
        }
        Offer(message, () => { Store("used", oldUsed); Store("focus", oldFocus); });
        Later(Refresh);
    }

    void Restore(int upTo)
    {
        var old = Stored("used");
        if (upTo == TopSpellLevel)
            foreach (var key in _c.Sheet.Keys.Where(k => k.StartsWith("free:") || k.StartsWith("use:") || k == "luck_spent").ToList()) _c.Sheet.Remove(key);
        Save();
        Store("used", Used().Select((n, i) => (i <= upTo ? 0 : n).ToString()));
        Offer("Spell slots restored.", () => Store("used", old));
        Later(Refresh);
    }

    void Forget(string name)
    {
        var mine = Stored("mine");
        var extra = Stored("extra");
        Store("mine", mine.Where(n => n != name));
        Store("extra", extra.Where(n => n != name));
        Offer($"Removed {name}.", () => { Store("mine", mine); Store("extra", extra); });
        Later(Refresh);
    }

    void BuildAddSpells(LinearLayout col)
    {
        var (maxCantrips, maxSpells) = SpellLimits();
        var extra = Stored("extra").Concat(Cothik.Core.Effects.Granted(_c)).ToList();
        var counted = Known().Where(s => !extra.Contains(s.Name)).ToList();
        AddTo(col, Tx($"Cantrips {counted.Count(s => s.Level == 0)} of {maxCantrips}  ·  Spells {counted.Count(s => s.Level > 0)} of {maxSpells}", Tokens.TextTitle, null, true), Tokens.SpaceM);
        AddTo(col, Tx(_allSpells ? "Every spell. Anything added here is an extra and doesn't count towards your limit." : "Only spells you can use now. Tap a name to read about it.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
        AddTo(col, Chip(_allSpells ? "Back to my class spells" : "Add an extra (species, feat or subclass)", () => { _allSpells = !_allSpells; Later(Refresh); }), Tokens.SpaceS);
        Field(col, "Search by name", Edit(_spellQuery, "For example, light", v => { _spellQuery = v; FillSpellRows(); }));
        _spellRows = Col();
        AddTo(col, _spellRows, 0);
        FillSpellRows();
    }

    void FillSpellRows()
    {
        if (_spellRows == null) return;
        _spellRows.RemoveAllViews();
        int top = CharacterBuild.MaxSpellLevel(_c);
        var (maxCantrips, maxSpells) = SpellLimits();
        var mine = Stored("mine");
        var granted = Cothik.Core.Effects.Granted(_c);
        var extra = Stored("extra").Concat(granted).ToList();
        var counted = Known().Where(s => !extra.Contains(s.Name)).ToList();
        var hits = (_allSpells
                ? GameData.SearchSpells("All", null, _spellQuery)
                : GameData.SearchSpells(CharacterBuild.SpellList(_c), null, _spellQuery).Where(s => maxSpells > 0 && s.Level <= top && (s.Level > 0 || maxCantrips > 0)))
            .OrderBy(s => s.Level).ThenBy(s => s.Name).ToList();
        if (hits.Count == 0) AddTo(_spellRows, Tx("No spells match. Clear the search, or add an extra."), Tokens.SpaceM);
        foreach (var spell in hits.Take(SpellRowLimit))
        {
            var card = SpellHeader(_spellRows, spell);
            if (_selectedSpell?.Name == spell.Name) AddResult(card, Advisor.SpellPrompt(_c, spell));
            bool full = !_allSpells && (spell.Level == 0
                ? counted.Count(s => s.Level == 0) >= maxCantrips
                : counted.Count(s => s.Level > 0) >= maxSpells);
            if (granted.Contains(spell.Name)) AddTo(card, Tx("✓ Granted by your species or feat", Tokens.TextLabel, Dim), Tokens.SpaceXs);
            else if (mine.Contains(spell.Name)) AddTo(card, Chip("✓ Added. Tap to remove", () => Forget(spell.Name)), Tokens.SpaceXs);
            else if (full) AddTo(card, Tx("Limit reached. Remove one to add this.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
            else AddTo(card, Chip("Add", () =>
            {
                Store("mine", mine.Append(spell.Name));
                if (_allSpells) Store("extra", extra.Append(spell.Name));
                Later(Refresh);
            }), Tokens.SpaceXs);
        }
        if (hits.Count > SpellRowLimit) AddTo(_spellRows, Tx($"{hits.Count - SpellRowLimit} more. Search to narrow the list.", Tokens.TextLabel, Dim), Tokens.SpaceM);
    }
}
