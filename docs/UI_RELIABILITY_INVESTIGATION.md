# UI reliability investigation: update restart, drive storage, List/Details thumbnails

Date: 2026-11-30. Baseline: `master` at `b49f742` with a clean working tree. Line numbers were verified against the source on that date. Where Stage 1 changed a file, the numbers given are for the file after the change.

This report covers three issues. For each one it keeps **confirmed** causes (proven by code and/or an automated test) separate from **hypotheses** (still to reproduce).

---

## 1. Update shutdown and restart ("Install and restart" does not close Fyltrix)

### Reproduction (owner-reported path)

1. Open **Settings → Updates** and choose **Release notes and download options**. The Update window opens.
2. With a verified download ready, choose **Install and restart** and confirm.
3. Fyltrix stays open with the message "Close other Fyltrix dialogs and tool windows first."

The same refusal happens whenever any other Fyltrix window is open: Compare, Quick View, a tool window, or a finished job window.

### Confirmed root cause

- **Settings is modal.** `MainWindow.OpenSettings(string?)` (`src/Fyltrix/UI/MainWindow.Palette.cs:21`, `ShowDialog()` at `:26`) shows Settings with `ShowDialog`. While it is open, Settings is an owned window of the main window.
- **The Update window is opened from inside that modal loop.** `MainWindow.OpenUpdates` (`src/Fyltrix/UI/MainWindow.Updates.cs:17`) uses `Show()`, owned by the main window. This is why it is the only other window that can be used.
- **The Update window closes only itself.** `UpdateWindow.InstallAsync` (`src/Fyltrix/UI/UpdateWindow.cs:57`) then calls `MainWindow.InstallUpdateAsync` (`MainWindow.Updates.cs:27`).
- **The close check refuses.** At `MainWindow.Updates.cs:33`, `InstallUpdateAsync` calls `UpdateCloseProblem()` (`src/Fyltrix/UI/MainWindow.UpdateShutdown.cs:14`). That check refuses when `!IsEnabled || OwnedWindows.Count > 0`, so the still-open Settings dialog (or any other owned window) blocks the update.
- **The UI told the user to work around it.** Settings showed the note "Close Settings before choosing Install and restart in the update window." The download-verified message said "close tools before installing".

**Test evidence.** `UpdateLifecycleTests.Install_with_Settings_open_saves_when_chosen_and_closes_the_other_windows` asserts that `UpdateCloseProblem()` returns exactly that refusal while Settings is open.

### Confirmed: what is not broken

These pieces were inspected and kept unchanged:

- the handover: `UpdateHandover.PrepareAsync` / `RequestCloseAsync`
- the worker start: `UpdateWorker.StartInfo`
- the strict close: `TryCloseForUpdate`, `MainWindow.UpdateShutdown.cs:59`
- the main window's `Closing` safeguards:
  - transfers
  - tab confirmation
  - sharing
  - the update recheck at `src/Fyltrix/UI/MainWindow.cs:104`

`App` uses `ShutdownMode.OnMainWindowClose` (`src/Fyltrix/App.cs:86`), and every tool window is owned by the main window. Once the main window closes, no ordinary Fyltrix window can keep the process alive.

### Settings contract (inspected)

- Settings saves only through `TrySave` (`src/Fyltrix/UI/SettingsWindow.cs:414`): page validators, then `AppSettings.Save()`.
- **Save** sets `DialogResult = true` (`:421`); **Cancel** sets `DialogResult = false` (`:422`).
- After `ShowDialog` returns, `OpenSettings` applies a saved result.
- There is no dirty tracking. Fyltrix cannot tell whether Settings has unsaved edits, so it must ask.

### Related finding (not changed in Stage 1)

Install on safe exit is affected by the same window check. `MainWindow.OnClosing` → `ExitUpdateAllowed` (`src/Fyltrix/UI/MainWindow.InstallOnExit.cs:15`, `:28`) requires `UpdateCloseProblem() == null`. So closing Fyltrix with Compare or another tool window open exits without installing, and the download is kept.

This is safe (nothing is lost) but not seamless. It is recorded as a follow-up so that Stage 1's change to the explicit Install and restart path stays small.

### Existing tests and missing coverage

- **Existing coverage:**
  - `UpdateShutdownTests`: strict close refusals for jobs, automation, sharing, tab confirmation, owned tools and image saves
  - `InstallOnExitTests`
  - `ManualUpdateTests`
  - `AutomaticDownloadTests`
  - PlacementProbe `ManualUpdateStartupProbe`: the private-desktop, real-worker path
- **Missing before Stage 1:**
  - Install and restart with Settings or tool windows open
  - the Settings save/discard choice
  - a window that refuses to close
  - unsaved image edits during an update

### Change made (Stage 1)

**Install and restart flow** (`UpdateWindow.cs:57`, `MainWindow.UpdateShutdown.cs:30`):

1. **Confirmation.** If Settings is open, the confirmation itself asks **Save settings and install / Install without saving settings / Cancel**. Otherwise the existing confirmation is used.
2. **Coordinated close.** The new `MainWindow.CloseWindowsForUpdateAsync(keep, saveSettings)` runs after the confirmation:
   - **Work check first.** It returns early, closing nothing, when work is active: jobs, tracked writes, pastes, transfers, automation or sharing. The new `UpdateWorkProblem()` holds the same work conditions as before; it is the old check without the window clause.
   - **Unsaved image edits.** It refuses, closing nothing, while the image editor has unsaved edits (`ImageToolsWindow.HasUnsavedEdits`).
   - **Settings.** It saves through `TrySave` (a validation failure keeps everything open and says why) or closes without saving, as chosen. It ends the modal loop with the same `DialogResult` as the Settings buttons.
   - **Other windows.** It closes the other owned windows normally, so their own `Closing` handlers still apply.
   - **Final check.** It yields so the modal loop unwinds, then reports any window that is still open.
3. **Hand-over.** Only then does the existing `InstallUpdateAsync` run. It is unchanged, and the strict `UpdateCloseProblem` / `TryCloseForUpdate` check still decides whether Fyltrix closes.

**Messages:**

- The Settings note now explains the new behaviour.
- The "Download verified" message no longer tells the user to close tools.

### Risks

- **Modal Settings path not tested for real.** The real modal `ShowDialog` path, where Settings' message loop unwinds before the hand-over, is not run by unattended tests because it would show a modal window on the desktop. The tests show Settings non-modally and exercise the same `CloseDialog` fallback. **Manual acceptance:** with Settings open, choose Install and restart.
- **Other dialogs.** Other modal dialogs, such as a confirmation, disable the Update window while open, so they cannot be part of this flow.

### Files modified (Stage 1)

- `src/Fyltrix/UI/MainWindow.UpdateShutdown.cs`
- `src/Fyltrix/UI/UpdateWindow.cs`
- `src/Fyltrix/UI/ImageToolsWindow.cs`
- `src/Fyltrix/UI/SettingsWindow.Updates.cs`
- `src/Fyltrix/Core/ManualUpdateSession.cs`
- `tests/Fyltrix.Tests/UpdateLifecycleTests.cs` (new)

---

## 2. Drive capacity refresh (sidebar "x GB free of y GB" goes stale)

### Reproduction

1. Note a drive's free space in the sidebar.
2. Copy or move a large file onto it, or delete or recycle one, in Fyltrix or elsewhere.
3. The sidebar figure does not change until **This PC** is opened or refreshed, or Fyltrix is restarted.

### Confirmed root cause (by code reading)

- **Where the figures come from.** The sidebar draws usage from `_driveCache` (`src/Fyltrix/UI/MainWindow.cs:524`, rendered at `:594`). `RebuildSidebar` (`:529`) asks the drives only when the cache is empty (`:537`, first build).
- **When they refresh.** The only other refresh is `SetSidebarDrives` (`:579`). It runs when a **This PC** listing loads (`:390`) or from `RefreshSidebarDrives` (`:569`), which nothing calls except the first build and tests.
- **No refresh trigger after operations.** None of the operations below trigger a refresh:
  - `TransferAsync` (`:1123`, completion at `:1151`)
  - delete or recycle
  - paste
  - extract or compress
  - folder watcher events (`FolderView.cs:733`)
- **No other refresh.** There is no periodic reconciliation and no device-change handling.
- **What the query does.** `FolderView.Drives()` (`src/Fyltrix/UI/FolderView.cs:622`) uses `DriveInfo` with a per-drive timeout (`DriveTimeoutMs`, `:618`). These are Windows volume API calls, not a scan, so the query is already suitable for reuse.

### Existing tests and missing coverage

- **Existing:** `PlacesTests` covers the usage display at first load, low space, and a non-responding drive (`:159`, `:211`, `:255`).
- **Missing:**
  - refresh after a completed operation, including both drives of a cross-drive move
  - debounce
  - removable drives arriving or leaving
  - unavailable drives during a refresh

### Change made (Stage 2, 2026-11-30)

All of this is in `src/Fyltrix/UI/MainWindow.DriveUsage.cs`.

**Refresh triggers.** `RequestDriveRefresh()` gathers requests for 750 ms, then runs one background query. It is called:
- after every `TransferAsync`, which covers both drives of a cross-drive move
- after a delete
- when a shown folder's watcher reports a change (the new `FolderView.ContentChanged`, which covers paste, extract, compress, rename and changes made by other programs)
- on `WM_DEVICECHANGE` volume arrival or removal

**Reconciliation.** About once a minute while the window is visible and not minimised.

**One query at a time.** While a query is still answering, new requests set a flag and run once afterwards.

**Bounded threads.** `FolderView.Drives()` now reuses a still-running per-drive volume query (`VolumeQuery`). A hung network share therefore holds at most one thread however often the drives are asked.

**Slow drives.** A drive that didn't answer in time (new `FileItem.DriveAnswered`) keeps its last figures. A drive that answered "not ready" shows no usage, as before.

**In-place updates.** When the same drives are listed, the bar, text, colour and tooltip are updated in place. There is no sidebar rebuild, so hover, drag-and-drop and context menus are undisturbed. Drives arriving or leaving rebuild the list.

**Tests.** `DriveUsageRefreshTests` (8):
- a burst of requests becomes one query, updated in place
- drives arriving and leaving
- a drive that doesn't answer, and an unavailable one
- only one query at a time
- a move between folders that aren't shown
- a change in a shown folder
- device-change messages
- reconciliation, and no queries after closing

**Owner follow-up:** paste, copy/move, delete and undo refresh immediately, and switching back to Fyltrix refreshes at most once per 5 s (this covers programs uninstalled in Windows).

### Original proposal

- **Refresh after operations.** Use a debounced `RequestDriveRefresh(paths)` after transfers, deletes, pastes and archive operations, covering the source and target roots. Coalesce requests with a ~1 s timer and keep the existing version guard so a stale answer can't overwrite a newer one.
- **Periodic reconciliation.** Re-query light, ready drives at a slow interval (e.g. 60 s) while the window is visible. A slow or unavailable drive keeps its last figures or shows no usage, as today.
- **Drive arrival and removal.** Handle `WM_DEVICECHANGE` volume arrival and removal.
- **Never scan.** Only volume APIs are used; nothing enumerates folders.

**Risks:**

- sleeping USB or network drives: mitigated by the existing per-drive timeout and background thread
- sidebar rebuild cost: rebuild only when a figure changed

**Files (expected):** `MainWindow.cs` (sidebar drives), operation completion sites in `MainWindow*.cs`, and `PlacesTests.cs`.

---

## 3. List/Details thumbnails

### Facts (confirmed)

- **Only two view modes exist:** `ViewMode { Details, Tiles }` (`src/Fyltrix/UI/FolderView.Tiles.cs:11`). "List" means the Details listing.
- **Details uses a 16 px image.** The Details name cell uses a `ThumbnailImage` at 16 px with `ImageFilesOnly = true` (`src/Fyltrix/UI/FolderView.cs:226-229`). By the documented design, only image files get a picture there. Videos, PDFs and folders keep their Shell icons (`src/Fyltrix/UI/ThumbnailImage.cs:35`, `:105-111`).
- **When the control reloads.** `ThumbnailImage` reloads when `Item`, `Size`, `ImageFilesOnly`, the DPI, loading or visibility change (`ThumbnailImage.cs:16-21`, `:60-77`, `:152`). It cancels stale requests by version and `ReferenceEquals(Item, item)` (`:122-125`), so recycled rows cannot show another row's picture.
- **Caching.** The cache is a byte-bounded LRU keyed by path, size bucket, modified time and length (`src/Fyltrix/Core/Media/ThumbnailService.cs:29`, `:51`, `:90`).
- **Icon loading.** Icons are loaded before items are added (`FolderView.cs:561`, `:863`, `:894`).

### Hypotheses (to reproduce in Stage 3 before changing code)

1. **Stale thumbnail after a change in place.** `ThumbnailImage` listens to `Item` identity only. If a watcher update changes `Modified`/`Size` on the same `FileItem` instead of replacing it, the row keeps the old picture until it is recycled.
2. **Late icon.** `FileItem.Icon` raises `PropertyChanged` (`src/Fyltrix/Core/FileItem.cs:91`), but `ThumbnailImage` copies `item.Icon` only during `Reload`. If an icon arrives after the row is shown, the row keeps its placeholder.
3. **Eligibility expectations.** The owner may expect thumbnails for videos or PDFs in Details, which the current eligibility rule excludes by design. This needs an owner decision, not a silent change.
4. **DPI.** Mixed-DPI monitor moves rely on `OnDpiChanged`. This needs a check with the 16 px bucket.

**Existing tests:** `ThumbnailGridTests` (Details cold thumbnail, Details↔tiles switch, bounded cache) and `ThumbnailPipelineTests`.

**Missing coverage:**

- in-place change invalidation
- late icon
- recycled-row identity under fast scrolling in Details
- eligibility per file kind

### Stage 3 outcome (2026-11-30)

**Owner decision:** in Details, image files show their thumbnail. PDFs and videos show the icon of the program that opens them; there is no real thumbnail for them in Details. Everything else, audio included, shows its file-type icon. Tiles are unchanged.

**Hypotheses checked:**
1. **Stale thumbnail after a change in place: refuted.** `FileItem.Modified`/`Size` are immutable, a refresh creates new items, and the cache key includes modified time and length. A test rewrites an image in place and sees the new picture.
2. **Late icon: fixed.** `ThumbnailImage` now subscribes to its item's `Icon` change while loaded and unsubscribes on unload or item change, so no handler keeps a recycled row alive.
3. **Eligibility: decided by the owner** (above).
4. **DPI:** unchanged (`OnDpiChanged` reloads). The program icon is the system small icon (scaled by Windows), or the Store-app logo decoded at 48 px.

**Change:**
- **New `Core/OpeningApp.cs`.** It reads the association API (`AssocQueryString`) for the executable, then the Store-app icon reference via `SHLoadIndirectString`. Nothing is launched.
  - Generic hosts (Open With, rundll32, dllhost, explorer…) and missing programs give null, so the file-type icon is used instead.
  - Results are cached per extension for 2 minutes.
- **`ThumbnailImage`:** for Details rows of PDFs and videos (`UsesOpeningAppIcon`), the program icon is used.

**Tests:** `DetailsIconTests` (5):
- per-kind icons in Details, with Tiles unaffected
- the fallback without a known program
- a changed image and a late icon
- 400 recycled rows matching their own file across scrolling, with virtualization kept
- the real lookup: never throws, and is cached and fast

**Manual check:** the real default-program icons on this machine, e.g. Edge or Acrobat for PDF and VLC or Media Player for video.

**Original proposal:**

- reproduce the hypotheses with offscreen tests
- reload on relevant `FileItem` property changes (modified, size, icon) with a weak/unsubscribed handler
- keep the bounded cache and cancellation
- confirm the eligibility rule with the owner

**Files (expected):** `ThumbnailImage.cs`, possibly `FolderView.cs`, `ThumbnailGridTests.cs`.
