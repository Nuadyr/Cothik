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
public partial class MainActivity : Activity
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

    static string? s_crashPath;

    Character _c = new();
    string _savePath = "";
    string? _crashText;
    int _tab;

    FrameLayout _content = null!;
    LinearLayout _bar = null!;
    ScrollView? _scroll;

    // Character tab: which page is open (OverviewPage = the list), and whether first-time setup is running
    int _charStep = OverviewPage;
    bool _setup;
    bool _classMore;
    bool _otherSkills;

    // Play tab: one flat screen, every roll is one tap. The latest result is pinned above the tab bar
    // (so the buttons never move under the player's thumb) until it is closed or replaced by the next roll.
    RollPrompt? _lastPrompt;
    LinearLayout _resultHost = null!;
    bool _allSkills;

    // "How this is worked out" is collapsed until asked for, and stays open once opened (this session only).
    bool _showWhy;

    // Spells tab: choosing a spell replaces the list with that spell; Back returns to the same scroll position.
    LinearLayout? _spellRows;
    TextView? _spellCount;
    SpellInfo? _selectedSpell;
    int _spellListY;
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
            // A brand-new character is walked through the steps one at a time; otherwise open on Play.
            _setup = string.IsNullOrWhiteSpace(_c.Name);
            int start = _setup ? CharacterTab : PlayTab;
            _tab = savedInstanceState?.GetInt(TabKey, start) ?? start;
            if (_setup) _charStep = StepWho;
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
        OpenLibrary(_savePath);
        if (GameData.FindClass(_c.ClassName) == null && GameData.Classes.Count > 0) _c.ClassName = GameData.Classes[0].Name;
        NormalizeHp();
    }

    void NormalizeHp() => _c.CurrentHp = Rules.CurrentHp(_c);

    void Save()
    {
        CharacterBuild.Sync(_c);
        try { _lib.Save(_charId, _c); }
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

        _resultHost = Col();
        _resultHost.SetBackgroundColor(Bg);
        _resultHost.SetPadding(Dp(14), Dp(Tokens.SpaceS), Dp(14), Dp(Tokens.SpaceS));
        _resultHost.Visibility = ViewStates.Gone;
        root.AddView(_resultHost, new LinearLayout.LayoutParams(Match, Wrap));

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
        RenderResult();
        RenderUndo();
    }

    /// <summary>The Play tab's latest roll, pinned above the tab bar. Hidden on every other tab.</summary>
    void RenderResult()
    {
        _resultHost.RemoveAllViews();
        var p = _tab == PlayTab ? _lastPrompt : null;
        _resultHost.Visibility = p == null ? ViewStates.Gone : ViewStates.Visible;
        if (p == null) return;

        var card = RollCardView(p, () => { _lastPrompt = null; Later(Refresh); });
        if (OperatingSystem.IsAndroidVersionAtLeast(28)) card.AccessibilityPaneTitle = p.Title;
        // Long answers (death save rules, spell text) scroll inside the panel instead of pushing the buttons off screen.
        int max = (int)((Resources?.DisplayMetrics?.HeightPixels ?? Dp(800)) * 0.45f);
        var sv = new MaxHeightScrollView(this, max);
        sv.AddView(card, new ViewGroup.LayoutParams(Match, Wrap));
        _resultHost.AddView(sv, new LinearLayout.LayoutParams(Match, Wrap));
    }

    /// <summary>A ScrollView that grows with its content up to a maximum height.</summary>
    sealed class MaxHeightScrollView : ScrollView
    {
        readonly int _maxHeight;

        public MaxHeightScrollView(Android.Content.Context context, int maxHeight) : base(context) => _maxHeight = maxHeight;

        public MaxHeightScrollView(IntPtr handle, JniHandleOwnership ownership) : base(handle, ownership) { }

        protected override void OnMeasure(int widthMeasureSpec, int heightMeasureSpec)
        {
            int limit = Math.Min(_maxHeight, MeasureSpec.GetSize(heightMeasureSpec));
            base.OnMeasure(widthMeasureSpec, MeasureSpec.MakeMeasureSpec(limit > 0 ? limit : _maxHeight, MeasureSpecMode.AtMost));
        }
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
            var chip = Chip(names[i], () => SelectTab(idx), _tab == i);
            chip.Selected = _tab == i;
            int[] navIcons = { Resource.Drawable.cothik_ic_user, Resource.Drawable.cothik_ic_dice, Resource.Drawable.cothik_ic_star };
            SetIcon(chip, navIcons[i], 0);
            if (_tab != i) chip.Background = Surface(Color.Transparent, Tokens.CornerPill);
            var lp = new LinearLayout.LayoutParams(0, Wrap, 1f);
            lp.SetMargins(Dp(3), 0, Dp(3), 0);
            _bar.AddView(chip, lp);
        }
    }

    /// <summary>Tapping another tab switches to it. Tapping the tab you are already on returns it to its list.</summary>
    void SelectTab(int idx)
    {
        if (_tab == idx)
        {
            switch (idx)
            {
                case CharacterTab:
                    if (!_setup) { _charStep = OverviewPage; _lvlActive = false; }
                    break;
                case PlayTab:
                    _lastPrompt = null;
                    break;
                default:
                    _selectedSpell = null;
                    break;
            }
        }
        _tab = idx;
        Render();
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

    // ------------------------------------------------------------------ navigation helpers
    //
    // Design rule for every tab: ONE thing on screen at a time. A tab opens on a short list; each row opens a single
    // page with a Back button at the top. Detail that only some people need sits one tap away.

    /// <summary>Applies a state change, then redraws the tab from the top.</summary>
    void Go(Action change)
    {
        change();
        Later(Render);
    }

    /// <summary>Small left-aligned button (Back, "show more"). Keeps secondary actions visually quiet.</summary>
    Button LeftChip(LinearLayout parent, string text, Action onClick, string? description = null, int topDp = 0)
    {
        var b = Chip(text, onClick);
        if (description != null) b.ContentDescription = description;
        var lp = new LinearLayout.LayoutParams(Wrap, Wrap);
        lp.TopMargin = Dp(topDp);
        parent.AddView(b, lp);
        return b;
    }

    void BackButton(LinearLayout parent, Action onClick, string description) =>
        LeftChip(parent, "Back", onClick, description);

    /// <summary>A full-width row that opens a page (drill = true, shows a chevron) or does something straight away.</summary>
    void Nav(LinearLayout parent, string title, string hint, Action onClick, int topDp = Tokens.SpaceS, bool drill = true)
    {
        var b = Chip($"{title}\n{hint}", onClick);
        b.Gravity = GravityFlags.Start | GravityFlags.CenterVertical;
        b.Background = Surface(CardC, Tokens.CornerCard);
        b.SetPadding(Dp(Tokens.SpaceL), Dp(Tokens.SpaceM), Dp(Tokens.SpaceL), Dp(Tokens.SpaceM));
        if (drill) SetIcon(b, 0, Resource.Drawable.cothik_ic_chevron_right);
        b.ContentDescription = $"{title}, {hint}";
        AddTo(parent, b, topDp);
    }

    // ------------------------------------------------------------------ Character tab

    static readonly string[] StepTitles =
    {
        "Who are you?", "What can you do?", "How good are you?", "What are you trained in?", "What do you carry?",
    };
    const int StepWho = 0, StepClass = 1, StepScores = 2, StepSkills = 3, StepGear = 4;
    const int StepCount = 5;
    const int NotesPage = 5, NumbersPage = 6, OverviewPage = -1;
    const int FeaturesPage = 7, GearPage = 8, TrainingPage = 9, ChoicesPage = 10, CharactersPage = 11;
    const int DefaultScore = 10;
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

    void BuildCharacter(LinearLayout col)
    {
        if (_lvlActive && _lvlSteps.Count > 0) { BuildLevelUp(col); return; }
        if (_charStep == OverviewPage) BuildOverview(col);
        else BuildCharacterPage(col, _charStep);
    }

    string Summary()
    {
        string who = string.Join(" ", new[] { $"Level {_c.Level}", _c.Species, _c.ClassName }.Where(s => !string.IsNullOrWhiteSpace(s)));
        if (!string.IsNullOrWhiteSpace(_c.Subclass)) who += $" ({_c.Subclass})";
        return string.IsNullOrWhiteSpace(_c.Background) ? who : $"{who} · {_c.Background}";
    }

    bool BackgroundGives(string skill) =>
        Rules.BackgroundSkills(_c).Any(s => string.Equals(s, skill, StringComparison.OrdinalIgnoreCase));

    /// <summary>Picks the player makes: the class's, plus any a species, feat or subclass gives. The background's are automatic.</summary>
    int SkillsWanted() => (GameData.FindClass(_c.ClassName)?.SkillChoices ?? 0) + Rules.ExtraSkillSlots(_c);

    int SkillsPicked() => Rules.Skills.Count(x => !BackgroundGives(x.Name) &&
        _c.SkillProficiencies.Any(s => string.Equals(s, x.Name, StringComparison.OrdinalIgnoreCase)));

    static string Status(bool done, string text) => done ? $"✓ {text}" : text;

    string StepStatus(int step)
    {
        switch (step)
        {
            case StepWho:
                return Status(!string.IsNullOrWhiteSpace(_c.Name) && !string.IsNullOrEmpty(_c.Species) && !string.IsNullOrEmpty(_c.Background),
                    "Name, species, background");
            case StepClass:
                return $"✓ {_c.ClassName}, level {_c.Level}";
            case StepScores:
                return Status(Abilities.All.Any(a => _c.Get(a) != DefaultScore), "Six ability scores");
            case StepSkills:
                return Status(SkillsPicked() >= SkillsWanted(), $"{SkillsPicked()} of {SkillsWanted()} chosen");
            case StepGear:
                return Status(_c.Weapons.Count > 0 || _c.StartingKit.Length > 0, "Starting kit and weapons");
            case NotesPage:
                return "Backstory and reminders";
            case FeaturesPage:
                return "What your class, species and feats give you";
            case GearPage:
                return $"Armor Class {Gear.ArmorClass(_c).Ac}, items and coins";
            case TrainingPage:
                return "Languages, tools and training";
            case ChoicesPage:
                return "Feats, fighting style and other picks";
            case CharactersPage:
                return "Switch character, back up or restore";
            default:
                return "Bonuses and saves";
        }
    }

    /// <summary>The Character tab's home: who this is, and one row per page. Nothing else.</summary>
    void BuildOverview(LinearLayout col)
    {
        bool named = !string.IsNullOrWhiteSpace(_c.Name);
        Heading(col, named ? _c.Name : "Your character", Tokens.TextHeadline);
        AddTo(col, Tx(Summary(), Tokens.TextBody, Dim), Tokens.SpaceXs);
        BuildXpCard(col);
        for (int i = 0; i < StepCount; i++)
        {
            int step = i;
            Nav(col, StepTitles[i], StepStatus(i), () => Go(() => _charStep = step), i == 0 ? Tokens.SpaceM : Tokens.SpaceS);
        }
        Nav(col, "Armour, items and coins", StepStatus(GearPage), () => Go(() => _charStep = GearPage), Tokens.SpaceL);
        Nav(col, "Features and traits", StepStatus(FeaturesPage), () => Go(() => _charStep = FeaturesPage));
        Nav(col, "Feats and picks", StepStatus(ChoicesPage), () => Go(() => _charStep = ChoicesPage));
        Nav(col, "Languages and tools", StepStatus(TrainingPage), () => Go(() => _charStep = TrainingPage));
        Nav(col, "Notes", StepStatus(NotesPage), () => Go(() => _charStep = NotesPage), Tokens.SpaceL);
        Nav(col, "All my numbers", StepStatus(NumbersPage), () => Go(() => _charStep = NumbersPage));
        Nav(col, "Characters and backup", StepStatus(CharactersPage), () => Go(() => _charStep = CharactersPage));
    }

    /// <summary>One page of the character. First-time players get Back / Next and a step counter; everyone else gets a Back button.</summary>
    void BuildCharacterPage(LinearLayout col, int step)
    {
        bool wizard = _setup && step < StepCount;
        if (!wizard) BackButton(col, () => Go(() => _charStep = OverviewPage), "Back to your character");

        string title = step < StepCount ? StepTitles[step] : PageTitle(step);
        Heading(col, title, Tokens.TextHeadline);
        if (wizard) AddTo(col, Tx($"Step {step + 1} of {StepCount}. Everything saves as you go.", Tokens.TextLabel, Dim), Tokens.SpaceXs);

        switch (step)
        {
            case StepWho: BuildWhoPage(col); break;
            case StepClass: BuildClassPage(col); break;
            case StepScores: BuildScoresPage(col); break;
            case StepSkills: BuildSkillsPage(col); break;
            case StepGear: BuildWeapons(col); break;
            case NotesPage: AddTo(Card(col), Edit(_c.Notes, "Backstory, bonds, reminders", v => { _c.Notes = v; Save(); }, multiline: true), 0); break;
            case FeaturesPage: BuildFeaturesPage(col); break;
            case GearPage: BuildGearPage(col); break;
            case TrainingPage: BuildTrainingPage(col); break;
            case ChoicesPage: BuildChoicesPage(col); break;
            case CharactersPage: BuildCharactersPage(col); break;
            default: BuildNumbersPage(col); break;
        }

        if (wizard) BuildWizardButtons(col, step);
    }

    static string PageTitle(int step) => step switch
    {
        NotesPage => "Notes",
        FeaturesPage => "Features and traits",
        GearPage => "Armour, items and coins",
        TrainingPage => "Languages and tools",
        ChoicesPage => "Feats and picks",
        CharactersPage => "Characters and backup",
        _ => "All my numbers",
    };

    void BuildWizardButtons(LinearLayout col, int step)
    {
        bool last = step == StepCount - 1;
        var row = Row();
        if (step > 0) AddW(row, Chip("Back", () => Go(() => _charStep = step - 1)));
        AddW(row, Chip(last ? "Finish" : "Next", () => Go(() =>
        {
            if (last)
            {
                _setup = false;
                _charStep = OverviewPage;
                _tab = PlayTab;
            }
            else
            {
                _charStep = step + 1;
            }
        }), true));
        AddTo(col, row, Tokens.SpaceL);
    }

    void BuildWhoPage(LinearLayout g)
    {
        Field(g, "Name", Edit(_c.Name, "Character name", v => { _c.Name = v; Save(); }));
        Field(g, "Species (what you are)", DropOptional(Rules.Species, _c.Species, "Choose a species", v => { _c.Species = v; Save(); }));
        Field(g, "Background (your life before adventuring)", DropOptional(Rules.Backgrounds, _c.Background, "Choose a background", v => { _c.Background = v; Save(); }));
    }

    void BuildClassPage(LinearLayout g)
    {
        Field(g, "Class (your adventuring job)", Drop(GameData.Classes.Select(k => k.Name).ToList(), _c.ClassName, v =>
        {
            string snapshot = CharacterStore.ToJson(_c);
            Offer($"Class is now {v}. HP reset to full.", () => { _c = CharacterStore.FromJson(snapshot) ?? _c; });
            _c.ClassName = v;
            _c.StartingKit = ""; // each class has its own equipment options
            _c.Subclass = "";
            _c.CurrentHp = null; // new class starts at full HP
            _c.PreparedSpells.Clear();
            _c.KnownCantrips.Clear();
            _c.WeaponMasteries.Clear();
            _c.Expertise.Clear();
            _c.FightingStyle = "";
            _c.ResourceUsed.Clear();
            Array.Clear(_c.SlotsUsed);
            NormalizeHp();
            Save();
            Later(Refresh);
        }));
        AddTo(g, Tx("Starting a new character above level 1? Set the level here. To level up during play, use Level up on the Character tab: it guides you.", Tokens.TextLabel, Dim), Tokens.SpaceM);
        AddTo(g, Stepper("Level", () => _c.Level, MinLevel, MaxLevel, v => { _c.Level = v; _c.Xp = Rules.XpForLevel[v - 1]; _c.HitDiceSpent = Math.Min(_c.HitDiceSpent, v); NormalizeHp(); Save(); }), Tokens.SpaceS);
        var subclasses = GameData.FindClass(_c.ClassName)?.Subclasses;
        if (_c.Level < CharacterBuild.SubclassMinLevel || subclasses == null)
            AddTo(g, Tx($"You choose a subclass at level {CharacterBuild.SubclassMinLevel}.", Tokens.TextLabel, Dim), Tokens.SpaceM);
        else
            Field(g, "Subclass", DropOptional(subclasses, _c.Subclass, "Choose a subclass", v => { _c.Subclass = v; NormalizeHp(); Save(); }));
        AddTo(Card(g), Tx(ClassSummary()), 0);
        LeftChip(g, _classMore ? "Hide class details" : $"More about {_c.ClassName}", () => { _classMore = !_classMore; Later(Refresh); }, null, Tokens.SpaceS);
        if (_classMore) AddTo(Card(g), Tx(ClassDetails()), 0);
    }

    CheckBox SkillTick(string skill, Ability ability)
    {
        bool fromBackground = BackgroundGives(skill);
        string text = $"{skill} ({ability.Short()}) {Rules.Signed(Rules.SkillBonus(_c, skill))}\n{SkillHints.GetValueOrDefault(skill, "")}" +
                      (fromBackground ? "\nFrom your background" : "");
        var box = Tick(text, Rules.HasSkill(_c, skill), on =>
        {
            _c.SkillProficiencies.RemoveAll(x => string.Equals(x, skill, StringComparison.OrdinalIgnoreCase));
            if (on) _c.SkillProficiencies.Add(skill);
            Save();
            Later(Refresh);
        });
        if (fromBackground) box.Enabled = false;
        return box;
    }

    /// <summary>Only the skills the class offers are shown first; the rest (for the background's picks) are one tap away.</summary>
    void BuildSkillsPage(LinearLayout g)
    {
        var cls = GameData.FindClass(_c.ClassName);
        bool FromClass(string skill) => cls != null && (cls.SkillOptions == null || cls.SkillOptions.Contains(skill, StringComparer.OrdinalIgnoreCase));

        AddTo(g, Tx($"{SkillsPicked()} of {SkillsWanted()} chosen", Tokens.TextTitle, null, true), Tokens.SpaceS);
        int extra = Rules.ExtraSkillSlots(_c);
        string bgText = Rules.BackgroundSkills(_c).Count > 0
            ? $"Your background gives you {string.Join(" and ", Rules.BackgroundSkills(_c))} automatically."
            : "Choose a background on the first page and its two skills are added for you.";
        string extraText = extra > 0 ? $", and your species, feats or subclass give {extra} more of any skill" : "";
        AddTo(g, Tx($"Your class lets you pick {cls?.SkillChoices ?? 0} of these{extraText}. {bgText}", Tokens.TextLabel, Dim), Tokens.SpaceXs);

        foreach (var (name, ability) in Rules.Skills)
            if (FromClass(name)) AddTo(g, SkillTick(name, ability), Tokens.SpaceXs);

        var others = Rules.Skills.Where(x => !FromClass(x.Name)).ToList();
        if (others.Count == 0) return;
        if (_otherSkills || others.Any(x => Rules.HasSkill(_c, x.Name)))
        {
            AddTo(g, Tx("Other skills (for your background's picks)", Tokens.TextLabel, Dim), Tokens.SpaceM);
            foreach (var (name, ability) in others) AddTo(g, SkillTick(name, ability), Tokens.SpaceXs);
        }
        else
        {
            LeftChip(g, $"Show the other {others.Count} skills", () => { _otherSkills = true; Later(Refresh); }, null, Tokens.SpaceS);
        }
    }

    void BuildNumbersPage(LinearLayout g)
    {
        var card = Card(g);
        void Line(string k, string v) => AddTo(card, KeyVal(k, v), Tokens.SpaceXs);
        Line("Max Hit Points", Rules.MaxHp(_c).ToString());
        Line("Armor Class", Gear.ArmorClass(_c).Ac.ToString());
        Line("Speed", $"{Gear.Speed(_c)} ft");
        Line("Hit Dice", $"{PlayState.HitDiceLeft(_c)} of {_c.Level} (d{LevelUp.HitDie(_c)})");
        Line("Proficiency Bonus", Rules.Signed(Rules.ProficiencyBonus(_c.Level)));
        if (!string.IsNullOrWhiteSpace(_c.Subclass)) Line("Subclass", _c.Subclass);
        if (_c.Feats.Count > 0) Line("Feats", string.Join(", ", _c.Feats));
        Line("Initiative", Rules.Signed(Rules.InitiativeBonus(_c)));
        Line("Passive Perception", Rules.PassivePerception(_c).ToString());
        if (Rules.SpellSaveDc(_c) is int dc) Line("Spell save DC", dc.ToString());
        if (Rules.SpellAttackBonus(_c) is int atk) Line("Spell attack", Rules.Signed(atk));
        foreach (var a in Abilities.All) Line(a.Name() + " save", Rules.Signed(Rules.SaveBonus(_c, a)));
    }

    void Field(LinearLayout parent, string label, View input)
    {
        var t = Tx(label, Tokens.TextLabel, Dim);
        input.Id = View.GenerateViewId();
        t.LabelFor = input.Id;
        AddTo(parent, t, Tokens.SpaceM);
        AddTo(parent, input, Tokens.SpaceXs);
    }

    CheckBox Tick(string text, bool on, Action<bool> changed)
    {
        var cb = new CheckBox(this) { Text = text, Checked = on };
        cb.SetTextColor(TextC);
        cb.SetMinHeight(Dp(Tokens.TouchTarget));
        cb.CheckedChange += (_, e) => changed(e.IsChecked);
        return cb;
    }

    /// <summary>Pick which starting equipment option you took. The Play tab's attack buttons come from it.</summary>
    void BuildKitChoice(LinearLayout g)
    {
        var kits = Rules.StarterKits(_c);
        if (kits.Count == 0) return;
        string chosen = Rules.EffectiveKit(_c);
        AddTo(g, Tx("Which starting equipment did you take?", Tokens.TextTitle, null, true), Tokens.SpaceS);
        AddTo(g, Tx("Your attack buttons on the Play tab come from this.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
        foreach (var kit in kits)
        {
            string letter = kit.Substring(0, 1);
            var b = Chip(kit, () => { _c.StartingKit = letter; Save(); Later(Refresh); }, chosen == letter);
            b.Gravity = GravityFlags.Start | GravityFlags.CenterVertical;
            b.SetPadding(Dp(Tokens.SpaceL), Dp(Tokens.SpaceS), Dp(Tokens.SpaceL), Dp(Tokens.SpaceS));
            b.ContentDescription = $"Option {letter}" + (chosen == letter ? ", chosen" : "");
            AddTo(g, b, Tokens.SpaceS);
        }
        if (_c.Weapons.Count == 0)
            AddTo(g, Tx("Bought or found other weapons? Add them below and they replace the ones above.", Tokens.TextLabel, Dim), Tokens.SpaceM);
        AddTo(g, Tx("Weapons", Tokens.TextTitle, null, true), Tokens.SpaceL);
    }

    void BuildWeapons(LinearLayout g)
    {
        BuildKitChoice(g);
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
            AddTo(g, Stepper($"{w.Name} magic bonus", () => w.MagicBonus, 0, 3, v => { w.MagicBonus = v; Save(); }), 0);
            var versatile = Gear.FindWeaponData(w.Name)?.VersatileDice;
            if (versatile != null)
                AddTo(g, Tick($"{w.Name} held in two hands ({versatile} damage)", w.TwoHanded, on => { w.TwoHanded = on; Save(); }), 0);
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

    /// <summary>The two lines a beginner needs when choosing a class.</summary>
    string ClassSummary()
    {
        var k = GameData.FindClass(_c.ClassName);
        if (k == null) return "";
        return $"{k.Name}: Hit Point Die d{k.HitDie}. Primary ability: {k.PrimaryAbility}.\n" +
               $"Saving throws: {string.Join(" and ", k.SavingThrows)}.";
    }

    /// <summary>Everything else about the class, behind "More about ...".</summary>
    string ClassDetails()
    {
        var k = GameData.FindClass(_c.ClassName);
        if (k == null) return "";
        string skills = k.SkillOptions != null
            ? $"choose {k.SkillChoices} from {string.Join(", ", k.SkillOptions)}"
            : $"choose any {k.SkillChoices}";
        var s = $"Skills: {skills}.\nWeapons: {k.WeaponProficiencies}. Armor: {k.ArmorTraining}.";
        if (!string.IsNullOrEmpty(k.ToolProficiencies)) s += $"\nTools: {k.ToolProficiencies}.";
        s += "\nStarting equipment (pick one):\n" + string.Join("\n", k.StartingEquipment);
        if (!string.IsNullOrEmpty(k.SpellcastingAbility)) s += $"\nSpellcasting ability: {k.SpellcastingAbility}.";
        s += $"\n(Book: Core {k.Name} Traits, p.{k.TraitsPage})";
        return s;
    }

    // ------------------------------------------------------------------ Level up
    //
    // One short screen per decision. Every screen opens with a suggestion worked out from THIS character (class, scores,
    // Hit Die), so the fastest path is: read it, tap Next. Changing it is always one tap away.

    bool _lvlActive;
    int _lvlTarget;
    List<LevelStep> _lvlSteps = new();
    int _lvlIdx;
    int? _lvlHpRoll;
    bool _lvlRoll;
    List<(Ability Ability, int Amount)> _lvlAsi = new();
    bool _lvlChangeAsi;
    bool _lvlFeatMode;
    string _lvlFeat = "";
    string _lvlSubclass = "";
    string _lvlFeatAbility = "";
    string _lvlFeatAsi = "";
    string _xpAdd = "";

    void StartLevelUp()
    {
        if (_c.Level >= 20) return;
        _lvlTarget = _c.Level + 1;
        _lvlSteps = LevelUp.Steps(_c, _lvlTarget);
        _lvlIdx = 0;
        _lvlHpRoll = null;
        _lvlRoll = false;
        _lvlAsi = LevelUp.SuggestAsi(_c).Picks.ToList();
        _lvlChangeAsi = false;
        _lvlFeatMode = LevelUp.IsEpicBoonLevel(_lvlTarget) && _lvlSteps.Contains(LevelStep.Asi); // level 19 is an Epic Boon
        _lvlFeat = "";
        _lvlFeatAbility = "";
        _lvlFeatAsi = "";
        _lvlSubclass = _c.Subclass;
        _lvlActive = true;
        _tab = CharacterTab;
        Later(Render);
    }

    /// <summary>XP and the Level up button, at the top of the Character tab.</summary>
    void BuildXpCard(LinearLayout col)
    {
        bool pending = LevelUp.Pending(_c);
        var card = NewCard();
        AddTo(col, card, Tokens.SpaceM);
        string line = _c.Level >= 20 ? $"XP {_c.Xp} (top level)" : $"XP {_c.Xp} of {LevelUp.XpForNext(_c)} for level {_c.Level + 1}";
        AddTo(card, Tx(line, Tokens.TextTitle, null, true), 0);
        if (pending)
            AddTo(card, Tx($"You have enough XP for level {_c.Level + 1}.", Tokens.TextBody, Accent, true), Tokens.SpaceXs);
        if (_c.Level < 20)
            AddTo(card, Chip($"Level up to {_c.Level + 1}", StartLevelUp, pending), Tokens.SpaceS);

        var row = Row();
        row.SetGravity(GravityFlags.CenterVertical);
        var edit = Edit(_xpAdd, "XP gained", v => _xpAdd = v, number: true);
        row.AddView(edit, new LinearLayout.LayoutParams(0, Wrap, 1f));
        var add = Chip("Add XP", () =>
        {
            if (!int.TryParse(_xpAdd, out var n) || n <= 0) return;
            _c.Xp = (int)Math.Min(10_000_000L, (long)_c.Xp + n);
            _xpAdd = "";
            Save();
            Later(Refresh);
        });
        row.AddView(add);
        AddTo(card, row, Tokens.SpaceS);
        AddTo(card, Tx("Your DM levels you up by milestones? Just tap Level up.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
    }

    void BuildLevelUp(LinearLayout col)
    {
        var step = _lvlSteps[_lvlIdx];
        Heading(col, $"Level {_lvlTarget}", Tokens.TextHeadline);
        AddTo(col, Tx($"Step {_lvlIdx + 1} of {_lvlSteps.Count}", Tokens.TextLabel, Dim), Tokens.SpaceXs);
        switch (step)
        {
            case LevelStep.HitPoints: BuildLvlHp(col); break;
            case LevelStep.Features: BuildLvlFeatures(col); break;
            case LevelStep.Asi: BuildLvlAsi(col); break;
            case LevelStep.Spells: BuildLvlSpells(col); break;
            default: BuildLvlSubclass(col); break;
        }

        if (step == LevelStep.Subclass) AddSpellsStepIfNeeded(); // a subclass that casts adds the spells step
        bool last = _lvlIdx == _lvlSteps.Count - 1;
        var row = Row();
        AddW(row, Chip(_lvlIdx == 0 ? "Cancel" : "Back", () => Go(() => { if (_lvlIdx == 0) _lvlActive = false; else _lvlIdx--; })));
        AddW(row, Chip(last ? $"Finish level {_lvlTarget}" : "Next", () =>
        {
            if (step == LevelStep.Asi && !AsiValid()) return; // the page says what is missing
            if (step == LevelStep.Subclass) AddSpellsStepIfNeeded(); // Eldritch Knight and Arcane Trickster start casting here
            if (_lvlIdx == _lvlSteps.Count - 1) FinishLevelUp(); else Go(() => _lvlIdx++);
        }, true));
        AddTo(col, row, Tokens.SpaceL);
    }

    void BuildLvlHp(LinearLayout col)
    {
        int die = LevelUp.HitDie(_c);
        int con = Rules.AbilityBonus(_c, Ability.Con);
        int avg = Rules.FixedHpPerLevel(die);
        AddTo(col, Tx("Hit Points", Tokens.TextTitle, null, true), Tokens.SpaceM);
        AddTo(col, Tx($"Your {_c.ClassName} uses a d{die}. Your Constitution adds {Rules.Signed(con)} each level.", Tokens.TextBody, Dim), Tokens.SpaceXs);

        var avgBtn = Chip($"Take the average: +{avg + con} Hit Points", () => { _lvlRoll = false; _lvlHpRoll = null; Later(Refresh); }, !_lvlRoll);
        AddTo(col, avgBtn, Tokens.SpaceM);
        AddTo(col, Tx("Recommended. No dice needed.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
        AddTo(col, Chip($"I'd rather roll a d{die}", () => { _lvlRoll = true; _lvlHpRoll ??= avg; Later(Refresh); }, _lvlRoll), Tokens.SpaceM);
        if (_lvlRoll)
        {
            AddTo(col, Tx($"Roll one d{die} and enter what it shows.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
            AddTo(col, Stepper("Your roll", () => _lvlHpRoll ?? avg, 1, die, v => _lvlHpRoll = v), Tokens.SpaceXs);
        }

        int before = Rules.MaxHp(_c);
        int after = LevelUp.PreviewMaxHp(_c, _lvlTarget, _lvlHpRoll, Array.Empty<(Ability, int)>());
        AddTo(col, Tx($"Max Hit Points: {before} → {after}", Tokens.TextTitle, Accent, true), Tokens.SpaceL);

        int pbNow = Rules.ProficiencyBonus(_c.Level), pbNext = Rules.ProficiencyBonus(_lvlTarget);
        if (pbNext != pbNow)
            AddTo(col, Tx($"Your Proficiency Bonus rises to {Rules.Signed(pbNext)}. Cothik updates every roll for you.", Tokens.TextBody), Tokens.SpaceM);
    }

    void BuildLvlFeatures(LinearLayout col)
    {
        AddTo(col, Tx($"New at level {_lvlTarget}", Tokens.TextTitle, null, true), Tokens.SpaceM);
        foreach (var f in LevelUp.Features(_c, _lvlTarget))
        {
            var card = Card(col);
            AddTo(card, Tx(f.Name, Tokens.TextTitle, Accent, true), 0);
            if (f.Summary.Length > 0) AddTo(card, Tx(f.Summary, Tokens.TextBody), Tokens.SpaceXs);
            if (f.Page > 0) AddTo(card, Tx($"Book: p.{f.Page}", Tokens.TextLabel, Dim), Tokens.SpaceXs);
        }
    }

    int AsiAdded(Ability a) => _lvlAsi.Where(x => x.Ability == a).Sum(x => x.Amount);

    bool AsiValid()
    {
        if (_lvlFeatMode) return !string.IsNullOrWhiteSpace(_lvlFeat) && (_lvlFeat != "Resilient" || _lvlFeatAbility.Length > 0);
        if (!_lvlChangeAsi) return true;
        return _lvlAsi.Sum(x => x.Amount) >= 2 || Abilities.All.All(a => _c.Get(a) + AsiAdded(a) >= LevelUp.MaxScore);
    }

    void UseSuggestedAsi()
    {
        _lvlAsi = LevelUp.SuggestAsi(_c).Picks.ToList();
        _lvlChangeAsi = false;
        _lvlFeatMode = false;
        Later(Refresh);
    }

    void BuildLvlAsi(LinearLayout col)
    {
        AddTo(col, Tx("Ability Score Improvement", Tokens.TextTitle, null, true), Tokens.SpaceM);

        if (_lvlFeatMode)
        {
            BuildLvlFeat(col);
            return;
        }

        if (!_lvlChangeAsi)
        {
            var sug = LevelUp.SuggestAsi(_c);
            var card = Card(col);
            AddTo(card, Tx($"Suggested for your {_c.ClassName}", Tokens.TextLabel, Dim), 0);
            if (sug.Picks.Count == 0)
                AddTo(card, Tx("No score is worth raising. Take a feat instead.", Tokens.TextTitle, null, true), Tokens.SpaceXs);
            foreach (var (a, n) in sug.Picks)
                AddTo(card, Tx($"{a.Name()} {_c.Get(a)} → {Math.Min(LevelUp.MaxScore, _c.Get(a) + n)}  ({Rules.Signed(n)})", Tokens.TextTitle, null, true), Tokens.SpaceXs);
            AddTo(card, Tx(sug.Reason, Tokens.TextBody), Tokens.SpaceS);
            LeftChip(col, "Choose my own scores", () => { _lvlChangeAsi = true; _lvlAsi = new(); Later(Refresh); }, null, Tokens.SpaceM);
            LeftChip(col, "Take a feat instead", () => { _lvlFeatMode = true; _lvlAsi = new(); Later(Refresh); }, null, Tokens.SpaceS);
            return;
        }

        int used = _lvlAsi.Sum(x => x.Amount);
        AddTo(col, Tx($"Points left: {Math.Max(0, 2 - used)}. Tap an ability to add +1 (a score can't pass {LevelUp.MaxScore}).", Tokens.TextBody, Dim), Tokens.SpaceXs);
        var items = Abilities.All.Select(a =>
        {
            int add = AsiAdded(a);
            string label = add > 0 ? $"{a.Short()} {_c.Get(a)} → {_c.Get(a) + add}" : $"{a.Short()} {_c.Get(a)}";
            return new QuickRoll(label, $"{a.Name()}, currently {_c.Get(a)}, add one point", () =>
            {
                if (_lvlAsi.Sum(x => x.Amount) >= 2 || _c.Get(a) + AsiAdded(a) >= LevelUp.MaxScore) return;
                int i = _lvlAsi.FindIndex(x => x.Ability == a);
                if (i >= 0) _lvlAsi[i] = (a, _lvlAsi[i].Amount + 1); else _lvlAsi.Add((a, 1));
                Later(Refresh);
            });
        }).ToList();
        Grid(col, items, 3);
        if (!AsiValid()) AddTo(col, Tx("Spend both points to continue.", Tokens.TextLabel, Accent), Tokens.SpaceXs);
        LeftChip(col, "Start over", () => { _lvlAsi = new(); Later(Refresh); }, null, Tokens.SpaceS);
        LeftChip(col, "Use the suggestion", UseSuggestedAsi, null, Tokens.SpaceS);
        LeftChip(col, "Take a feat instead", () => { _lvlFeatMode = true; _lvlAsi = new(); Later(Refresh); }, null, Tokens.SpaceS);
    }

    void BuildLvlFeat(LinearLayout col)
    {
        bool epic = LevelUp.IsEpicBoonLevel(_lvlTarget);
        var feats = epic ? LevelUp.EpicBoonFeats().Concat(LevelUp.GeneralFeats()).ToList() : LevelUp.GeneralFeats();
        AddTo(col, Tx(epic
            ? "Level 19 gives you an Epic Boon feat, or another feat you qualify for. An Epic Boon can lift a score by 1, up to 30."
            : "Choose a feat you qualify for. Your book lists what each one needs.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
        Field(col, "Feat", DropOptional(feats, _lvlFeat, "Choose a feat", v =>
        {
            _lvlFeat = v;
            _lvlFeatAbility = "";
            _lvlFeatAsi = "";
            Later(Refresh);
        }));
        var info = GameData.FindFeat(_lvlFeat);
        if (info != null)
        {
            string detail = (string.IsNullOrEmpty(info.Prerequisite) ? "" : $"Needs: {info.Prerequisite}. ") + (info.Effects.Tip ?? "");
            if (detail.Length > 0) AddTo(col, Tx(detail, Tokens.TextLabel, Dim), Tokens.SpaceXs);
            if (info.Page > 0) AddTo(col, Tx($"Book: p.{info.Page}", Tokens.TextLabel, Dim), Tokens.SpaceXs);
        }
        if (_lvlFeat == "Resilient")
            Field(col, "Resilient: which saving throw?", DropOptional(Abilities.All.Select(a => a.Name()), _lvlFeatAbility, "Choose an ability", v => { _lvlFeatAbility = v; Later(Refresh); }));
        if (info?.Effects.AsiAny == true)
        {
            int cap = info.Category == "Epic Boon" ? LevelUp.EpicMaxScore : LevelUp.MaxScore;
            var open = Abilities.All.Where(a => _c.Raw(a) < cap).Select(a => a.Name());
            Field(col, $"Raise one score by 1 (your feat says which are allowed; up to {cap})", DropOptional(open, _lvlFeatAsi, "No increase", v => { _lvlFeatAsi = v; Later(Refresh); }));
        }
        if (!AsiValid()) AddTo(col, Tx("Choose a feat to continue.", Tokens.TextLabel, Accent), Tokens.SpaceXs);
        LeftChip(col, "Use the suggested scores instead", UseSuggestedAsi, null, Tokens.SpaceM);
    }

    /// <summary>The feat's score increase as a list, or empty.</summary>
    List<(Ability Ability, int Amount)> FeatAsiPicks()
    {
        var picks = new List<(Ability Ability, int Amount)>();
        if (_lvlFeatAsi.Length > 0 && Abilities.FromName(_lvlFeatAsi) is Ability a) picks.Add((a, 1));
        return picks;
    }

    void AddSpellsStepIfNeeded()
    {
        if (_lvlSteps.Contains(LevelStep.Spells)) return;
        var tmp = CharacterStore.FromJson(CharacterStore.ToJson(_c)) ?? _c;
        if (!string.IsNullOrWhiteSpace(_lvlSubclass)) tmp.Subclass = _lvlSubclass;
        if (LevelUp.GainsSpells(tmp, _lvlTarget)) _lvlSteps.Add(LevelStep.Spells);
    }

    void BuildLvlSpells(LinearLayout col)
    {
        AddTo(col, Tx("Spells", Tokens.TextTitle, null, true), Tokens.SpaceM);
        var tmp = CharacterStore.FromJson(CharacterStore.ToJson(_c)) ?? _c;
        if (!string.IsNullOrWhiteSpace(_lvlSubclass)) tmp.Subclass = _lvlSubclass;
        var now = SpellBook.RowAt(tmp, _lvlTarget);
        var was = SpellBook.RowAt(tmp, _lvlTarget - 1);
        if (now == null) return;
        var card = Card(col);
        if (now.Cantrips > 0) AddTo(card, Tx($"Cantrips you know: {was?.Cantrips ?? 0} → {now.Cantrips}", Tokens.TextBody, null, true), 0);
        if (now.Prepared > 0) AddTo(card, Tx($"Spells you can prepare: {was?.Prepared ?? 0} → {now.Prepared}", Tokens.TextBody, null, true), Tokens.SpaceXs);
        var slots = new List<string>();
        for (int i = 0; i < now.Slots.Length; i++) if (now.Slots[i] > 0) slots.Add($"{now.Slots[i]} at level {i + 1}");
        if (slots.Count > 0) AddTo(card, Tx("Spell slots: " + string.Join(", ", slots), Tokens.TextBody), Tokens.SpaceXs);
        AddTo(col, Tx("Choose your new spells on the Spells tab after you finish: open Browse all, tap a spell, then tap Add to my spells. You can also swap a prepared spell there after a rest.", Tokens.TextLabel, Dim), Tokens.SpaceM);
    }

    void BuildLvlSubclass(LinearLayout col)
    {
        AddTo(col, Tx("Subclass", Tokens.TextTitle, null, true), Tokens.SpaceM);
        AddTo(col, Tx($"Your {_c.ClassName} now chooses a subclass: a specialisation that shapes how you play. Read the options in your book, then pick one.", Tokens.TextBody, Dim), Tokens.SpaceXs);
        var names = GameData.FindClass(_c.ClassName)?.Subclasses;
        if (names != null && names.Count > 0)
            Field(col, "Subclass", DropOptional(names, _lvlSubclass, "Choose a subclass", v => { _lvlSubclass = v; Later(Refresh); }));
        else
            Field(col, "Subclass name", Edit(_lvlSubclass, "For example, Champion", v => _lvlSubclass = v));
        var subFeatures = GameData.FindClass(_c.ClassName)?.SubclassFeatures;
        if (_lvlSubclass.Length > 0 && subFeatures != null && subFeatures.TryGetValue(_lvlSubclass, out var gained))
            foreach (var f in gained.Where(x => x.Level == _lvlTarget))
            {
                var card = Card(col);
                AddTo(card, Tx(f.Name, Tokens.TextTitle, Accent, true), 0);
                if (f.Summary.Length > 0) AddTo(card, Tx(f.Summary, Tokens.TextBody), Tokens.SpaceXs);
            }
        AddTo(col, Tx("Not decided? Leave it blank and finish. Cothik asks again next level, and you can type it any time on the Class page.", Tokens.TextLabel, Dim), Tokens.SpaceXs);
    }

    void FinishLevelUp()
    {
        string snapshot = CharacterStore.ToJson(_c);
        int target = _lvlTarget;
        bool feat = _lvlSteps.Contains(LevelStep.Asi) && _lvlFeatMode && !string.IsNullOrWhiteSpace(_lvlFeat);
        var asi = feat ? FeatAsiPicks()
            : _lvlSteps.Contains(LevelStep.Asi) ? _lvlAsi : new List<(Ability Ability, int Amount)>();
        string featName = _lvlFeat == "Resilient" ? $"Resilient ({_lvlFeatAbility})" : _lvlFeat;
        int cap = feat && GameData.FindFeat(_lvlFeat)?.Category == "Epic Boon" ? LevelUp.EpicMaxScore : LevelUp.MaxScore;
        string? subclass = _lvlSteps.Contains(LevelStep.Subclass) ? _lvlSubclass : null;
        LevelUp.Apply(_c, target, _lvlHpRoll, asi, feat ? featName : null, subclass, cap);
        Save();
        _lvlActive = false;
        _charStep = OverviewPage;
        string more = LevelUp.Pending(_c) ? " You have XP for another level." : "";
        Offer($"You are now level {target}.{more}", () => { _c = CharacterStore.FromJson(snapshot) ?? _c; });
        Later(Render);
    }

    // ------------------------------------------------------------------ Play tab
    //
    // Used mid-session, with a table waiting. So: one flat screen, no menus. Every roll is ONE tap, the buttons already
    // show the number, and the answer pins above the tab bar without moving anything.

    void BuildPlay(LinearLayout col)
    {
        BuildHp(col);
        BuildStatStrip(col);
        BuildDeathSaves(col);
        if (LevelUp.Pending(_c))
        {
            var up = Chip($"Level up available: level {_c.Level + 1}", StartLevelUp, true);
            up.ContentDescription = $"Level up to level {_c.Level + 1}";
            AddTo(col, up, Tokens.SpaceM);
        }
        BuildStatus(col);

        // Attack: one button per weapon, to-hit on the button. Works with no setup: until the player adds weapons by hand
        // it offers the class's starting weapons. Spells live on their own tab, one tap away on the bar.
        SectionLabel(col, "Attack");
        Grid(col, Rules.PlayWeapons(_c).Select(w =>
        {
            int hit = Rules.WeaponAttackBonus(_c, w);
            return new QuickRoll($"{w.Name} {Rules.Signed(hit)}", $"Attack with {w.Name}, {Rules.Signed(hit)} to hit",
                () => Show(Advisor.WeaponAttack(_c, w)));
        }).ToList(), 2);

        SectionLabel(col, "Quick");
        Grid(col, new List<QuickRoll>
        {
            new($"Initiative {Rules.Signed(Rules.InitiativeBonus(_c))}", "Roll initiative", () => Show(Advisor.Initiative(_c))),
            new("Death save", "Death saving throw", () => Show(Advisor.DeathSave(_c))),
            new($"Concentration {Rules.Signed(Rules.SaveBonus(_c, Ability.Con))}", "Concentration check, hurt while concentrating on a spell", () => Show(Advisor.Concentration(_c))),
        }, 2);
        BuildRests(col);
        BuildLimitedUse(col);

        SectionLabel(col, "Saving throws");
        Grid(col, Abilities.All.Select(a => new QuickRoll(
            $"{a.Short()} {Rules.Signed(Rules.SaveBonus(_c, a))}",
            $"{a.Name()} saving throw",
            () => Show(Advisor.SavingThrow(_c, a)))).ToList(), 3);

        SectionLabel(col, "Ability checks");
        Grid(col, Abilities.All.Select(a => new QuickRoll(
            $"{a.Short()} {Rules.Signed(Rules.AbilityBonus(_c, a) + Rules.ExhaustionPenalty(_c))}",
            $"{a.Name()} check, no skill",
            () => Show(Advisor.AbilityCheck(_c, a)))).ToList(), 3);

        // Skills: trained ones first (that is what gets rolled); the rest are one tap away.
        var trained = Rules.Skills.Where(s => Rules.HasSkill(_c, s.Name)).Select(s => s.Name).ToList();
        bool all = _allSkills || trained.Count == 0;
        SectionLabel(col, all ? "All skills" : "Your trained skills");
        Grid(col, (all ? Rules.Skills.Select(s => s.Name).ToList() : trained).Select(skill => new QuickRoll(
            $"{skill} {Rules.Signed(Rules.SkillBonus(_c, skill))}",
            $"{skill} check, {SkillHints.GetValueOrDefault(skill, skill)}",
            () => Show(Advisor.SkillCheck(_c, skill)))).ToList(), 2);
        if (trained.Count > 0)
            LeftChip(col, _allSkills ? "Show only my trained skills" : "Show all skills", () => { _allSkills = !_allSkills; Later(Refresh); }, null, Tokens.SpaceS);
        AddTo(col, Chip($"Passive Perception {Rules.PassivePerception(_c)}", () => Show(Advisor.PassivePerception(_c))), Tokens.SpaceS);
    }

    sealed record QuickRoll(string Text, string Description, Action Click);

    void SectionLabel(LinearLayout parent, string text)
    {
        var t = Tx(text, Tokens.TextLabel, Dim, true);
        if (OperatingSystem.IsAndroidVersionAtLeast(28)) t.AccessibilityHeading = true;
        AddTo(parent, t, Tokens.SpaceL);
    }

    /// <summary>Equal-width buttons, <paramref name="cols"/> per row. Short rows are padded so widths stay the same.</summary>
    void Grid(LinearLayout parent, List<QuickRoll> items, int cols)
    {
        for (int i = 0; i < items.Count; i += cols)
        {
            var row = Row();
            for (int j = 0; j < cols; j++)
            {
                if (i + j >= items.Count) { AddW(row, new View(this)); continue; }
                var item = items[i + j];
                var b = Chip(item.Text, item.Click);
                b.ContentDescription = item.Description;
                AddW(row, b);
            }
            AddTo(parent, row, Tokens.SpaceS);
        }
    }

    void Show(RollPrompt p)
    {
        _lastPrompt = p;
        Later(Refresh);
    }

    /// <summary>The answer on its own: the dice, the sum, and an optional "how this is worked out".</summary>
    void AddResult(LinearLayout col, RollPrompt p)
    {
        var card = RollCardView(p);
        // Announced by screen readers when the answer appears (replaces the old live region).
        if (OperatingSystem.IsAndroidVersionAtLeast(28)) card.AccessibilityPaneTitle = p.Title;
        AddTo(col, card, Tokens.SpaceM);
    }

    LinearLayout RollCardView(RollPrompt p, Action? onClose = null)
    {
        var card = NewCard();
        if (onClose == null)
        {
            AddTo(card, Tx(p.Title, Tokens.TextTitle, Accent, true), 0);
        }
        else
        {
            var head = Row();
            head.SetGravity(GravityFlags.CenterVertical);
            head.AddView(Tx(p.Title, Tokens.TextTitle, Accent, true), new LinearLayout.LayoutParams(0, Wrap, 1f));
            var close = Chip("Close", onClose);
            close.ContentDescription = "Close this result";
            head.AddView(close);
            AddTo(card, head, 0);
        }
        AddTo(card, Tx(p.Roll, Tokens.TextRoll, null, true), onClose == null ? 8 : 0);
        AddTo(card, Tx(p.Then, Tokens.TextBody), 8);
        bool hasMore = p.Breakdown.Length > 0 || p.Tips.Count > 0 || p.Reference.Length > 0;
        if (!hasMore) return card;

        bool open = _showWhy || p.ExpandDetails;
        if (open)
        {
            if (p.Breakdown.Length > 0) AddTo(card, Tx(p.Breakdown, Tokens.TextLabel, Dim), 8);
            if (p.Tips.Count > 0) AddTo(card, Tx(string.Join("\n", p.Tips), Tokens.TextLabel, Dim), 8);
            if (p.Reference.Length > 0) AddTo(card, Tx(p.Reference, 13, Accent), 8);
        }
        if (!p.ExpandDetails)
            LeftChip(card, open ? "Hide the working" : "How this is worked out", () => { _showWhy = !_showWhy; Later(Refresh); }, null, Tokens.SpaceM);
        return card;
    }

    // ------------------------------------------------------------------ Spells tab

    const int SpellRowLimit = 100;
    bool _allSpells;

    void BuildSpellBrowser(LinearLayout col)
    {
        bool caster = Rules.SpellSaveDc(_c) != null;
        string intro = _allSpells ? "Showing every spell."
            : caster ? $"Spells a level {_c.Level} {_c.ClassName} can use{(CharacterBuild.IsThirdCaster(_c) ? " (from the Wizard list)" : "")}. Tap one to see what to roll."
            : $"The {_c.ClassName} class has no spellcasting of its own. A species, feat or subclass may still give you spells.";
        AddTo(col, Tx(intro, Tokens.TextBody, Dim), Tokens.SpaceXs);

        LeftChip(col, _allSpells ? "Show my class only" : "Show all spells", () => { _allSpells = !_allSpells; Later(Refresh); }, null, Tokens.SpaceM);
        if (!caster && !_allSpells) return;

        if (_allSpells)
        {
            var classes = new List<string> { "All", "Bard", "Cleric", "Druid", "Paladin", "Ranger", "Sorcerer", "Warlock", "Wizard" };
            var levels = new List<string> { "Any level", "Cantrip", "1", "2", "3", "4", "5", "6", "7", "8", "9" };
            string current = _spellLevel < 0 ? levels[0] : _spellLevel == 0 ? levels[1] : _spellLevel.ToString();
            var left = Col();
            Field(left, "Class", Drop(classes, _spellClass, v => { _spellClass = v; RefreshSpells(); }));
            var right = Col();
            Field(right, "Spell level", Drop(levels, current, v =>
            {
                _spellLevel = v == "Any level" ? -1 : v == "Cantrip" ? 0 : int.Parse(v);
                RefreshSpells();
            }));
            var filters = Row();
            AddW(filters, left);
            AddW(filters, right);
            AddTo(col, filters, 0);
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
        int max = CharacterBuild.MaxSpellLevel(_c);
        var found = _allSpells
            ? GameData.SearchSpells(_spellClass, _spellLevel < 0 ? null : _spellLevel, _spellQuery)
            : GameData.SearchSpells(CharacterBuild.SpellList(_c), null, _spellQuery).Where(x => x.Level <= max);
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
            // The list only needs enough to choose by; school, range and page are on the spell's own page.
            string detail = $"{spell.CastingTime}{(spell.Concentration ? ", needs concentration" : "")}";
            AddTo(card, Tx(spell.Name + (spell.NameUncertain ? " (name unverified)" : "") + (SpellBook.IsPrepared(_c, spell) ? " (in my spells)" : ""), Tokens.TextBody, null, true), 0);
            AddTo(card, Tx(detail, Tokens.TextLabel, Dim), Tokens.SpaceXs);
            card.Clickable = true;
            card.Focusable = true;
            card.Click += (_, _) => ShowSpell(spell);
            AddTo(_spellRows, card, Tokens.SpaceS);
        }
    }

    void ShowSpell(SpellInfo sp)
    {
        _spellListY = _scroll?.ScrollY ?? 0;
        _castLevel = null;
        _selectedSpell = sp;
        Later(Render);
    }

    /// <summary>Back to the list exactly where the player left it.</summary>
    void CloseSpell()
    {
        _selectedSpell = null;
        _castLevel = null;
        Render();
        int y = _spellListY;
        var s = _scroll;
        s?.Post(() => s.ScrollTo(0, y));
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
