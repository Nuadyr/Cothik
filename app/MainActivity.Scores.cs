using System;
using System.Collections.Generic;
using System.Linq;
using Android.Views;
using Android.Widget;
using Cothik.Core;

namespace Cothik.App;

// Ability scores: the standard set, point buy, or numbers the player types, plus scores that an item sets.
public partial class MainActivity
{
    bool _itemScores;

    void BuildScoresPage(LinearLayout g)
    {
        if (_c.BaseScores == null && _c.ScoreMode.Length == 0 && _c.Scores.All(x => x == DefaultScore))
        {
            // A brand-new character starts with the standard numbers placed for the class.
            var bonus = CharacterBuild.BonusOptions(_c);
            CharacterBuild.Apply(_c, CharacterBuild.Suggested(_c), bonus.Count > 0 ? bonus[0].Bonus : new int[CharacterBuild.StandardArray.Length]);
            _c.ScoreMode = "array";
            NormalizeHp();
            Save();
        }

        bool pointBuy = CharacterBuild.IsPointBuy(_c);
        bool manual = !pointBuy && CharacterBuild.IsManual(_c);
        AddTo(g, Tx("How did you get your scores?", Tokens.TextLabel, Dim), Tokens.SpaceXs);
        var modes = Row();
        AddW(modes, Chip("Standard set", () => SwitchScores("array"), !pointBuy && !manual));
        AddW(modes, Chip("Point buy", () => SwitchScores("pointbuy"), pointBuy));
        AddW(modes, Chip("My own numbers", () => SwitchScores("manual"), manual));
        AddTo(g, modes, Tokens.SpaceS);

        if (pointBuy) BuildPointBuy(g);
        else if (manual) BuildManualScores(g);
        else BuildArrayScores(g);
        BuildItemScores(g);
    }

    void SwitchScores(string mode)
    {
        bool already = mode == "pointbuy" ? CharacterBuild.IsPointBuy(_c)
            : mode == "manual" ? !CharacterBuild.IsPointBuy(_c) && CharacterBuild.IsManual(_c)
            : !CharacterBuild.IsPointBuy(_c) && !CharacterBuild.IsManual(_c);
        if (already) return;
        Changed(() =>
        {
            switch (mode)
            {
                case "pointbuy": CharacterBuild.UsePointBuy(_c); break;
                case "manual": CharacterBuild.UseManual(_c); break;
                default: CharacterBuild.UseArray(_c); break;
            }
            NormalizeHp();
            return mode == "manual" ? "Scores are now yours to type." : "Scores rebuilt. Level-up increases were reset.";
        });
    }

    void BuildBackgroundBonus(LinearLayout g)
    {
        var options = CharacterBuild.BonusOptions(_c);
        if (options.Count == 0)
        {
            AddTo(g, Tx("Choose a background in step 1 to add your bonus.", Tokens.TextBody), Tokens.SpaceM);
            return;
        }
        var current = options.FirstOrDefault(o => o.Bonus.SequenceEqual(_c.BonusScores ?? Array.Empty<int>())).Label ?? options[0].Label;
        Field(g, $"{_c.Background} bonus", Drop(options.Select(o => o.Label).ToList(), current, v =>
        {
            CharacterBuild.Apply(_c, _c.BaseScores!, options.First(o => o.Label == v).Bonus);
            NormalizeHp();
            Save();
            Later(Refresh);
        }));
    }

    void BuildArrayScores(LinearLayout g)
    {
        AddTo(g, Tx("We've placed the standard numbers to suit your class. To move one, pick it on another ability and the two swap.", Tokens.TextLabel, Dim), Tokens.SpaceS);
        BuildBackgroundBonus(g);
        var numbers = CharacterBuild.StandardArray.Select(n => n.ToString()).ToList();
        foreach (var a in Abilities.All)
        {
            var ab = a;
            int total = _c.Get(ab);
            string label = $"{ab.Name()}: {total} gives {Rules.Signed(Rules.AbilityMod(total))}\n{AbilityHints[ab]}";
            Field(g, label, Drop(numbers, _c.BaseScores![(int)ab].ToString(), v =>
            {
                CharacterBuild.Assign(_c, ab, int.Parse(v));
                NormalizeHp();
                Save();
                Later(Refresh);
            }));
        }
    }

    void BuildPointBuy(LinearLayout g)
    {
        AddTo(g, Tx($"Points left: {CharacterBuild.PointsLeft(_c)} of {CharacterBuild.PointBuyBudget}. Each score runs from {CharacterBuild.PointBuyMin} to {CharacterBuild.PointBuyMax} before your background bonus.", Tokens.TextBody), Tokens.SpaceS);
        BuildBackgroundBonus(g);
        foreach (var a in Abilities.All)
        {
            var ab = a;
            int cost = CharacterBuild.PointCost(_c.BaseScores![(int)ab]);
            AddTo(g, Stepper($"{ab.Name()}: {_c.Get(ab)}", () => _c.BaseScores![(int)ab], CharacterBuild.PointBuyMin, CharacterBuild.PointBuyMax, v =>
            {
                if (!CharacterBuild.SetPointBuy(_c, ab, v)) Offer("You don't have enough points for that.", () => { });
                NormalizeHp();
                Save();
            }), Tokens.SpaceM);
            AddTo(g, Tx($"{AbilityHints[ab]}. Costs {cost} points now.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
        }
    }

    void BuildManualScores(LinearLayout g)
    {
        AddTo(g, Tx("Type the scores your character has now: rolled scores, or a character built somewhere else. Nothing is checked, and the background bonus is not added for you.", Tokens.TextLabel, Dim), Tokens.SpaceS);
        foreach (var a in Abilities.All)
        {
            var ab = a;
            AddTo(g, Stepper($"{ab.Name()} ({AbilityHints[ab]})", () => _c.Raw(ab), MinScore, MaxScore, v =>
            {
                _c.Set(ab, v);
                NormalizeHp();
                Save();
            }), Tokens.SpaceM);
        }
    }

    /// <summary>Items that set a score (Gauntlets of Ogre Power and similar). They only help while the character's own score is lower.</summary>
    void BuildItemScores(LinearLayout g)
    {
        bool anySet = _c.ItemScores.Any(x => x > 0);
        LeftChip(g, _itemScores || anySet ? "Hide items that set a score" : "An item sets one of my scores", () => { _itemScores = !(_itemScores || anySet); Later(Refresh); }, null, Tokens.SpaceL);
        if (!_itemScores && !anySet) return;
        AddTo(g, Tx("For an item that sets a score to a number, like Gauntlets of Ogre Power. It only helps while your own score is lower. 0 means no item.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
        foreach (var a in Abilities.All)
        {
            var ab = a;
            AddTo(g, Stepper($"{ab.Name()} set by an item", () => _c.ItemScores[(int)ab], 0, MaxScore, v =>
            {
                _c.ItemScores[(int)ab] = v;
                NormalizeHp();
                Save();
            }), Tokens.SpaceS);
        }
    }
}
