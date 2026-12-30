# Settings: window and tab compared

Settings moved from a separate window to a tab (2026-12-29). The controls, the checks, and the code that writes each setting are the same;
only where they are shown changed. Nothing was removed, renamed or given another default.

| Category | Settings | In the tab | Automated check |
|---|---|---|---|
| Appearance | Theme, colour, size, extensions, hidden files, tab icons, preview at startup | Same | `SettingsApplyTests`, `LookTests` |
| Navigation | Reopen tabs, start folder, new tabs, ask before closing tabs | Same; a missing start folder is still refused | `SettingsCustomizationTests` |
| Sidebar | Icons, sections, folding, Quick access places, recent folders; Clear buttons act at once | Same | `SidebarTests`, `SettingsCustomizationTests` |
| Views | Default view, view per folder, sorting; Reset buttons act at once | Same; "Reset the view of ..." follows the folder tab used last | `FolderViewTests` |
| Context menu | Actions, IDEs, New menu, restore default | Same; file types are now merged with the list on disk, so changes in Manage templates are kept | `ContextMenuTests` |
| Toolbar | Labels, buttons, extra buttons and their order, restore default | Same | `ApplicationDefaultsTests`, `ToolbarBehaviorTests` |
| Navigation, new after 0.1.17 | – | Default file manager for folders. Kept in the Windows registry, not in the settings file | `FolderAppTests` |
| Search | Subfolders, what it finds, filter while typing | Same; new after 0.1.17: instant search and its folders | `SettingsTabTests` (all settings survive) |
| Downloads, new after 0.1.18 | – | Connects browsers (kept in the Windows registry); clicks in the browser, file types, key | `BrowserTests` |
| Advanced | Archives as folders, scripts, safety limits, FFmpeg | Same; limits are still checked | `SettingsTabTests` |
| Updates | Mode, check now, cancel download, release notes | Same | `UpdateNotificationTests`, `AutomaticDownloadTests`, `InstallOnExitTests` |

`Every_setting_of_the_last_release_still_exists_and_survives_the_Settings_page` lists all 53 settings of 0.1.14 with their types, changes
them, saves the page without a change, and compares the file. The IDE list is left out of that comparison: the page also adds the programs it finds on the PC.

## What is different

| | Window | Tab |
|---|---|---|
| Rest of Fyltrix while it is open | Blocked | Usable: other tabs, copying, Compare |
| How many | One | One for each Fyltrix window; opening it again shows the same tab, as it was left |
| Changed elsewhere meanwhile (Ctrl+H, "Scripts on") | Not possible | The page follows; the user's own unsaved changes stay |
| Unsaved changes | Asked on closing | Asked on closing the tab or Fyltrix. When Windows shuts down they are dropped |
| Enter and Esc | Save, close | No effect on the tab; Ctrl+W closes it. Ctrl+F searches the settings, Esc clears the search |
| After a restart | – | Not reopened. Only folders are saved as tabs, so older versions can read the file |
| Installing an update | Asked whenever Settings was open | Asked only when something is unsaved; the tab then closes by itself |

New: search in all categories, and "Reset this category" (kept only with Apply or Save).

**Known limit, as before:** two Fyltrix windows started separately share one settings file. The one that saves last wins.
