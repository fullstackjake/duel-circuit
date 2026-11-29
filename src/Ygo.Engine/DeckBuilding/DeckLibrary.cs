using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Ygo.Engine.DeckBuilding
{
    /// <summary>
    /// All decks the game knows: the built-in ones (read-only) and the player's own in mods/decks (editable).
    /// A player deck with the same name as a built-in one replaces it, so editing a built-in deck saves a copy.
    /// </summary>
    public sealed class DeckLibrary
    {
        private readonly string _builtIn;
        private readonly string _own;
        private readonly Dictionary<string, string> _paths = new Dictionary<string, string>();
        private readonly HashSet<string> _ownNames = new HashSet<string>();
        private readonly HashSet<string> _campaignNames = new HashSet<string>();

        public DeckLibrary(string builtInFolder, string ownFolder)
        {
            _builtIn = builtInFolder;
            _own = ownFolder;
            Directory.CreateDirectory(_own);
            Refresh();
        }

        public string OwnFolder => _own;

        public IReadOnlyList<string> Names => _paths.Keys.OrderBy(n => n).ToList();

        public void Refresh()
        {
            _paths.Clear();
            _ownNames.Clear();
            _campaignNames.Clear();
            foreach (var folder in new[] { _builtIn, _own }) // own decks last, so they win on a name clash
            {
                if (!Directory.Exists(folder)) continue;
                // Built-in decks may sit in subfolders (decks/history); a deck's name is its file name.
                foreach (var file in Directory.GetFiles(folder, "*.ydk", folder == _builtIn ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly))
                {
                    var name = Path.GetFileNameWithoutExtension(file);
                    _paths[name] = file;
                    if (folder == _own)
                    {
                        _ownNames.Add(name);
                        if (IsCampaignFile(file)) _campaignNames.Add(name);
                    }
                }
            }
        }

        /// <summary>The structure decks sold in the campaign's Card Shop (built-in decks/structure).</summary>
        public IReadOnlyList<string> StructureNames =>
            _paths.Where(p => Path.GetFileName(Path.GetDirectoryName(p.Value)) == "structure" && !_ownNames.Contains(p.Key))
                .Select(p => p.Key).OrderBy(n => n).ToList();

        public bool Contains(string name) => _paths.ContainsKey(name);

        /// <summary>True if the deck is the player's own (saved in mods/decks), so it can be deleted.</summary>
        public bool IsOwn(string name) => _ownNames.Contains(name);

        /// <summary>A deck you built in the campaign (from your collection). Anyone can play it; only the campaign edits it.</summary>
        public bool IsCampaign(string name) => _campaignNames.Contains(name);

        public IReadOnlyList<string> CampaignNames => _campaignNames.OrderBy(n => n).ToList();

        private static bool IsCampaignFile(string path)
        {
            foreach (var line in File.ReadLines(path))
            {
                if (line.StartsWith("#campaign")) return true;
                if (line.StartsWith("#main")) return false;
            }
            return false;
        }

        public Deck Load(string name) => Deck.LoadYdk(_paths[name]);

        /// <summary>Saves to mods/decks/&lt;name&gt;.ydk (a built-in deck of the same name is then replaced in the game).</summary>
        public void Save(Deck deck)
        {
            var path = Path.Combine(_own, SafeName(deck.Name) + ".ydk");
            File.WriteAllText(path, DeckCodes.ToYdk(deck));
            Refresh();
        }

        /// <summary>Deletes one of the player's own decks. Built-in decks can't be deleted.</summary>
        public bool Delete(string name)
        {
            if (!IsOwn(name)) return false;
            File.Delete(_paths[name]);
            Refresh();
            return true;
        }

        /// <summary>The existing deck name equal to this one ignoring case ("My Deck" vs "my deck"), or null. The name is
        /// compared as it would be saved (<see cref="SafeName"/>).</summary>
        public string? Clash(string name)
        {
            var safe = SafeName(name);
            return _paths.Keys.Where(n => string.Equals(n, safe, System.StringComparison.OrdinalIgnoreCase))
                .OrderBy(n => n == safe ? 0 : 1).ThenBy(n => n, System.StringComparer.Ordinal).FirstOrDefault();
        }

        /// <summary>
        /// Renames an own deck's file (keeps its #campaign line and contents: the file is moved, not rewritten). False with a
        /// reason when: it's built-in, it doesn't exist, the new name is empty, the same, or clashes (ignoring case) with
        /// another deck. A rename that only changes case ("my deck" to "My Deck") works on a case-insensitive file system
        /// too (it moves through a temporary name). On success <paramref name="finalName"/> is the SafeName saved under.
        /// </summary>
        public bool Rename(string oldName, string newName, out string finalName, out string error)
        {
            finalName = oldName;
            error = "";
            if (!_paths.ContainsKey(oldName)) { error = $"There's no deck called {oldName}."; return false; }
            if (!IsOwn(oldName)) { error = $"{oldName} is a built-in deck: save a copy under a new name instead."; return false; }
            if (string.IsNullOrWhiteSpace(newName)) { error = "Type a name for the deck."; return false; }
            var safe = SafeName(newName);
            if (safe == oldName) { error = $"The deck is already called {oldName}."; return false; }
            var other = _paths.Keys.FirstOrDefault(n => n != oldName && string.Equals(n, safe, System.StringComparison.OrdinalIgnoreCase));
            if (other != null) { error = $"There's already a deck called {other}."; return false; }
            var from = _paths[oldName];
            var to = Path.Combine(_own, safe + ".ydk");
            bool IoFailure(System.Exception e) => e is IOException || e is System.UnauthorizedAccessException;
            if (string.Equals(safe, oldName, System.StringComparison.OrdinalIgnoreCase))
            {
                // Only the case changes: on macOS / Windows both names are one file, so go through a temporary name. If the
                // second move fails, the file goes back under its old name.
                var temp = Path.Combine(_own, $".rename-{System.Guid.NewGuid():N}.tmp");
                try { File.Move(from, temp); }
                catch (System.Exception e) when (IoFailure(e)) { error = $"Couldn't rename {oldName}: the decks folder refused the move."; return false; }
                try { File.Move(temp, to); }
                catch (System.Exception e) when (IoFailure(e))
                {
                    try { File.Move(temp, from); }
                    catch (System.Exception back) when (IoFailure(back)) { }
                    Refresh();
                    error = $"Couldn't rename {oldName}: the decks folder refused the move.";
                    return false;
                }
            }
            else
            {
                if (File.Exists(to)) { error = $"There's already a deck called {safe}."; return false; }
                try { File.Move(from, to); }
                catch (System.Exception e) when (IoFailure(e)) { error = $"Couldn't rename {oldName}: the decks folder refused the move."; return false; }
            }
            Refresh();
            finalName = safe;
            return true;
        }

        /// <summary>The longest deck name the editor lets you type (<see cref="SafeName"/> itself never shortens a name, so an
        /// old long-named deck still saves in place).</summary>
        public const int MaxNameLength = 64;

        /// <summary>A deck name that is safe as a file name.</summary>
        public static string SafeName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var clean = new string(name.Trim().Select(c => invalid.Contains(c) || c == '/' || c == '\\' ? '-' : c).ToArray());
            return clean.Length == 0 ? "new deck" : clean;
        }
    }
}
