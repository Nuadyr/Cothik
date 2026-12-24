namespace Cothik.Core;

public sealed record CharacterSummary(string Id, string Name, string ClassName, int Level);

/// <summary>
/// Keeps more than one character in a folder, one JSON file each, and remembers which is open.
/// Export gives the text to save or share; import reads it back as a new character.
/// </summary>
public sealed class CharacterLibrary
{
    const string Ext = ".json";
    const string CurrentFile = "current.txt";
    readonly string _dir;

    public CharacterLibrary(string dir)
    {
        _dir = dir;
        Directory.CreateDirectory(_dir);
    }

    string PathFor(string id) => Path.Combine(_dir, id + Ext);

    static bool SafeId(string id) => id.Length > 0 && id.All(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == '_');

    public string? CurrentId
    {
        get
        {
            var f = Path.Combine(_dir, CurrentFile);
            if (!File.Exists(f)) return null;
            var id = File.ReadAllText(f).Trim();
            return SafeId(id) && File.Exists(PathFor(id)) ? id : null;
        }
        set
        {
            if (value != null && SafeId(value)) File.WriteAllText(Path.Combine(_dir, CurrentFile), value);
        }
    }

    public List<CharacterSummary> List()
    {
        var list = new List<CharacterSummary>();
        foreach (var f in Directory.GetFiles(_dir, "*" + Ext).OrderBy(x => File.GetLastWriteTimeUtc(x)).Reverse())
        {
            var id = Path.GetFileNameWithoutExtension(f);
            var c = Load(id);
            if (c != null) list.Add(new CharacterSummary(id, string.IsNullOrWhiteSpace(c.Name) ? "Unnamed character" : c.Name, c.ClassName, c.Level));
        }
        return list;
    }

    public Character? Load(string id)
    {
        if (!SafeId(id) || !File.Exists(PathFor(id))) return null;
        try { return CharacterStore.FromJson(File.ReadAllText(PathFor(id))); }
        catch (IOException) { return null; }
    }

    /// <summary>Writes through a temporary file so a crash mid-save never leaves half a character.</summary>
    public void Save(string id, Character c)
    {
        if (!SafeId(id)) throw new ArgumentException("Bad character id", nameof(id));
        var tmp = PathFor(id) + ".tmp";
        File.WriteAllText(tmp, CharacterStore.ToJson(c));
        File.Move(tmp, PathFor(id), overwrite: true);
    }

    public string NewId() => "c" + Guid.NewGuid().ToString("N")[..10];

    public string Create(Character c)
    {
        var id = NewId();
        Save(id, c);
        return id;
    }

    public bool Delete(string id)
    {
        if (!SafeId(id) || !File.Exists(PathFor(id))) return false;
        File.Delete(PathFor(id));
        if (CurrentId == null && File.Exists(Path.Combine(_dir, CurrentFile))) File.Delete(Path.Combine(_dir, CurrentFile));
        return true;
    }

    /// <summary>The file text to save or share, or null if there is no such character.</summary>
    public string? Export(string id) => SafeId(id) && File.Exists(PathFor(id)) ? File.ReadAllText(PathFor(id)) : null;

    /// <summary>A name for the exported file, like "Nuadyr.cothik.json".</summary>
    public static string ExportFileName(Character c)
    {
        var name = new string((string.IsNullOrWhiteSpace(c.Name) ? "character" : c.Name).Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray()).Trim('-');
        return (name.Length == 0 ? "character" : name) + ".cothik.json";
    }

    /// <summary>Adds the character in the text as a new one. Returns its id, or null if the text is not a character.</summary>
    public string? Import(string json)
    {
        var c = CharacterStore.FromJson(json);
        return c == null ? null : Create(c);
    }

    /// <summary>
    /// Moves the old single-file save (character.json) into the library the first time. Keeps a copy beside it.
    /// Returns the new id, or null if there was nothing to move.
    /// </summary>
    public string? MigrateLegacy(string legacyPath)
    {
        if (!File.Exists(legacyPath) || List().Count > 0) return null;
        var c = CharacterStore.FromJson(File.ReadAllText(legacyPath));
        if (c == null) return null;
        var id = Create(c);
        CurrentId = id;
        File.Move(legacyPath, legacyPath + ".migrated", overwrite: true);
        return id;
    }
}
