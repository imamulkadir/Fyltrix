using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Fyltrix.Core;
using Fyltrix.UI;
using ThemeMode = Fyltrix.Core.ThemeMode;

namespace Fyltrix.Tests;

/// <summary>The right-click menu is grouped, and no command may get lost by that.</summary>
[Collection("UI")]
public class MenuInventoryTests
{
    /// <summary>Every command of every menu, written by <see cref="MenuInventory"/> from the code before the menu was grouped
    /// (8569589). A command may be added here with a new feature; one that disappears is a mistake.</summary>
    private static readonly string[] Before =
    {
        "background: copy-folder-path duplicates-here favourite-add-folder folder-sizes new*23 new-folder open-command-prompt open-explorer open-powershell properties refresh search-here show-hidden undo!",
        "text file: checksums compress-options compress-quick copy-path custom-actions*1 delete-permanently icon:copy icon:cut icon:delete icon:rename label*8 open open-with properties quick-view send-to-desktop share show-in-explorer tags",
        "downloaded file: checksums compress-options compress-quick copy-path custom-actions*1 delete-permanently icon:copy icon:cut icon:delete icon:rename label*8 open open-with properties quick-view send-to-desktop share show-in-explorer tags unblock",
        "program: checksums compress-options compress-quick copy-path custom-actions*1 delete-permanently icon:copy icon:cut icon:delete icon:rename label*8 open open-with properties quick-view run-as-administrator send-to-desktop share show-in-explorer tags",
        "picture: checksums compress-options compress-quick convert copy-path custom-actions*1 delete-permanently icon:copy icon:cut icon:delete icon:rename images-to-pdf label*8 open open-with properties quick-view send-to-desktop share show-in-explorer tags",
        "pdf: checksums compress-options compress-quick copy-path custom-actions*1 delete-permanently icon:copy icon:cut icon:delete icon:rename label*8 open open-with pdf-tools properties quick-view send-to-desktop share show-in-explorer tags",
        "video: checksums compress-options compress-quick convert copy-path custom-actions*1 delete-permanently icon:copy icon:cut icon:delete icon:rename label*8 open open-with properties quick-view send-to-desktop share show-in-explorer tags",
        "zip: archive-browse checksums compress-options compress-quick copy-path custom-actions*1 delete-permanently extract-here extract-to extract-to-named icon:copy icon:cut icon:delete icon:rename label*8 open open-default-app open-with properties quick-view send-to-desktop share show-in-explorer tags",
        "two zips: batch-rename checksums compare! compress-options compress-quick copy-path custom-actions*1 delete-permanently extract-each icon:copy icon:cut icon:delete icon:rename label*8 open properties quick-view! send-to-desktop share show-in-explorer tags",
        "two files: batch-rename checksums compare compress-options compress-quick copy-path custom-actions*1 delete-permanently icon:copy icon:cut icon:delete icon:rename label*8 open properties quick-view! send-to-desktop share show-in-explorer tags",
        "two pdfs: batch-rename checksums compare compress-options compress-quick copy-path custom-actions*1 delete-permanently icon:copy icon:cut icon:delete icon:rename label*8 open pdf-merge properties quick-view! send-to-desktop share show-in-explorer tags",
        "two pictures: batch-rename checksums compare compress-options compress-quick convert copy-path custom-actions*1 delete-permanently icon:copy icon:cut icon:delete icon:rename images-to-pdf label*8 open properties quick-view! send-to-desktop share show-in-explorer tags",
        "three files: batch-rename checksums compress-options compress-quick copy-path custom-actions*1 delete-permanently icon:copy icon:cut icon:delete icon:rename images-to-pdf label*8 open properties quick-view! send-to-desktop share show-in-explorer tags",
        "folder: compress-options compress-quick copy-path delete-permanently duplicates-in favourite-add folder-icon*20 folder-sizes icon:copy icon:cut icon:delete icon:rename label*8 open open-command-prompt open-new-tab open-powershell properties send-to-desktop share show-in-explorer tags",
        "two folders: batch-rename compare-folders compress-options compress-quick copy-path delete-permanently duplicates-in favourite-add folder-icon*20 icon:copy icon:cut icon:delete icon:rename label*8 open properties send-to-desktop share show-in-explorer tags",
        "file and folder: batch-rename checksums compress-options compress-quick copy-path delete-permanently icon:copy icon:cut icon:delete icon:rename label*8 open properties quick-view! send-to-desktop share show-in-explorer tags",
        "in a zip, background: archive-close copy-archive-path extract-all-here extract-all-to refresh",
        "in a zip, file: copy copy-path extract-to extract-to-folder open quick-view",
        "in a zip, folder: copy copy-path extract-to extract-to-folder open open-new-tab",
        "this pc, background: new! new-folder! refresh show-hidden undo!",
        "drive: copy-path favourite-add open open-command-prompt open-new-tab open-powershell properties",
        "search result: checksums copy-path custom-actions*1 delete-permanently icon:copy icon:cut icon:delete icon:rename label*8 open open-location open-with properties quick-view send-to-desktop share show-in-explorer tags",
    };

    [Fact]
    public void Every_command_is_still_there_for_every_selection_and_as_available_as_before()
    {
        using var t = new TempDir();
        Sta.Run(() =>
        {
            int most = 0;
            var now = MenuInventory.Collect(t, (name, menu) =>
            {
                int entries = menu.Items.OfType<MenuItem>().Count(i => i.Header is string);
                most = Math.Max(most, entries);
                foreach (var list in MainWindowUiTests.AllItems(menu).Cast<ItemsControl>().Append(menu))
                {
                    if (list.Items.Count == 0) continue;
                    Assert.False(list.Items[0] is Separator || list.Items[^1] is Separator, name + ": a line at the edge");
                    for (int i = 1; i < list.Items.Count; i++) Assert.False(list.Items[i] is Separator && list.Items[i - 1] is Separator, name + ": two lines");
                }
                Assert.DoesNotContain(MainWindowUiTests.AllItems(menu), i => MenuGroup.IsGroup(i) && i.Items.Count < 2);
            });
            Assert.Equal(Before.Length, now.Count);
            // all differences at once: another computer may have more than one
            var wrong = Before.Zip(now).Where(x => x.First != x.Second).Select(x => $"was {x.First}\nis  {x.Second}").ToList();
            Assert.True(wrong.Count == 0, string.Join("\n\n", wrong));
            Assert.InRange(most, 8, 13); // it was up to 17; 13 for a ZIP where Windows offers "Run as administrator" for it
        });
    }

    [Fact]
    public void Each_action_hidden_in_Settings_is_hidden_wherever_it_stands_and_nothing_else()
    {
        using var t = new TempDir();
        Sta.Run(() =>
        {
            static HashSet<string> Set(string line) => line[(line.IndexOf(": ", StringComparison.Ordinal) + 2)..].Split(' ').ToHashSet();
            // what is in the Compress/Archive submenu is hidden with that submenu, not one by one: as before
            var wrong = new List<string>();
            var inArchive = new[] { "extract-here", "extract-to-named", "extract-each", "archive-browse", "compress-quick", "compress-options" };
            foreach (var actions in ContextMenuActions.All.Chunk(3)) // three at a time, from different places
            {
                var hidden = actions.Select(a => a.Id).ToList();
                var ids = actions.SelectMany(a => a.Commands).ToHashSet();
                var now = MenuInventory.Collect(t, configure: s => s.HiddenMenuActions = hidden);
                foreach (var (before, after) in Before.Zip(now))
                {
                    bool Hides(string entry)
                    {
                        var id = entry.TrimEnd('!').Replace("icon:", "").Split('*')[0];
                        if (inArchive.Contains(id)) return ids.Contains("archive-menu");
                        if (id == "extract-to" && before.StartsWith("zip:", StringComparison.Ordinal)) return ids.Contains("archive-menu");
                        return ids.Contains(id);
                    }
                    var expected = Set(before).Where(e => !Hides(e)).Order().ToList();
                    if (!expected.SequenceEqual(Set(after).Order())) wrong.Add($"hidden {string.Join(", ", hidden)}; {before.Split(':')[0]}\nexpected {string.Join(" ", expected)}\nis       {string.Join(" ", Set(after).Order())}");
                }
            }
            Assert.True(wrong.Count == 0, string.Join("\n\n", wrong));
        });
    }

    [Fact]
    public void A_single_entry_takes_the_place_of_its_group_with_a_full_caption()
    {
        Sta.Run(() =>
        {
            var menu = new ContextMenu();
            menu.Items.Add(Theme.MenuItem("Open", null, () => { }).Id("open"));
            menu.Items.Add(new Separator());
            menu.Items.Add(MenuGroup.Create("Open in", "", "group-open-in", Theme.MenuItem("Terminal", null, () => { }).Id("open-terminal").Alone("Open terminal here"), null, new Separator(),
                Theme.MenuItem("Git Bash", null, () => { }).Id("open-git-bash").Alone("Open Git Bash here")));
            menu.Items.Add(MenuGroup.Create("Tools", "", "group-tools", Theme.MenuItem("Checksums…", null, () => { }).Id("checksums")));
            MenuGroup.Settle(menu, new HashSet<string> { "gitbash", "checksums" });
            Assert.Equal(new[] { "Open", "-", "Open terminal here" }, menu.Items.Cast<object>().Select(i => i is MenuItem m ? (string)m.Header : "-"));
        });
    }

    [Theory]
    [InlineData(ThemeMode.Dark, TextSize.Normal)]
    [InlineData(ThemeMode.Light, TextSize.Large)]
    public void Submenus_open_with_the_mouse_and_the_keyboard_without_running_anything(ThemeMode mode, TextSize text)
    {
        using var t = new TempDir();
        Sta.Run(() =>
        {
            Theme.Change(Application.Current, mode, ThemeColour.Blue, Density.Compact, text);
            try
            {
                MenuInventory.Collect(t, (name, menu) =>
                {
                    if (name is not ("text file" or "folder" or "background" or "picture")) return;
                    int clicked = 0;
                    menu.AddHandler(MenuItem.ClickEvent, new RoutedEventHandler((_, _) => clicked++), true);
                    menu.PlacementTarget = Application.Current.Windows.OfType<MainWindow>().First();
                    menu.IsOpen = true;
                    Sta.DoEvents(80);
                    Sta.Render(menu, $"menu-{mode}-{name}");
                    foreach (var group in menu.Items.OfType<MenuItem>().Where(i => MenuGroup.IsGroup(i)))
                    {
                        group.Focus();
                        group.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(group)!, 0, Key.Right) { RoutedEvent = Keyboard.KeyDownEvent });
                        Sta.WaitUntil(() => group.IsSubmenuOpen, $"{name}: {group.Header} opened with Right");
                        Assert.All(group.Items.OfType<MenuItem>(), i => Assert.True(i.IsVisible));
                        group.IsSubmenuOpen = false;
                    }
                    Assert.Equal(0, clicked);
                    Assert.True(menu.IsOpen);
                    menu.IsOpen = false;
                    Sta.DoEvents(40);
                });
            }
            finally { Theme.Change(Application.Current, ThemeMode.Dark, ThemeColour.Blue, Density.Compact); }
        });
    }

    [Fact]
    public void A_menu_higher_than_the_room_scrolls()
    {
        Sta.Run(() =>
        {
            var menu = new ContextMenu { MaxHeight = 200 };
            for (int i = 0; i < 30; i++) menu.Items.Add(Theme.MenuItem("Entry " + i, null, () => { }));
            var window = new Window { Width = 300, Height = 200 };
            Sta.ShowOffscreen(window);
            try
            {
                menu.PlacementTarget = window;
                menu.IsOpen = true;
                Sta.DoEvents(100);
                var scroller = VisualTree.FindDescendant<ScrollViewer>(menu)!;
                Assert.True(scroller.ScrollableHeight > 0);
                ((MenuItem)menu.Items[29]).BringIntoView();
                Sta.WaitUntil(() => scroller.VerticalOffset > 0, "scrolled to the last entry");
                menu.IsOpen = false;
            }
            finally { window.Close(); }
        });
    }
}
