using System.Windows;
using System.Windows.Controls;
using Fyltrix.Core;

namespace Fyltrix.UI;

/// <summary>Settings → Navigation: Fyltrix as the default file manager. What Windows has registered is the truth, not Fyltrix's own
/// settings: it is read when the page opens, and written only when the user changed it here.</summary>
public sealed partial class SettingsPage
{
    internal CheckBox FolderAppCheck { get; private set; } = null!;

    private void BuildFolderApp(Panel page, SettingsHost? host, List<Func<AppSettings, bool, string?>> last)
    {
        var app = host?.FolderApp;
        bool folders = app?.OpensFolders == true;
        page.Children.Add(Spaced(Dialogs.Heading("Default file manager")));
        var text = $"Open folders in {ProductBranding.Name}, from the desktop and other programs";
        FolderAppCheck = new CheckBox { Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, IsChecked = folders, IsEnabled = app != null, Margin = new Thickness(0, 8, 0, 0) };
        page.Children.Add(FolderAppCheck);
        Track(text, () => OnOff(FolderAppCheck.IsChecked == true), true, null, _ => { if (app != null) FolderAppCheck.IsChecked = false; }); // "Reset this category" switches it off
        page.Children.Add(Dialogs.Note($"They open as a tab in the {ProductBranding.Name} window you used last. You can switch this off at any time; Windows then opens File Explorer again. " +
                                       $"File Explorer stays available: use Win+E or its icon on the taskbar. Folders you double-click inside File Explorer stay there; to open one here, right-click it and choose Open in {ProductBranding.Name}."));
        page.Children.Add(Dialogs.Note($"\"Show in folder\" of other programs opens the folder in {ProductBranding.Name} and selects the file, unless a program insists on File Explorer. The Recycle Bin, Control Panel, and the windows for opening and saving files stay with Windows."));
        if (app != null && TaskbarIdentity.Current.Id != Launcher.WindowsAppIdentity.ProductionId)
            page.Children.Add(Dialogs.Note($"This copy is not installed: switch this off before you move or delete it, or folders will not open. ({app.Program})", "Fg1"));
        if (app?.OtherCopy is { } other) page.Children.Add(Dialogs.Note($"Another copy of {ProductBranding.Name} is chosen now: {other}"));
        last.Add((_, keep) =>
        {
            if (!keep || app == null) return null;
            try
            {
                if (FolderAppCheck.IsChecked == true != folders) { app.SetFolders(!folders); folders = !folders; }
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
