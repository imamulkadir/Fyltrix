using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>Settings → Search: which folders are remembered for instant searches.</summary>
public sealed partial class SettingsPage
{
    internal CheckBox IndexCheck { get; private set; } = null!;
    internal ListBox IndexFolders { get; } = new() { Height = 170 };
    internal TextBlock IndexState { get; private set; } = null!;
    internal Button IndexRemove { get; private set; } = null!;
    internal Button IndexRebuild { get; private set; } = null!;
    /// <summary>Tests: the folder chosen under Add.</summary>
    internal Func<string?>? PickIndexFolderForTest { get; set; }
    internal Action AddIndexFolder { get; private set; } = () => { };

    private void BuildSearchIndex(Panel page, AppSettings s, SettingsHost? host, List<Func<AppSettings, bool, string?>> saves)
    {
        var (added, removed) = (s.SearchIndexAdded.ToList(), s.SearchIndexRemoved.ToList());
        page.Children.Add(Spaced(Dialogs.Heading("Instant search")));
        IndexCheck = Check(page, "Remember the file names in these folders, so that searching them is instant", s => s.SearchIndex);
        var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        var side = new StackPanel { Width = 120, Margin = new Thickness(8, 0, 0, 0) };
        Button Side(string text, Action action)
        {
            var b = Dialogs.Button(text);
            b.Margin = new Thickness(0, 0, 0, 6);
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.Click += (_, _) => action();
            side.Children.Add(b);
            return b;
        }
        void Fill(string? select = null)
        {
            IndexFolders.Items.Clear();
            foreach (var folder in AppSettings.SearchIndexFolders(_settings.Favourites, added, removed))
            {
                var item = new ListBoxItem { Content = new TextBlock { Text = folder, TextTrimming = TextTrimming.CharacterEllipsis }, ToolTip = folder, Tag = folder };
                AutomationProperties.SetName(item, folder);
                IndexFolders.Items.Add(item);
                if (string.Equals(folder, select, StringComparison.OrdinalIgnoreCase)) IndexFolders.SelectedItem = item;
            }
            ShowState();
        }
        string? Selected() => (IndexFolders.SelectedItem as ListBoxItem)?.Tag as string;
        AddIndexFolder = () =>
        {
            string? folder;
            if (PickIndexFolderForTest != null) folder = PickIndexFolderForTest();
            else
            {
                var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Add a folder to instant search" };
                folder = dialog.ShowDialog(_owner) == true ? dialog.FolderName : null;
            }
            if (folder == null) return;
            removed.RemoveAll(f => string.Equals(f, folder, StringComparison.OrdinalIgnoreCase));
            if (!AppSettings.SearchIndexFolders(_settings.Favourites, added, removed).Contains(folder, StringComparer.OrdinalIgnoreCase)) added.Add(folder);
            Fill(folder);
            OnChanged();
        };
        Side("Add…", () => AddIndexFolder());
        IndexRemove = Side("Remove", () =>
        {
            if (Selected() is not { } folder) return;
            if (added.RemoveAll(f => string.Equals(f, folder, StringComparison.OrdinalIgnoreCase)) == 0 || AppSettings.SearchIndexFolders(_settings.Favourites, added, removed).Contains(folder, StringComparer.OrdinalIgnoreCase)) removed.Add(folder);
            Fill();
            OnChanged();
        });
        IndexRebuild = Side("Read again", () => host?.RebuildIndex?.Invoke());
        DockPanel.SetDock(side, Dock.Right);
        row.Children.Add(side);
        row.Children.Add(IndexFolders);
        AutomationProperties.SetName(IndexFolders, "Folders for instant search");
        ScrollViewer.SetHorizontalScrollBarVisibility(IndexFolders, ScrollBarVisibility.Disabled);
        page.Children.Add(row);
        IndexState = Dialogs.Note("");
        page.Children.Add(IndexState);
        page.Children.Add(Dialogs.Note("Your own folders and favourites are there from the start; subfolders belong to them. Only names are remembered, only on this computer. " +
                                       "Switched off, they are deleted. Everywhere else, searching works as always."));

        void ShowState()
        {
            if (!Dispatcher.CheckAccess()) { _ = Dispatcher.InvokeAsync(ShowState); return; }
            var state = host?.ReadIndexStatus?.Invoke();
            IndexState.Text = state == null ? IndexCheck.IsChecked == true ? "Not read yet." : "Off."
                : (state.Reading ? $"Reading… {state.Names:N0} names so far." : $"Up to date: {state.Names:N0} names.")
                  + string.Concat(state.Left.Select(l => $"\nLeft out, {l.Reason}: {l.Folder}"));
            IndexRebuild.IsEnabled = state is { Reading: false };
            IndexRemove.IsEnabled = Selected() != null;
        }
        IndexFolders.SelectionChanged += (_, _) => IndexRemove.IsEnabled = Selected() != null;
        IndexCheck.Checked += (_, _) => ShowState();
        IndexCheck.Unchecked += (_, _) => ShowState();
        host?.SubscribeIndex?.Invoke(ShowState);
        Closed += () => host?.UnsubscribeIndex?.Invoke(ShowState);
        static string Text(IEnumerable<string> added, IEnumerable<string> removed) => string.Join("\n", added) + "\n-\n" + string.Join("\n", removed);
        Track("Folders for instant search", () => Text(added, removed), show: false, from: s => Text(s.SearchIndexAdded, s.SearchIndexRemoved),
            set: s => { (added, removed) = (s.SearchIndexAdded.ToList(), s.SearchIndexRemoved.ToList()); Fill(); });
        saves.Add((s, _) =>
        {
            s.SearchIndex = IndexCheck.IsChecked == true;
            (s.SearchIndexAdded, s.SearchIndexRemoved) = (added.ToList(), removed.ToList());
            return null;
        });
        Fill();
    }
}
