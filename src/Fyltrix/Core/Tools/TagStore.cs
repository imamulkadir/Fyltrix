using System.Text.Json;

namespace Fyltrix.Core.Tools;

public enum ColorLabel { None, Red, Orange, Yellow, Green, Blue, Purple, Gray }

public sealed class TagEntry
{
    public List<string> Tags { get; set; } = new();
    public ColorLabel Label { get; set; }
}

/// <summary>
/// Tags and colour labels, kept in %AppData%\Fyltrix\tags.json keyed by full path. Files are never modified.
/// Moves and renames done in Fyltrix carry the tags along; items deleted or moved elsewhere can be cleaned up.
/// </summary>
public sealed class TagStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly object _gate = new();
    private Dictionary<string, TagEntry> _entries = new(StringComparer.OrdinalIgnoreCase);
    private string? _loadedFrom;
    /// <summary>The file as it was last read or written here; another running copy may have replaced it since.</summary>
    private (DateTime, long) _seen;

    public static TagStore Shared { get; } = new();
    public event EventHandler? Changed;

    public static string FilePath => Path.Combine(AppSettings.Folder, "tags.json");

    private void EnsureLoaded()
    {
        var path = FilePath;
        if (_loadedFrom == path) return;
        _loadedFrom = path;
        _entries = new Dictionary<string, TagEntry>(StringComparer.OrdinalIgnoreCase);
        Read();
    }

    /// <summary>Reads the file. When that isn't possible, or it is damaged, the entries stay as they are.</summary>
    private void Read()
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                var stamp = Stamp();
                var entries = new Dictionary<string, TagEntry>(StringComparer.OrdinalIgnoreCase);
                if (SharedFile.Read(FilePath) is { } text && JsonSerializer.Deserialize<Dictionary<string, TagEntry>>(text, Json) is { } data)
                    foreach (var (k, v) in data) entries[k] = v;
                (_entries, _seen) = (entries, stamp);
                return;
            }
            catch (JsonException) { return; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { if (attempt == 3) return; Thread.Sleep(30); }
        }
    }

    private static (DateTime, long) Stamp() => new FileInfo(FilePath) is { Exists: true } f ? (f.LastWriteTimeUtc, f.Length) : default;

    /// <summary>Another running copy may have changed the tags: reads them again if the file is different.</summary>
    public void Refresh()
    {
        lock (_gate)
        {
            EnsureLoaded();
            if (Stamp() == _seen) return;
            Read();
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Makes a change to what is in the file now, not to what this copy read earlier, and writes it.</summary>
    private void Change(Func<bool> change)
    {
        lock (_gate)
        {
            EnsureLoaded();
            using var turn = SharedFile.Enter(FilePath);
            Read();
            if (!change()) return;
            try
            {
                SharedFile.Write(FilePath, JsonSerializer.Serialize(_entries, Json));
                _seen = Stamp();
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Whether anything at this path or below it has tags. Asked for every file that is moved or copied, so the file is
    /// only read again when it is different.</summary>
    private bool HasTagsAt(string key)
    {
        lock (_gate)
        {
            EnsureLoaded();
            if (Stamp() != _seen) Read();
            return _entries.Keys.Any(k => IsAt(k, key));
        }
    }

    private static bool IsAt(string key, string place) =>
        key.Equals(place, StringComparison.OrdinalIgnoreCase) || key.StartsWith(place + "\\", StringComparison.OrdinalIgnoreCase);

    private static string Key(string path) => Path.GetFullPath(path).TrimEnd('\\');

    public TagEntry? Get(string path)
    {
        lock (_gate)
        {
            EnsureLoaded();
            return _entries.TryGetValue(Key(path), out var e) ? e : null;
        }
    }

    public void SetLabel(IEnumerable<string> paths, ColorLabel label)
    {
        var keys = paths.Select(Key).ToList();
        Change(() =>
        {
            foreach (var key in keys) Update(key, e => e.Label = label);
            return true;
        });
    }

    public void SetTags(IEnumerable<string> paths, IEnumerable<string> add, IEnumerable<string> remove)
    {
        var addList = Clean(add);
        var removeSet = new HashSet<string>(Clean(remove), StringComparer.OrdinalIgnoreCase);
        var keys = paths.Select(Key).ToList();
        Change(() =>
        {
            foreach (var key in keys)
                Update(key, e =>
                {
                    e.Tags.RemoveAll(t => removeSet.Contains(t));
                    foreach (var t in addList) if (!e.Tags.Contains(t, StringComparer.OrdinalIgnoreCase)) e.Tags.Add(t);
                    e.Tags.Sort(StringComparer.CurrentCultureIgnoreCase);
                });
            return true;
        });
    }

    private static List<string> Clean(IEnumerable<string> tags) =>
        tags.Select(t => t.Trim()).Where(t => t.Length > 0 && t.Length <= 60).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private void Update(string key, Action<TagEntry> change)
    {
        if (!_entries.TryGetValue(key, out var e)) e = new TagEntry();
        change(e);
        if (e.Tags.Count == 0 && e.Label == ColorLabel.None) _entries.Remove(key);
        else _entries[key] = e;
    }

    public List<string> AllTags()
    {
        lock (_gate)
        {
            EnsureLoaded();
            return _entries.Values.SelectMany(e => e.Tags).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(t => t, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
    }

    public List<string> PathsWithTag(string tag)
    {
        lock (_gate)
        {
            EnsureLoaded();
            return _entries.Where(kv => kv.Value.Tags.Contains(tag, StringComparer.OrdinalIgnoreCase)).Select(kv => kv.Key).ToList();
        }
    }

    public List<string> PathsWithLabel(ColorLabel label)
    {
        lock (_gate)
        {
            EnsureLoaded();
            return _entries.Where(kv => kv.Value.Label == label).Select(kv => kv.Key).ToList();
        }
    }

    /// <summary>Follows a rename or move made in Fyltrix (folders take their contents' tags along).</summary>
    public void Move(string from, string to)
    {
        var f = Key(from);
        var t = Key(to);
        if (!HasTagsAt(f)) return;
        Change(() =>
        {
            var moved = _entries.Keys.Where(k => IsAt(k, f)).ToList();
            foreach (var k in moved)
            {
                var e = _entries[k];
                _entries.Remove(k);
                _entries[t + k.Substring(f.Length)] = e;
            }
            return moved.Count > 0;
        });
    }

    /// <summary>Copies tags along with a copy made in Fyltrix.</summary>
    public void Copy(string from, string to)
    {
        var f = Key(from);
        var t = Key(to);
        if (!HasTagsAt(f)) return;
        Change(() =>
        {
            var add = _entries.Where(kv => IsAt(kv.Key, f))
                .Select(kv => (t + kv.Key.Substring(f.Length), new TagEntry { Label = kv.Value.Label, Tags = kv.Value.Tags.ToList() })).ToList();
            foreach (var (k, e) in add) _entries[k] = e;
            return add.Count > 0;
        });
    }

    /// <summary>Drops entries whose files no longer exist. Returns how many were removed.</summary>
    public int RemoveMissing()
    {
        Refresh();
        List<string> keys;
        lock (_gate) keys = _entries.Keys.ToList();
        var gone = keys.Where(k => !File.Exists(k) && !Directory.Exists(k)).ToList(); // may take long on a network: not while others wait
        int removed = 0;
        if (gone.Count > 0) Change(() => (removed = gone.Count(_entries.Remove)) > 0);
        return removed;
    }

    public static string? Color(ColorLabel l) => l switch
    {
        ColorLabel.Red => "#FF6B6B", ColorLabel.Orange => "#FFA94D", ColorLabel.Yellow => "#FFD43B", ColorLabel.Green => "#69DB7C",
        ColorLabel.Blue => "#4DABF7", ColorLabel.Purple => "#B197FC", ColorLabel.Gray => "#ADB5BD", _ => null,
    };
}
