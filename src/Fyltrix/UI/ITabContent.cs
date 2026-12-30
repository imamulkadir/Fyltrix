using System.Windows;

namespace Fyltrix.UI;

/// <summary>What a tab of the main window holds: a folder (<see cref="FolderView"/>) or Settings (<see cref="SettingsPage"/>).
/// Implemented by elements; the main window shows the one of the active tab.</summary>
internal interface ITabContent
{
    string TabTitle { get; }
    string TabTip { get; }
    (string Glyph, string Brush) TabIcon { get; }
    /// <summary>The tab was activated: take the keyboard.</summary>
    void Shown();
    /// <summary>Closes it. False when the user chose to keep it open.</summary>
    bool CloseTab();
}

public sealed partial class FolderView : ITabContent
{
    string ITabContent.TabTitle => Title;
    string ITabContent.TabTip => IsSearchResults ? $"Search for '{SearchQuery}' in {CurrentPath}" : CurrentPath == ThisPC ? "This PC" : CurrentPath;
    // the same icon the sidebar shows for this place (Downloads, Documents…, a drive, or the folder icon)
    (string Glyph, string Brush) ITabContent.TabIcon => LocationIcons.For(CurrentPath, IsThisPC, IsSearchResults, IsArchive, IsWeb);
    void ITabContent.Shown() => FocusList();
    bool ITabContent.CloseTab() { Close(); return true; }
}
