using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Android.App;
using Android.Content.PM;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Runtime;
using Android.Text;
using Android.Util;
using Android.Views;
using Android.Widget;
using Cothik.Core;

[assembly: Application(Label = "Cothik")]

namespace Cothik.App;

[Activity(
    Label = "Cothik",
    MainLauncher = true,
    Exported = true,
    Theme = "@android:style/Theme.DeviceDefault.NoActionBar",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden | ConfigChanges.UiMode | ConfigChanges.ScreenLayout)]
public class MainActivity : Activity
{
    const int Match = -1;
    const int Wrap = -2;

    static readonly Color Bg = Color.ParseColor("#12151F");
    static readonly Color CardC = Color.ParseColor("#1C2130");
    static readonly Color ChipC = Color.ParseColor("#2A3045");
    static readonly Color Accent = Color.ParseColor("#E0B34A");
    static readonly Color TextC = Color.ParseColor("#F2EFE6");
    static readonly Color Dim = Color.ParseColor("#A7ADBD");

    static string? s_crashPath;

    Character _c = new();
    string _savePath = "";
    string? _crashText;
    int _tab;

    FrameLayout _content = null!;
    LinearLayout _bar = null!;
    ScrollView? _scroll;

    // Play tab
    LinearLayout? _cardHost;
    RollPrompt? _lastPrompt;
    int _concDamage = 10;
    string _pickSkill = "Perception";

    // Spells tab
    LinearLayout? _spellCardHost;
    LinearLayout? _spellRows;
    TextView? _spellCount;
    SpellInfo? _selectedSpell;
    string _spellClass = "All";
    int _spellLevel = -1;
    string _spellQuery = "";

    // New-weapon form (kept across redraws)
    const string ChooseWeapon = "Choose a weapon";
    const string OtherWeapon = "Other weapon";
    const string ChooseDice = "Choose damage dice";
    string _newWName = "";
    string _newWCustom = "";
    string _newWDice = "";
    bool _newWDex;
    bool _newWProf = true;

    // ------------------------------------------------------------------ lifecycle

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        try
        {
            var dir = System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData);
            Directory.CreateDirectory(dir);
            _savePath = System.IO.Path.Combine(dir, "character.json");
            s_crashPath = System.IO.Path.Combine(dir, "crash.log");
            HookCrashLogging();
            if (File.Exists(s_crashPath)) _crashText = File.ReadAllText(s_crashPath);

            LoadCharacter();
            BuildShell();
            Render();
        }
        catch (Exception ex)
        {
            ShowFatal(ex);
        }
    }

    static void HookCrashLogging()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => WriteCrash(e.ExceptionObject?.ToString() ?? "unknown error");
        TaskScheduler.UnobservedTaskException += (_, e) => WriteCrash(e.Exception.ToString());
        AndroidEnvironment.UnhandledExceptionRaiser += (_, e) => WriteCrash(e.Exception.ToString());
    }

    static void WriteCrash(string text)
    {
        try
        {
            if (s_crashPath != null) File.WriteAllText(s_crashPath, DateTime.Now.ToString("u") + "\n" + text);
        }
        catch (IOException) { }
    }

    void ShowFatal(Exception ex)
    {
        WriteCrash(ex.ToString());
        var tv = Tx("Cothik could not start.\n\n" + ex, 13);
        tv.SetTextIsSelectable(true);
        tv.SetPadding(Dp(16), Dp(48), Dp(16), Dp(16));
        var sv = new ScrollView(this);
        sv.SetBackgroundColor(Bg);
        sv.AddView(tv);
        SetContentView(sv);
    }

    // ------------------------------------------------------------------ state

    void LoadCharacter()
    {
        Character? loaded = null;
        try
        {
            if (File.Exists(_savePath)) loaded = CharacterStore.FromJson(File.ReadAllText(_savePath));
        }
        catch (IOException) { }
        _c = loaded ?? new Character();
        if (GameData.FindClass(_c.ClassName) == null && GameData.Classes.Count > 0) _c.ClassName = GameData.Classes[0].Name;
        NormalizeHp();
    }

    void NormalizeHp() => _c.CurrentHp = Rules.CurrentHp(_c);

    void Save()
    {
        try { File.WriteAllText(_savePath, CharacterStore.ToJson(_c)); }
        catch (IOException) { }
    }

    // ------------------------------------------------------------------ shell and tabs

    void BuildShell()
    {
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetBackgroundColor(Bg);

        _content = new FrameLayout(this);
        root.AddView(_content, new LinearLayout.LayoutParams(Match, 0, 1f));

        _bar = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        _bar.SetBackgroundColor(CardC);
        _bar.SetPadding(Dp(6), Dp(6), Dp(6), Dp(6));
        root.AddView(_bar, new LinearLayout.LayoutParams(Match, Wrap));

        root.SetOnApplyWindowInsetsListener(new InsetsListener());
        SetContentView(root);
        root.RequestApplyInsets();
    }

    void Render()
    {
        _content.RemoveAllViews();
        _cardHost = null;
        _spellCardHost = null;
        _spellRows = null;
        _spellCount = null;

        var scroll = new ScrollView(this) { FillViewport = true };
        _scroll = scroll;
        var col = Col();
        col.SetPadding(Dp(14), Dp(14), Dp(14), Dp(14));
        scroll.AddView(col, new ViewGroup.LayoutParams(Match, Wrap));

        if (_crashText != null) BuildCrashBanner(col);
        switch (_tab)
        {
            case 0: BuildCharacter(col); break;
            case 1: BuildPlay(col); break;
            default: BuildSpells(col); break;
        }
        _content.AddView(scroll, new FrameLayout.LayoutParams(Match, Match));
        RenderBar();
    }

    /// <summary>Redraws the current tab and keeps the scroll position.</summary>
    void Refresh()
    {
        int y = _scroll?.ScrollY ?? 0;
        Render();
        var s = _scroll;
        s?.Post(() => s.ScrollTo(0, y));
    }

    void Later(Action a) => _content.Post(a);

    void RenderBar()
    {
        _bar.RemoveAllViews();
        string[] names = { "Character", "Play", "Spells" };
        for (int i = 0; i < names.Length; i++)
        {
            int idx = i;
            var chip = Chip(names[i], () => { _tab = idx; Render(); }, _tab == i);
            var lp = new LinearLayout.LayoutParams(0, Wrap, 1f);
            lp.SetMargins(Dp(3), 0, Dp(3), 0);
            _bar.AddView(chip, lp);
        }
    }

    void BuildCrashBanner(LinearLayout col)
    {
        var card = Card(col);
        AddTo(card, Tx("Cothik closed unexpectedly last time", 16, Accent, true), 0);
        var t = Tx(_crashText ?? "", 12, Dim);
        t.SetTextIsSelectable(true);
        AddTo(card, t, 6);
        AddTo(card, Chip("Dismiss", () =>
        {
            try { if (s_crashPath != null) File.Delete(s_crashPath); } catch (IOException) { }
            _crashText = null;
            Later(Refresh);
        }), 8);
    }

    // ------------------------------------------------------------------ Character tab

    void BuildCharacter(LinearLayout col)
    {
        Heading(col, "Your character", 24);

        var card = Card(col);
        AddTo(card, Tx("Name"), 0);
        AddTo(card, Edit(_c.Name, "Character name", v => { _c.Name = v; Save(); }), 0);
        AddTo(card, Tx("Species"), 8);
        AddTo(card, DropOptional(Rules.Species, _c.Species, "Choose a species", v => { _c.Species = v; Save(); }), 0);
        AddTo(card, Tx("Background"), 8);
        AddTo(card, DropOptional(Rules.Backgrounds, _c.Background, "Choose a background", v => { _c.Background = v; Save(); }), 0);
        AddTo(card, Tx("Class"), 8);
        AddTo(card, Drop(GameData.Classes.Select(k => k.Name).ToList(), _c.ClassName, v =>
        {
            _c.ClassName = v;
            _c.CurrentHp = null; // new class starts at full HP
            NormalizeHp();
            Save();
            Later(Refresh);
        }), 0);
        AddTo(card, Stepper("Level", () => _c.Level, 1, 20, v => { _c.Level = v; NormalizeHp(); Save(); }), 8);

        Heading(col, "Ability scores");
        var scores = Card(col);
        foreach (var a in Abilities.All)
        {
            var ab = a;
            string label = $"{ab.Name()}  ({Rules.Signed(Rules.AbilityMod(_c.Get(ab)))})";
            AddTo(scores, Stepper(label, () => _c.Get(ab), 1, 30, v => { _c.Set(ab, v); NormalizeHp(); Save(); }), 4);
        }

        Heading(col, "Class guide");
        var guide = Card(col);
        AddTo(guide, Tx(ClassGuide(), 15), 0);

        Heading(col, "Numbers");
        var nums = Card(col);
        int max = Rules.MaxHp(_c);
        AddTo(nums, Tx($"Hit Points {Rules.CurrentHp(_c)} / {max}", 18, null, true), 0);
        var hpRow = Row();
        foreach (var (label, delta) in new[] { ("-5", -5), ("-1", -1), ("+1", 1), ("+5", 5) })
        {
            int d = delta;
            AddW(hpRow, Chip(label, () => { AdjustHp(d); }));
        }
        AddW(hpRow, Chip("Full", () => { _c.CurrentHp = Rules.MaxHp(_c); Save(); Later(Refresh); }));
        AddTo(nums, hpRow, 8);
        AddTo(nums, KeyVal("Proficiency Bonus", Rules.Signed(Rules.ProficiencyBonus(_c.Level))), 8);
        AddTo(nums, KeyVal("Initiative", Rules.Signed(Rules.InitiativeBonus(_c))), 4);
        AddTo(nums, KeyVal("Passive Perception", Rules.PassivePerception(_c).ToString()), 4);
        var dc = Rules.SpellSaveDc(_c);
        var atk = Rules.SpellAttackBonus(_c);
        if (dc != null && atk != null)
        {
            AddTo(nums, KeyVal("Spell save DC", dc.Value.ToString()), 4);
            AddTo(nums, KeyVal("Spell attack", Rules.Signed(atk.Value)), 4);
        }
        foreach (var a in Abilities.All)
            AddTo(nums, KeyVal(a.Name() + " save", Rules.Signed(Rules.SaveBonus(_c, a))), 4);

        Heading(col, "Skills (tick the ones you are proficient in)");
        var skills = Card(col);
        foreach (var (name, ability) in Rules.Skills)
        {
            string skill = name;
            var row = Row();
            row.SetGravity(GravityFlags.CenterVertical);
            var cb = new CheckBox(this) { Text = $"{skill} ({ability.Short()})", Checked = Rules.HasSkill(_c, skill) };
            cb.SetTextColor(TextC);
            cb.CheckedChange += (_, e) =>
            {
                _c.SkillProficiencies.RemoveAll(x => string.Equals(x, skill, StringComparison.OrdinalIgnoreCase));
                if (e.IsChecked) _c.SkillProficiencies.Add(skill);
                Save();
                Later(Refresh);
            };
            row.AddView(cb, new LinearLayout.LayoutParams(0, Wrap, 1f));
            row.AddView(Tx(Rules.Signed(Rules.SkillBonus(_c, skill)), 16, null, true));
            AddTo(skills, row, 0);
        }

        Heading(col, "Weapons");
        var weapons = Card(col);
        for (int i = 0; i < _c.Weapons.Count; i++)
        {
            int idx = i;
            var w = _c.Weapons[i];
            var row = Row();
            row.SetGravity(GravityFlags.CenterVertical);
            string text = $"{w.Name}  {w.DamageDice}  {(w.UsesDex ? "DEX" : "STR")}{(w.Proficient ? "  prof" : "")}";
            row.AddView(Tx(text), new LinearLayout.LayoutParams(0, Wrap, 1f));
            row.AddView(Chip("x", () =>
            {
                if (idx < _c.Weapons.Count) _c.Weapons.RemoveAt(idx);
                Save();
                Later(Refresh);
            }));
            AddTo(weapons, row, 4);
        }
        AddTo(weapons, Tx("Weapon"), 12);
        var weaponItems = new List<string> { ChooseWeapon };
        weaponItems.AddRange(Rules.WeaponList.Select(w => w.Name));
        weaponItems.Add(OtherWeapon);
        AddTo(weapons, Drop(weaponItems, string.IsNullOrEmpty(_newWName) ? ChooseWeapon : _newWName, v =>
        {
            _newWName = v == ChooseWeapon ? "" : v;
            var t = Rules.FindWeapon(v);
            if (t != null)
            {
                _newWDice = t.Dice;
                _newWDex = t.UsesDexByDefault;
                _newWProf = Rules.WeaponDefaultProficient(_c, t);
            }
            Later(Refresh);
        }), 0);
        if (_newWName == OtherWeapon)
            AddTo(weapons, Edit(_newWCustom, "Name of the weapon", v => _newWCustom = v), 8);
        AddTo(weapons, Tx("Damage dice"), 8);
        var diceItems = new List<string> { ChooseDice };
        diceItems.AddRange(Rules.DamageDice);
        AddTo(weapons, Drop(diceItems, string.IsNullOrEmpty(_newWDice) ? ChooseDice : _newWDice,
            v => _newWDice = v == ChooseDice ? "" : v), 0);
        var dex = new CheckBox(this) { Text = "Uses Dexterity (finesse / ranged)", Checked = _newWDex };
        dex.SetTextColor(TextC);
        dex.CheckedChange += (_, e) => _newWDex = e.IsChecked;
        AddTo(weapons, dex, 8);
        var prof = new CheckBox(this) { Text = "I'm proficient", Checked = _newWProf };
        prof.SetTextColor(TextC);
        prof.CheckedChange += (_, e) => _newWProf = e.IsChecked;
        AddTo(weapons, prof, 0);
        AddTo(weapons, Chip("Add weapon", () =>
        {
            string name = _newWName == OtherWeapon ? _newWCustom.Trim() : _newWName;
            if (string.IsNullOrWhiteSpace(name)) return;
            _c.Weapons.Add(new Weapon { Name = name, DamageDice = _newWDice, UsesDex = _newWDex, Proficient = _newWProf });
            _newWName = "";
            _newWCustom = "";
            _newWDice = "";
            _newWDex = false;
            _newWProf = true;
            Save();
            Later(Refresh);
        }), 8);

        Heading(col, "Notes");
        var notes = Card(col);
        AddTo(notes, Edit(_c.Notes, "Backstory, bonds, reminders", v => { _c.Notes = v; Save(); }, multiline: true), 0);
    }

    void AdjustHp(int delta)
    {
        _c.CurrentHp = Rules.CurrentHp(_c) + delta;
        NormalizeHp();
        Save();
        Later(Refresh);
    }

    string ClassGuide()
    {
        var k = GameData.FindClass(_c.ClassName);
        if (k == null) return "";
        string skills = k.SkillOptions != null
            ? $"choose {k.SkillChoices} from {string.Join(", ", k.SkillOptions)}"
            : $"choose any {k.SkillChoices}";
        var s = $"{k.Name}: Hit Point Die d{k.HitDie}. Primary ability: {k.PrimaryAbility}.\n" +
                $"Saving throws: {string.Join(" and ", k.SavingThrows)}.\nSkills: {skills}.\n" +
                $"Weapons: {k.WeaponProficiencies}. Armor: {k.ArmorTraining}.";
        if (!string.IsNullOrEmpty(k.ToolProficiencies)) s += $"\nTools: {k.ToolProficiencies}.";
        s += "\nStarting equipment (pick one):\n" + string.Join("\n", k.StartingEquipment);
        if (!string.IsNullOrEmpty(k.SpellcastingAbility)) s += $"\nSpellcasting ability: {k.SpellcastingAbility}.";
        s += $"\n(Book: Core {k.Name} Traits, p.{k.TraitsPage})";
        return s;
    }

    // ------------------------------------------------------------------ Play tab

    void BuildPlay(LinearLayout col)
    {
        Heading(col, "What do I roll?", 24);
        AddTo(col, Tx("Tap what is happening. The app tells you which physical dice to grab - it never rolls for you.", 15, Dim), 4);

        _cardHost = Col();
        AddTo(col, _cardHost, 10);
        if (_lastPrompt != null) _cardHost.AddView(RollCardView(_lastPrompt));

        Heading(col, "Combat");
        var row = Row();
        AddW(row, Chip("Initiative", () => Show(Advisor.Initiative(_c))));
        AddW(row, Chip("Death save", () => Show(Advisor.DeathSave())));
        AddTo(col, row, 4);
        AddTo(col, Chip("Hit Die (short rest)", () => Show(Advisor.ShortRestHitDie(_c))), 8);

        AddTo(col, Tx("Weapon attack"), 14);
        if (_c.Weapons.Count == 0)
            AddTo(col, Tx("No weapons yet - add one in the Character tab.", 14, Dim), 4);
        for (int i = 0; i < _c.Weapons.Count; i++)
        {
            int idx = i;
            AddTo(col, Chip(_c.Weapons[i].Name, () => Show(Advisor.WeaponAttack(_c, idx))), 6);
        }

        AddTo(col, Tx("Concentration check - damage taken:"), 14);
        var conc = Row();
        conc.SetGravity(GravityFlags.CenterVertical);
        var dmg = Edit(_concDamage.ToString(), "Damage", v => { if (int.TryParse(v, out var n)) _concDamage = Math.Clamp(n, 0, 1000); }, number: true);
        conc.AddView(dmg, new LinearLayout.LayoutParams(0, Wrap, 1f));
        var checkChip = Chip("Check", () => Show(Advisor.Concentration(_c, _concDamage)));
        var clp = new LinearLayout.LayoutParams(Wrap, Wrap);
        clp.LeftMargin = Dp(8);
        conc.AddView(checkChip, clp);
        AddTo(col, conc, 4);

        Heading(col, "Saving throws");
        var saves = Row();
        foreach (var a in Abilities.All)
        {
            var ab = a;
            var chip = Chip(ab.Short(), () => Show(Advisor.SavingThrow(_c, ab)), false, 4);
            AddW(saves, chip, 2);
        }
        AddTo(col, saves, 4);

        Heading(col, "Skill check");
        var skillRow = Row();
        skillRow.SetGravity(GravityFlags.CenterVertical);
        var names = Rules.Skills.Select(s => s.Name).ToList();
        skillRow.AddView(Drop(names, _pickSkill, v => _pickSkill = v), new LinearLayout.LayoutParams(0, Wrap, 1f));
        var rollLp = new LinearLayout.LayoutParams(Wrap, Wrap);
        rollLp.LeftMargin = Dp(8);
        skillRow.AddView(Chip("Roll it", () => Show(Advisor.SkillCheck(_c, _pickSkill))), rollLp);
        AddTo(col, skillRow, 4);

        Heading(col, "Look-ups");
        AddTo(col, Chip("Passive Perception", () => Show(Advisor.PassivePerception(_c))), 4);
    }

    void Show(RollPrompt p)
    {
        _lastPrompt = p;
        if (_cardHost == null) return;
        _cardHost.RemoveAllViews();
        _cardHost.AddView(RollCardView(p));
        _scroll?.SmoothScrollTo(0, 0);
    }

    View RollCardView(RollPrompt p)
    {
        var card = NewCard();
        AddTo(card, Tx(p.Title, 18, Accent, true), 0);
        AddTo(card, Tx(p.Roll, 26, null, true), 8);
        AddTo(card, Tx(p.Then, 16), 8);
        if (p.Breakdown.Length > 0) AddTo(card, Tx(p.Breakdown, 14, Dim), 8);
        if (p.Tips.Count > 0) AddTo(card, Tx(string.Join("\n", p.Tips), 14, Dim), 8);
        if (p.Reference.Length > 0) AddTo(card, Tx(p.Reference, 13, Accent), 8);
        return card;
    }

    // ------------------------------------------------------------------ Spells tab

    void BuildSpells(LinearLayout col)
    {
        Heading(col, "Spells", 24);

        var filters = Row();
        var classes = new List<string> { "All", "Bard", "Cleric", "Druid", "Paladin", "Ranger", "Sorcerer", "Warlock", "Wizard" };
        var levels = new List<string> { "Any level", "Cantrip", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
        filters.AddView(Drop(classes, _spellClass, v => { _spellClass = v; RefreshSpells(); }), new LinearLayout.LayoutParams(0, Wrap, 1f));
        string lvlLabel = _spellLevel < 0 ? "Any level" : _spellLevel == 0 ? "Cantrip" : _spellLevel.ToString();
        filters.AddView(Drop(levels, lvlLabel, v =>
        {
            _spellLevel = v == "Any level" ? -1 : v == "Cantrip" ? 0 : int.Parse(v);
            RefreshSpells();
        }), new LinearLayout.LayoutParams(0, Wrap, 1f));
        AddTo(col, filters, 4);

        AddTo(col, Edit(_spellQuery, "Search by name", v => { _spellQuery = v; RefreshSpells(); }), 6);
        _spellCount = Tx("", 15);
        AddTo(col, _spellCount, 6);
        _spellCardHost = Col();
        AddTo(col, _spellCardHost, 6);
        if (_selectedSpell != null) _spellCardHost.AddView(RollCardView(Advisor.SpellPrompt(_c, _selectedSpell)));
        _spellRows = Col();
        AddTo(col, _spellRows, 6);
        RefreshSpells();
    }

    void RefreshSpells()
    {
        if (_spellRows == null || _spellCount == null) return;
        var hits = GameData.SearchSpells(_spellClass, _spellLevel < 0 ? null : _spellLevel, _spellQuery);
        _spellCount.Text = $"{hits.Count} spells" + (hits.Count > 100 ? " (showing 100 - narrow the filter)" : "");
        _spellRows.RemoveAllViews();
        foreach (var sp in hits.Take(100))
        {
            var spell = sp;
            var card = NewCard();
            card.SetPadding(Dp(10), Dp(10), Dp(10), Dp(10));
            string title = spell.Name + (spell.NameUncertain ? " (?)" : "");
            string lvl = spell.Level == 0 ? "Cantrip" : $"Level {spell.Level}";
            string detail = $"{lvl} | {spell.School} | {spell.CastingTime}{(spell.Concentration ? " | Concentration" : "")} | p.{spell.Page}";
            AddTo(card, Tx(title, 16, null, true), 0);
            AddTo(card, Tx(detail, 13, Dim), 2);
            card.Clickable = true;
            card.Click += (_, _) => ShowSpell(spell);
            AddTo(_spellRows, card, 8);
        }
    }

    void ShowSpell(SpellInfo sp)
    {
        _selectedSpell = sp;
        if (_spellCardHost == null) return;
        _spellCardHost.RemoveAllViews();
        _spellCardHost.AddView(RollCardView(Advisor.SpellPrompt(_c, sp)));
        _scroll?.SmoothScrollTo(0, 0);
    }

    // ------------------------------------------------------------------ view helpers

    int Dp(float v) => (int)(v * (Resources?.DisplayMetrics?.Density ?? 2f) + 0.5f);

    LinearLayout Col() => new(this) { Orientation = Orientation.Vertical };

    LinearLayout Row() => new(this) { Orientation = Orientation.Horizontal };

    GradientDrawable Round(Color c, float radiusDp)
    {
        var g = new GradientDrawable();
        g.SetColor(c);
        g.SetCornerRadius(Dp(radiusDp));
        return g;
    }

    LinearLayout NewCard()
    {
        var card = Col();
        card.Background = Round(CardC, 12);
        card.SetPadding(Dp(14), Dp(14), Dp(14), Dp(14));
        return card;
    }

    LinearLayout Card(LinearLayout parent)
    {
        var card = NewCard();
        AddTo(parent, card, 8);
        return card;
    }

    void AddTo(LinearLayout parent, View child, int topDp = 8)
    {
        var lp = new LinearLayout.LayoutParams(Match, Wrap);
        lp.TopMargin = Dp(topDp);
        parent.AddView(child, lp);
    }

    void AddW(LinearLayout row, View child, int marginDp = 3)
    {
        var lp = new LinearLayout.LayoutParams(0, Wrap, 1f);
        lp.SetMargins(Dp(marginDp), 0, Dp(marginDp), 0);
        row.AddView(child, lp);
    }

    TextView Tx(string text, float sp = 16, Color? color = null, bool bold = false)
    {
        var t = new TextView(this) { Text = text };
        t.SetTextSize(ComplexUnitType.Sp, sp);
        t.SetTextColor(color ?? TextC);
        if (bold) t.SetTypeface(null, TypefaceStyle.Bold);
        return t;
    }

    void Heading(LinearLayout parent, string text, float sp = 18)
    {
        AddTo(parent, Tx(text, sp, Accent, true), 16);
    }

    View KeyVal(string label, string value)
    {
        var row = Row();
        row.AddView(Tx(label), new LinearLayout.LayoutParams(0, Wrap, 1f));
        row.AddView(Tx(value, 16, null, true));
        return row;
    }

    Button Chip(string text, Action onClick, bool active = false, int padDp = 12)
    {
        var b = new Button(this) { Text = text };
        b.SetAllCaps(false);
        b.SetTextSize(ComplexUnitType.Sp, 15);
        b.SetTextColor(active ? Bg : TextC);
        b.Background = Round(active ? Accent : ChipC, 22);
        b.SetMinHeight(Dp(44));
        b.SetMinimumHeight(Dp(44));
        b.SetMinWidth(Dp(44));
        b.SetMinimumWidth(Dp(44));
        b.SetPadding(Dp(padDp), 0, Dp(padDp), 0);
        b.Click += (_, _) => onClick();
        return b;
    }

    EditText Edit(string value, string hint, Action<string> changed, bool multiline = false, bool number = false)
    {
        var e = new EditText(this) { Text = value, Hint = hint };
        e.SetTextColor(TextC);
        e.SetHintTextColor(Dim);
        if (number) e.InputType = InputTypes.ClassNumber;
        else if (multiline) e.InputType = InputTypes.ClassText | InputTypes.TextFlagMultiLine | InputTypes.TextFlagCapSentences;
        else e.InputType = InputTypes.ClassText | InputTypes.TextFlagCapWords;
        if (multiline)
        {
            e.SetMinLines(3);
            e.Gravity = GravityFlags.Top | GravityFlags.Start;
        }
        e.TextChanged += (_, _) => changed(e.Text ?? "");
        return e;
    }

    Spinner Drop(List<string> items, string selected, Action<string> picked)
    {
        var sp = new Spinner(this);
        var adapter = new ArrayAdapter<string>(this, Android.Resource.Layout.SimpleSpinnerItem, items);
        adapter.SetDropDownViewResource(Android.Resource.Layout.SimpleSpinnerDropDownItem);
        sp.Adapter = adapter;
        int cur = items.IndexOf(selected);
        if (cur < 0) cur = 0;
        sp.SetSelection(cur, false);
        string current = items.Count > 0 ? items[cur] : "";
        sp.ItemSelected += (_, e) =>
        {
            var v = items[e.Position];
            if (v == current) return; // ignore the initial selection callback
            current = v;
            picked(v);
        };
        return sp;
    }

    /// <summary>Dropdown with a "nothing chosen" first row. A saved value that is not in the list is kept as an extra row.</summary>
    Spinner DropOptional(IEnumerable<string> options, string selected, string blank, Action<string> picked)
    {
        var items = new List<string> { blank };
        items.AddRange(options);
        string current = blank;
        if (!string.IsNullOrWhiteSpace(selected))
        {
            var match = items.FirstOrDefault(x => string.Equals(x, selected.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match == null) { match = selected.Trim(); items.Add(match); }
            current = match;
        }
        return Drop(items, current, v => picked(v == blank ? "" : v));
    }

    View Stepper(string label, Func<int> get, int min, int max, Action<int> set)
    {
        var row = Row();
        row.SetGravity(GravityFlags.CenterVertical);
        row.AddView(Tx(label), new LinearLayout.LayoutParams(0, Wrap, 1f));
        row.AddView(Chip("-", () =>
        {
            int v = get();
            if (v > min) { set(v - 1); Later(Refresh); }
        }));
        var val = Tx(get().ToString(), 18, null, true);
        val.Gravity = GravityFlags.Center;
        val.SetMinWidth(Dp(44));
        row.AddView(val, new LinearLayout.LayoutParams(Wrap, Wrap));
        row.AddView(Chip("+", () =>
        {
            int v = get();
            if (v < max) { set(v + 1); Later(Refresh); }
        }));
        return row;
    }

    // ------------------------------------------------------------------ window insets (status bar / gesture bar / keyboard)

    sealed class InsetsListener : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        public WindowInsets? OnApplyWindowInsets(View? v, WindowInsets? insets)
        {
            if (v == null || insets == null) return insets;
            int top, bottom;
            if (OperatingSystem.IsAndroidVersionAtLeast(30))
            {
                var i = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout() | WindowInsets.Type.Ime());
                top = i?.Top ?? 0;
                bottom = i?.Bottom ?? 0;
            }
            else
            {
#pragma warning disable CA1422
                top = insets.SystemWindowInsetTop;
                bottom = insets.SystemWindowInsetBottom;
#pragma warning restore CA1422
            }
            v.SetPadding(0, top, 0, bottom);
            return insets;
        }
    }
}
