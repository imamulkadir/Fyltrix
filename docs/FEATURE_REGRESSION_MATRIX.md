# Feature and regression matrix

- **Baseline:** 2026-12-28, source `90155679` (0.1.14), Windows 11 build 26200, .NET SDK 10.0.405, .NET runtime 8.0.34
- **Use:** before a stage, list the rows it touches. After it, mark each one: *unchanged and tested / changed and tested / manual test pending / blocked / not applicable (reason)*.
- **Evidence words:** **Auto** = automated test passed in Stage 0. **Review** = code read only. **Manual** = needs a person on a real desktop; none was done in Stage 0.

Automated UI tests use off-screen windows. They do not prove that something looks or feels right on screen.

## 1. Baseline test results

Build (Release): 0 errors, 4 known warnings (three `CS8602`, one `WFAC010`).

| Suite | Tests | Result |
|---|---:|---|
| `Fyltrix.Tests` | 700 | First full run: 699 passed, 1 failed |
| `Fyltrix.Updates.Tests` | 136 | Passed |
| `Fyltrix.Packaging.Tests` | 39 | Passed |
| `tests/installer/test_builder.py` | 10 | Passed |
| `tests/release/test_tools.py` | 14 | Passed |

`Fyltrix.Tests` ran as parallel groups in separate processes, which loads the machine more than CI does. A second run of 469 of the 700 tests had 467 passes and 2 different failures. **Every test passed in at least one run, and all three failing ones passed when repeated alone.** No single run was fully green.

| Test | What happened | Repeats |
|---|---|---|
| `NumberedRenameUiTests.Rename_routes…("keyboard", 256, False)` | Undo met a locked file; the app's modal error then **blocked the run for 9 minutes** until it was closed. Shows defect R2. What held the file is unknown. | 6 of 6 class runs passed |
| `CustomActionTests.Runs_without_a_shell…` | Test read a file while `cmd` was still writing it. Fixed in 1A step 5: it waits | 3 of 3 passed |
| `MonitorPlacementTests.Closing_the_palette_keeps_the_app_active(True)` | Another program took the focus after the palette had closed. Fixed in 1A step 5: that attempt is repeated | 3 of 3 passed |
| `PdfCommentSyncTests.Native_pdfs_synchronize_both_directions…` *(found in Stage 0.5)* | PDF scroll position not reached in time | .NET 8: 2 of 8 failed; .NET 10: 0 of 8, plus 1 of 3 earlier |
| `PdfCommentsUiTests.Preview_shows_a_Comments_button…` *(found in Stage 1B)* | Showing the place of a comment did not finish within 30 s, once | 11 of 11 passed on `bff0753`, 11 of 11 with Stage 1B |
| `PdfAnnotationRevealTests.Every_comment_is_scrolled_into_view…` *(found in Stage 1C)* | The scroll position could not be confirmed, once | 8 of 8 passed on `bff0753`, 8 of 8 with Stage 1C |
| `MediaUiTests.Avi_plays_in_the_native_media_foundation_player` *(release run of 0.1.15)* | The video did not open within 15 s on the GitHub machine, once | Passed in the re-run and in the run before |
| `NativePdfCompareTests.Both_panes_use…` *(preparing 0.1.18)* | Access to the native PDF after swapping the sides was not there in time, once | 3 of 3 passed alone; PDF and Compare code unchanged since 0.1.17 |
| `MainWindowUiTests.Browse_extract_and_compress…` *(web folders)* | Undo entry checked before the extraction had ended, once; a list that did not come within 15 s during another build, once | 8 of 9 later runs passed; the first is a race of the test |
| `NumberedRenameUiTests.Rename_routes_share…` *(web folders)* | A file was in use by another program | Also failed once on the code before |

Commands (repository root):

```powershell
dotnet build tests/Fyltrix.Tests/Fyltrix.Tests.csproj -c Release -p:Platform=x64
dotnet test tests/Fyltrix.Tests/Fyltrix.Tests.csproj -c Release -p:Platform=x64 --no-build --blame-hang-timeout 60s --blame-hang-dump-type none
dotnet test tests/Fyltrix.Updates.Tests/Fyltrix.Updates.Tests.csproj -c Release
dotnet test tests/Fyltrix.Packaging.Tests/Fyltrix.Packaging.Tests.csproj -c Release
python -m unittest discover -s tests/installer -p test_builder.py
python -m unittest discover -s tests/release -p "test_*.py"
```

Keep the hang timeout: without it, an unexpected dialog can stop a run indefinitely.

Not run in Stage 0: `tests/installer/verify_*.py`, building or running Setup, and any real update. They install or start applications and need owner approval.

## 2. Features

### Navigation and workspace

| Feature | Code | Tests | Gaps and manual checks |
|---|---|---|---|
| Tabs: new, close, duplicate, cycle, overflow | `MainWindow.cs`, `.TitleBar.cs` | Auto: `TitleBarUiTests`, `MainWindowUiTests` | Manual: middle-click, switch while dragging a file |
| Tab order, pinned tabs, reopening; highlighted drop target | `.Tabs.cs`, `FolderView.cs` | Auto: `TabManagementTests` | Dragging checked on a screen 2026-12-29. Manual: from another program |
| A tab in its own window; one copy runs automation; shares per copy | `.MoveOut.cs`, `MovedTab.cs`, `.Automation.cs`, `ShareHost.cs` | Auto: `MoveTabTests`, `OtherCopiesTests` | Two windows checked on a screen 2026-12-29. Manual: second monitor |
| Keyboard: defaults, chosen shortcuts, Windows shortcuts fixed | `Shortcuts.cs`, `.Shortcuts.cs`, `SettingsPage.Shortcuts.cs` | Auto: `ShortcutTests` (every key and modifier against the earlier rules) | Manual: other keyboard layouts |
| Delete and undo in the background | `MainWindow.cs`, `UndoManager.cs`, `DuplicatesWindow.cs` | Auto: `BackgroundDeleteTests`, `MultiFileOperationsTests` | Manual: Windows' progress and questions |
| Tabs and sidebar with the keyboard | `ChromeRow.cs`, `.Keyboard.cs` | Auto: `KeyboardAccessTests` | Manual: a real screen reader |
| Two folders side by side | `.Sides.cs`, `.Address.cs`, `.Search.cs` | Auto: `TwoSidesTests` | Mouse, keyboard and dragging checked on a screen 2026-12-29. Manual: network folders, screen reader |
| Title bar, Snap Layouts, maximized edges | `.TitleBar.cs` | Auto: `TitleBarUiTests` | Manual: Snap flyout, second monitor |
| Back, Forward, Up | `FolderView.cs` | Auto: `BreadcrumbTests` | Add: history limits before 2A |
| Breadcrumbs, path typing, ▸ menus | `BreadcrumbBar.cs`, `.Address.cs` | Auto: `BreadcrumbTests`, `TextMenuTests` | Manual: menus on screen, DPI |
| Sidebar: Quick Access, Favourites, Recent, tags, drives | `.Sidebar.cs`, `.Places.cs`, `.DriveUsage.cs` | Auto: `SidebarTests`, `PlacesTests`, `DriveUsageRefreshTests` | Not reachable by keyboard; Manual: USB and network drives |
| Restore tabs, window position | `AppSettings.cs`, `MainWindow.cs` | Auto: `SettingsCustomizationTests` | Add: restore with missing folders |
| Popups on the right monitor | `WindowPlacement.cs` | Auto: `MonitorPlacementTests`; most skip their checks with one monitor, as here | Manual: two monitors, mixed DPI |

### Views and selection

| Feature | Code | Tests | Gaps and manual checks |
|---|---|---|---|
| Details and four icon sizes, per-folder views | `FolderView.Tiles.cs`, `.View.cs` | Auto: `FolderViewUiTests`, `FolderViewStorageTests`, `ThumbnailGridTests` | – |
| Sort, filter, group by date | `FolderView.cs`, `.Sorting.cs`, `.Groups.cs` | Auto: `DateGroupTests`, `DateGroupUiTests`, `LargeFolderTests` (all columns) | – |
| Marquee, Ctrl and Shift selection | `FolderView.Marquee.cs` | Auto: `MarqueeSelectionTests` | Manual: feel, auto-scroll speed |
| Large folders | `VirtualizingWrapPanel.cs`, `FolderView.Sorting.cs`, `FileItemList.cs` | Auto (5,000 files), `LargeFolderTests`; benchmark (100,000) | Large selections: `ReliabilityTests`, benchmark |
| Thumbnails and icons | `ThumbnailService.cs`, `ThumbnailImage.cs` | Auto: `ThumbnailPipelineTests`, `DetailsIconTests` | Manual: third-party codecs |

### File operations

| Feature | Code | Tests | Gaps and manual checks |
|---|---|---|---|
| Copy, cut, paste, move | `FileOps.cs`, `MainWindow.cs` | Auto: `MultiFileOperationsTests`, `ToolbarBehaviorTests` | Manual: real clipboard with Explorer |
| Background transfer, refuse to close | `TransferAsync` | Auto: `BackgroundFileOperationTests` | Manual: large copy, cancel, disk full, unplugged drive |
| Conflicts | `ConflictDialog.cs` | Auto: `BackgroundFileOperationTests` | Add: *Replace* on a drive without a Recycle Bin |
| Delete, permanent delete | `DeleteSelection` | Auto with a stand-in for the Recycle Bin | Manual: real Recycle Bin, locked files |
| Undo | `UndoManager.cs` | Auto: rename, create, delete (stand-in) | Fixed in 0.6 (`ReliabilityTests`). Manual: real Recycle Bin |
| Drag and drop | `FolderView.cs` | Auto: handler level | Manual: to and from Explorer, Shift and Ctrl |
| Inline, numbered and batch rename | `FolderView.Rename.cs`, `.Rename.cs`, `BatchRename.cs` | Auto: `InlineRenameTests`, `NumberedRename*`, `BatchRenameTests` | On screen 2026-12-29: 26 checks passed |
| Paste image as file | `ClipboardFiles.cs` | Auto: `ToolbarBehaviorTests` | Manual: Snipping Tool |
| New menu, templates | `FileTemplates.cs`, `.New.cs` | Auto: `TemplateTests`, `TemplateUiTests` | – |

### Windows integration

| Feature | Code | Tests | Gaps and manual checks |
|---|---|---|---|
| Context menu and icon row | `MainWindow.cs`, `MenuGroup.cs`, `ContextActionBar.cs` | Auto: `MenuInventoryTests` (every command), `ContextMenuUiTests`, `ContextActionBarTests`, `BackgroundMenuUiTests` | R8 fixed in 1A (`CommandIdTests`) |
| Run as administrator | `Elevation.cs` | Auto: `RunAsAdministratorTests` (no prompt) | Manual: real UAC prompt |
| Git Bash, terminal, IDEs | `GitBash.cs`, `IdeIntegration.cs` | Auto: `GitBashTests`, `IdeIntegrationTests` | Manual: launch |
| Send to Desktop | `DesktopShortcuts.cs` | Auto: `SendToDesktopTests` | Manual: OneDrive Desktop |
| Properties, Open with | `Shell.cs` | Review | Manual |
| Taskbar identity | `TaskbarIdentity.cs`, `ShortcutLogo.cs` | Auto: `TaskbarIdentityTests`, `WindowsAppIdentityTests`, `ShortcutLogoTests` | Manual: pin and group; logo after the next update |

### Preview, PDF and Compare

| Feature | Code | Tests | Gaps and manual checks |
|---|---|---|---|
| Documents, code, tables, images | `PreviewPane.cs`, `viewer.js` | Auto: `PreviewUiTests`, `FileKindTests` | Manual: visual check per type |
| Audio, video, subtitles | `NativeMediaPlayer.cs` | Auto: `MediaUiTests`, `MediaSweepTests`, `SubtitleTests` | Manual: codecs, fullscreen |
| Copying from a preview | `MainWindow.cs`, `viewer.js`, `SlideText.cs` | Auto: `PreviewCopyTests` | On screen 2026-12-29: 11 file types and a picture |
| Engine recovery | `PreviewPane.cs` | Auto: `PreviewRecoveryTests` | – |
| Shell preview handlers | `ShellPreviewHost.cs` | Review | Manual: Office, Outlook |
| Quick View | `QuickViewWindow.cs` | Auto: availability only | Manual |
| PDF comments, threads, popups | `PdfComments*.cs`, `NativePdf*.cs` | Auto: `PdfAnnotation*`, `PdfComment*` | Manual: outline position after WebView2 updates |
| PDF and file Compare, sync scrolling | `CompareWindow.cs` | Auto: `CompareScrollTests`, `NativePdfCompareTests`, `NativePdfInputTests` | Manual: scrollbar, touch |

### Tools

| Feature | Code | Tests | Gaps and manual checks |
|---|---|---|---|
| Search, saved searches | `SearchCriteria.cs`, `.Search.cs` | Auto: `SearchCriteriaTests`, `SearchUiTests` | – |
| Instant search (index of names) | `Core/Search/*`, `.SearchIndex.cs` | Auto: `NameIndexTests` compares every answer with a search on the disk | Manual: an external disk, on screen |
| Archives | `Core/Archives/*` | Auto: `ArchiveTests`, `ArchiveFixtureTests` | – |
| Web folders | `Core/Web/*`, `.Web.cs` | Auto: `WebFolderTests` with a server on this computer | Manual: on screen, full screen, VLC |
| Downloads | `Core/Web/Downloads.cs`, `DownloadStore.cs`, `DownloadsPage.cs`, `.Downloads.cs` | Auto: `DownloadTests` | Manual: on screen, several gigabytes, a lost network, in the background |
| Browser add-on | `Core/Browser/*`, `BrowserAddOn/*`, `.Browser.cs` | Auto: `BrowserTests` | Manual: each browser, on screen, a site with a sign-in |
| Duplicates, folder sizes, checksums | `Core/Tools/*` | Auto: `DuplicateFinderTests`, `FolderAnalyzerTests`, `FileHasherTests`, `ToolsUiTests` | – |
| Folder compare and sync | `FolderSync.cs` | Auto: `FolderSyncTests` | Manual: network folder |
| PDF and image tools | `PdfService.cs`, `ImageService.cs` | Auto: `PdfTests`, `ImageServiceTests` | – |
| FFmpeg conversion | `Ffmpeg.cs` | Auto: `FfmpegTests`, `ConvertUiTests` | FFmpeg not on PATH here; real conversion unverified |
| Tags and labels | `TagStore.cs` | Auto: `TagStoreTests`, `TagChipUiTests`, `OtherCopiesTests` | R5 fixed after 0.1.16. Manual: two visible windows |
| Palette, custom actions | `CommandPalette.cs`, `CustomActions.cs` | Auto: `PaletteUiTests`, `CustomAction*` | Keyboard map not covered as a whole; add before 2C |
| Automation | `AutomationEngine.cs` | Auto: `AutomationTests` | – |
| Sharing | `ShareHost.cs` | Auto: `ShareServerTests`, `SharingLifecycleUiTests` | Manual: second device, firewall |

### Settings, updates, packaging

| Feature | Code | Tests | Gaps and manual checks |
|---|---|---|---|
| Every setting survives save and load | `AppSettings.cs`, `SettingsPage.cs` | Auto: `SettingsTabTests` (all settings of 0.1.14), `SettingsCustomizationTests`, `ApplicationDefaultsTests` | R3 fixed in 0.6 (`ReliabilityTests`), R5 after 0.1.16 (`OtherCopiesTests`). **R4.** Add before 1B: a fixture `settings.json` from 0.1.14, and a check that no property disappears |
| Choice cards, text size, sidebar width | `ChoiceCards.cs`, `ChoiceSamples.cs`, `Metrics.cs` | Auto: `ChoiceCardsTests`, `LookTests` | On screen 2026-12-29: 14 checks passed. Manual: display scaling, screen reader |
| Save, Apply, Close, immediate buttons | `SettingsPage.cs`, `SettingsPage.Changes.cs` | Auto: `SettingsApplyTests`, `SettingsTabTests` | [Parity list](SETTINGS_PARITY.md) done. Manual: on screen |
| Themes | `Theme.cs` | Auto: `ThemeTests` | Manual: light theme, high contrast |
| Profile migration | `DataFolders.cs` | Auto: `DataFolderMigrationTests` | – |
| Check, download, verify | `Fyltrix.Updates` | Auto: `Fyltrix.Updates.Tests`, `ManualUpdateTests`, `AutomaticDownloadTests` | – |
| Install and restart, install on exit | `.Updates.cs`, `.UpdateInstall.cs`, `.InstallOnExit.cs`, `CopyLink.cs` | Auto: `UpdateShutdownTests`, `InstallOnExitTests`, `UpdateLifecycleTests` | Complete updates on a hidden desktop 2026-12-30: 4 cases passed. Manual: real update from 0.1.18 |
| Trial, rollback, recovery | `UpdateApplier.cs`, `UpdateRecovery.cs` | Auto: `ApplyTests`, `HandoverTests` | – |
| Default file manager | `FolderApp.cs`, `.OpenedByWindows.cs`, `Fyltrix.iss` | Auto: `FolderAppTests` (own place in the registry) | Checked on a real desktop 2026-12-30. Manual: uninstall |
| Launcher, layout, installer script | `Fyltrix.Launcher`, `Fyltrix.iss` | Auto: `Fyltrix.Packaging.Tests`, `test_builder.py` | Manual: install, upgrade, uninstall |

### Accessibility and reliability

| Feature | Evidence | Gaps |
|---|---|---|
| Keyboard use | Auto for the address bar, menu row and tiles | Tabs and sidebar rows are not keyboard stops |
| Screen-reader names | Auto for a few controls | No full pass with Narrator |
| High contrast, reduced motion | None found in source | Not supported today |
| Logs, crash reports | Auto: `DiagnosticsTests` | – |
| Offline use | Review | Manual |

## 3. Tests to add before the stage that needs them

| Before | Test |
|---|---|
| 0.6 | Done: `ReliabilityTests` |
| 1A | Before/after renders of the main window in both themes at 100 % and 150 % |
| 1B | Settings fixture and parity list |
| 2A | Every command acts on the active pane |
| 2C | Full list of current keyboard shortcuts |
| 3A | Transfer results compared with today's engine: attributes, streams, long paths, locked files |
| 4A | Index results equal live search results |

## 4. Stage log

| Stage | Date | Rows changed | Result |
|---|---|---|---|
| 0 | 2026-12-28 | None (no production change) | Baseline recorded |
| 0.5 | 2026-12-28 | All (runtime change) | All suites passed (700, 136, 39, 10, 14); CI built the launcher and Setup; manual checks pending |
| 0.6 | 2026-12-29 | Selection, delete, undo, settings, message boxes | Changed and tested (`ReliabilityTests`); manual checks pending |
| 1A, steps 1–4 | 2026-12-29 | Sidebar, context menus, toolbar, palette, title bar, address bar, Details view, themes | Changed and tested (`SidebarTests`, `CommandIdTests`); manual checks pending |
| 1A, step 5 | 2026-12-29 | Themes, Settings, preview colours, row and bar sizes, tab close button | Changed and tested (`LookTests`); manual checks pending |
| 1B | 2026-12-29 | Tabs, Settings, sidebar, update installation, closing | Changed and tested (`SettingsTabTests`); manual checks pending |
| 1C | 2026-12-29 | Icons of the application, windows, notification area, launcher, Setup | Changed and tested (`PlacesTests`, `RebrandingTests`, taskbar identity tests); manual: pinned icons after Setup and after an in-app update |
