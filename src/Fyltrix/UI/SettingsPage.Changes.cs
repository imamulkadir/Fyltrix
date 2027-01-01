using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>Unsaved changes in Settings: they show at once in the main window, are listed, and are kept only by Apply or Save.
/// Closing with changes left asks what to do with them.</summary>
public sealed partial class SettingsPage
{
    /// <summary>One choice in the window: how it reads now, when it was last applied, and when Settings was opened.</summary>
    private sealed class Tracked
    {
        public required string Label { get; init; }
        public required Func<string> Read { get; init; }
        /// <summary>False for lists, where "from → to" would be unreadable.</summary>
        public bool ShowValues { get; init; }
        /// <summary>The same text for the value in some settings, and how to show it; null for what can only change here.</summary>
        public Func<AppSettings, string>? From { get; init; }
        public Action<AppSettings>? Set { get; init; }
        public string? Page { get; init; }
        /// <summary>"Reset this category" leaves it alone.</summary>
        public bool KeptOnReset { get; init; }
        public string Applied = "", Opened = "";
        public string Describe(string from, string to) => ShowValues ? $"{Label}: {Text(from)} \u2192 {Text(to)}" : Label + " changed";
        private static string Text(string value) => value.Length == 0 ? "(empty)" : value;
    }

    /// <summary>What is seen in the main window, and so previewed. The rest has no visible effect, or shouldn't start before it is
    /// applied (scripts in previews, updates, archive limits).</summary>
    private static readonly System.Reflection.PropertyInfo[] Previewed = new[]
    {
        nameof(AppSettings.Theme), nameof(AppSettings.Colour), nameof(AppSettings.Density), nameof(AppSettings.TextSize), nameof(AppSettings.SidebarCollapsed), nameof(AppSettings.ShowExtensions), nameof(AppSettings.ShowHidden),
        nameof(AppSettings.ShowTabIcons), nameof(AppSettings.SidebarIcons), nameof(AppSettings.DriveLook), nameof(AppSettings.FolderIcons), nameof(AppSettings.ShowQuickAccess), nameof(AppSettings.ShowFavourites),
        nameof(AppSettings.ShowRecent), nameof(AppSettings.HiddenQuickAccess), nameof(AppSettings.ViewTileSize), nameof(AppSettings.RememberFolderViews),
        nameof(AppSettings.ShowFileOperationLabels), nameof(AppSettings.ShowSecondaryToolbarLabels), nameof(AppSettings.HiddenToolbarButtons), nameof(AppSettings.ToolbarExtras),
    }.Select(name => typeof(AppSettings).GetProperty(name)!).ToArray();

    private readonly List<Tracked> _tracked = new();
    private readonly List<Func<AppSettings, bool, string?>> _saves;
    private readonly TextBlock _changesText = new() { Foreground = Theme.Brush("Fg2"), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 8, 0, 0) };
    /// <summary>The applied values of what is previewed (<see cref="AppSettings.AppliedValues"/>).</summary>
    private readonly Dictionary<string, object?> _held = new();
    private TextBlock? _problem;
    private bool _tracking, _previewWaiting, _keeping, _syncing;

    internal Button ApplyButton { get; }
    /// <summary>Closes without the question about unsaved changes, which are then dropped.</summary>
    internal bool CloseWithoutAsking { get; set; }
    /// <summary>Asks what to do with these changes: true saves, false discards, null keeps Settings open (tests answer it themselves).</summary>
    internal Func<IReadOnlyList<string>, bool?>? AskAboutChanges { get; set; }

    /// <summary>Changes that haven't been applied, as text ("Theme: Dark → Light").</summary>
    internal IReadOnlyList<string> UnsavedChanges =>
        _tracked.Select(t => (t, now: t.Read())).Where(x => x.now != x.t.Applied).Select(x => x.t.Describe(x.t.Applied, x.now)).ToList();

    /// <summary>What was applied since Settings was opened.</summary>
    internal IReadOnlyList<string> AppliedChanges => _tracked.Where(t => t.Applied != t.Opened).Select(t => t.Describe(t.Opened, t.Applied)).ToList();

    internal string ChangesText => _changesText.Text;
    /// <summary>Tests: the problem and the list of changes above the buttons.</summary>
    internal IEnumerable<string> Texts => ((Panel)_changesText.Parent).Children.OfType<TextBlock>().Select(b => b.Text);

    private void Track(string label, Func<string> read, bool show = true, Func<AppSettings, string>? from = null, Action<AppSettings>? set = null, bool keptOnReset = false) =>
        _tracked.Add(new Tracked { Label = label, Read = read, ShowValues = show, From = from, Set = set, KeptOnReset = keptOnReset, Page = _pages.LastOrDefault().Name });
    private void Track(string label, Func<string> read, Func<AppSettings, string> from, Action<string> set) => Track(label, read, true, from, s => set(from(s)));
    private void Track(string label, TextBox box, Func<AppSettings, string> from) => Track(label, () => box.Text.Trim(), from, v => box.Text = v);
    private void Track(string label, CheckBox box, Func<AppSettings, bool>? from = null) => Track(label, () => OnOff(box.IsChecked == true), true,
        from == null ? null : s => OnOff(from(s)), from == null ? null : s => box.IsChecked = from(s));
    private void Track<T>(string label, Selector box, Func<AppSettings, T> from)
    {
        // a value that isn't offered reads as the first choice, as when the page is built
        ListBoxItem Item(AppSettings s) => box.Items.OfType<ListBoxItem>().FirstOrDefault(i => Equals(i.Tag, from(s))) ?? (ListBoxItem)box.Items[0];
        static string Text(object? item) => (item as ChoiceCard)?.Label ?? (item as ListBoxItem)?.Content as string ?? "";
        Track(label, () => Text(box.SelectedItem), true, s => Text(Item(s)), s => box.SelectedItem = Item(s));
    }
    private static string OnOff(bool on) => on ? "on" : "off";

    /// <summary>Everything is built and filled in: from here on, a different value is a change.</summary>
    private void TrackChanges()
    {
        Track("Open in IDE list", () => IdeText(_ides), show: false);
        (_idesApplied, _idesFrom) = (_ides.Select(i => i.Clone()).ToList(), _settings.Ides);
        foreach (var t in _tracked) t.Opened = t.Applied = t.Read();
        AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler((_, _) => OnChanged()));
        AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler((_, _) => OnChanged()));
        AddHandler(Selector.SelectionChangedEvent, new SelectionChangedEventHandler((_, _) => OnChanged()));
        AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) => OnChanged()));
        _tracking = true;
        ShowChanges();
    }

    private static string IdeText(IEnumerable<IdeEntry> ides) => string.Join("\n", ides.Select(i => $"{i.Id}|{i.Name}|{i.Program}|{i.Arguments}|{i.Enabled}"));

    /// <summary>The IDE list as last applied, and the list in the settings it stands for.</summary>
    private List<IdeEntry> _idesApplied = new(), _idesFrom = new();

    /// <summary>Another running copy changed the IDE list: what was changed here is put on top of it.</summary>
    private void SyncIdes()
    {
        if (ReferenceEquals(_settings.Ides, _idesFrom)) return;
        _idesFrom = _settings.Ides;
        static JsonNode? Json(List<IdeEntry> list) => JsonSerializer.SerializeToNode(list);
        var now = IdeCatalog.Merge(_settings.Ides, IdeCatalog.DetectedWait());
        var both = SettingsMerge.Merge(Json(_idesApplied), Json(_ides), Json(now)).Deserialize<List<IdeEntry>>()!;
        _idesApplied = now;
        var t = _tracked.Single(t => t.Label == "Open in IDE list");
        if (t.Opened == t.Applied) t.Opened = IdeText(now);
        t.Applied = IdeText(now);
        if (IdeText(both) == IdeText(_ides)) return;
        _ides.Clear();
        _ides.AddRange(both);
        RefreshIdes();
    }

    /// <summary>Settings can also change outside this page while it is open (Ctrl+H, the View menu, "Scripts on" in a preview, or in
    /// another running copy). What the user hasn't touched here follows; a change of theirs stays, against the new value.</summary>
    internal void Sync()
    {
        if (!_tracking || _syncing) return;
        _syncing = true;
        try
        {
            SyncIdes();
            var applied = _settings.WithAppliedValues();
            foreach (var t in _tracked)
            {
                if (t.From?.Invoke(applied) is not { } now || now == t.Applied) continue;
                bool untouched = t.Read() == t.Applied;
                if (t.Opened == t.Applied) t.Opened = now; // not something this page applied
                t.Applied = now;
                if (untouched) t.Set!(applied);
            }
        }
        finally { _syncing = false; }
        ShowChanges();
    }

    /// <summary>The user collapsed or opened the sidebar with its own button, which applies at once: also over a choice made here.</summary>
    internal void SidebarToggled()
    {
        if (!_tracking) return;
        if (_held.Remove(nameof(AppSettings.SidebarCollapsed)) && _held.Count == 0) _settings.AppliedValues = null;
        _syncing = true;
        try { SidebarWidthChoice.Choose(_settings.SidebarCollapsed); } finally { _syncing = false; }
        var width = _tracked.Single(t => t.Label == "Sidebar width");
        if (width.Opened == width.Applied) width.Opened = width.Read();
        width.Applied = width.Read();
        ShowChanges();
    }

    /// <summary>"Reset this category": shows the defaults, to be applied like any other change.</summary>
    internal void ResetPage(string page)
    {
        var defaults = ApplicationDefaults.Create();
        foreach (var t in _tracked.Where(t => t.Page == page && !t.KeptOnReset)) t.Set?.Invoke(defaults);
    }

    private void OnChanged()
    {
        if (!_tracking || _syncing) return;
        ShowChanges();
        if (_previewWaiting || _host?.Show == null) return;
        _previewWaiting = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { _previewWaiting = false; if (_tracking) Preview(); }); // once for several changes
    }

    private void ShowChanges()
    {
        var (unsaved, applied) = (UnsavedChanges, AppliedChanges);
        ApplyButton.IsEnabled = unsaved.Count > 0;
        var before = _changesText.Text;
        _changesText.Text = unsaved.Count > 0 ? $"Not applied yet ({unsaved.Count}): {string.Join("; ", unsaved)}"
            : applied.Count > 0 ? $"Applied: {string.Join("; ", applied)}" : "No changes.";
        if (_problem != null && _changesText.Text != before) _problem.Text = ""; // it was about the value before
        _changesText.ToolTip = unsaved.Count > 0 ? string.Join("\n", unsaved) : applied.Count > 0 ? string.Join("\n", applied) : null;
    }

    /// <summary>Shows the choices in the main window. Until they are applied, saving the settings writes the applied values.</summary>
    private void Preview()
    {
        Sync();
        var draft = new AppSettings();
        foreach (var save in _saves) save(draft, false); // a problem (a limit half typed) is reported on Apply
        bool changed = false;
        foreach (var p in Previewed)
        {
            var shown = p.GetValue(_settings);
            var applied = _held.TryGetValue(p.Name, out var held) ? held : shown;
            var wanted = p.GetValue(draft);
            if (Same(wanted, applied)) { wanted = applied; _held.Remove(p.Name); }
            else _held[p.Name] = applied;
            if (Same(wanted, shown)) continue;
            p.SetValue(_settings, wanted);
            changed = true;
        }
        _settings.AppliedValues = _held.Count > 0 ? _held : null;
        if (changed) _host?.Show?.Invoke(false);
    }

    private static bool Same(object? a, object? b) => a is List<string> x && b is List<string> y ? x.SequenceEqual(y) : Equals(a, b);

    private void DropPreview()
    {
        if (_held.Count == 0) return;
        foreach (var p in Previewed) if (_held.TryGetValue(p.Name, out var applied)) p.SetValue(_settings, applied);
        _held.Clear();
        _settings.AppliedValues = null;
        _host?.Show?.Invoke(false);
    }

    /// <summary>Apply and Save: checks everything first, then writes it and puts it into effect.</summary>
    private bool Keep(TextBlock problemText)
    {
        Sync();
        problemText.Text = "";
        _keeping = true; // a problem may switch to its page
        try
        {
            foreach (var save in _saves)
                if (save(new AppSettings(), false) is { } problem) { problemText.Text = problem; return false; }
        }
        finally { _keeping = false; }
        _settings.AppliedValues = null;
        foreach (var save in _saves)
            if (save(_settings, true) is { } problem) return Failed(problem);
        if (!_settings.Save()) return Failed("Your settings could not be saved. " + _settings.SaveProblem);
        _held.Clear();
        (_idesApplied, _idesFrom) = (_ides.Select(i => i.Clone()).ToList(), _settings.Ides);
        var changes = UnsavedChanges;
        foreach (var t in _tracked) t.Applied = t.Read();
        ShowChanges();
        _host?.Show?.Invoke(true);
        _host?.Status?.Invoke(changes.Count > 0 ? "Settings applied: " + string.Join("; ", changes) : "Settings saved.");
        return true;

        bool Failed(string problem)
        {
            problemText.Text = problem;
            _settings.AppliedValues = _held.Count > 0 ? _held : null;
            return false;
        }
    }

    /// <summary>The page has closed; its tab goes with it.</summary>
    internal event Action? Closed;
    internal bool IsOpen { get; private set; } = true;

    /// <summary>Closes Settings, after asking about unsaved changes. False when it stays open.</summary>
    internal bool Close()
    {
        if (!IsOpen) return true;
        if (!CloseWithoutAsking && IsLoaded && UnsavedChanges is { Count: > 0 } unsaved)
        {
            var answer = AskAboutChanges != null ? AskAboutChanges(unsaved) : Ask(unsaved);
            if (answer == null || (answer == true && !TrySave())) return false;
            if (!IsOpen) return true; // closed while the question was shown
        }
        IsOpen = _tracking = false; // a preview still waiting must not come after this
        DropPreview();
        Closed?.Invoke();
        return true;
    }

    private bool? Ask(IReadOnlyList<string> unsaved)
    {
        if (Dialogs.MessageForTest is { } test) { test("Unsaved changes", string.Join("\n", unsaved)); return false; }
        bool? answer = null;
        var d = UnsavedDialog(unsaved, a => answer = a);
        d.ShowDialog();
        return answer;
    }

    /// <summary>"Save your changes?", with the changes left and those already applied.</summary>
    internal DialogWindow UnsavedDialog(IReadOnlyList<string> unsaved, Action<bool?> answer)
    {
        var d = new DialogWindow(_owner, "Unsaved changes", 480);
        void List(string heading, IReadOnlyList<string> items)
        {
            d.AddContent(Dialogs.Heading(heading));
            const int most = 12;
            var lines = items.Take(most).Select(i => "\u2022 " + i).ToList();
            if (items.Count > most) lines.Add($"and {items.Count - most} more");
            d.AddContent(Dialogs.Note(string.Join("\n", lines)));
        }
        List(unsaved.Count == 1 ? "Save this change?" : $"Save these {unsaved.Count} changes?", unsaved);
        if (AppliedChanges is { Count: > 0 } applied) List("Already applied", applied);
        d.AddButton("Save", () => { answer(true); d.Close(); }, primary: true);
        d.AddButton("Discard", () => { answer(false); d.Close(); });
        d.AddButton("Keep editing", () => { }, cancel: true);
        return d;
    }
}
