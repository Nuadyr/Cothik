using System;
using System.Collections.Generic;
using System.Linq;
using Android.Views;
using Android.Widget;
using Cothik.Core;

namespace Cothik.App;

// The Play tab's state cards: Hit Points, Armor Class, death saves, conditions, rests and limited-use features.
public partial class MainActivity
{
    string _hpAmount = "";
    bool _showConditions;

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
        string temp = _c.TempHp > 0 ? $" + {_c.TempHp} temporary" : "";
        AddTo(nums, Tx($"Hit Points {Rules.CurrentHp(_c)} / {Rules.MaxHp(_c)}{temp}", Tokens.TextTitle, null, true), 0);
        string status = PlayState.DeathStatus(_c);
        if (status == "Dying")
            AddTo(nums, Tx($"Dying. Death saves: {_c.DeathSuccesses} successes, {_c.DeathFailures} failures.", Tokens.TextBody, Accent, true), Tokens.SpaceXs);
        else if (status.Length > 0)
            AddTo(nums, Tx(status + ".", Tokens.TextBody, Accent, true), Tokens.SpaceXs);

        var hpRow = Row();
        foreach (int delta in new[] { -HpBigStep, -HpSmallStep, HpSmallStep, HpBigStep })
        {
            int d = delta;
            var b = Chip(Rules.Signed(d), () => AdjustHp(d));
            b.ContentDescription = d < 0 ? $"Lose {-d} Hit Points" : $"Regain {d} Hit Points";
            AddW(hpRow, b);
        }
        AddW(hpRow, Chip("Full", () => AdjustHp(Rules.MaxHp(_c))));
        AddTo(nums, hpRow, Tokens.SpaceS);

        var amount = Row();
        amount.SetGravity(GravityFlags.CenterVertical);
        var edit = Edit(_hpAmount, "Amount", v => _hpAmount = v, number: true);
        edit.ContentDescription = "Amount of damage, healing or temporary Hit Points";
        amount.AddView(edit, new LinearLayout.LayoutParams(0, Wrap, 1f));
        amount.AddView(Chip("Damage", () => ApplyAmount(HpDamage)));
        amount.AddView(Chip("Heal", () => ApplyAmount(HpHeal)));
        amount.AddView(Chip("Temp", () => ApplyAmount(HpTemp)));
        AddTo(nums, amount, Tokens.SpaceS);
        AddTo(nums, Tx("Type a number, then tap Damage, Heal or Temp (temporary Hit Points).", Tokens.TextLabel, Dim), Tokens.SpaceXs);
    }

    const int HpDamage = 0, HpHeal = 1, HpTemp = 2;

    void AdjustHp(int delta)
    {
        bool wasDown = PlayState.IsDown(_c);
        if (delta < 0) PlayState.Damage(_c, -delta); else PlayState.Heal(_c, delta);
        Battle.AfterHpChange(_c, wasDown);
        if (Rules.CurrentHp(_c) == 0) PlayState.StopConcentrating(_c);
        Save();
        Later(Refresh);
    }

    void ApplyAmount(int kind)
    {
        if (!int.TryParse(_hpAmount, out var n) || n <= 0) return;
        _hpAmount = "";
        bool wasDown = PlayState.IsDown(_c);
        switch (kind)
        {
            case HpDamage:
                PlayState.Damage(_c, n);
                Battle.AfterHpChange(_c, wasDown);
                Save();
                if (Rules.CurrentHp(_c) == 0) { PlayState.StopConcentrating(_c); Save(); Later(Refresh); }
                else if (_c.Concentrating.Length > 0) Show(Advisor.Concentration(_c, n));
                else Later(Refresh);
                return;
            case HpHeal:
                PlayState.Heal(_c, n);
                break;
            default:
                PlayState.GiveTempHp(_c, n);
                break;
        }
        Battle.AfterHpChange(_c, wasDown);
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

    /// <summary>Armor Class, Speed and Proficiency Bonus: the three numbers asked for most often.</summary>
    void BuildStatStrip(LinearLayout col)
    {
        var (ac, how) = Gear.ArmorClass(_c);
        int speed = Gear.Speed(_c);
        var fight = Battle.For(_c);
        if (fight.Active)
        {
            ac = Battle.ArmorClass(_c, fight);
            speed = Battle.Speed(fight);
        }
        int pb = Rules.ProficiencyBonus(_c.Level);
        var card = NewCard();
        AddTo(col, card, Tokens.SpaceS);
        var row = Row();
        AddW(row, StatTile("Armor Class", ac.ToString(), $"Armor Class {ac}. {how}"));
        AddW(row, StatTile("Speed", $"{speed} ft", $"Speed {speed} feet"));
        AddW(row, StatTile("Proficiency", Rules.Signed(pb), $"Proficiency bonus {Rules.Signed(pb)}"));
        card.AddView(row, new LinearLayout.LayoutParams(Match, Wrap));
        foreach (var w in Gear.ArmorWarnings(_c)) AddTo(card, Tx(w, Tokens.TextLabel, Accent), Tokens.SpaceS);
        if (_c.Exhaustion > 0)
            AddTo(card, Tx($"Exhaustion {_c.Exhaustion}: d20 rolls are {2 * _c.Exhaustion} lower and Speed is {5 * _c.Exhaustion} ft lower. Already counted.", Tokens.TextLabel, Accent), Tokens.SpaceS);
    }

    void RecordDeath(DeathSave kind) => Changed(() =>
    {
        bool wasDown = PlayState.IsDown(_c);
        string message = PlayState.RecordDeathSave(_c, kind);
        Battle.AfterHpChange(_c, wasDown);
        return message;
    });

    void BuildDeathSaves(LinearLayout col)
    {
        if (!PlayState.IsDown(_c)) return;
        SectionLabel(col, "Death saves");
        if (_c.Stable)
        {
            AddTo(col, Tx("You are stable at 0 Hit Points. Any healing wakes you.", Tokens.TextBody), Tokens.SpaceS);
            return;
        }
        if (PlayState.IsDead(_c))
            AddTo(col, Tx("Three failures. Heal or clear the tally if the story brings the character back.", Tokens.TextBody, Accent, true), Tokens.SpaceS);
        Grid(col, new List<QuickRoll>
        {
            new("Roll a death save", "Roll a death saving throw", () => Show(Advisor.DeathSave(_c))),
            new("Success", "Record a death save success", () => RecordDeath(DeathSave.Success)),
            new("Failure", "Record a death save failure", () => RecordDeath(DeathSave.Failure)),
            new("Natural 20", "Record a natural 20: regain 1 Hit Point", () => RecordDeath(DeathSave.NaturalTwenty)),
            new("Natural 1", "Record a natural 1: two failures", () => RecordDeath(DeathSave.NaturalOne)),
            new("Clear tally", "Clear the death save tally", () => { PlayState.ClearDeathSaves(_c); Save(); Later(Refresh); }),
        }, 2);
    }

    /// <summary>Heroic Inspiration, Exhaustion, concentration and conditions in one card.</summary>
    void BuildStatus(LinearLayout col)
    {
        SectionLabel(col, "Status");
        var card = NewCard();
        AddTo(col, card, Tokens.SpaceS);
        AddTo(card, Tick("Heroic Inspiration", _c.HeroicInspiration, on => { _c.HeroicInspiration = on; Save(); }), 0);
        AddTo(card, Stepper("Exhaustion", () => _c.Exhaustion, 0, 6, v => { _c.Exhaustion = v; Save(); }), Tokens.SpaceXs);
        if (_c.Concentrating.Length > 0)
        {
            var row = Row();
            row.SetGravity(GravityFlags.CenterVertical);
            row.AddView(Tx($"Concentrating on {_c.Concentrating}", Tokens.TextBody, null, true), new LinearLayout.LayoutParams(0, Wrap, 1f));
            var stop = Chip("Stop", () => { PlayState.StopConcentrating(_c); Save(); Later(Refresh); });
            stop.ContentDescription = $"Stop concentrating on {_c.Concentrating}";
            row.AddView(stop);
            AddTo(card, row, Tokens.SpaceS);
        }
        string active = _c.Conditions.Count == 0 ? "No conditions." : "Conditions: " + string.Join(", ", _c.Conditions) + ".";
        AddTo(card, Tx(active, Tokens.TextBody, null, _c.Conditions.Count > 0), Tokens.SpaceS);
        LeftChip(card, _showConditions ? "Hide conditions" : "Change conditions", () => { _showConditions = !_showConditions; Later(Refresh); }, null, Tokens.SpaceS);
        if (!_showConditions) return;
        foreach (var (name, summary) in Conditions.All)
        {
            string cond = name;
            AddTo(card, Tick($"{name}\n{summary}", Conditions.Has(_c, name), on =>
            {
                if (on != Conditions.Has(_c, cond)) Conditions.Toggle(_c, cond);
                Save();
                Later(Refresh);
            }), Tokens.SpaceXs);
        }
    }

    void SpendHitDie()
    {
        if (PlayState.HitDiceLeft(_c) <= 0)
        {
            Offer("No Hit Point Dice left.", () => { });
            Later(Refresh);
            return;
        }
        var prompt = Advisor.ShortRestHitDie(_c);
        PlayState.SpendHitDie(_c);
        Save();
        Offer("Spent a Hit Point Die. Tap Heal when you have rolled.", () => _c.HitDiceSpent = Math.Max(0, _c.HitDiceSpent - 1));
        Show(prompt);
    }

    void BuildRests(LinearLayout col)
    {
        SectionLabel(col, "Rest");
        var row = Row();
        AddW(row, Chip("Short rest", () => Changed(() =>
        {
            PlayState.ShortRest(_c);
            return "Short rest: your Short Rest features are back.";
        })));
        AddW(row, Chip("Long rest", () => Changed(() =>
        {
            PlayState.LongRest(_c);
            return "Long rest: Hit Points, slots and features restored.";
        })));
        AddTo(col, row, Tokens.SpaceS);
        var die = Chip($"Spend a Hit Die ({PlayState.HitDiceLeft(_c)} of {_c.Level} left)", SpendHitDie);
        AddTo(col, die, Tokens.SpaceS);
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
