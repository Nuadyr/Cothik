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
