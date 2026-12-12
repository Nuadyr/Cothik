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
    Theme = "@style/Theme.Cothik",
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden | ConfigChanges.ScreenLayout)]
public class MainActivity : Activity
{
    const int Match = -1;
    const int Wrap = -2;

    Color Bg => Res(Resource.Color.cothik_background);
    Color CardC => Res(Resource.Color.cothik_surface_low);
    Color BarC => Res(Resource.Color.cothik_surface_container);
    Color ChipC => Res(Resource.Color.cothik_secondary_container);
    Color OnChip => Res(Resource.Color.cothik_on_secondary_container);
    Color Accent => Res(Resource.Color.cothik_primary);
    Color TextC => Res(Resource.Color.cothik_on_surface);
    Color Dim => Res(Resource.Color.cothik_on_surface_variant);
    Color Edge => Res(Resource.Color.cothik_outline_variant);
    Color HeadingC => Res(Resource.Color.cothik_heading);

    // GetColor returns a plain ARGB int in the .NET 10 Android bindings, so wrap it.
    Color Res(int id) => new Color(GetColor(id));

    const int CharacterTab = 0;
    const int PlayTab = 1;
    const int SpellsTab = 2;
    const string TabKey = "tab";
    string? _openGroup;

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
            int start = string.IsNullOrWhiteSpace(_c.Name) ? CharacterTab : PlayTab;
            _tab = savedInstanceState?.GetInt(TabKey, start) ?? start;
            if (start == CharacterTab) _openGroup = StepWho;
            BuildShell();
            Render();
        }
        catch (Exception ex)
        {
            ShowFatal(ex);
        }
    }

    protected override void OnSaveInstanceState(Bundle outState)
    {
        outState.PutInt(TabKey, _tab);
        base.OnSaveInstanceState(outState);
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

    LinearLayout _undoHost = null!;
    Action? _undo;
    string _undoText = "";

    void Offer(string text, Action undo) { _undoText = text; _undo = undo; }

    void RenderUndo()
    {
        _undoHost.RemoveAllViews();
        _undoHost.Visibility = _undo == null ? ViewStates.Gone : ViewStates.Visible;
        if (_undo == null) return;
        var t = Tx(_undoText, Tokens.TextLabel, Bg);
        _undoHost.AddView(t, new LinearLayout.LayoutParams(0, Wrap, 1f));
        _undoHost.AddView(Chip("Undo", () => { _undo?.Invoke(); _undo = null; Save(); Later(Refresh); }));
        _undoHost.AddView(Chip("Dismiss", () => { _undo = null; Later(Refresh); }));
    }

    void SetIcon(TextView view, int top, int end)
    {
        view.SetCompoundDrawablesRelativeWithIntrinsicBounds(0, top, end, 0);
        view.CompoundDrawableTintList = Android.Content.Res.ColorStateList.ValueOf(TextC);
    }

    void BuildShell()
    {
        var root = new LinearLayout(this) { Orientation = Orientation.Vertical };
        root.SetBackgroundColor(Bg);

        _content = new FrameLayout(this);
        root.AddView(_content, new LinearLayout.LayoutParams(Match, 0, 1f));

        _undoHost = Row();
        _undoHost.SetBackgroundColor(TextC);
        _undoHost.SetGravity(GravityFlags.CenterVertical);
        _undoHost.SetPadding(Dp(Tokens.SpaceM), Dp(Tokens.SpaceXs), Dp(Tokens.SpaceM), Dp(Tokens.SpaceXs));
        _undoHost.AccessibilityLiveRegion = AccessibilityLiveRegion.Polite;
        root.AddView(_undoHost, new LinearLayout.LayoutParams(Match, Wrap));

        _bar = new LinearLayout(this) { Orientation = Orientation.Horizontal };
        _bar.SetBackgroundColor(BarC);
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
        RenderUndo();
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
            chip.Selected = _tab == i;
            int[] navIcons = { Resource.Drawable.cothik_ic_user, Resource.Drawable.cothik_ic_dice, Resource.Drawable.cothik_ic_star };
            SetIcon(chip, navIcons[i], 0);
            if (_tab != i) chip.Background = Surface(Color.Transparent, Tokens.CornerPill);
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

    const string StepWho = "1. Who are you?";
    const string StepClass = "2. What can you do?";
    const string StepScores = "3. How good are you?";
    const string StepSkills = "4. What are you trained in?";
    const string StepGear = "5. What do you carry?";
    const int DefaultScore = 10;
    const int BackgroundSkills = 2;
    const int MinLevel = 1, MaxLevel = 20, MinScore = 1, MaxScore = 30;
    const int HpSmallStep = 1, HpBigStep = 5;

    static readonly Dictionary<Ability, string> AbilityHints = new()
    {
        [Ability.Str] = "Lifting, climbing, melee hits",
        [Ability.Dex] = "Dodging, sneaking, ranged attacks",
        [Ability.Con] = "Toughness and Hit Points",
        [Ability.Int] = "Memory and reasoning",
        [Ability.Wis] = "Awareness and instinct",
        [Ability.Cha] = "Talking and presence",
    };

    void BuildCharacter(LinearLayout col)
    {
        Heading(col, "Your character", Tokens.TextHeadline);
        bool named = !string.IsNullOrWhiteSpace(_c.Name);
        if (named) BuildNumbers(col);
        else AddTo(col, Tx("Five short steps. Everything saves as you go.", Tokens.TextBody, Dim), Tokens.SpaceXs);

        bool who = named && !string.IsNullOrEmpty(_c.Species) && !string.IsNullOrEmpty(_c.Background);
        Group(col, StepWho, Status(who, "Name, species, background"), g =>
        {
            Field(g, "Name", Edit(_c.Name, "Character name", v => { _c.Name = v; Save(); }));
            Field(g, "Species (what you are)", DropOptional(Rules.Species, _c.Species, "Choose a species", v => { _c.Species = v; Save(); Later(Refresh); }));
            Field(g, "Background (your life before adventuring)", DropOptional(Rules.Backgrounds, _c.Background, "Choose a background", v => { _c.Background = v; Save(); Later(Refresh); }));
            Next(g, StepClass);
        });

        Group(col, StepClass, $"✓ {_c.ClassName}, level {_c.Level}", g =>
        {
            Field(g, "Class (your adventuring job)", Drop(GameData.Classes.Select(k => k.Name).ToList(), _c.ClassName, v =>
            {
                string oldClass = _c.ClassName;
                int? oldHp = _c.CurrentHp;
                Offer($"Class is now {v}. HP reset to full.", () => { _c.ClassName = oldClass; _c.CurrentHp = oldHp; });
                _c.ClassName = v;
                _c.CurrentHp = null; // new class starts at full HP
                NormalizeHp();
                Save();
                Later(Refresh);
            }));
            AddTo(g, Stepper("Level (new characters are usually 1)", () => _c.Level, MinLevel, MaxLevel, v => { _c.Level = v; NormalizeHp(); Save(); }), Tokens.SpaceS);
            AddTo(Card(g), Tx(ClassGuide()), 0);
            Next(g, StepScores);
        });

        bool scored = Abilities.All.Any(a => _c.Get(a) != DefaultScore);
        Group(col, StepScores, Status(scored, "Six ability scores"), g =>
        {
            AddTo(g, Tx("Not sure? Use 15, 14, 13, 12, 10, 8, with the highest in your class's primary ability. Then your background adds +2 and +1, or +1 to three scores.", Tokens.TextLabel, Dim), Tokens.SpaceS);
            foreach (var a in Abilities.All)
            {
                var ab = a;
                string label = $"{ab.Name()} {_c.Get(ab)} gives {Rules.Signed(Rules.AbilityMod(_c.Get(ab)))}\n{AbilityHints[ab]}";
                AddTo(g, Stepper(label, () => _c.Get(ab), MinScore, MaxScore, v => { _c.Set(ab, v); NormalizeHp(); Save(); }), Tokens.SpaceS);
            }
            Next(g, StepSkills);
        });

        var cls = GameData.FindClass(_c.ClassName);
        int wanted = (cls?.SkillChoices ?? 0) + BackgroundSkills;
        int picked = Rules.Skills.Count(x => Rules.HasSkill(_c, x.Name));
        Group(col, StepSkills, Status(picked >= wanted, $"{picked} of {wanted} chosen"), g =>
        {
            AddTo(g, Tx($"Your class gives {cls?.SkillChoices ?? 0} (marked ★). Your background gives {BackgroundSkills} more: check which in your book.", Tokens.TextLabel, Dim), Tokens.SpaceS);
            foreach (var (name, ability) in Rules.Skills)
            {
                string skill = name;
                bool fromClass = cls != null && (cls.SkillOptions == null || cls.SkillOptions.Contains(skill, StringComparer.OrdinalIgnoreCase));
                var cb = Tick($"{(fromClass ? "★ " : "")}{skill} ({ability.Short()}) {Rules.Signed(Rules.SkillBonus(_c, skill))}\n{SkillHints.GetValueOrDefault(skill, "")}", Rules.HasSkill(_c, skill), on =>
                {
                    _c.SkillProficiencies.RemoveAll(x => string.Equals(x, skill, StringComparison.OrdinalIgnoreCase));
                    if (on) _c.SkillProficiencies.Add(skill);
                    Save();
                    Later(Refresh);
                });
                AddTo(g, cb, Tokens.SpaceXs);
            }
            Next(g, StepGear);
        });

        Group(col, StepGear, Status(_c.Weapons.Count > 0, "Weapons"), BuildWeapons);

        if (!named) BuildNumbers(col);
        Heading(col, "Notes");
        AddTo(Card(col), Edit(_c.Notes, "Backstory, bonds, reminders", v => { _c.Notes = v; Save(); }, multiline: true), 0);
    }

    static string Status(bool done, string text) => done ? $"✓ {text}" : text;

    void Field(LinearLayout parent, string label, View input)
    {
        var t = Tx(label, Tokens.TextLabel, Dim);
        input.Id = View.GenerateViewId();
        t.LabelFor = input.Id;
        AddTo(parent, t, Tokens.SpaceM);
        AddTo(parent, input, Tokens.SpaceXs);
    }

    void Next(LinearLayout parent, string step) =>
        AddTo(parent, Chip($"Next: {step[(step.IndexOf(' ') + 1)..]}", () => { _openGroup = step; Later(Refresh); }), Tokens.SpaceM);

    CheckBox Tick(string text, bool on, Action<bool> changed)
    {
        var cb = new CheckBox(this) { Text = text, Checked = on };
        cb.SetTextColor(TextC);
        cb.SetMinHeight(Dp(Tokens.TouchTarget));
        cb.CheckedChange += (_, e) => changed(e.IsChecked);
        return cb;
    }

    void BuildNumbers(LinearLayout col)
    {
        var nums = Card(col);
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

        const string More = "All my numbers";
        Group(col, More, "Bonuses and saves", g =>
        {
            var card = Card(g);
            void Line(string k, string v) => AddTo(card, KeyVal(k, v), Tokens.SpaceXs);
            Line("Proficiency Bonus", Rules.Signed(Rules.ProficiencyBonus(_c.Level)));
            Line("Initiative", Rules.Signed(Rules.InitiativeBonus(_c)));
            Line("Passive Perception", Rules.PassivePerception(_c).ToString());
            if (Rules.SpellSaveDc(_c) is int dc) Line("Spell save DC", dc.ToString());
            if (Rules.SpellAttackBonus(_c) is int atk) Line("Spell attack", Rules.Signed(atk));
            foreach (var a in Abilities.All) Line(a.Name() + " save", Rules.Signed(Rules.SaveBonus(_c, a)));
        });
    }

    void BuildWeapons(LinearLayout g)
    {
        for (int i = 0; i < _c.Weapons.Count; i++)
        {
            int idx = i;
            var w = _c.Weapons[i];
            var row = Row();
            row.SetGravity(GravityFlags.CenterVertical);
            row.AddView(Tx($"{w.Name}, {w.DamageDice}, {(w.UsesDex ? "DEX" : "STR")}{(w.Proficient ? ", proficient" : "")}"), new LinearLayout.LayoutParams(0, Wrap, 1f));
            var remove = Chip("Remove", () =>
            {
                if (idx >= _c.Weapons.Count) return;
                _c.Weapons.RemoveAt(idx);
                Offer($"Removed {w.Name}", () => _c.Weapons.Insert(Math.Min(idx, _c.Weapons.Count), w));
                Save();
                Later(Refresh);
            });
            remove.ContentDescription = $"Remove {w.Name}";
            row.AddView(remove);
            AddTo(g, row, Tokens.SpaceXs);
        }

        var items = new List<string> { ChooseWeapon };
        items.AddRange(Rules.WeaponList.Select(w => w.Name));
        items.Add(OtherWeapon);
        Field(g, "Add a weapon", Drop(items, string.IsNullOrEmpty(_newWName) ? ChooseWeapon : _newWName, v =>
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
        }));
        if (_newWName.Length == 0) return; // details appear once a weapon is chosen

        if (_newWName == OtherWeapon)
            Field(g, "Weapon name", Edit(_newWCustom, "Name of the weapon", v => _newWCustom = v));
        var dice = new List<string> { ChooseDice };
        dice.AddRange(Rules.DamageDice);
        Field(g, "Damage dice", Drop(dice, string.IsNullOrEmpty(_newWDice) ? ChooseDice : _newWDice, v => _newWDice = v == ChooseDice ? "" : v));
        AddTo(g, Tick("Uses Dexterity (finesse or ranged)", _newWDex, on => _newWDex = on), Tokens.SpaceS);
        AddTo(g, Tick("I'm proficient (trained with it)", _newWProf, on => _newWProf = on), 0);
        AddTo(g, Chip("Add weapon", () =>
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
        }), Tokens.SpaceS);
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

    static readonly Dictionary<string, string> SkillHints = new()
    {
        ["Acrobatics"] = "Keep your balance, tumble", ["Animal Handling"] = "Calm or steer an animal",
        ["Arcana"] = "Recall magic lore", ["Athletics"] = "Climb, jump, swim, shove",
        ["Deception"] = "Lie convincingly", ["History"] = "Recall past events",
        ["Insight"] = "Tell if someone is honest", ["Intimidation"] = "Threaten someone",
        ["Investigation"] = "Search for clues", ["Medicine"] = "Diagnose or stabilise",
        ["Nature"] = "Recall plants, animals, terrain", ["Perception"] = "Notice something",
        ["Performance"] = "Entertain people", ["Persuasion"] = "Talk someone round",
        ["Religion"] = "Recall gods and rites", ["Sleight of Hand"] = "Pick a pocket, palm an item",
        ["Stealth"] = "Sneak or hide", ["Survival"] = "Track, forage, find the way",
    };

    void BuildPlay(LinearLayout col)
    {
        Heading(col, "What's happening?", Tokens.TextHeadline);
        AddTo(col, Tx("Pick one. Cothik tells you which dice to roll.", Tokens.TextBody, Dim), Tokens.SpaceXs);

        _cardHost = Col();
        _cardHost.AccessibilityLiveRegion = AccessibilityLiveRegion.Polite;
        AddTo(col, _cardHost, Tokens.SpaceM);
        if (_lastPrompt != null) _cardHost.AddView(RollCardView(_lastPrompt));

        Group(col, "I'm attacking", "Weapon or spell", g =>
        {
            for (int i = 0; i < _c.Weapons.Count; i++)
            {
                int idx = i;
                Option(g, _c.Weapons[i].Name, () => Show(Advisor.WeaponAttack(_c, idx)));
            }
            if (_c.Weapons.Count == 0) Option(g, "Add a weapon first", () => { _tab = CharacterTab; Render(); });
            Option(g, "Cast a spell", () => { _tab = SpellsTab; Render(); });
        });

        Group(col, "I'm trying something", "Sneak, search, persuade", g =>
        {
            foreach (var (name, _) in Rules.Skills)
            {
                string skill = name;
                string hint = SkillHints.GetValueOrDefault(skill, skill);
                Option(g, $"{hint} ({skill})", () => Show(Advisor.SkillCheck(_c, skill)));
            }
            Option(g, "Notice without looking (Passive Perception)", () => Show(Advisor.PassivePerception(_c)));
        });

        Group(col, "Something is happening to me", "Traps, spells, damage", g =>
        {
            AddTo(g, Tx("The DM asks for a saving throw:", Tokens.TextLabel, Dim), Tokens.SpaceS);
            foreach (var a in Abilities.All)
            {
                var ab = a;
                Option(g, ab.Name() + " save", () => Show(Advisor.SavingThrow(_c, ab)));
            }
            AddTo(g, Tx("Hurt while concentrating on a spell? Damage taken:", Tokens.TextLabel, Dim), Tokens.SpaceM);
            AddTo(g, Edit(_concDamage.ToString(), "Damage", v => { if (int.TryParse(v, out var n)) _concDamage = Math.Clamp(n, 0, 1000); }, number: true), Tokens.SpaceXs);
            Option(g, "Check concentration", () => Show(Advisor.Concentration(_c, _concDamage)));
            Option(g, "I'm at 0 Hit Points (death save)", () => Show(Advisor.DeathSave()));
        });

        Group(col, "A fight is starting", "Turn order", g => Option(g, "Roll initiative", () => Show(Advisor.Initiative(_c))));
        Group(col, "We're taking a short rest", "Heal", g => Option(g, "Spend a Hit Die", () => Show(Advisor.ShortRestHitDie(_c))));
    }

    void Group(LinearLayout col, string title, string hint, Action<LinearLayout> body)
    {
        bool open = _openGroup == title;
        var header = Chip($"{title}\n{hint}", () => { _openGroup = open ? null : title; Later(Refresh); });
        header.Gravity = GravityFlags.Start | GravityFlags.CenterVertical;
        header.Background = Surface(CardC, Tokens.CornerCard);
        header.SetPadding(Dp(Tokens.SpaceL), Dp(Tokens.SpaceM), Dp(Tokens.SpaceL), Dp(Tokens.SpaceM));
        SetIcon(header, 0, open ? Resource.Drawable.cothik_ic_chevron_up : Resource.Drawable.cothik_ic_chevron_down);
        header.ContentDescription = $"{title}, {hint}, {(open ? "expanded" : "collapsed")}";
        AddTo(col, header, Tokens.SpaceS);
        if (!open) return;
        var inner = Col();
        body(inner);
        AddTo(col, inner, 0);
    }

    void Option(LinearLayout parent, string text, Action onClick) => AddTo(parent, Chip(text, onClick), Tokens.SpaceS);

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
        AddTo(card, Tx(p.Roll, Tokens.TextRoll, null, true), 8);
        AddTo(card, Tx(p.Then, 16), 8);
        if (p.Breakdown.Length > 0) AddTo(card, Tx(p.Breakdown, 14, Dim), 8);
        if (p.Tips.Count > 0) AddTo(card, Tx(string.Join("\n", p.Tips), 14, Dim), 8);
        if (p.Reference.Length > 0) AddTo(card, Tx(p.Reference, 13, Accent), 8);
        return card;
    }

    // ------------------------------------------------------------------ Spells tab

    const int SpellRowLimit = 100;
    bool _allSpells;

    void BuildSpells(LinearLayout col)
    {
        Heading(col, "Spells", Tokens.TextHeadline);
        bool caster = Rules.SpellSaveDc(_c) != null;
        string intro = _allSpells ? "Showing every spell."
            : caster ? $"Spells a level {_c.Level} {_c.ClassName} can use. Tap one to see what to roll."
            : $"The {_c.ClassName} class has no spellcasting of its own. A species, feat or subclass may still give you spells.";
        AddTo(col, Tx(intro, Tokens.TextBody, Dim), Tokens.SpaceXs);

        _spellCardHost = Col();
        _spellCardHost.AccessibilityLiveRegion = AccessibilityLiveRegion.Polite;
        AddTo(col, _spellCardHost, Tokens.SpaceM);
        if (_selectedSpell != null) _spellCardHost.AddView(RollCardView(Advisor.SpellPrompt(_c, _selectedSpell)));

        AddTo(col, Chip(_allSpells ? "Show my class only" : "Show all spells", () => { _allSpells = !_allSpells; Later(Refresh); }), Tokens.SpaceM);
        if (!caster && !_allSpells) return;

        if (_allSpells)
        {
            var classes = new List<string> { "All", "Bard", "Cleric", "Druid", "Paladin", "Ranger", "Sorcerer", "Warlock", "Wizard" };
            var levels = new List<string> { "Any level", "Cantrip", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
            Field(col, "Class", Drop(classes, _spellClass, v => { _spellClass = v; RefreshSpells(); }));
            string current = _spellLevel < 0 ? levels[0] : _spellLevel == 0 ? levels[1] : _spellLevel.ToString();
            Field(col, "Spell level", Drop(levels, current, v =>
            {
                _spellLevel = v == "Any level" ? -1 : v == "Cantrip" ? 0 : int.Parse(v);
                RefreshSpells();
            }));
        }

        Field(col, "Search by name", Edit(_spellQuery, "For example, light", v => { _spellQuery = v; RefreshSpells(); }));
        _spellCount = Tx("", Tokens.TextLabel, Dim);
        AddTo(col, _spellCount, Tokens.SpaceS);
        _spellRows = Col();
        AddTo(col, _spellRows, 0);
        RefreshSpells();
    }

    void RefreshSpells()
    {
        if (_spellRows == null || _spellCount == null) return;
        int max = Rules.MaxSpellLevel(_c.ClassName, _c.Level);
        var found = _allSpells
            ? GameData.SearchSpells(_spellClass, _spellLevel < 0 ? null : _spellLevel, _spellQuery)
            : GameData.SearchSpells(_c.ClassName, null, _spellQuery).Where(x => x.Level <= max);
        var hits = found.OrderBy(x => x.Level).ThenBy(x => x.Name).ToList();
        _spellCount.Text = hits.Count == 0 ? "No spells match. Clear the search or change the filter."
            : hits.Count > SpellRowLimit ? $"{hits.Count} spells, showing {SpellRowLimit}. Search to narrow."
            : $"{hits.Count} spells";
        _spellRows.RemoveAllViews();
        int shown = -1;
        foreach (var sp in hits.Take(SpellRowLimit))
        {
            var spell = sp;
            if (spell.Level != shown)
            {
                shown = spell.Level;
                Heading(_spellRows, shown == 0 ? "Cantrips: cast as often as you like" : $"Level {shown}: usually uses a spell slot");
            }
            var card = NewCard();
            string detail = $"{spell.CastingTime}, {spell.School}{(spell.Concentration ? ", needs concentration" : "")}, p.{spell.Page}";
            AddTo(card, Tx(spell.Name + (spell.NameUncertain ? " (name unverified)" : ""), Tokens.TextBody, null, true), 0);
            AddTo(card, Tx(detail, Tokens.TextLabel, Dim), Tokens.SpaceXs);
            card.Clickable = true;
            card.Focusable = true;
            card.Click += (_, _) => ShowSpell(spell);
            AddTo(_spellRows, card, Tokens.SpaceS);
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
        card.Background = Surface(CardC, Tokens.CornerCard);
        int pad = Dp(Tokens.SpaceL);
        card.SetPadding(pad, pad, pad, pad);
        return card;
    }

    /// <summary>Rounded fill with ripple and a focus ring for keyboard, d-pad and switch users.</summary>
    Drawable Surface(Color fill, int radiusDp)
    {
        var normal = Round(fill, radiusDp);
        if (fill == CardC) normal.SetStroke(Dp(Tokens.EdgeStroke), Edge);
        var focused = Round(fill, radiusDp);
        focused.SetStroke(Dp(Tokens.FocusStroke), Accent);
        var states = new StateListDrawable();
        states.AddState(new[] { Android.Resource.Attribute.StateFocused }, focused);
        states.AddState(Array.Empty<int>(), normal);
        var ripple = new Color(Accent.R, Accent.G, Accent.B, (byte)Tokens.RippleAlpha);
        return new RippleDrawable(Android.Content.Res.ColorStateList.ValueOf(ripple), states, Round(Color.White, radiusDp));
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

    void Heading(LinearLayout parent, string text, float sp = Tokens.TextTitle)
    {
        var t = Tx(text, sp, HeadingC);
        t.SetTypeface(Typeface.Serif, TypefaceStyle.Bold);
        if (OperatingSystem.IsAndroidVersionAtLeast(28)) t.AccessibilityHeading = true;
        AddTo(parent, t, Tokens.SpaceL);
    }

    View KeyVal(string label, string value)
    {
        var row = Row();
        row.AddView(Tx(label), new LinearLayout.LayoutParams(0, Wrap, 1f));
        row.AddView(Tx(value, 16, null, true));
        return row;
    }

    Button Chip(string text, Action onClick, bool active = false, int padDp = Tokens.SpaceM)
    {
        var b = new Button(this) { Text = text };
        b.SetAllCaps(false);
        b.SetTextSize(ComplexUnitType.Sp, Tokens.TextLabel);
        b.SetTextColor(active ? OnChip : TextC);
        if (active) b.SetTypeface(b.Typeface, TypefaceStyle.Bold);
        b.Background = Surface(ChipC, Tokens.CornerPill);
        b.StateListAnimator = null;
        int target = Dp(Tokens.TouchTarget);
        b.SetMinHeight(target);
        b.SetMinimumHeight(target);
        b.SetMinWidth(target);
        b.SetMinimumWidth(target);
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
        var minus = Chip("-", () =>
        {
            int v = get();
            if (v > min) { set(v - 1); Later(Refresh); }
        });
        minus.ContentDescription = "Decrease " + label;
        row.AddView(minus);
        var val = Tx(get().ToString(), 18, null, true);
        val.Gravity = GravityFlags.Center;
        val.SetMinWidth(Dp(44));
        row.AddView(val, new LinearLayout.LayoutParams(Wrap, Wrap));
        var plus = Chip("+", () =>
        {
            int v = get();
            if (v < max) { set(v + 1); Later(Refresh); }
        });
        plus.ContentDescription = "Increase " + label;
        row.AddView(plus);
        return row;
    }

    // ------------------------------------------------------------------ window insets (status bar / gesture bar / keyboard)

    sealed class InsetsListener : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        public WindowInsets OnApplyWindowInsets(View? v, WindowInsets? insets)
        {
            if (v == null || insets == null) return insets!;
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
