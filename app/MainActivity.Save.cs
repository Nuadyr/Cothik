using System;
using System.IO;
using System.Linq;
using Android.App;
using Android.Content;
using Android.Views;
using Android.Widget;
using Cothik.Core;

namespace Cothik.App;

// Several characters, and backing them up to a file the player keeps.
public partial class MainActivity
{
    const int RequestExport = 4201;
    const int RequestImport = 4202;

    CharacterLibrary _lib = null!;
    string _charId = "";
    string _confirmDelete = "";
    /// <summary>The character that owns the original spellbook store (the one that was saved before there were several).</summary>
    string _legacyId = "";

    /// <summary>A new, empty character that starts on the first class in the list.</summary>
    static Character NewBlankCharacter() =>
        new() { ClassName = GameData.Classes.Count > 0 ? GameData.Classes[0].Name : "Fighter" };

    /// <summary>Opens the library, moves an old single-file save into it, and loads the character that was open last.</summary>
    void OpenLibrary(string legacyPath)
    {
        var dir = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(legacyPath) ?? "", "characters");
        _lib = new CharacterLibrary(dir);
        string? migrated = null;
        try { migrated = _lib.MigrateLegacy(legacyPath); }
        catch (IOException) { }
        // Remember which character owns the original spellbook, so the others do not share it.
        var meta = GetSharedPreferences("cothik_meta", FileCreationMode.Private)!;
        string known = meta.GetString("legacy", "") ?? "";
        if (migrated != null) known = migrated;
        else if (known.Length == 0) known = _lib.List().LastOrDefault()?.Id ?? "";
        if (known.Length > 0)
        {
            var edit = meta.Edit()!;
            edit.PutString("legacy", known);
            edit.Apply();
        }
        _legacyId = known;

        Character? loaded = null;
        string? id = _lib.CurrentId ?? _lib.List().FirstOrDefault()?.Id;
        try { if (id != null) loaded = _lib.Load(id); }
        catch (IOException) { }
        if (loaded == null)
        {
            loaded = NewBlankCharacter();
            id = _lib.Create(loaded);
        }
        _c = loaded;
        _charId = id!;
        _lib.CurrentId = _charId;
    }

    /// <summary>Saves the open character, then opens another one from the list.</summary>
    void OpenCharacter(string id)
    {
        Save();
        var next = _lib.Load(id);
        if (next == null) return;
        _c = next;
        _charId = id;
        _lib.CurrentId = id;
        AfterCharacterChange(setup: false);
    }

    void NewCharacter()
    {
        Save();
        _c = NewBlankCharacter();
        _charId = _lib.Create(_c);
        _lib.CurrentId = _charId;
        AfterCharacterChange(setup: true);
    }

    void AfterCharacterChange(bool setup)
    {
        NormalizeHp();
        _lastPrompt = null;
        _undo = null;
        _selectedSpell = null;
        _fight = null; // the Battle tab reads this character's own saved state next time
        _fightPrompt = null;
        _fightNews = "";
        _lvlActive = false;
        _confirmDelete = "";
        _setup = setup;
        _charStep = setup ? StepWho : OverviewPage;
        _tab = setup ? CharacterTab : PlayTab;
        Later(Render);
    }

    void DeleteCharacter(string id)
    {
        if (_confirmDelete != id)
        {
            _confirmDelete = id; // the button now says "Tap again to delete"
            Later(Refresh);
            return;
        }
        _confirmDelete = "";
        bool wasOpen = id == _charId;
        _lib.Delete(id);
        if (!wasOpen)
        {
            Later(Refresh);
            return;
        }
        var next = _lib.List().FirstOrDefault();
        if (next != null) OpenCharacter(next.Id);
        else NewCharacter();
    }

    void BuildCharactersPage(LinearLayout g)
    {
        AddTo(g, Tx("Every character is kept on this phone. Back one up to a file you can keep, or move to another phone.", Tokens.TextBody, Dim), Tokens.SpaceXs);

        SectionLabel(g, "Back up");
        AddTo(g, Chip("Back up this character to a file", ExportCharacter), Tokens.SpaceS);
        AddTo(g, Chip("Restore a character from a file", ImportCharacter), Tokens.SpaceS);
        AddTo(g, Tx("Restoring adds a new character. It never replaces one you already have. Back up before you uninstall Cothik or install a build signed with a different key, because the saved characters are removed with the app.", Tokens.TextLabel, Dim), Tokens.SpaceXs);

        SectionLabel(g, "Your characters");
        foreach (var s in _lib.List())
        {
            string id = s.Id;
            var card = NewCard();
            AddTo(g, card, Tokens.SpaceS);
            AddTo(card, Tx(s.Name, Tokens.TextTitle, null, true), 0);
            AddTo(card, Tx($"Level {s.Level} {s.ClassName}" + (id == _charId ? ", open now" : ""), Tokens.TextLabel, Dim), Tokens.SpaceXs);
            var row = Row();
            if (id != _charId) AddW(row, Chip("Open", () => OpenCharacter(id)));
            AddW(row, Chip(_confirmDelete == id ? "Tap again to delete" : "Delete", () => DeleteCharacter(id)));
            AddTo(card, row, Tokens.SpaceS);
        }
        AddTo(g, Chip("New character", NewCharacter), Tokens.SpaceM);
    }

    void ExportCharacter()
    {
        Save();
        var intent = new Intent(Intent.ActionCreateDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("application/json");
        intent.PutExtra(Intent.ExtraTitle, CharacterLibrary.ExportFileName(_c));
        StartActivityForResult(intent, RequestExport);
    }

    void ImportCharacter()
    {
        var intent = new Intent(Intent.ActionOpenDocument);
        intent.AddCategory(Intent.CategoryOpenable);
        intent.SetType("*/*");
        StartActivityForResult(intent, RequestImport);
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (resultCode != Result.Ok || data?.Data == null) return;
        if (requestCode != RequestExport && requestCode != RequestImport) return;
        try
        {
            if (requestCode == RequestExport)
            {
                using var stream = ContentResolver?.OpenOutputStream(data.Data);
                if (stream == null) return;
                var bytes = System.Text.Encoding.UTF8.GetBytes(CharacterStore.ToJson(_c));
                stream.Write(bytes, 0, bytes.Length);
                Offer("Backup saved.", () => { });
            }
            else
            {
                using var stream = ContentResolver?.OpenInputStream(data.Data);
                if (stream == null) return;
                using var reader = new StreamReader(stream);
                var id = _lib.Import(reader.ReadToEnd());
                var imported = id == null ? null : _lib.Load(id);
                Offer(imported == null ? "That file is not a Cothik character." : $"Restored {(string.IsNullOrWhiteSpace(imported.Name) ? "a character" : imported.Name)}. Open it from the list.", () => { });
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Java.IO.IOException)
        {
            Offer("Cothik could not read or write that file.", () => { });
        }
        Later(Refresh);
    }
}
