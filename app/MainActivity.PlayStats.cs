using System;
using System.Collections.Generic;
using System.Linq;
using Android.Views;
using Android.Widget;
using Cothik.Core;

namespace Cothik.App;

// The Play tab: Hit Points, Armor Class and Speed, rests and class limited-use counters.
// Combat itself (turns, actions, conditions, death saves) is on the Battle tab.
public partial class MainActivity
{
    /// <summary>Runs a change to the character, saves it and offers Undo with the message (if any).</summary>
    void Changed(Func<string> action)
    {
        string snapshot = CharacterStore.ToJson(_c);
        string message = action();
        Save();
        if (message.Length > 0) Offer(message, () => { _c = CharacterStore.FromJson(snapshot) ?? _c; });
        Later(Refresh);
    }

    /// <summary>Hit Points lead the Play tab: that is where they change.</summary>
    void BuildHp(LinearLayout col)
    {
        var nums = NewCard();
        AddTo(col, nums, 0);
        AddTo(nums, Tx($"Hit Points {Rules.CurrentHp(_c)} / {Rules.MaxHp(_c)}", Tokens.TextTitle, null, true), 0);
        var hpRow = Row();
        foreach (int delta in new[] { -HpBigStep, -HpSmallStep, HpSmallStep, HpBigStep })
        {
            int d = delta;
            var b = Chip(Rules.Signed(d), () => AdjustHp(d));
            b.ContentDescription = d < 0 ? $"Lose {-d} Hit Points" : $"Regain {d} Hit Points";
            AddW(hpRow, b);
        }
        AddW(hpRow, Chip("Full", () => { _c.CurrentHp = Rules.MaxHp(_c); Save(); Later(Refresh); }));
        AddTo(nums, hpRow, Tokens.SpaceS);
    }

    void AdjustHp(int delta)
    {
        _c.CurrentHp = Rules.CurrentHp(_c) + delta;
        NormalizeHp();
        Save();
        Later(Refresh);
    }

    View StatTile(string label, string value, string description)
    {
        var tile = Col();
        tile.SetGravity(GravityFlags.Center);
        var v = Tx(value, Tokens.TextHeadline, null, true);
        v.Gravity = GravityFlags.Center;
        tile.AddView(v, new LinearLayout.LayoutParams(Match, Wrap));
        var l = Tx(label, Tokens.TextLabel, Dim);
        l.Gravity = GravityFlags.Center;
        tile.AddView(l, new LinearLayout.LayoutParams(Match, Wrap));
        tile.ContentDescription = description;
        tile.Focusable = true;
        return tile;
    }

    /// <summary>Armor Class, Speed and Proficiency Bonus, worked out by the same rules as the Battle tab.</summary>
    void BuildStatStrip(LinearLayout col)
    {
        int ac = Cothik.Core.Effects.ArmourClass(_c, Fight);
        int speed = Math.Max(0, SpeciesData.Speed(_c) - Cothik.Core.Effects.SpeedPenalty(_c));
        int pb = Rules.ProficiencyBonus(_c.Level);
        var card = NewCard();
        AddTo(col, card, Tokens.SpaceS);
        var row = Row();
        AddW(row, StatTile("Armor Class", ac.ToString(), $"Armor Class {ac}"));
        AddW(row, StatTile("Speed", $"{speed} ft", $"Speed {speed} feet"));
        AddW(row, StatTile("Proficiency", Rules.Signed(pb), $"Proficiency bonus {Rules.Signed(pb)}"));
        card.AddView(row, new LinearLayout.LayoutParams(Match, Wrap));
        if (Cothik.Core.Effects.Untrained(_c))
            AddTo(card, Tx("You aren't trained in this armour: disadvantage on Strength and Dexterity rolls, and no spells.", Tokens.TextLabel, Accent), Tokens.SpaceS);
    }

    /// <summary>Also clears what the Battle and Spells tabs keep: species uses, free casts and spell slots.</summary>
    void ResetTableState(bool longRest)
    {
        foreach (var item in Cothik.Core.Effects.SpeciesUses(_c).Where(x => longRest || x.ShortRest)) _c.Sheet.Remove("use:" + item.Name);
        if (!longRest) return;
        foreach (var key in _c.Sheet.Keys.Where(k => k.StartsWith("free:") || k == "luck_spent").ToList()) _c.Sheet.Remove(key);
        Store("used", Array.Empty<string>());
    }

    void BuildRests(LinearLayout col)
    {
        SectionLabel(col, "Rest");
        var row = Row();
        AddW(row, Chip("Short rest", () => Changed(() =>
        {
            PlayState.ShortRest(_c);
            ResetTableState(false);
            return "Short rest: your Short Rest features are back.";
        })));
        AddW(row, Chip("Long rest", () => Changed(() =>
        {
            PlayState.LongRest(_c);
            ResetTableState(true);
            return "Long rest: Hit Points, slots and features restored.";
        })));
        AddTo(col, row, Tokens.SpaceS);
    }

    void SetLeft(string id, int left)
    {
        var r = LimitedUse.For(_c).FirstOrDefault(x => x.Id == id);
        if (r == null) return;
        int used = r.Max - Math.Clamp(left, 0, r.Max);
        if (used <= 0) _c.ResourceUsed.Remove(id); else _c.ResourceUsed[id] = used;
        Save();
    }

    int LeftOf(string id) => LimitedUse.For(_c).FirstOrDefault(x => x.Id == id)?.Left ?? 0;

    void BuildLimitedUse(LinearLayout col)
    {
        var list = LimitedUse.For(_c);
        if (list.Count == 0) return;
        SectionLabel(col, "Limited-use features");
        foreach (var r in list)
        {
            string id = r.Id;
            var card = NewCard();
            AddTo(col, card, Tokens.SpaceS);
            AddTo(card, Stepper($"{r.Name} (of {r.Max})", () => LeftOf(id), 0, r.Max, v => SetLeft(id, v)), 0);
            if (r.Max >= 20)
            {
                var row = Row();
                AddW(row, Chip("-5", () => { SetLeft(id, LeftOf(id) - 5); Later(Refresh); }));
                AddW(row, Chip("+5", () => { SetLeft(id, LeftOf(id) + 5); Later(Refresh); }));
                AddTo(card, row, Tokens.SpaceXs);
            }
            string note = r.RefreshText + (r.Note.Length > 0 ? ". " + r.Note : "");
            AddTo(card, Tx(note, Tokens.TextLabel, Dim), Tokens.SpaceXs);
        }
    }
}
