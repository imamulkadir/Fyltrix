using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>Unsaved changes in Settings: they show at once in the main window, are listed, and are kept only by Apply or Save.
/// Closing with changes left asks what to do with them.</summary>
public sealed partial class SettingsWindow
{
    /// <summary>One choice in the window: how it reads now, when it was last applied, and when Settings was opened.</summary>
    private sealed class Tracked
    {
        public required string Label { get; init; }
        public required Func<string> Read { get; init; }
        /// <summary>False for lists, where "from → to" would be unreadable.</summary>
        public bool ShowValues { get; init; }
        public string Applied = "", Opened = "";
        public string Describe(string from, string to) => ShowValues ? $"{Label}: {Text(from)} \u2192 {Text(to)}" : Label + " changed";
        private static string Text(string value) => value.Length == 0 ? "(empty)" : value;
    }

    /// <summary>What is seen in the main window, and so previewed. The rest has no visible effect, or shouldn't start before it is
    /// applied (scripts in previews, updates, archive limits).</summary>
    private static readonly System.Reflection.PropertyInfo[] Previewed = new[]
    {
        nameof(AppSettings.Theme), nameof(AppSettings.Colour), nameof(AppSettings.Density), nameof(AppSettings.ShowExtensions), nameof(AppSettings.ShowHidden),
        nameof(AppSettings.ShowTabIcons), nameof(AppSettings.SidebarIcons), nameof(AppSettings.ShowQuickAccess), nameof(AppSettings.ShowFavourites),
        nameof(AppSettings.ShowRecent), nameof(AppSettings.HiddenQuickAccess), nameof(AppSettings.ViewTileSize), nameof(AppSettings.RememberFolderViews),
        nameof(AppSettings.ShowFileOperationLabels), nameof(AppSettings.ShowSecondaryToolbarLabels), nameof(AppSettings.HiddenToolbarButtons), nameof(AppSettings.ToolbarExtras),
    }.Select(name => typeof(AppSettings).GetProperty(name)!).ToArray();

    private readonly List<Tracked> _tracked = new();
    private readonly List<Func<AppSettings, bool, string?>> _saves;
    private readonly TextBlock _changesText = new() { Foreground = Theme.Brush("Fg2"), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 8, 0, 0) };
    private Dictionary<string, object?> _applied = new();
    private bool _tracking, _previewWaiting, _previewing, _keeping;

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

    private void Track(string label, Func<string> read, bool show = true) => _tracked.Add(new Tracked { Label = label, Read = read, ShowValues = show });
    private void Track(string label, CheckBox box) => Track(label, () => box.IsChecked == true ? "on" : "off");
    private void Track(string label, ComboBox box) => Track(label, () => (box.SelectedItem as ComboBoxItem)?.Content as string ?? "");

    /// <summary>Everything is built and filled in: from here on, a different value is a change.</summary>
    private void TrackChanges()
    {
        Track("Open in IDE list", () => string.Join("\n", _ides.Select(i => $"{i.Id}|{i.Name}|{i.Program}|{i.Arguments}|{i.Enabled}")), show: false);
        foreach (var t in _tracked) t.Opened = t.Applied = t.Read();
        _applied = Previewed.ToDictionary(p => p.Name, p => p.GetValue(_settings));
        AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler((_, _) => OnChanged()));
        AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler((_, _) => OnChanged()));
        AddHandler(Selector.SelectionChangedEvent, new SelectionChangedEventHandler((_, _) => OnChanged()));
        AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler((_, _) => OnChanged()));
        Closing += OnClosing;
        Closed += (_, _) => { if (_previewing) DropPreview(); };
        _tracking = true;
        ShowChanges();
    }

    private void OnChanged()
    {
        if (!_tracking) return;
        ShowChanges();
        if (_previewWaiting || _host?.Show == null) return;
        _previewWaiting = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => { _previewWaiting = false; if (_tracking) Preview(); }); // once for several changes
    }

    private void ShowChanges()
    {
        var (unsaved, applied) = (UnsavedChanges, AppliedChanges);
        ApplyButton.IsEnabled = unsaved.Count > 0;
        _changesText.Text = unsaved.Count > 0 ? $"Not applied yet ({unsaved.Count}): {string.Join("; ", unsaved)}"
            : applied.Count > 0 ? $"Applied: {string.Join("; ", applied)}" : "No changes.";
        _changesText.ToolTip = unsaved.Count > 0 ? string.Join("\n", unsaved) : applied.Count > 0 ? string.Join("\n", applied) : null;
    }

    /// <summary>Shows the choices in the main window. Until they are applied, saving the settings writes the applied values.</summary>
    private void Preview()
    {
        var draft = new AppSettings();
        foreach (var save in _saves) save(draft, false); // a problem (a limit half typed) is reported on Apply
        bool changed = false;
        foreach (var p in Previewed)
        {
            var value = p.GetValue(draft);
            if (Same(value, p.GetValue(_settings))) continue;
            _settings.AppliedValues = _applied;
            p.SetValue(_settings, value);
            changed = _previewing = true;
        }
        if (changed) _host?.Show?.Invoke(false);
    }

    private static bool Same(object? a, object? b) => a is List<string> x && b is List<string> y ? x.SequenceEqual(y) : Equals(a, b);

    private void DropPreview()
    {
        _previewing = false;
        foreach (var p in Previewed) p.SetValue(_settings, _applied[p.Name]);
        _settings.AppliedValues = null;
        _host?.Show?.Invoke(false);
    }

    /// <summary>Apply and Save: checks everything first, then writes it and puts it into effect.</summary>
    private bool Keep(TextBlock problemText)
    {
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
            if (save(_settings, true) is { } problem) { problemText.Text = problem; _settings.AppliedValues = _previewing ? _applied : null; return false; }
        if (!_settings.Save())
        {
            problemText.Text = "Your settings could not be saved. " + _settings.SaveProblem;
            _settings.AppliedValues = _previewing ? _applied : null;
            return false;
        }
        _previewing = false;
        _applied = Previewed.ToDictionary(p => p.Name, p => p.GetValue(_settings));
        foreach (var t in _tracked) t.Applied = t.Read();
        ShowChanges();
        _host?.Show?.Invoke(true);
        return true;
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (e.Cancel || CloseWithoutAsking || !IsLoaded || DialogResult == true) { _tracking = e.Cancel; return; }
        var unsaved = UnsavedChanges;
        if (unsaved.Count > 0)
        {
            var answer = AskAboutChanges != null ? AskAboutChanges(unsaved) : Ask(unsaved);
            if (answer == null || (answer == true && !TrySave())) { e.Cancel = true; return; }
        }
        _tracking = false; // a preview still waiting must not come after the window has closed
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
        var d = new DialogWindow(this, "Unsaved changes", 480);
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
