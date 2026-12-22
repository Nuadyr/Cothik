using System.Collections.Generic;
using Android.Widget;
using Cothik.Core;

namespace Cothik.App;

// Who the character is away from the dice. Kept in Character.Sheet, so it is saved and backed up with them.
public partial class MainActivity
{
    static readonly string[] Alignments =
    {
        "Lawful Good", "Neutral Good", "Chaotic Good", "Lawful Neutral", "Neutral", "Chaotic Neutral",
        "Lawful Evil", "Neutral Evil", "Chaotic Evil", "Unaligned",
    };

    string Value(string key) => _c.Sheet.GetValueOrDefault(key, "");

    void Put(string key, string value)
    {
        if (value.Length == 0) _c.Sheet.Remove(key); else _c.Sheet[key] = value;
        Save();
    }

    void TextField(LinearLayout g, string key, string label, string hint, bool multiline = false) =>
        Field(g, label, Edit(Value(key), hint, v => Put(key, v), multiline: multiline));

    void BuildAboutPage(LinearLayout g)
    {
        Field(g, "Alignment", DropOptional(Alignments, Value("alignment"), "Choose an alignment", v => Put("alignment", v)));
        var species = GameData.FindSpecies(_c.Species);
        if (species != null && species.Size.Contains(" or "))
            Field(g, "Size", DropOptional(species.Size.Split(" or "), Value("size"), "Choose a size", v => Put("size", v)));
        TextField(g, "deity", "Religion or deity (optional)", "Deity or faith name");
        TextField(g, "appearance", "Appearance", "What people see", multiline: true);
        TextField(g, "personality", "Personality", "How you behave", multiline: true);
        AddTo(g, Tx("Backstory goes on the Notes page. Languages are under Languages and tools.", Tokens.TextLabel, Dim), Tokens.SpaceM);
    }
}
