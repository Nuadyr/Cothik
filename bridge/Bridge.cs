using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using Cothik.Core;

public static class Bridge
{
    [UnmanagedCallersOnly(EntryPoint = "cothik_call")]
    public static IntPtr Call(IntPtr request)
    {
        string reply;
        try { reply = Handle(JsonNode.Parse(Marshal.PtrToStringUTF8(request)!)!).ToJsonString(); }
        catch (Exception e) { reply = new JsonObject { ["error"] = e.Message }.ToJsonString(); }
        return Marshal.StringToCoTaskMemUTF8(reply);
    }

    [UnmanagedCallersOnly(EntryPoint = "cothik_free")]
    public static void Free(IntPtr p) => Marshal.FreeCoTaskMem(p);

    static JsonArray Arr(IEnumerable<string> s) => new(s.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
    static string S(JsonNode r, string k) => r[k]?.GetValue<string>() ?? "";

    static JsonNode Handle(JsonNode r)
    {
        var lib = new CharacterLibrary(S(r, "dir"));
        var c = new Character { Name = S(r, "name"), ClassName = S(r, "class"), Species = S(r, "species"), Background = S(r, "background") };
        switch (S(r, "op"))
        {
            case "options":
                return new JsonObject {
                    ["classes"] = Arr(GameData.Classes.Select(x => x.Name)),
                    ["species"] = Arr(GameData.SpeciesList.Select(x => x.Name)),
                    ["backgrounds"] = Arr(GameData.BackgroundList.Select(x => x.Name)) };
            case "suggest":
                return new JsonObject {
                    ["scores"] = Arr(CharacterBuild.Suggested(c).Select(x => x.ToString())),
                    ["bonuses"] = Arr(CharacterBuild.BonusOptions(c).Select(x => x.Label)) };
            case "create":
                var scores = r["scores"]!.AsArray().Select(x => int.Parse(x!.GetValue<string>())).ToArray();
                var options = CharacterBuild.BonusOptions(c);
                var picked = options.FirstOrDefault(x => x.Label == S(r, "bonus"));
                CharacterBuild.Apply(c, scores, picked.Bonus ?? new int[6]);
                lib.Create(c);
                break;
            case "set_xp": {
                var x = lib.Load(S(r, "id"))!;
                x.Xp = Math.Max(0, int.Parse(S(r, "xp")));
                lib.Save(S(r, "id"), x);
                return new JsonObject();
            }
            case "level": {
                var x = lib.Load(S(r, "id"))!;
                if (S(r, "subclass") != "") x.Subclass = S(r, "subclass");
                int to = Math.Min(20, x.Level + 1);
                var sug = LevelUp.SuggestAsi(x);
                var feats = (LevelUp.IsEpicBoonLevel(to) ? LevelUp.EpicBoonFeats().Concat(LevelUp.GeneralFeats()) : LevelUp.GeneralFeats()).ToList();
                var now = SpellBook.RowAt(x, to);
                var spells = new List<string>();
                if (LevelUp.GainsSpells(x, to) && now != null) {
                    spells.Add($"Cantrips {now.Cantrips}, prepared spells {now.Prepared}");
                    for (int i = 0; i < now.Slots.Length; i++) if (now.Slots[i] > 0) spells.Add($"{now.Slots[i]} slots at level {i + 1}");
                }
                return new JsonObject {
                    ["level"] = x.Level, ["to"] = to, ["die"] = LevelUp.HitDie(x), ["fixed"] = Rules.FixedHpPerLevel(LevelUp.HitDie(x)),
                    ["xp"] = x.Xp, ["next"] = LevelUp.XpForNext(x),
                    ["features"] = Arr(LevelUp.Features(x, to).Select(f => $"{f.Name}. {f.Summary}")),
                    ["asi"] = LevelUp.GetsAsi(x, to), ["epic"] = LevelUp.IsEpicBoonLevel(to),
                    ["picks"] = Arr(sug.Picks.SelectMany(q => Enumerable.Repeat(q.Ability.Name(), q.Amount))), ["reason"] = sug.Reason,
                    ["feats"] = Arr(feats), ["raises"] = Arr(feats.Where(f => GameData.FindFeat(f)!.Effects.AsiAny)),
                    ["subclass"] = LevelUp.NeedsSubclass(lib.Load(S(r, "id"))!, to),
                    ["subclasses"] = Arr(GameData.FindClass(x.ClassName)?.Subclasses ?? new()),
                    ["spells"] = Arr(spells), ["undo"] = File.Exists(Path.Combine(S(r, "dir"), S(r, "id") + ".undo")) };
            }
            case "level_up": {
                var x = lib.Load(S(r, "id"))!;
                if (x.Level >= 20) return new JsonObject();
                int to = x.Level + 1;
                File.WriteAllText(Path.Combine(S(r, "dir"), S(r, "id") + ".undo"), CharacterStore.ToJson(x));
                var feat = S(r, "feat");
                var info = GameData.FindFeat(feat);
                var asi = new List<(Ability, int)>();
                if (LevelUp.GetsAsi(x, to))
                    foreach (var k in feat == "" ? new[] { "a1", "a2" } : info?.Effects.AsiAny == true ? new[] { "a1" } : Array.Empty<string>())
                        if (Abilities.FromName(S(r, k)) is Ability a) asi.Add((a, 1));
                if (feat == "Resilient") feat = $"Resilient ({S(r, "save")})";
                LevelUp.Apply(x, to, int.TryParse(S(r, "hp"), out var roll) ? roll : null, asi, feat, S(r, "subclass"),
                    info?.Category == "Epic Boon" ? LevelUp.EpicMaxScore : LevelUp.MaxScore);
                lib.Save(S(r, "id"), x);
                return new JsonObject();
            }
            case "level_undo": {
                var f = Path.Combine(S(r, "dir"), S(r, "id") + ".undo");
                var x = CharacterStore.FromJson(File.ReadAllText(f))!;
                lib.Save(S(r, "id"), x);
                File.Delete(f);
                return new JsonObject();
            }
            case "delete":
                lib.Delete(S(r, "id"));
                break;
            case "sheet":
                var h = lib.Load(S(r, "id"))!;
                var lines = new List<string> {
                    $"Level {h.Level} {h.Species} {h.ClassName}, {h.Background}",
                    $"Hit points {Rules.MaxHp(h)} · Proficiency +{Rules.ProficiencyBonus(h.Level)}",
                    $"Initiative {Rules.InitiativeBonus(h):+0;-0;+0} · Passive Perception {Rules.PassivePerception(h)}" };
                foreach (var a in Enum.GetValues<Ability>())
                    lines.Add($"{a.Name()} {h.Get(a)} ({Rules.AbilityBonus(h, a):+0;-0;+0}) · Save {Rules.SaveBonus(h, a):+0;-0;+0}{(Rules.SaveProficient(h, a) ? " proficient" : "")}");
                foreach (var k in Rules.Skills)
                    lines.Add($"{k.Name} {Rules.SkillBonus(h, k.Name):+0;-0;+0}{(Rules.HasSkill(h, k.Name) ? " proficient" : "")}");
                return new JsonObject { ["name"] = h.Name, ["lines"] = Arr(lines) };
        }
        return new JsonObject { ["list"] = new JsonArray(lib.List().Select(x => (JsonNode?)new JsonObject {
            ["id"] = x.Id, ["name"] = x.Name, ["about"] = $"Level {x.Level} {x.ClassName}" }).ToArray()) };
    }
}
