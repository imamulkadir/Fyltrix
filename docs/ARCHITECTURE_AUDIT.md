# Architecture audit and roadmap feasibility (Stage 0)

- **Date:** 2026-12-28
- **Source:** `90155679` (`master`, version 0.1.14)
- **Method:** source reading, plus the tests and benchmarks named below. Statements are *code reviewed* unless a test or measurement is cited.
- **Scope:** describes what exists and proposes decisions. No production code was changed. Nothing here is approved for implementation.

Related: [regression matrix](FEATURE_REGRESSION_MATRIX.md), [performance baseline](PERFORMANCE_BASELINE.md), [stage tracker](ROADMAP_EXECUTION_STATUS.md), [roadmap](FYLTRIX_AGENT_IMPLEMENTATION_ROADMAP.md).

## 1. Components

| Area | Where | How it works today |
|---|---|---|
| Startup | `App.cs` | Handles updater worker arguments first, then taskbar identity, startup lease, one-time FileLens profile copy, settings, theme, `MainWindow`. The process ends when the main window closes. There is no single-instance rule. |
| Main window | `UI/MainWindow*.cs` (25 files) | One partial class owns layout, tabs, commands, file operations, sharing, updates and settings. UI is built in C#, without XAML files. |
| Tabs | `MainWindow.cs` (`Tab`, `AddTab`, `ActivateTab`) | A private `Tab` requires a `FolderView`. Hidden tabs stay in the visual tree, collapsed. Session state is `OpenTabs` (paths) and `ActiveTab`; history, sort and selection are not saved. |
| Folder view | `UI/FolderView*.cs` | Owns location, Back/Forward, sort, filter, search, watcher, selection, rename and drag and drop. Talks to its owner through `IFolderHost`. |
| Listing | `FolderView.LoadAsync` | Enumeration, icons and type names run in the background. **Sorting and list population run on the UI thread.** A load version drops stale results. |
| Virtualization | WPF recycling (Details), `VirtualizingWrapPanel` (tiles) | Works at 100,000 files; see the baseline. |
| Address bar | `BreadcrumbBar.cs`, `MainWindow.Address.cs` | Display-only bar with data supplied by the window. |
| Commands | toolbar `Cmd(...)`, `BuildContextMenuCore`, `PaletteEntries`, `OnKeyDown` / `HandleFileShortcut` | Four separate lists. `Availability()` / `CommandState` is the shared enablement check. |
| Menu hiding | `ContextMenuActions` | Matches menu items by their **visible English text**. Toolbar extras are saved by **palette title**. |
| File operations | `Core/FileOps.cs`, `MainWindow.TransferAsync` | `SHFileOperation`. Copy and move use a foreground STA thread per transfer. **Delete and Undo run on the UI thread.** |
| Undo | `Core/UndoManager.cs` | In memory, per window, 100 steps. No redo. |
| Other jobs | `UI/JobWindow.cs` | In-process tasks with progress and cancel, for archives, PDF, conversion and folder sync. |
| Settings | `Core/AppSettings.cs`, `UI/SettingsWindow*.cs` | One mutable object, saved whole to `settings.json` through a temporary file. Modal window with nine pages; each page adds a save callback. |
| Theme | `UI/Theme.cs` | Two palettes and XAML text snippets with colours inserted at startup. No dynamic resources, so a theme change needs a restart. |
| Preview | `Preview/*`, `Viewer/*` | WebView2 with an in-process responder, shell preview handlers, native media player. Has crash recovery and a watchdog. |
| Thumbnails | `Core/Media/ThumbnailService.cs` | Three STA workers, coalesced queue, 192 MiB memory cache. |
| Search | `FolderView.StartSearch`, `SearchCriteria` | Live recursive enumeration, batches of 200, cap of 100,000 results. No index. |
| Sharing | `Core/Sharing/*`, `MainWindow.Sharing.cs` | Local HTTP host. The window can hide to a tray icon while shares are active. |
| Updates | `Fyltrix.Updates`, `Fyltrix.Launcher`, `Fyltrix.Bootstrap` | Signed manifest, verified staging, journal, isolated trial run, pointer switch, rollback. |

### Data files

In `%AppData%\Fyltrix`: `settings.json`, `tags.json`, `templates.json`, `automation.json`, `automation.log`, `shares.json` (tokens protected with DPAPI), folder-sync baselines, `error.log`, `crashes\`. Caches and update staging are in `%LocalAppData%\Fyltrix`. None of the JSON files the audit read has a schema version.

## 2. Defects and risks found

None of these were fixed in Stage 0.

| ID | Severity | Finding | Evidence |
|---|---|---|---|
| R1 | **Highest** | **Selecting many files freezes the window.** *Fixed in Stage 0.6.* Select All took 1.4 s for 1,000 files and 14–20 s for 10,000 in most runs. Runs right after the files were created were about 17 times faster. Each selection change checks that every selected file exists and opens it, on the UI thread (`Availability`, `FileAccessPolicy.Readable`). The checks alone took over a minute for 100,000 files, with Windows Defender using CPU at the same time. | Measured on local SSD; cause from source and a separate timing of the checks |
| R2 | High | **A failed Undo cannot be retried.** *Fixed in Stage 0.6.* `UndoManager.Undo` removes the step before running it. A brief file lock shows an error and loses the step. | Source; the error dialog occurred once in a test run |
| R3 | High | **Unreadable settings are silently replaced.** *Fixed in Stage 0.6.* `AppSettings.Load` returns defaults on any error, and the next save overwrites the original file. `Save` ignores all errors. | Source |
| R4 | High for Stage 1B | **Removing or renaming a setting would block updates.** The trial run of a new version rejects unknown properties in the existing `settings.json` (`LoadForUpdateTrial`). | Source |
| R5 | Medium | **Two Fyltrix processes overwrite each other's settings and tags.** Each holds its own copy and saves the whole file. | Source |
| R6 | Medium | **Delete and Undo block the window** while Windows works. | Source |
| R7 | High for Stage 3A | **The updater finds running copies by process name** (`Fyltrix`, `FileLens`). A worker with another name would not be seen; one named `Fyltrix` would block every update. | Source (`UpdateApplier.NoOtherProcesses`) |
| R8 | Medium | **Menu hiding and toolbar extras depend on English captions.** *Fixed in Stage 1A.* Rewording a command can bring back a hidden item or drop a toolbar button. | Source |
| R9 | Medium | **100,000-file folders stall the UI for about 0.7–0.8 s**, mainly for the name sort. | Measured |
| R10 | Medium | **Accessibility is uneven.** Names are set in 10 UI files. Tab headers and sidebar rows are plain borders, so they are not keyboard stops. There is no high-contrast handling. | Source; no screen-reader test |
| R11 | Medium | **Folder navigation checks run on the UI thread** (`Directory.Exists` in `Navigate`). An unreachable share could freeze the window. | Source; not measured |
| R12 | Low | Three tests can fail when the machine is busy, and one can hang on a modal dialog. | Test runs; see the matrix |
| R13 | High | **.NET 8 is out of support** since November 2026. Self-contained releases bundle that runtime. | Microsoft's download page. **Resolved in Stage 0.5** |

To check before Stage 3A: how *Replace* behaves on drives without a Recycle Bin. It calls a silent recycle before copying, so the old file might be deleted permanently.

## 3. What the roadmap can reuse

| Roadmap item | Already there | Missing |
|---|---|---|
| 1A main window | Integrated tabs, breadcrumbs, collapsible sidebar sections, customizable toolbar, status bar | Shared tokens for spacing, type and radii; density; live theme change |
| 1B Settings tab | Pages, validation, save callbacks, `SettingsHost` seam, save-or-discard step in the update flow | A tab type that is not a folder; settings search; unsaved-change tracking |
| 1C logo | `tools/LogoGen`, `RebrandingTests` | Approved artwork |
| 2A dual pane | `FolderView` is self-contained; `IFolderHost` | An active-pane concept; preview, status and address are tied to the one active view |
| 2B tabs | Duplicate, overflow list, session restore | Reorder, detach, pin, rename, reopen closed |
| 2C shortcuts | `CommandState`, palette | Stable command IDs; one key map |
| 3A worker | Captured sources and destination, STA thread, close and update guards, tray icon, authenticated pipe code in the updater | Separate process, protocol, persistence, conflict and undo handling without a window |
| 3B transfer center | `OperationProgress` | Own copy engine. `SHFileOperation` offers no pause, speed cap or resume. |
| 3C updates | Verification, staging, trial, rollback; windows close automatically since 0.1.14 | Coordination with a transfer worker |
| 4A index | `SearchCriteria` | Index, change tracking, storage |
| 5 remote | Archive browsing is a small precedent for virtual paths | Provider abstraction. `FileItem`, navigation and commands assume Windows paths. |
| 6 default manager | Accepts a start path | Registration and undo of it |

## 4. Proposed decisions (owner approval needed)

*D1–D4 were approved on 2026-12-29. D2 and the first part of D4 are done; D1 follows in Stage 1B.*

**D1 — Tabs hold content, not folders.** Introduce a small tab-content interface (title, icon, can close, saved form). `FolderView` implements it, Settings becomes the second type, and a later dual-pane container the third. *Alternative:* a special case for Settings; cheaper now, but repeated in Phase 2. Session restore keeps writing plain folder paths to `OpenTabs`, so an older version can still read the file.

**D2 — One command registry with stable IDs.** Toolbar, menus, palette and keys read from it, with `Availability` as the check. Existing saved menu IDs stay. Saved palette titles need a mapping. Do this before 2C, and ideally before 1A rewords any command.

**D3 — Settings are add-only.** Never remove or rename a property. Before 1B: keep a copy of an unreadable file, report failed saves, and add a schema number. Two processes need a merge or a single-writer rule.

**D4 — Tokens before visuals.** Add spacing, type, radius and density tokens to `Theme`. The UI has about 270 literal thickness values, 215 fixed brush lookups and no dynamic resources, so convert one area at a time. A live theme change is a separate, optional step.

**D5 — A location provider introduced late.** Define list, open, transfer, capabilities and watch for local paths and archives when 2A needs it. Do not route local browsing through a generic layer without measuring it.

**D6 — Separate transfer worker process.** Per-user pipe, one owner per job, state on disk, versioned protocol. The updater must learn to detect it by install path. Undo and conflict prompts must be designed for the time when no window is open. This is the riskiest stage; begin it with a prototype on test folders.

**D7 — Two copy engines.** Keep the Windows shell engine as the default for compatibility. Offer pause, speed caps and verification only with an own engine, and say so in the UI.

**D8 — Extend the update flow, do not replace it.** Add "transfers running" as another reason to wait.

**D9 — Index as an accelerator.** Live search stays the reference and the fallback. A filename search over 111,000 local files already finishes in about 0.3–0.5 s with a warm cache, so the index needs proof on cold and much larger trees first.

**D10 — Move to .NET 10 before Phase 1**, as a separate stage (called 0.5 below). Not in the roadmap today.

## 5. Dependencies and conflicts

| Stage | Needs first | Main conflict or risk |
|---|---|---|
| 0.5 .NET 10 *(proposed)* | This baseline | WPF behaviour changes, WebView2 and packaging; repeat all tests and benchmarks |
| 1A | D4; ideally D2 | R8 if captions change; R10 must not get worse |
| 1B | D1, D3 | R3, R4. Settings is modal today, so an open tab can meet running work, file changes and updates |
| 1C | Owner picks a logo | Taskbar identity and installer IDs must not change |
| 2A | D1, D5 design | Commands use the single `View`; a wrong target could move or delete files in the wrong pane |
| 2B | 2A state | Detach means more windows, which makes R5 common |
| 2C | D2 | Hard-coded keys, including keys used inside previews |
| 3A | D6, R7 | Undo and tags are updated by the window after a transfer |
| 3B | 3A, D7 | Attributes, streams, permissions and long paths must match the shell engine |
| 3C | 1B, 3A, 3B | The worker locks files in the versioned folder |
| 4A | D9 | Reading the NTFS change journal normally needs administrator rights; Fyltrix runs without them |
| 4B | Same machine and fixtures | – |
| 5A / 5B | D5, 3A, 3B | Credentials; new libraries need a licence and security review |
| 6 | 2A, 3C | Must be fully reversible |

**Security notes.** Keep previews isolated, HTML scripts off by default, share tokens protected and masked in logs, and update keys pinned. New surfaces are the worker pipe (3A), stored credentials (5) and shell registration (6).

**Windows compatibility.** The minimum is Windows 10 1809. This audit ran only on Windows 11 with one 1920×1080 monitor. Windows 10, mixed DPI, high contrast and touch are unverified.

## 6. Phase 1 readiness

**Not ready to start until the owner decides the items below.** No finding makes Phase 1 impossible.

Recommended order:

1. **0.5 — .NET 10 upgrade** on its own, with a before/after comparison.
2. **0.6 — small reliability fixes** *(proposed, not in the roadmap)*: R1, R2, R3, and the test dialogs that can hang.
3. **1A.1 — design tokens with no visible change**, checked with before/after renders.
4. **1A.2 onward** — one area at a time: title bar and tabs, navigation bar, toolbar, sidebar, file panel, status bar.

Owner decisions:

- [ ] Add 0.5 and 0.6 to the roadmap?
- [ ] Approve D1–D4 as the basis for Phase 1?
- [ ] Add a command registry step before captions change (D2)?
- [ ] Accept the regression budgets proposed in the performance baseline?
- [ ] Approve a visual direction (mock-ups) before 1A changes any screen?
