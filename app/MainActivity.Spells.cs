using System;
using System.Collections.Generic;
using System.Linq;
using Android.Views;
using Android.Widget;
using Cothik.Core;

namespace Cothik.App;

// The Spells tab for someone who casts: slots, the spells they have, and casting at a chosen level.
public partial class MainActivity
{
    bool _browse;
    int? _castLevel;
    int _spellListY;
    const int SpellRowLimit = 60;

    /// <summary>Opens one spell, remembering where the list was scrolled to.</summary>
    void ShowSpell(SpellInfo sp)
    {
        _spellListY = _scroll?.ScrollY ?? 0;
        _selectedSpell = sp;
        _castLevel = null;
        Later(Render);
    }

    /// <summary>Back to the list, at the same place it was left.</summary>
    void CloseSpell()
    {
        _selectedSpell = null;
        _castLevel = null;
        Render();
        var scroll = _scroll;
        int y = _spellListY;
        scroll?.Post(() => scroll.ScrollTo(0, y));
    }

    /// <summary>Every spell in the book: filter by class list and level, search by name, tap one to open it.</summary>
    void BuildSpellBrowser(LinearLayout col)
    {
        var classes = new List<string> { "All" };
        classes.AddRange(GameData.Classes.Select(k => k.Name));
        Field(col, "Spell list", Drop(classes, _spellClass, v => { _spellClass = v; Later(Refresh); }));

        var levels = new List<string> { "Any level", "Cantrips" };
        for (int l = 1; l <= SpellBook.MaxSlotLevel; l++) levels.Add($"Level {l}");
        string levelNow = _spellLevel < 0 ? levels[0] : _spellLevel == 0 ? levels[1] : $"Level {_spellLevel}";
        Field(col, "Level", Drop(levels, levelNow, v =>
        {
            _spellLevel = v == levels[0] ? -1 : v == levels[1] ? 0 : int.Parse(v.Substring("Level ".Length));
            Later(Refresh);
        }));

        Field(col, "Search by name", Edit(_spellQuery, "For example, Fireball", v => { _spellQuery = v; FillSpellRows(); }));

        _spellCount = Tx("", Tokens.TextLabel, Dim);
        AddTo(col, _spellCount, Tokens.SpaceS);
        _spellRows = Col();
        AddTo(col, _spellRows, Tokens.SpaceXs);
        FillSpellRows();
    }

    void FillSpellRows()
    {
        if (_spellRows == null || _spellCount == null) return;
        _spellRows.RemoveAllViews();
        var hits = GameData.SearchSpells(_spellClass, _spellLevel < 0 ? null : _spellLevel, _spellQuery)
            .OrderBy(x => x.Level).ThenBy(x => x.Name).ToList();
        _spellCount.Text = hits.Count == 0 ? "No spells match. Clear the search or pick another list."
            : hits.Count > SpellRowLimit ? $"{hits.Count} spells. Showing the first {SpellRowLimit}: narrow it with the search."
            : $"{hits.Count} spell{(hits.Count == 1 ? "" : "s")}";
        foreach (var sp in hits.Take(SpellRowLimit))
        {
            var spell = sp;
            string level = spell.Level == 0 ? "Cantrip" : $"Level {spell.Level}";
            LeftChip(_spellRows, $"{spell.Name}\n{level} · {spell.CastingTime}", () => ShowSpell(spell), $"{spell.Name}, {level}", Tokens.SpaceXs);
        }
    }

    void BuildSpells(LinearLayout col)
    {
        if (_selectedSpell != null)
        {
            BackButton(col, () => Later(CloseSpell), "Back to the spell list");
            BuildSpellDetail(col, _selectedSpell);
            return;
        }

        Heading(col, "Spells", Tokens.TextHeadline);
        if (SpellBook.IsCaster(_c) || Effects.Granted(_c).Count > 0)
        {
            var tabs = Row();
            AddW(tabs, Chip("My spells", () => { _browse = false; Later(Refresh); }, !_browse));
            AddW(tabs, Chip("Browse all", () => { _browse = true; Later(Refresh); }, _browse));
            AddTo(col, tabs, Tokens.SpaceS);
            if (!_browse)
            {
                BuildMySpells(col);
                return;
            }
        }
        BuildSpellBrowser(col);
    }

    void BuildMySpells(LinearLayout col)
    {
        var slots = SpellBook.Slots(_c);
        bool pact = _c.ClassName == "Warlock";
        SectionLabel(col, pact ? "Pact slots (back on a Short Rest)" : "Spell slots (back on a Long Rest)");
        var card = NewCard();
        AddTo(col, card, Tokens.SpaceS);
        bool first = true;
        for (int lvl = 1; lvl <= SpellBook.MaxSlotLevel; lvl++)
        {
            int total = slots[lvl - 1];
            if (total == 0) continue;
            int l = lvl;
            AddTo(card, Stepper($"Level {l} slots (of {total})", () => SpellBook.SlotsLeft(_c, l), 0, total, v => { _c.SlotsUsed[l - 1] = total - v; Save(); }), first ? 0 : Tokens.SpaceXs);
            first = false;
        }
        if (first) AddTo(card, Tx("No spell slots yet. Cantrips never use one.", Tokens.TextBody, Dim), 0);

        if (_c.Concentrating.Length > 0)
        {
            var row = Row();
            row.SetGravity(GravityFlags.CenterVertical);
            row.AddView(Tx($"Concentrating on {_c.Concentrating}", Tokens.TextBody, null, true), new LinearLayout.LayoutParams(0, Wrap, 1f));
            row.AddView(Chip("Stop", () => { PlayState.StopConcentrating(_c); Save(); Later(Refresh); }));
            AddTo(col, row, Tokens.SpaceM);
        }

        int cantrips = SpellBook.CantripsAllowed(_c), prepared = SpellBook.PreparedAllowed(_c);
        var counts = new List<string>();
        if (cantrips > 0) counts.Add($"Cantrips {_c.KnownCantrips.Count} of {cantrips}");
        if (prepared > 0) counts.Add($"Prepared spells {_c.PreparedSpells.Count} of {prepared}");
        if (counts.Count > 0)
            AddTo(col, Tx(string.Join(". ", counts) + ". Spells from a feat, species or item don't count against these.", Tokens.TextLabel, Dim), Tokens.SpaceM);

        BuildSpeciesSpells(col);

        var mine = SpellBook.MySpells(_c);
        if (mine.Count == 0)
        {
            AddTo(col, Tx("You haven't chosen any spells yet. Open Browse all, tap a spell, then tap Add to my spells.", Tokens.TextBody, Dim), Tokens.SpaceM);
            return;
        }
        int shown = -1;
        foreach (var sp in mine)
        {
            var spell = sp;
            if (spell.Level != shown)
            {
                shown = spell.Level;
                Heading(col, shown == 0 ? "Cantrips" : $"Level {shown}");
            }
            var spellCard = NewCard();
            AddTo(col, spellCard, Tokens.SpaceS);
            AddTo(spellCard, Tx(spell.Name, Tokens.TextBody, null, true), 0);
            AddTo(spellCard, Tx($"{spell.CastingTime}{(spell.Concentration ? ", needs concentration" : "")}", Tokens.TextLabel, Dim), Tokens.SpaceXs);
            var buttons = Row();
            var info = Chip("Details", () => ShowSpell(spell));
            info.ContentDescription = $"Details for {spell.Name}";
            AddW(buttons, info);
            var cast = Chip("Cast", () => QuickCast(spell));
            cast.ContentDescription = $"Cast {spell.Name}";
            AddW(buttons, cast);
            AddTo(spellCard, buttons, Tokens.SpaceS);
        }
    }

    /// <summary>Spells the species gives for free: cantrips always, the others once per Long Rest (or with a slot, from Details).</summary>
    void BuildSpeciesSpells(LinearLayout col)
    {
        var granted = Effects.Granted(_c).Select(GameData.FindSpell).Where(s => s != null).Select(s => s!).ToList();
        if (granted.Count == 0) return;
        Heading(col, "From your species and feats");
        foreach (var sp in granted)
        {
            var spell = sp;
            var card = NewCard();
            AddTo(col, card, Tokens.SpaceS);
            AddTo(card, Tx(spell.Name, Tokens.TextBody, null, true), 0);
            int left = spell.Level == 0 ? 0 : LeftOf(LimitedUse.FreeCastId(spell.Name));
            string uses = spell.Level == 0 ? "Cantrip" : $"Level {spell.Level}, {left} free cast{(left == 1 ? "" : "s")} left";
            AddTo(card, Tx(uses, Tokens.TextLabel, Dim), Tokens.SpaceXs);
            var buttons = Row();
            var info = Chip("Details", () => ShowSpell(spell));
            info.ContentDescription = $"Details for {spell.Name}";
            AddW(buttons, info);
            if (spell.Level == 0 || left > 0)
            {
                var cast = Chip(spell.Level == 0 ? "Cast" : "Cast free", () => CastGranted(spell));
                cast.ContentDescription = $"Cast {spell.Name}";
                AddW(buttons, cast);
            }
            AddTo(card, buttons, Tokens.SpaceS);
        }
    }

    void CastGranted(SpellInfo sp)
    {
        if (sp.Level == 0)
        {
            CastSpell(sp, 0);
            return;
        }
        Changed(() =>
        {
            LimitedUse.Spend(_c, LimitedUse.FreeCastId(sp.Name));
            if (sp.Concentration) PlayState.StartConcentrating(_c, sp.Name);
            return $"Cast {sp.Name} without a slot.";
        });
        ShowSpell(sp);
    }

    /// <summary>Casts at the lowest slot that still has one. Cantrips use none.</summary>
    void QuickCast(SpellInfo sp)
    {
        int slot = sp.Level == 0 ? 0 : SpellBook.LowestSlotFor(_c, sp);
        if (sp.Level > 0 && slot == 0)
        {
            Offer($"No spell slots left for {sp.Name}.", () => { });
            Later(Refresh);
            return;
        }
        CastSpell(sp, slot);
    }

    /// <summary>Spends the slot, tracks concentration, and opens the spell so the numbers for that level are in front of the player.</summary>
    void CastSpell(SpellInfo sp, int slot)
    {
        string snapshot = CharacterStore.ToJson(_c);
        string note = SpellBook.Cast(_c, sp, slot);
        Save();
        _castLevel = slot > 0 ? slot : null;
        string left = slot > 0 ? $" {SpellBook.SlotsLeft(_c, slot)} level {slot} slots left." : "";
        Offer($"Cast {sp.Name}.{left} {note}".Trim(), () => { _c = CharacterStore.FromJson(snapshot) ?? _c; });
        if (_selectedSpell == null) _spellListY = _scroll?.ScrollY ?? 0;
        _selectedSpell = sp;
        Later(Render);
    }

    void BuildSpellDetail(LinearLayout col, SpellInfo sp)
    {
        AddResult(col, Advisor.SpellPrompt(_c, sp, _castLevel));
        if (!SpellBook.IsCaster(_c)) return;

        SectionLabel(col, "Cast it");
        if (sp.Level == 0)
            AddTo(col, Chip("Cast (no slot needed)", () => CastSpell(sp, 0)), Tokens.SpaceS);
        else
        {
            bool any = false;
            for (int l = sp.Level; l <= SpellBook.MaxSlotLevel; l++)
            {
                int left = SpellBook.SlotsLeft(_c, l);
                if (left <= 0) continue;
                any = true;
                int level = l;
                AddTo(col, Chip($"Cast at level {l} ({left} left)", () => CastSpell(sp, level)), Tokens.SpaceS);
            }
            if (!any) AddTo(col, Tx("No slots left at or above this spell's level.", Tokens.TextLabel, Dim), Tokens.SpaceS);
        }

        SectionLabel(col, "In my spells");
        bool has = SpellBook.IsPrepared(_c, sp);
        if (has)
        {
            AddTo(col, Chip("Remove from my spells", () => { SpellBook.Remove(_c, sp); Save(); Later(Refresh); }), Tokens.SpaceS);
            return;
        }
        if (!sp.Classes.Contains(CharacterBuild.SpellList(_c), StringComparer.OrdinalIgnoreCase))
            AddTo(col, Tx($"This is not on the {_c.ClassName} list. Add it only if a feat, species or item gives it to you.", Tokens.TextLabel, Dim), Tokens.SpaceS);
        string? reason = SpellBook.CannotAdd(_c, sp);
        if (reason == null)
            AddTo(col, Chip("Add to my spells", () => { SpellBook.Add(_c, sp); Save(); Later(Refresh); }), Tokens.SpaceS);
        else
        {
            AddTo(col, Tx(reason, Tokens.TextLabel, Accent), Tokens.SpaceS);
            AddTo(col, Chip("Add anyway (a feat, species or item gives it to me)", () => { SpellBook.Add(_c, sp); Save(); Later(Refresh); }), Tokens.SpaceS);
        }
    }
}
