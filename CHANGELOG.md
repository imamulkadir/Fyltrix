# Changelog

User-facing changes are collected under **Unreleased**. Before tagging a release,
move its notes into `## [X.Y.Z] - YYYY-MM-DD` and update the application's version.
The release workflow uses that exact section as the GitHub release notes.

## [Unreleased]

## [0.1.23] - 2027-01-01

New looks for drives and folders, windows you can split and join by dragging tabs, and a much smaller Fyltrix.

### Added

- Folder icons of Fyltrix' own: Music, Pictures, Invoices and others get their icon by their name. Right-click a folder and choose Folder icon to pick another one.
- Five styles for the folder icons under Settings > Appearance: Flat, Two-tone, Outline, Badge and Tile. Windows icons are still there, too.
- Six looks for the drives in the sidebar, also under Appearance: Details (as before), Simple, Filled row, Cards, Ring and Large ring.
- Drag a tab onto the tabs of another Fyltrix window to move it there. With the last tab, its old window closes.
- Command Prompt and PowerShell in the right-click menu, under Open in, for the open folder and for a folder you right-click.
- Drag favourites in the sidebar to put them in order, or right-click one and choose Sort by name. The list stays in that order.

### Changed

- When you drag a tab out, its new window follows the mouse and stays where you let go.
- This PC in the sidebar opens with a click. Its arrow shows or hides the drives below it, as in Windows.
- Right-clicking a place in the sidebar marks it while its menu is open.
- Closing the last tab closes Fyltrix.
- Compact is the default size for rows and bars. The other two are now called Medium (was Default) and Large (was Comfortable). If you already use Fyltrix, your size stays as it is.
- Buttons you add to the toolbar have their own icons, and none is there twice.
- Fyltrix needs a quarter less space: 159 MB instead of 216 MB, with everything still in it. The download is smaller, too.
- Old versions no longer pile up after updates: only the current one and the one before it are kept.

### Fixed

- Fyltrix could freeze in rare cases while it was making the small pictures and icons in a folder.
- "Show in folder" in browsers and other programs selects the file in Fyltrix, not only its folder.
- With Fyltrix as the default file manager, folders you double-click inside File Explorer stay in File Explorer. Right-click > Open in Fyltrix still opens them in Fyltrix.
- The address is no longer cut off while you type in it.
- A click anywhere outside the address or search box now leaves it.

## [0.1.21] - 2026-12-31

Comments beside the PDFs you compare, and a better name box when renaming.

### Changed

- Comparing two PDFs: the comments of both are in a sidebar beside them, which never covers a page. Drag its edge to resize it, or hide it with the Comments button.
- One line per comment, by page, with a search. Click a line to go to the comment, or click a comment in the PDF to see it in the sidebar.
- The chosen comment is shown in full below the list, with its replies: select and copy its text, or go to the next or previous one. Click it again in the list to go back to it in the PDF.
- The chosen comment has a bold dashed box, the same from the list and after a click in the PDF. It stays, and moves with the page.
- Swapping the two PDFs keeps their page, zoom, search and chosen comment.
- What is active while comparing is green in every theme.
- The right-click menu of text boxes also has Undo and Delete.
- The F in the Fyltrix icon is larger, so it is about as tall as the other icons in the taskbar.

### Fixed

- Renaming in the list: a right-click in the name opens the menu for text (Undo, Cut, Copy, Paste, Delete, Select all) and the rename goes on. Before, it ended and the file's menu opened.
- Renaming in the list: the pointer is the one for text everywhere in the name.
- With sidebar icons in the theme's colour, Home follows the colour, too.
- Comparing two PDFs: linked scrolling is ready much sooner when you open a comparison right after closing another.
- Choosing a comment right after a PDF was opened finds it more reliably.
- Comments are also found in a PDF that has an empty page.
- Comments are also marked in narrow windows, and when you choose one while the PDF is still opening.
- Several selected files stay selected after sorting, refreshing, grouping or renaming, also when you used the keyboard last.
- A PDF that rarely stayed empty is loaded again by itself.

## [0.1.20] - 2026-12-30

Web servers as folders, a download manager, and downloads from your browser.

### Added

- Web folders: paste the address of a server that lists its files, such as http://10.0.0.5/Films/, into the address bar, and it opens as a folder. Add it to Favourites to keep it in the sidebar.
- Videos and music on such a server play without a download: with a double-click in your usual player, such as PotPlayer or VLC, and with Space in Fyltrix. Files and whole folders can be downloaded with the button in the toolbar, from the right-click menu, with copy and paste, or by dragging them into a folder. A download goes on by itself after a broken connection.
- Download manager in a tab: every download with its progress, speed and time left; pause, resume, stop or try again, also several at once. Four run at the same time, the others wait. A button in the toolbar shows how far they are.
- Downloads from Chrome, Edge and Brave can come into the download manager, with an add-on for the browser: Settings > Downloads. A click on a link to a video or music downloads it, too; hold Alt to leave it to the browser. The add-on isn't in the browsers' stores yet: Settings shows how to add it.
- Downloads can continue after you close Fyltrix, and unfinished ones go on at the next start.

### Changed

- The window can be closed while files are being copied, moved, deleted or extracted. The work goes on, and Fyltrix ends when it is finished.
- The toolbar stays in one row in a narrow window. Commands without room are in its … menu, with icon and name.

### Fixed

- With Windows icons in the sidebar, Home has its own icon instead of a folder.
- Comparing two PDFs: clicking a comment while the pages are still moving no longer gets lost.
- Comments in a PDF are found faster, also right after a comparison was closed, and no longer missed because another page is out of view.

## [0.1.18] - 2026-12-30

Better tabs, instant search in your own folders, your own shortcuts, and updates with one button.

Updating to this version still uses the old way: close other Fyltrix windows before you install it.

### Added

- Drag tabs to put them in another order.
- Pin a tab: right-click it. Pinned tabs stay at the left, open at every start, and are not closed by accident.
- Reopen a closed tab with Ctrl+Shift+T or from the tab's menu, with its folders and its Back and Forward.
- Move a tab to its own window: drag it out of the row of tabs, or right-click it. It keeps its folders, its Back and Forward and what is selected.
- Choose your own shortcuts in Settings > Shortcuts, also for commands that had none. The usual Windows shortcuts stay as they are.
- Searching in your own folders and favourites is instant: Fyltrix remembers the file names there. Settings > Search chooses the folders or switches it off. The names stay on your computer.
- Fyltrix can be your default file manager: with the switch in Settings > Navigation, folders opened from the desktop and other programs open in Fyltrix. It is off at first and can be switched off again at any time. Win+E still opens File Explorer.
- Tabs and the sidebar can be used with the keyboard: Tab goes there, arrows move, Enter opens, the menu key shows the menu.
- While you drag files, the folder they would go into is highlighted.

### Changed

- Updates are in one place, Settings > Updates, with one button: check, download, install and restart. The notice above the files has it too.
- Install and restart does the rest by itself: it waits for running file operations, pauses automation, closes all Fyltrix windows and opens every tab again afterwards. It only asks about unsaved settings and active shares.
- Folders with tens of thousands of files open, refresh, sort and group without a pause, and faster, also when thousands of files are selected.
- Deleting files, removing duplicates and undoing no longer block the window. Undo right after a delete waits for it and brings those files back.

### Fixed

- An update no longer fails because a second Fyltrix window is open.
- With Fyltrix open more than once, automation rules run in one window only, and closing one window no longer affects shares of another.
- Sorting while a search is running no longer loses results found after it.
- After deleting files, the next file is always selected, also when the folder changed while the question was open.
- Ctrl+Shift+F opens the advanced search, as the menus say.
- Characters typed with AltGr no longer run a shortcut or switch tabs.
- Files that were just pasted or dropped are always selected; sometimes they were not.
- Dragging a file over another file of the same folder no longer shows that it would be moved.

## [0.1.17] - 2026-12-29

Two folders side by side, and several Fyltrix windows that no longer undo each other's changes.

### Added

- Two folders side by side in a tab: the new button left of Settings, or Ctrl+Shift+D. Each side has its own address bar, search and history. Copy, paste and all other commands act on the side you clicked last; F6 goes to the other one. Drag files from one side to the other.

### Changed

- When Fyltrix is open more than once, a change to settings, favourites, folder views or tags in one window shows in the others at once. Each window keeps its own tabs, size, sidebar width and preview pane.

### Fixed

- Closing one Fyltrix window no longer undoes settings, favourites, folder views, tags or labels changed in another.
- Finishing a copy or move, or undoing one, while the Settings tab is open no longer fails to refresh the folders.

## [0.1.16] - 2026-12-29

Copy text from previews, a shorter right-click menu, and Settings you can see before you choose.

### Added

- PowerPoint previews have a Text button that shows the text of the slides, to select and copy it. Without PowerPoint installed, the text is shown right away.
- Ctrl+C in a picture preview copies the picture.
- Settings > Appearance has a text size: small, normal or large.
- Settings > Sidebar can collapse the sidebar to icons.

### Changed

- The right-click menu for files, folders and empty space is shorter and grouped: Open in, Send to, Tags and labels, and Tools are submenus. All commands are still there.
- Text in menus is larger.
- Settings shows the choices for theme, colour, sizes, sidebar icons and the default view as cards with a picture of the result.
- Renaming a file ends as in File Explorer: a click anywhere else, another tab or another program renames it. Only Esc cancels.
- The right-click menu of the address bar and all other text boxes matches the theme.
- A name that can't be used stays in the box to be corrected, with the reason, instead of being lost.

### Fixed

- Delete, F2 and Ctrl+X pressed while reading a preview no longer act on the file.
- Ctrl+C copies the text highlighted in a preview (PDF, text, code, Word, Excel and others) instead of the file.
- Right-clicking in the name box to cut, copy or paste no longer ends the rename.
- Clicking another file while renaming keeps that file selected.
- Sorting or refreshing the list while renaming no longer ends the rename.
- Start menu, desktop and pinned taskbar icons show the current logo soon after an update, also after an update from inside Fyltrix. An icon you chose yourself is kept.
- A right-click menu that is higher than the screen can be scrolled.
- Cut, Copy and Paste are no longer grey when you right-click in the address bar.
- Text copied from a table preview no longer includes the row numbers.

## [0.1.15] - 2026-12-29

A new look, Settings in a tab, and a new logo.

### Added

- The sidebar can be collapsed to a narrow bar of icons with the button at its top, leaving more room for files. Point at an icon to see its name, or a drive's free space. Fyltrix remembers the state.
- The sidebar marks the folder you are in.
- Settings > Sidebar offers three icon styles: theme colour, multicolour, and Windows icons.
- Settings > Appearance offers three colours (blue, green, amber), each in dark and light, and three sizes for rows and bars (compact, default, comfortable). No restart needed.
- Settings has an Apply button. Changes to the look show at once, are listed, and are kept only when you apply or save them. Closing with unsaved changes asks whether to save or discard them.

### Changed

- Fyltrix has a new logo. After an update from inside Fyltrix, Start menu, desktop and pinned icons keep the old one until you run the installer once.
- Settings opens in a tab instead of a separate window, so you can keep working while it is open. You can search all settings, and reset a category to its defaults.
- Tabs look as in File Explorer: the active tab joins the address row, the others sit behind it.
- Tabs become narrower to fit before they scroll, so more of them stay visible.
- A tab's close button is clearly highlighted under the pointer.
- New look for the main window: rounded tabs, address bar and panels, calmer colours in dark and light, and roomier file rows. The Name column starts 300 pixels wide and can be dragged wider.
- Fyltrix now runs on .NET 10, the current long-term support release. .NET 8 no longer receives security updates.

### Fixed

- Settings > Navigation shows the start folder, and you can type one.
- Tick marks are visible in the light theme.
- After a start with several tabs, some folders no longer show a different icon.
- In a narrow window, the preview and the Settings button no longer end up outside the window.
- The window can be resized from its top-right corner, and no longer shrinks to an unusable size.
- Leaving full screen with Esc keeps the file selected.
- A sidebar folder is marked while you drag files over it.
- Files you select while a folder refreshes in the background stay selected.
- Selecting thousands of files, or refreshing a folder with many files selected, no longer freezes the window.
- An undo that fails, for example because a file is in use, is no longer lost. You can try again, or skip that step.
- If the settings file can't be read, Fyltrix keeps a copy and tells you, instead of silently starting over with default settings. It also tells you when settings can't be saved.

## [0.1.14] - 2026-11-30

### Added

- Windows 11-style context menus: a row of icons at the top for **Cut, Copy, Paste, Rename and Delete** (Paste only on a folder's background). As in Windows 11, the Paste icon appears only when there is something to paste. Paste on a folder pastes into it; **Shift+click Delete** deletes permanently after the usual confirmation. The icons have tooltips and work with the keyboard and screen readers; actions hidden in Settings stay hidden. Their former menu entries are now in the row; Delete permanently remains in the list.
- **File Explorer-style address bar.**
  - **Breadcrumbs:** every part of the path is clickable (This PC › Local Disk (C:) › Users › …) and goes straight to that folder, with Back/Forward working as usual.
  - **▸ menus:** the ▸ after a part lists the folders inside it, read in the background.
  - **Long paths:** parts that don't fit are gathered behind **…**; the drive and the current folder stay visible.
  - **Typing a path:** **Ctrl+L**, **Alt+D**, **F4** or a click on empty space in the bar shows the full path to type. **Enter** goes there (environment variables like %USERPROFILE% work), and **Escape** cancels.
  - **Tabs and special locations:** each tab shows its own path. Search results and archives keep working parts.
- **Send to → Desktop (create shortcut)** in the context menu of files and folders (several at once too). It creates real Windows shortcuts on your actual Desktop, including a Desktop moved to OneDrive or redirected by your organisation. The originals aren't touched, an existing desktop item is never replaced ("Report - Shortcut (2)"), and Ctrl+Z removes the shortcuts again. Not offered for archive contents or drives; it can be hidden in Settings.
- **Run as administrator** in the context menu of a program, batch file, management console or Control Panel item, and of a shortcut to one, exactly where File Explorer offers it (file types that register Windows' "runas" action). Windows shows its normal UAC prompt; declining it just leaves a note in the status bar. It can be hidden in Settings like the other context-menu actions.
- **Open Git Bash here** on a folder and on a folder's background (and in the command palette) when Git for Windows is installed, opening your own Git Bash in that folder. It doesn't appear when Git Bash isn't installed, or for network (UNC), virtual or archive locations.

### Changed

- Details view icons: image files show a small thumbnail as before; **PDFs and videos show the icon of the program that opens them** (for example your PDF reader or video player); everything else — audio, documents, folders — shows its file-type icon. When Windows doesn't name a specific program, the file-type icon is used. Thumbnail views are unchanged.

### Fixed

- Details rows now show an icon that arrives after the row appears, instead of keeping a placeholder.
- The sidebar's drive usage ("x GB free of y GB") now stays current: it updates right after a paste, copy, move (both drives), delete or undo, when you switch back to Fyltrix (for example after uninstalling a program in Windows), shortly after files change in a folder you're viewing or a USB drive or card is connected or removed, and about once a minute for other changes. Only Windows' drive figures are read, in the background; a drive that is slow to answer keeps its last figures.
- **Install and restart** now closes Fyltrix's own windows for you (Settings, Compare, Quick View and other tools) instead of asking you to close them first. With Settings open, it asks whether to save your Settings changes or close Settings without saving. Active file operations, automation and sharing still prevent installation, with the reason shown, and an image editor with unsaved changes is never closed. (This applies to updates installed from 0.1.14 onwards; when updating from 0.1.13, close Settings first as before.)

## [0.1.13] - 2026-11-15

### Added

- PDF comments in the Preview pane: a **Comments** button appears for previewed PDFs that have comments.
- PDF comment navigation: **Show** scrolls the PDF to the comment itself (not just its page), outlines it for a moment when its on-screen position is confirmed, and places the comment card beside it. When the exact position can't be confirmed, the card says so instead of guessing.
- A comment card: **Show** opens the chosen comment with its author, date, page and all replies as selectable plain text, next to the PDF it belongs to (each side of Compare has its own).

### Changed

- Copying and moving files (paste and drag-and-drop) now runs in the background, like File Explorer: keep browsing,
  switching tabs and previewing while files transfer, and bring Fyltrix in front of Windows' progress window at any
  time. Name conflicts are still asked without blocking the rest of Fyltrix. Closing Fyltrix waits until running
  transfers finish or are cancelled in their progress window. Archive and other progress windows no longer stay on top
  of Fyltrix or take the keyboard focus.
- Reopening a PDF's Comments list returns to where you were, with the comment you last showed selected (it no longer jumps to the end). The PDF is re-read only when it changed on disk.
- The comment card no longer closes by itself right after opening, and a PDF's comment count no longer goes missing when the list is closed and another PDF is selected quickly. The card closes with Close, Esc, another comment or a click elsewhere in Fyltrix; clicking in the PDF keeps it open.
- PDF comment lists thread replies under the comment they answer and show replace-text edits (strikeout plus replacement) as one item, so review documents are no longer dominated by separate "done" replies. A partly unreadable document still shows how many comments were read.

## [0.1.12] - 2026-11-13

### Fixed

- Previews no longer stop working for the rest of the session when the Microsoft Edge WebView2 preview engine
  crashes, hangs or fails to start. The Preview pane, Compare, Quick View and Duplicates restart the engine and
  show the file again automatically (at most three times a minute); after that, a message with a **Retry** button
  is shown instead of a blank pane or repeated error dialogs. Selecting another file also retries.
- Engine problems are now recorded in `error.log` (failure kind, exit code, WebView2 Runtime version, file kind —
  no file paths or contents), so a preview failure on another computer can be diagnosed.

### Changed

- Fyltrix now keeps its data under its own name: settings, tags, templates, automation, shares and `error.log` in
  `%AppData%\Fyltrix`, and caches in `%LocalAppData%\Fyltrix`. On the first start, settings from earlier versions are
  copied from `%AppData%\FileLens`; that folder is left unchanged (an older version restored by an update rollback
  still finds its settings) and nothing new is written there. If the copy can't be made, the old folder keeps being
  used and the copy is retried at the next start.
- The Windows Firewall rule for file sharing is now named "Fyltrix file sharing". An existing "FileLens file
  sharing" rule is renamed (in the same administrator-approved step) instead of a second rule being added.

### Security

- The internal preview address moved from `filelens.app` (a real internet domain owned by a third party) to
  `fyltrix.example`, a reserved name that can never resolve on a network. Previews were and remain served entirely
  inside Fyltrix; this removes any chance of a preview request reaching an outside server.

## [0.1.10] - 2026-11-05

### Added

- Simple numbered multi-item Rename through F2, the toolbar, context menu and
  command palette. Enter one base name, preserve extensions, follow visible
  selection order and skip occupied names without overwriting files.
- Keep single-item inline Rename and the separate advanced Batch rename tool,
  with existing batch rollback and undo reused for numbered renames.

### Fixed

- Show compact image thumbnails in List/Details rows instead of only file-type
  icons, while preserving folder and other file icons.
- Keep Cut and Delete available for valid multi-selections when an individual
  item is open; let Windows report per-item operation failures.
- Preserve skipped or failed cut/paste items on the clipboard, and retain a new
  clipboard selection made during a move.
- Keep deletion bound to its original selection and tab across confirmation;
  report actual completion and preserve undo for successfully recycled items.
- Prevent enlarged low-resolution placeholder icons and stale thumbnail results
  during size/DPI changes. Hidden tabs cancel pending work and release displayed pixels.

### Changed

- Prioritize visible thumbnails, coalesce identical pending requests, reuse
  larger cached images for smaller views, and share suitable fallback type icons
  within the existing bounded cache.
- Cancel obsolete FFmpeg frame extraction and clean up temporary output;
  keep thumbnail workers, pending requests and disk/memory caches bounded.

## [0.1.9] - 2026-11-03

### Added

- Select multiple files by holding the left mouse button on blank file-list
  space and dragging a selection rectangle. Supports Details and thumbnail
  views, grouped listings, modifier keys, cancellation and edge auto-scrolling.
- Read existing PDF annotation comments in a per-document Comments flyout in
  Compare, with available-comment counts, author/type/page information and
  navigation to the associated page. Source PDFs remain unchanged.

### Fixed

- Restore the interactive native WebView2 PDF viewer in Compare, preserving
  selectable text, native document controls and independent zoom.
- Mirror ordinary vertical mouse-wheel input into both native PDF panes at
  the start of the gesture, with relative-position scaling for different
  document lengths. Preserve optional independent scrolling and align the
  other pane when navigating from a comment, including immediately after scrolling.
- Allow the main window and Compare to switch focus normally without an owned
  Compare window remaining above the main window.
- Prevent intermittent release-test sharing violations by waiting for the IDE
  launch test's copied file to contain complete, readable output.

### Changed

- Replace permanent bottom comment panels with on-demand flyouts, leaving more
  space for the PDF pages.
- Add six actual application screenshots to the README.
- Update the WebView2 SDK to 1.0.3351.48 for supported native PDF host-input routing.

### Notes

- Comments are read-only. Native note icons do not gain Microsoft Edge's own
  popup cards; use the Comments button to inspect their text.
- Native scrollbar, touch and keyboard synchronization use the accessibility
  fallback. Exact frame lock and semantic page matching are not guaranteed.
- Existing preferences, user-data locations and the portable development
  workflow are preserved.

## [0.1.8] - 2026-11-02

### Fixed

- Give the launcher, application windows and installed shortcuts a consistent
  Windows taskbar identity. Running-window pins target the stable root launcher
  across payload versions; portable, development and Sandbox copies use separate
  identities.

### Changed

- Refresh the README with the existing logo, live release/statistics badges,
  detailed features, installation/build instructions, shortcuts, updates and
  legacy-profile compatibility guidance.
- Harden comparison-scroll tests by waiting separately for browser startup,
  expected document content, layout and scroll hooks. Include browser-state
  diagnostics on timeout without changing application behavior or skipping
  scrolling assertions.
- Give comparison tests a fixed off-screen viewport and independent browser
  profiles per test process; verify rapid mode switching separately and report
  native host geometry/runtime details if browser initialization fails.

### Notes

- This candidate carries forward the taskbar fix and README refresh from
  0.1.7, which was not published because its tagged CI runs failed.
- Install the new Setup to refresh the owned Start Menu shortcut, then unpin
  the old taskbar entry and pin Fyltrix again from that shortcut. Payload-only
  updates do not rewrite existing shortcuts or pins. Visual taskbar review
  remains pending.
- Windows publisher/SmartScreen warnings are separate from taskbar identity.
  This release does not add trusted Windows executable signing or change
  Windows security settings.

## [0.1.7] - 2026-11-02

### Fixed

- Give the launcher, application windows and installed shortcuts a consistent
  Windows taskbar identity. Running-window pins relaunch the stable root
  executable across payload versions; portable, development and Sandbox copies
  use separate identities. Existing pins need a one-time refresh after installing
  this release. Visual Windows taskbar review remains pending.

### Changed

- Refresh the README with the existing logo, live release/statistics badges,
  detailed feature descriptions, installation/build instructions, shortcuts,
  update controls and legacy-profile compatibility guidance.

### Notes

- Install the new Setup to refresh the owned Start Menu shortcut, then unpin
  the old taskbar entry and pin Fyltrix again from that shortcut. Payload-only
  updates do not rewrite existing shortcuts or pins.
- Windows publisher/SmartScreen warnings are separate from taskbar identity.
  This release does not add trusted Windows executable signing or change
  Windows security settings.

## [0.1.6] - 2026-11-01

### Added

- Optional automatic update notifications, a dismissible in-app banner, and
  Settings → Updates with persistent Manual only/Notify only preferences.
- Notify only is the approved default for a missing update preference. Checks
  wait until after startup and respect saved check times and GitHub backoff.
- Optional automatic download with manual installation, download progress and
  cancellation in Settings, and a verified update-ready notice.
- Downloaded updates can be offered after restart only after signature, package
  hash and layout verification.
- Optional automatic download and installation on a safe normal exit, with
  existing close confirmations/work safeguards and no automatic restart.
- Exit installation is skipped for busy work, tools, sharing, automation,
  Windows session ending and previous update-attempt evidence. Failed
  preparation keeps Fyltrix open; closing again exits without retrying.
- Manual signed-release checks, plain-text release notes, cancellable download
  progress, and confirmed installation/restart through the existing safe updater.
- Manual-installer link for copies that cannot update in place, with existing
  file-operation, sharing, automation and close-cancellation protections retained.

### Fixed

- Correct post-update status for already-installed cached packages and retained
  evidence from previous attempts, without deleting packages or resetting data.

## [0.1.5] - 2026-11-01

### Added

- MIT licence and an installer agreement page that requires acceptance before
  directory selection. Application packages include the licence text.

### Fixed

- Serialize tests that share the settings directory and isolate their fallback
  profile to prevent intermittent persistence-test failures in release builds.
- Isolate updater process tests from handover probes that start and exit under
  the application process name.

## [0.1.4] - 2026-11-01

### Added

- MIT licence and an installer agreement page that requires acceptance before
  directory selection. Application packages include the licence text.

## [0.1.3] - 2026-11-01

### Fixed

- Isolate Windows PowerShell child module paths in Python build tests so
  PowerShell 7 hosts do not break `Get-FileHash` and module loading.

### Added

- Manual GitHub build validation on `master`, without creating a tag or draft
  release, and downloadable build/test diagnostics.

## [0.1.2] - 2026-11-01

### Fixed

- Release tests no longer depend on optional Windows WebP decoders; format,
  dimensions, pixel colors and lossless image quality remain verified.
- Toolbar alignment tests use the actual window content width when Windows
  constrains the requested size on CI runners.

## [0.1.1] - 2026-11-01

### Added

- Separate versioned release packaging and per-user Inno Setup installation.
- Signed-release verification, manual staging and work-preserving update handover.
- Update backend with copied-profile health checks, atomic version selection,
  rollback and authenticated interruption recovery.
- Tag-triggered release builds and draft release notes from this changelog.
- Dedicated release-signing trust, protected owner-local key creation and verified encrypted backups.

### Safety and availability

- Existing preferences and legacy FileLens data locations are preserved.
- A dedicated production public key is pinned. Existing installations need a
  tested manual bootstrap build; the in-app update action and automatic
  installation are not enabled yet.

## [0.1.0]

### Available baseline

- Tabbed Windows file explorer with file previews, file operations and search.
- Customizable toolbar, themes, saved folder views and keyboard commands.
- Archive, image, PDF, comparison, synchronization, automation and sharing tools.
- Existing portable development publishing through `publish.ps1 -Run`.

See README.md for the complete feature list and prerequisite limitations.
