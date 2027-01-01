# Roadmap execution status

Tracks the stages in the [roadmap](FYLTRIX_AGENT_IMPLEMENTATION_ROADMAP.md). The roadmap defines the scope; this file only records progress. A stage may start only when the owner approves **that** stage.

**Current position (2026-12-31):** Stages 0 to 1C are complete, committed by the owner and released in 0.1.15. A few manual checks are open, see below. 2A, two folders side by side, is complete, committed and checked on the owner's screen; it is released in 0.1.17. 2B, advanced tabs, is complete. 2C, custom shortcuts, is complete. Of 3A, deleting and undoing in the background is complete. 3C, one button for updates, is complete. 4B, very large folders, is complete. 4A, instant search, is complete. 6, default file manager, is complete. All of these are released in 0.1.18. Of 5A, only web folders were built, with a download manager and a browser add-on; they are released in 0.1.20 (the tag v0.1.19 failed and stays unused). For 6 the owner decided: folders from other programs open in Fyltrix; Win+E stays with File Explorer. FTP, SFTP and cloud storage (5B) are not going to be done, by the owner's decision of 2026-12-31. With that no stage of the roadmap is left to start.

| Stage | Title | Status | Date | Source |
|---|---|---|---|---|
| 0 | Audit, baseline, architecture | Complete; owner committed it as `a67d355` | 2026-12-28 | `90155679` |
| 0.5 | .NET 10 upgrade | Complete; released in 0.1.15 | 2026-12-28 | `9193a18` |
| 0.6 | Reliability fixes (R1, R2, R3, test dialogs) | Complete; released in 0.1.15 | 2026-12-29 | `6cee63d` |
| 1A | Design system and main window | Complete; released in 0.1.15. Open: a second monitor | 2026-12-29 | based on `6cee63d` |
| 1B | Settings as a tab | Complete; released in 0.1.15 | 2026-12-29 | [Comparison](SETTINGS_PARITY.md) |
| 1C | Logo | Complete; released in 0.1.15 | 2026-12-29 | "White folder, green branch" |
| 2A | Dual panes | Complete; committed by the owner, checked on the owner's screen; released in 0.1.17 | 2026-12-29 | `df60b91` |
| 2B | Advanced tabs, without renaming (owner's choice) | Order, pinning, reopening complete (`05f118b`); a tab in its own window complete (`0cf520f`) and checked on the owner's screen | 2026-12-29 | `05f118b`, `0cf520f`, `7052697` |
| 2C | Custom shortcuts; those of Windows stay fixed (owner's choice) | Complete; committed by the owner | 2026-12-29 | `e3158c0` |
| 3A | Transfer worker | Owner chose a small part: deleting and undoing in the background. Complete; a check on a screen is open. The separate worker process: the owner decided against it on 2026-12-30; copying and moving stay as they are | 2026-12-29 | `11e6137` |
| 3B | Transfer center | The owner decided against it for copying and moving on 2026-12-30. For downloads from web servers and browsers a download manager is complete (`db572c0`), the browser add-on complete locally | 2026-12-30 | [WEB_FOLDERS.md](WEB_FOLDERS.md) |
| 3C | Unified updates | Complete. An update of the installed copy is open (from 0.1.18 on) | 2026-12-30 | `8fee4f5` |
| 4A | Indexed search | Complete | 2026-12-30 | `fed4522` |
| 4B | Performance optimization | Very large folders complete | 2026-12-30 | `dd4f429` |
| 5A | FTP / SFTP | Not going to be done: the owner decided against it on 2026-12-31. Web folders, made first by the owner's choice (not in the roadmap), are complete and stay | 2026-12-31 | [WEB_FOLDERS.md](WEB_FOLDERS.md) |
| 5B | Cloud storage | Not going to be done: the owner decided against it on 2026-12-31 | 2026-12-31 | – |
| 6 | Default file manager | Complete for folders, checked on the owner's desktop. Win+E left out by the owner: Windows 11 25H2 ignores the entry | 2026-12-30 | `99fabd5` |

## Outside the roadmap: the owner's work order of 2026-12-29

Six steps, each approved on its own. All are complete and released in 0.1.16. Details: [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

| Step | Content | Checked on the screen |
|---|---|---|
| A | Inline rename ends as in File Explorer | 26 of 26 |
| B | Copy text and pictures from previews | 11 file types and a picture |
| C | Themed right-click menu in text boxes | 18 of 18 |
| D | Settings with cards, text size | 14 of 14 |
| E | Grouped file menu | 33 of 33 |
| F | Logo of shortcuts and pins | Shortcuts checked after the owner's update to 0.1.17 |

## Wishes of the owner for later

- **Open terminal: Command Prompt or PowerShell** (2026-12-31, not started). The user should be able to choose. Today `Shell.OpenTerminal` starts Windows Terminal with its default profile, or PowerShell when that isn't installed. It is used by the toolbar button (hidden until switched on), the right-click menu and the command palette.
- **Added toolbar buttons: an icon of their own** (2026-12-31, not started). Buttons added under Settings > Toolbar > More buttons all show the same plus sign, except the two for sharing (`MainWindow.Customize.cs`); palette commands (`PaletteEntry`) carry no icon yet.
- **No toolbar button twice** (2026-12-31, not started). The same command can't be added a second time under More buttons, though without a word about why; but a command that already is one of the toolbar's own buttons, such as Open terminal here, can be added again (`SettingsPage.cs` compares only the added ones). Duplicates that users already have need a decision.
- **Show in folder selects the file** (2027-01-01, not started). With Fyltrix as the default file manager, "Show in folder" in Chrome's downloads or Free Download Manager opens the folder in Fyltrix, but the file isn't selected. Fyltrix is started with `--open "<folder>"` only, so it doesn't learn the file's name. [DEFAULT_FILE_MANAGER.md](DEFAULT_FILE_MANAGER.md) says such requests stay with File Explorer; the owner saw otherwise, so it has to be checked which way these programs ask, and the document corrected.
- **A right-click in the sidebar marks the row** (2027-01-01, not started). In Quick access, Favourites and the drives the menu opens, but nothing shows which row it belongs to. The row should be marked while its menu is open, without opening the folder.
- **Drives below This PC** (2027-01-01, not started). As in Windows: This PC is a row that can be clicked and browsed, with an arrow that shows or hides the drives below it. Today This PC is a heading, and under it This PC and the drives stand side by side.
- **A folder opened inside File Explorer stays there** (2027-01-01, not started). With Fyltrix as the default, a double-click on a folder inside a File Explorer window opens Fyltrix. The owner expects File Explorer to go on in its own window; folders on the desktop and from other programs go to Fyltrix as now. It is described as a limit in [DEFAULT_FILE_MANAGER.md](DEFAULT_FILE_MANAGER.md), because Windows passes on only the folder. Idea, not tried: when Fyltrix is started this way, see whether a File Explorer window is in front and let that one open the folder.
- **Folder icons of our own** (2027-01-01, not started): a set made for Fyltrix, for favourite folders and for other folders, too. Today every favourite has the same star, and folders in the file list have the icon of Windows. To be asked first: whether the user picks an icon per folder, Fyltrix chooses by the folder's name or content, or both; and whether the file list changes as well or only the sidebar.
- **Order of the favourites** (2027-01-01, not started). Move up and Move down exist in the right-click menu of a favourite, one step at a time. Wanted: an easier way, such as dragging, and sorting by name. To be asked first: sort once, or keep sorted.

## Open manual checks

- Fyltrix on a second monitor
- Large text with Windows display scaling
- A screen reader

## Open findings of the audit

[ARCHITECTURE_AUDIT.md](ARCHITECTURE_AUDIT.md) describes them. Fixed: R1, R2, R3, R5, R6, R8, R9, R13.

| Finding | Short | Belongs to |
|---|---|---|
| R4 | A setting must never be renamed or removed | A rule for every stage; a test guards it |
| R7 | The updater finds running copies by name (since 3C, Fyltrix asks all copies to close first; the check itself is unchanged) | 3A |
| R10 | No high contrast (the keyboard part is fixed) | The owner decided against it on 2026-12-30 |
| R11 | An unreachable network folder could freeze the window (not measured) | Open |
| R12 | A few PDF, media and menu tests fail at random | Open; see the [matrix](FEATURE_REGRESSION_MATRIX.md) |

## Stage 1A steps

| Step | Content | Status |
|---|---|---|
| 1 | Shared sizes, command IDs; no visible change | Done |
| 2 | Collapsible sidebar (owner specification) | Done |
| 3 | Title bar, tabs, address bar, rounded panels | Done |
| 4 | Toolbar, file list, status bar | Done |
| 5 | Colours (blue, green, amber) and density (Compact, Default, Comfortable) | Done |
| 6 | On-screen acceptance: themes, scaling, two monitors | Points 1–15 of 16 pass; a second screen is open ([checklist](STAGE_1A_ACCEPTANCE.md)) |

## Stage 0 evidence

- [Architecture audit](ARCHITECTURE_AUDIT.md): components, 13 findings, proposed decisions, dependencies, Phase 1 readiness
- [Feature and regression matrix](FEATURE_REGRESSION_MATRIX.md): features, tests, manual checks, test results
- [Performance baseline](PERFORMANCE_BASELINE.md): measurements, method, gaps
- Tool: `tests/Fyltrix.PlacementProbe/ScaleBench.cs` (opt-in; not part of the application)

## Already done, although older documents list it as missing

`AGENTS.md` describes version 0.1.8 and names marquee selection and PDF comments as the next tasks. Both are in the source with tests, and were released in 0.1.9–0.1.13. `AGENTS.md` was not changed; updating it needs owner approval.
