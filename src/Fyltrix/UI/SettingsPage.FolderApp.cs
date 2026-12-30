using System.Windows;
using System.Windows.Controls;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>Settings → Navigation: Fyltrix as the default file manager. What Windows has registered is the truth, not Fyltrix's own
/// settings: it is read when the page opens, and written only when the user changed it here.</summary>
public sealed partial class SettingsPage
{
    internal CheckBox FolderAppCheck { get; private set; } = null!;
    internal CheckBox WinECheck { get; private set; } = null!;

    private void BuildFolderApp(Panel page, SettingsHost? host, List<Func<AppSettings, bool, string?>> last)
    {
        var app = host?.FolderApp;
        bool folders = app?.OpensFolders == true, keys = app?.OpensWinE == true;
        CheckBox Choice(string text, bool on)
        {
            var box = new CheckBox { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, IsChecked = on, IsEnabled = app != null, Margin = new Thickness(0, 8, 0, 0) };
            page.Children.Add(box);
            Track(text, () => OnOff(box.IsChecked == true), true, null, _ => { if (app != null) box.IsChecked = false; }); // "Reset this category" switches it off
            return box;
        }
        page.Children.Add(Spaced(Dialogs.Heading("Default file manager")));
        FolderAppCheck = Choice($"Open folders in {ProductBranding.Name}, from the desktop and other programs", folders);
        WinECheck = Choice($"Open {ProductBranding.Name} with Win+E", keys);
        page.Children.Add(Dialogs.Note($"They open as a tab in the {ProductBranding.Name} window you used last. Both can be switched off here at any time; Windows then opens File Explorer again. " +
                                       "File Explorer stays available: right-click a folder and choose Open, or use its icon on the taskbar. Folders you double-click inside File Explorer open here, too."));
        page.Children.Add(Dialogs.Note("\"Show in folder\" of other programs, the Recycle Bin, Control Panel, and the windows for opening and saving files stay with Windows."));
        if (app != null && TaskbarIdentity.Current.Id != Launcher.WindowsAppIdentity.ProductionId)
            page.Children.Add(Dialogs.Note($"This copy is not installed: switch both off before you move or delete it, or folders will not open. ({app.Program})", "Fg1"));
        if (app?.OtherCopy is { } other) page.Children.Add(Dialogs.Note($"Another copy of {ProductBranding.Name} is chosen now: {other}"));
        last.Add((_, keep) =>
        {
            if (!keep || app == null) return null;
            try
            {
                if (FolderAppCheck.IsChecked == true != folders) { app.SetFolders(!folders); folders = !folders; }
                if (WinECheck.IsChecked == true != keys) { app.SetWinE(!keys); keys = !keys; }
                return null;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                Diagnostics.Log("Default file manager", ex);
                return "Windows didn't allow changing the default file manager: " + ex.Message;
            }
        });
    }
}
