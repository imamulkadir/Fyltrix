# Fyltrix — implementation status (formerly FileLens)

Keep this file current. An agent resuming after context compaction should read it first, then continue at **Next steps**.

## Current state (read first)

### Release 0.1.23 published (2027-01-01)

Status: **Published as latest on 2027-01-01, 16:12 UTC.** Tag `v0.1.23` at `5618ac2`.

- **GitHub runs:** the manual run and the run of the tag were green at the first try: 1,169 application, 142 updater, 39 packaging, 10 installer and 14 release tests.
- **Draft:** four files, checksums and digests agree, provenance of both packages confirmed for the tag, notes as in the changelog. Signed once on the owner's PC; the owner uploaded the two signed files and published.
- **Public release, read without an account:** all six files are the ones checked and signed, byte for byte, and the signature is valid. Setup 53.5 MB (65.3 MB in 0.1.21), ZIP 73.1 MB (92.2 MB).
- **A real update:** the owner's installed copy runs 0.1.23. In its folder are only `app-0.1.21` and `app-0.1.23`; the four older versions were removed.
- **README:** "Edit PDF files" sounded as if text in a PDF could be changed. It now says that it is about pages, and where to find it.

### Release 0.1.23 instead of 0.1.22: a rare freeze, and tests that failed by chance (2027-01-01)

Status: **Prepared locally; owner review, commit, push and release run pending.** Based on `ff11a63`.

- **Why not 0.1.22:** the manual run passed, but the run of the tag failed three times, each time with one of 1,167 tests, so there was no draft. `v0.1.22` stays as an unused tag. Looking for the causes also brought up a real fault, the first point below.
- **Fyltrix could stand still for good (fixed, in every version so far).** In the full set before this release a window test hung; it did so again in 2 of about 110 rounds, and the stacks of the waiting threads showed why. `ThumbnailService.Shrink` copied small pictures with a `WriteableBitmap` on a worker thread. That signs up with WPF's drawing while it holds the picture; a window drawing the same picture at that moment holds the drawing and waits for the picture. Now the pixels are copied without the drawing. The pictures are the same pixel for pixel, a test makes sure that the worker keeps away from the drawing, and 168 rounds went through.
- **Loading a PDF again (local run):** the test gave a healthy viewer only 0.4 seconds to show its pages, in real use it has 8. Now it has 4.
- **Comment card in the preview (attempts 1 and 3):** the test showed a PDF in the preview without selecting it in the list. A change in the folder the window shows refreshes the list, and with nothing selected that clears the preview. A change forced at that moment gave the same message as on GitHub. The window now shows another folder, as another test already did; also in the test for finding a comment's place.
- **Outline in narrow windows (attempt 2):** the outline was placed in all 22 cases. The test compares its size with what the PDF viewer tells, and the viewer can go on telling its zoom from before the page was fitted. Here it was right in 1 of 22 cases, on GitHub in none. Another window height makes it tell the present one. At least 11 of 22 must be compared now, before it was one.
- **Tests:** the full set passed on the final state: 1,169 application, 142 updater, 39 packaging, 10 installer and 14 release tests.

### Release 0.1.22 prepared, README with pictures of every feature (2027-01-01)

Status: **Prepared locally; owner review, commit, push and release run pending.** Based on `2fa5c12`.

- **Version and notes:** 0.1.22 in the project file, notes in `CHANGELOG.md`. The release check passes.
- **README:** a tour with pictures of every part: main window, two folders side by side, tabs and windows, views, previews, comparing PDFs, text, pictures and folders, the right-click menu and its settings, own shortcuts, everything under Appearance, toolbar and sidebar, search and commands, archives, tools, automation, sharing, default file manager. The list of features stays; the shortcut table has the missing keys.
- **Pictures:** 32 new ones of 0.1.22 replace the seven of 0.1.15. `Fyltrix.PlacementProbe readme` now makes its own sample files and takes all of them in one go, without the owner's files, settings or desktop. See [screenshots](screenshots/README.md). The title picture shows the window of 0.1.22 and the present logo; `Fyltrix.PlacementProbe title` makes it from `preview.png`.
- **Tests:** the full set passed on the first run on the final application code: 1,167 application, 142 updater, 39 packaging, 10 installer and 14 release tests. Afterwards only the tool that takes the pictures, the pictures and documents changed.
- **Not verified:** the real size of Setup (built only on GitHub), and the update from 0.1.21 to 0.1.22 with the removal of old versions.

### Show in folder also selects files in Downloads, Desktop and Documents (2027-01-01)

Status: **Complete locally; owner review pending.** Based on `c0c4357`. Reported by the owner with a test build: the folder opened in Fyltrix, but the file wasn't selected.

- **Why:** Windows has several internal names for one folder and takes them for different folders. Below the user's own folder, and that is where downloads are, a program that starts from the path on the disk, or asks for "the Downloads folder", uses another name than the one Fyltrix was listed under. The files were handed over, but to no one. On other drives the names are the same, so the earlier trial with its one way of asking didn't show it.
- **Now** (`ShownFolder.NamesOf`) the window is listed under every name of the folder: as it is shown, as it is on the disk, and as the folder Windows knows by name (Downloads, Desktop, Documents, Pictures, Music, Videos, the user's own). All are announced before the window is listed, so a request that is waiting already finds it.
- **Tests:** passed: 33 related app tests. The real request from a separate program, with three ways of naming, each once after the window is there and once waiting for it; for Downloads, Desktop and Documents, that Windows finds the window under every name.
- **Can't be done:** some programs only open the folder and never say which file they mean. Programs that start File Explorer themselves still get File Explorer.
- **Confirmed by the owner** with a test build: Chrome and another program. Ten ways of naming a folder were also looked up in five places (a plain folder, Downloads, Desktop, another drive, its root): the window is found every time.

### Drive looks as the owner chose them, dragging a tab out without a gap, and leaving the address (2027-01-01)

Status: **Complete locally; owner review pending.** Based on `7b584de`.

**Drives in the sidebar** (`DriveLooks.cs`), after the owner had used them and picked from 15 drafts

- **Details is the default.** Fine line is gone. The other looks are Simple, Filled row (two lines, with the percentage), Cards (with a ring and the percentage in it), Ring (as it was) and Large ring (with the percentage inside).
- **Icon and text line up:** the icon font draws a drive 0.7 pixels above the middle of the text, and the smaller size text stood 1 pixel higher than the name. Measured at four scalings, corrected in every look.
- **Settings of the test builds** keep their meaning; Fine line becomes Details.

**Dragging a tab out** (`StandInWindow.cs`), because it still felt slow to the owner

- **Why:** after letting go nothing was to be seen until the window was ready, and when the tab left the row the drag stood still for a moment.
- **Now** the window itself follows the pointer, as in Chrome: a live picture of the folder with one tab. It stays where the tab is let go, and the real window takes its place. Measured on the normal desktop: it appears about 15 ms after the tab has left the row, and follows in 0.4 ms.
- **How:** it is made once, four seconds after the start, and waits unseen outside the screen; making or showing a window takes 0.1 to 0.2 seconds. The mouse goes through it. Looking for other Fyltrix windows and starting the new one no longer hold up the mouse.
- **What stays:** the real window still needs its time (0.3 to 1.3 seconds from letting go, see below). Until then a click on the picture does nothing. A web page or PDF in the preview pane is empty in the picture.

**Typing an address ends with a click anywhere else** (`MainWindow.LeaveTextBoxes`), reported by the owner

- **Before:** toolbar, sidebar and preview don't take the keyboard, so after a click there the address stayed open for typing. Now it goes back to the path, and the files have the keyboard. A click inside the address only moves the caret, and switching to another program keeps what was typed, both as before.
- **A web page or PDF in the preview** takes the keyboard without WPF knowing; that is noticed, too.
- **The search box** lets go in the same way. What was typed there stays.

- **Tests:** the full set passed at the first run on the final state: 1,167 application, 142 updater, 39 packaging, 10 installer and 14 release tests. New: the six looks and the default, a number of a test build, the picture while dragging and until the window is there, a click in six places while an address is typed.
- **Not verified:** dragging by hand, and between monitors with different scaling.

### Old versions are removed, and a detached tab appears sooner (2027-01-01)

Status: **Complete locally; owner review pending.** Based on `356e5c5`. Both were decided by the owner: only the running version and the one before it stay, and the lighter way for detaching.

**Old versions** (`OldVersions.cs`, `MainWindow.RemoveOldVersions`)

- **When:** 45 seconds after a start, in the background. Only for an installed or unpacked copy, and only by the version that is selected. While Fyltrix runs, its lease on the startup gate keeps an update from starting.
- **Kept:** the running version, the one to go back to (after Setup, which names none, the newest other one), newer ones, versions that are running, that a shortcut, pin or browser connection points to, and folders with a file that isn't from Fyltrix or with a link in them. Nothing is removed during an update or after an interrupted one.
- **Order:** the program file goes first, so half a version can never be started. What can't be removed is tried again at another start.
- **The uninstaller** skips files that are gone already. The list of installed files (`update-files.ini`) now forgets versions that are gone; it would have reached its limit of 20,000 entries after some 40 updates, and updating would have failed.
- **For the owner:** the first start of 0.1.22 removes 0.1.15, 0.1.17, 0.1.18 and 0.1.20, about 870 MB.

**Detaching a tab** (`MainWindow.MoveOut.cs`, `MovedTab.cs`, `QuietStart.cs`)

- **Before:** the new window, a program of its own, was started when the tab was let go: 1.3 seconds.
- **Now** it is started as soon as the tab leaves the row, prepared with the tab's folder, and waits unseen. Let go after 0.6 seconds it appears 0.9 seconds later, after 1 second 0.5, after 1.6 seconds 0.27 (median of 4, the published program on a desktop of its own).
- **Not needed after all** (Esc, back into the row, into another window): it ends by itself, also when the first window is gone.
- **The busy pointer** isn't shown for these windows any more.
- **Not changed:** the first start after signing in, and "Move to new window" in the menu, which has no time to prepare.

- **Tests:** the full set passed at the first run: 1,165 application, 142 updater, 39 packaging, 10 installer and 14 release tests. The real program, in a copy of an installation with six versions, removed the four old ones. New: what goes and what stays in eight situations, a running old version, links, the list of files; preparing, giving up in three ways, arguments of the quiet start.
- **Not verified:** removing versions in the owner's installation (first with 0.1.22), and detaching by hand.

### A quarter smaller (2027-01-01)

Status: **Complete locally; owner review pending.** Based on `7fd55e7`. The owner asked why the build gets so much larger, and to make it smaller without losing quality or features.

- **What was found:** the download has hardly grown (ZIP 88.0 MB in 0.1.5, 88.2 in 0.1.14, 92.2 in 0.1.21; the one step came with .NET 10 in 0.1.15). What grows is the installed folder: updates never remove old versions, and each is 217 MB. The owner's has five, more than 1 GB. That is **not** changed here.
- **One version: 216 MB before, 159 MB now**; packed as a ZIP 88.4 MB before, 69.7 MB now. It starts as fast as before (about 1.3 seconds).
- **The library for all of Windows** (`Microsoft.Windows.SDK.NET.dll` and its helper, 25 MB) was there for drawing PDF pages in Compare and the PDF tools only. `WindowsPdf.cs` now calls the same Windows PDF engine directly. The projects therefore no longer name a Windows 10 version in their target, and use the variant of the WebView2 control without that library (`WebView2.targets`).
- **Translations** of Microsoft's own messages into 13 languages (18 MB) are left out; Fyltrix is in English. On a Windows in another language, an error text that comes from .NET itself is now English.
- **Parts for developing and debugging** (14 MB: form designers, debugger libraries, spare garbage collectors, the Ribbon, notes of libraries) are left out, also from .NET's own list of files.
- **The installer** gets smaller with it: about 54 MB instead of 65.3 MB. 10 MB of that is the smaller program, 1 MB the strongest packing of Inno Setup (`lzma2/ultra64`). Estimated by packing the files the same way, checked against the real installer of 0.1.21; Inno Setup is not on this computer, so the real size comes with the release run.
- **Compared with the old code:** 48 drawn pages (12 pages at 4 sizes) are the same byte for byte, also with a password; the same errors for a wrong password, damaged, empty and missing files. Speed the same (24 drawings in 1,279 against 1,238 ms), no memory leak in 400 documents.
- **Checked in the published program itself**, on a desktop of its own with a test profile: start, previews of a web page, PDF, Markdown, CSV and picture, drawing a PDF page, saving WebP, the tray icon, the host for Windows' previews, an archive, Settings.
- **Tests:** the full set passed at the first run: 1,160 application, 136 updater, 39 packaging, 10 installer and 14 release tests.
- **Looked at and left:** Windows Forms (20 MB, in the installer 5.5; the tray icon and Windows' own previews need it), SkiaSharp (12 MB, in the installer 3.4; saving WebP), precompiling (38 MB larger for 0.1 s).
- **Not verified:** a real update from 0.1.21 to a version without these files, and other Windows versions.

### A tab joins another window (2027-01-01)

Status: **Complete locally; owner review pending.** Based on `41676c7`. Asked for by the owner while trying the local build, to be in 0.1.22: tabs could be dragged out into a window of their own, but not back.

- **Dragging** a tab onto the row of tabs of another Fyltrix window puts it there, at the place where it is dropped (`MainWindow.JoinWindow.cs`). That window shows a line between its tabs meanwhile; the label at the pointer says "to this window". Dropped anywhere else, a tab gets a window of its own, as before.
- **It can't get lost:** it goes over in the same file as to a new window, with both folders, history, order and selection, and closes here only when the other window shows it. If that window is busy with a question, closing, or an older version, the tab stays and the status line says why.
- **The last tab** can be dragged to another window, too; its window then closes. If the tabs of that window were the ones for the next start, the other window keeps them from then on.
- **How:** every window is a process of its own. They ask each other over the existing connection (`CopyLink`, same user and computer only). Which window is under the pointer is asked from Windows, so a covered one doesn't count.
- **Not moved:** pinned tabs and Settings. What can be undone stays with the window where it was done, so it is gone when that window closes.
- **Tests:** passed: 88 related app tests, one of them on the normal desktop. New: joining with place and history, the line while dragging, Esc, the last tab, refusal and no answer.
- **Not verified:** dragging by hand between two real windows, also on two monitors with different scaling. The tests replace only the question which window is under the pointer.

### Toolbar: an icon for each added button, and no button twice (2027-01-01)

Status: **Complete locally; owner review pending.** Based on `61ce81c`. The eighth and ninth of the owner's nine wishes for the version after 0.1.21, which are all built now; the owner chose that doubles are removed automatically.

- **Icons** (`CommandIcons.cs`): each of the commands that can be added has its own, different from all others in the toolbar. Command Prompt, PowerShell, IDEs, file types and custom actions show their program's or file's icon. They were all a plus sign before. Saved searches share one icon, and so do custom actions without a full program path.
- **No button twice** (`ToolbarCommands.cs`): doubles are taken out when the settings are read, also those an older copy writes meanwhile. The toolbar's own button stays; if that was hidden, it is shown in place of the added one, so no command is lost. Back, Forward, Up and Refresh count, too.
- **Settings > Toolbar > More buttons** offers only commands that have no button yet; one that is removed is offered again. "Copy again" entries of the clipboard are no longer offered, because they change all the time.
- **Tests:** the full set passed at the first run: 1,155 application, 136 updater, 39 packaging, 10 installer and 14 release tests. New: an icon for every command and none twice, icons in the toolbar and in the … menu, doubles taken out, what Settings offers.

### Command Prompt and PowerShell in the right-click menu (2027-01-01)

Status: **Complete locally; owner review pending.** Based on `28d8856`. The seventh of the owner's nine wishes for the version after 0.1.21; the owner chose both in the menu over a setting.

- **In the menu** under Open in, each with its program's icon: Command Prompt and PowerShell, for the open folder and also for a folder or drive that is right-clicked. They take the place of Terminal there.
- **How they start** (`Terminal.cs`): in Windows Terminal when it is installed, otherwise in a window of their own. PowerShell is version 7 when that is installed, otherwise the one of Windows. Programs are started by their full path, so a file named cmd.exe in the folder is never started instead.
- **Open terminal here** (toolbar button, command palette, shortcut) goes on opening Windows Terminal with its default profile. New in the command palette: Open Command Prompt here, Open PowerShell here; they can be added to the toolbar.
- **Network folders** (`\\server\share`) offer only PowerShell, because the Command Prompt can't work there.
- **Semicolons in a folder's name** are escaped now: for Windows Terminal a bare one begins another command. Not tried with Windows Terminal itself.
- **Settings > Context menu:** the one entry hides both, and who had hidden Open terminal here doesn't see them.
- **Tests:** passed: 130 related app tests. New: what is started with and without Windows Terminal and PowerShell 7, both entries in both menus.
- **Not verified:** a real start of the two programs; the tests only look at what would be started.

### Folder icons of our own in five styles (2027-01-01)

Status: **Complete locally; owner review pending.** Based on `0ac0651`. The sixth of the owner's nine wishes for the version after 0.1.21; the owner wanted all five drafts, in the sidebar and the file list, chosen by the folder's name.

- **Styles** (`FolderIcons.cs`): Flat (the default), Two-tone, Outline, Badge, Tile, and Windows icons as up to 0.1.21. Chosen under Settings > Appearance, seen at once. Drawn in code with the symbols of Windows' icon font, so they are sharp at any size; no picture files.
- **18 kinds** (Work, Projects, Documents, Money, Downloads, Pictures, Music, Videos, Games, Books, School, Travel, Family, Home, Desktop, Backup, Private, Important) and the plain folder. The name decides, by whole English words; in a longer name the last one that fits counts ("Holiday pictures").
- **Another icon** is picked with a right-click > Folder icon, for one or several folders, in the list and for a favourite. It is saved in Fyltrix' settings, never in the folder, and stays with the folder when it is renamed or moved in Fyltrix, also after Undo. When the folder is renamed elsewhere, its name decides again.
- **Where:** Details, all thumbnail sizes, search results, archives, web folders and Favourites. Drives, Quick access, Recent and tabs keep their icons. With Windows icons chosen for the sidebar, favourites keep those.
- **Changed by it:** in thumbnail views a folder shows its icon, not Windows' preview of its contents; that is back with Windows icons. Favourites show the folder's icon in place of the star.
- **Speed:** 150 pages through 3,000 folders took 6.1 and 7.7 seconds with Flat, 6.2 and 7.6 with Windows icons.
- **Tests:** passed: 332 related app tests, one of them on the normal desktop. New: names, every icon in every style, list, thumbnails and favourites, each style from Settings, picking, renaming and undo. Tests of the star and of Windows' folder icon now choose Windows icons.
- **Not verified:** 125 and 150 % scaling of Windows.

### Order of the favourites: dragging and sort by name (2027-01-01)

Status: **Complete locally; owner review pending.** Based on `1ec4d0c`. The fifth of the owner's nine wishes for the version after 0.1.21; the owner chose sorting once over keeping the list sorted.

- **Dragging** (`MainWindow.FavouriteOrder.cs`): a favourite is dragged up or down in the sidebar, also when it is collapsed to icons. The others make room, as tabs do; the order changes and is saved when it is let go. Esc, or letting go beside the sidebar, puts it back. Near the edge a long sidebar scrolls.
- **Sort by name** in the right-click menu of a favourite puts the list in the order File Explorer uses (Folder 2 before Folder 10). Nothing sorts it again later: the order stays, also after a restart, until the user changes it, and a new favourite goes to the end. Grey when the list is in order already. There is no undo for it.
- **Move up and Move down** stay, also as the way without a mouse.
- **Only Favourites** can be dragged; Quick access, Recent and the drives keep their order.
- **Tests:** passed: 85 related app tests, two of them on the normal desktop. New: dragging with and without the collapsed sidebar, a small movement is still a click, giving up in four ways, scrolling, holding the mouse, sorting once.
- **Not verified:** dragging by hand with a real mouse.

### Drives below This PC in six looks, Compact rows by default (2027-01-01)

Status: **Complete locally; owner review pending.** Based on `5ac04cf`. The third and fourth of the owner's nine wishes for the version after 0.1.21, and three requests made meanwhile.

- **Right-click in the sidebar:** the row has a border and a light background as long as its menu is open, also when the sidebar is collapsed and with the Menu key.
- **This PC** is a row: a click opens it, its arrow (or Left and Right) shows or hides the drives below it. Whether it is folded is kept, as for the other sections.
- **Drives in six looks** (`DriveLooks.cs`): Fine line (the new default), Simple, Ring, Filled row, Cards and Details (as up to 0.1.21). Chosen under Settings > Appearance, where the cards are drawn with the same code as the sidebar. A nearly full drive is marked in every look.
- **Rows and bars:** Compact is the default. The former Default is now called Medium, the former Comfortable Large. Saved choices keep their size, because the numbers in the settings are unchanged; so whoever already had Default gets Medium, not Compact.
- **Cut-off address:** with the address being typed, the text field had 12 pixels for letters that need 17 in Compact, and 16 in Default. The space above and below was subtracted twice.
- **Closing the last tab** closes the window; with one window open, Fyltrix ends. The closed tab doesn't return at the next start, which begins in the start folder. When a running task keeps the window open, the tab stays. Closing Settings as the last tab from its own Close button still opens a folder.
- **Tests:** the full set passed on the final state: 1,127 application, 136 updater, 39 packaging, 10 installer and 14 release tests. The runs before it found three tests that looked too early (fixed, same checks) and one that failed once and wasn't explained: the PDF comment search in `PdfCommentsUiTests` ran into its 30 seconds. It passed in every repetition, and now says what it waits for. New: the marked row, folding This PC, the six looks in both themes, the look switched in Settings, closing the last tab three ways and when it is refused, and that no text is cut off at any of the nine sizes of rows and text.
- **Not verified:** 125 and 150 % scaling of Windows and a screen reader. The pictures in the README still show the old sidebar and row size.

### Show in folder selects the file (2027-01-01)

Status: **Complete locally; owner review pending.** Based on `ba2e589`. The second of the owner's nine wishes for the version after 0.1.21.

- **Before:** "Show in folder" in Chrome or Free Download Manager opened the folder in Fyltrix, but the file wasn't selected: Windows starts the default file manager with the folder only.
- **How Windows does it** (found by trying, `SHOpenFolderAndSelectItems`): after starting the file manager it waits up to 20 seconds for a folder window that shows this folder, and hands the files to that one.
- **Now** (`ShownFolder.cs`): having opened a folder for Windows, Fyltrix lists its window there with documented interfaces, takes the files, selects them and leaves the list. The same in a window that is open already and after a fresh start. A file that isn't listed yet is found by reading the folder again. When the user closed the tab or went on meanwhile, the folder is shown again.
- **Two things that weren't obvious:** the window has to be announced with its place before it is listed, or a waiting request doesn't notice it; and the announcement has to name the thread the window belongs to.
- **Tried with the real request from a separate program:** the file is selected about 0.15 seconds after the folder has opened, with the request waiting 0.3, 1 and 3 seconds; names with `#` and `%`, and two files at once.
- **Tests:** passed: 185 related app tests. Two new ones; one makes the real request and needs the real desktop (`Desktop=Real`), because File Explorer only knows windows of its own.
- **Not verified:** Chrome and Free Download Manager themselves, and the case that Fyltrix has to start first; both need an installed copy with this change. A program that starts File Explorer itself (`explorer /select`) still gets File Explorer.

### Folders inside File Explorer stay there (2027-01-01)

Status: **Complete locally; owner review pending.** Based on `b168d10`. The first of the owner's nine wishes for the version after 0.1.21; the owner chose that folders on the desktop go on opening in Fyltrix.

- **Before:** with Fyltrix as the default file manager, a double-click on a folder inside a File Explorer window opened Fyltrix, because Windows runs the same command everywhere and passes on only the folder.
- **Now** (`ExplorerWindow.cs`): Fyltrix, started this way, looks whether a File Explorer window is in front and exactly this folder is selected in its visible tab. Then that window goes there, with its Back button working, and Fyltrix ends. Otherwise Fyltrix opens the folder as before.
- **The menu entry "Open in Fyltrix"** has a command of its own (`Fyltrix.Here`) and always opens Fyltrix. Copies that were the default before get it at their next start; the uninstaller removes it.
- **Not chosen:** hiding the default entry would leave File Explorer completely alone and cost no time, but folders on the desktop would open in File Explorer, too.
- **Tried in File Explorer windows opened for it (owner's approval), by calling the check directly:** a folder, names with `#`, `%` and `&`, a shortcut to a folder, two folders together, and a drive stay; nothing or another folder selected goes to Fyltrix. The check takes about 0.15 seconds, the start of Fyltrix before it about 0.16.
- **Tests:** passed: 67 related app tests, packaging 39, installer 10. New: what stays and what doesn't, entries of an older version, the second command.
- **Not verified:** a real double-click through Windows, which needs an installed or portable copy with this change; a window with several tabs; File Explorer set to open each folder in its own window (not followed).

### Release 0.1.21 published (2026-12-31)

Status: **Published by the owner as Latest at 07:41 UTC.** Tag `v0.1.21` at `622c3fa`.

- **Contents:** the redesigned PDF Compare with its comments sidebar, the name box when renaming, the lost-selection fix, comments in narrow and slow PDF windows, and the larger F in the icon. Notes: `CHANGELOG.md`, 0.1.21.
- **Runs:** the first manual run 52853422486 on `f2bcaab` was red (two tests, a real fault in narrow PDF windows). After the fixes the manual run 52921421510 and the tag run 52923131115, both on `622c3fa`, were green at the first try: 1,110 application, 136 updater, 39 packaging, 10 installer and 14 release tests.
- **Checked before signing:** checksums and provenance of ZIP and Setup for this tag and commit, ZIP contents, version, the new icon in launcher, application and Setup, and the notes. Signed once.
- **Checked after publication:** six files; manifest and signature are byte for byte the signed ones; both packages, downloaded publicly, match the manifest; the public check offers 0.1.21 to 0.1.18 and 0.1.20, and reports 0.1.21 as up to date.
- **The owner's installed copy** is 0.1.20, with 0.1.18 as the previous version, so that update worked.
- **Open for the owner:** the update to 0.1.21 from inside the application, and the icon of the taskbar pin afterwards. Not checked by anyone: 125 and 150 % scaling, the light theme and a screen reader in Compare.

### Release 0.1.21: the original logo, only bigger (2026-12-31)

Status: **Complete locally; owner review pending.** Based on `510a227`, for 0.1.21, which is not tagged yet.

- **Decided by the owner after several rounds of drafts:** the original logo stays as it is; it only had to be bigger. The green edge and the changed proportions of the entry below are gone, and the flat drafts were not used.
- **Now:** exactly the drawing of 0.1.15 to 0.1.20 (white F with the folder tab, green branch with its point, dark rounded square), with only the F scaled up: by 32 % up to 48 pixels (taskbar, title bars, lists), by 16 % above. In the taskbar the F is about 21 of 24 pixels tall; it was 16. The square already filled all 24.
- **Sizes in the file:** 30 and 36 are new, for the taskbar at 125 and 150 %. Up to 48 the stem and the top begin on whole pixels.
- **Unchanged:** identity, launcher, installer, updater. Pins of the installed copy get the new picture at the first start after the update.
- **Tests:** a new one checks the size and place of the F, and that there is no border, at all 12 sizes. Passed: 71 related app tests, packaging 39, installer 10. The full app set was not repeated; the Release run on GitHub does that.
- **Not verified:** Alt+Tab, 125 and 150 % scaling, the installed update.

### Release 0.1.21: the icon looks as large as others in the taskbar (2026-12-31)

Status: **Complete locally; owner review pending.** Based on `eb7f174`, for 0.1.21, which is not tagged yet. Asked for by the owner with a taskbar screenshot; investigation first, then approved.

- **Cause:** the artwork, not a cache or a wrong file: the owner's pin and Start menu shortcut already use the current logo. The square (`#0C1210`) can hardly be told from a dark taskbar (`#232323`), so only the F was seen: 14 x 16 of 24 x 24 pixels, while VS Code, Git and WhatsApp show 24 x 24. The F's branch sat at 64 % of its height, so only a stub of the stem was left below it.
- **Now** (`tools/LogoGen`, one definition for all files): a thin edge in a darker shade of the brand green (`#2F8F5B`) shows the whole square; the F is 16 % larger, its branch higher and shorter, the stem longer below it, and it stands a little further right because its weight is on the left. Same symbol and colours otherwise.
- **Small sizes:** stem and top begin on whole pixels. 30 and 36 pixels are new, for the taskbar at 125 and 150 %. At 100 % Windows most likely shrinks the 32-pixel image to 24 (closest match in the screenshot), so its edge is one pixel wide after that.
- **Identity, launcher, installer, updater and shortcuts are unchanged.** The installed Fyltrix points its own pins and shortcuts to the new logo at its first start after the update (`ShortcutLogo`, since 0.1.16).
- **Tests:** a new one checks edge, size, place and balance of the F in all 12 sizes, and fails on the old icon. The fingerprint of the approved logo in `RebrandingTests` is the new one. Passed: 63 related app tests, updater 136, packaging 39, installer 10, release 14. The full app set was not repeated for this change of pictures; the Release run on GitHub does that.
- **Not verified:** the real taskbar, Alt+Tab, and 125 and 150 % scaling. The comparison pictures put the new icon into the owner's screenshot.

### Release 0.1.21: comments in narrow PDF windows (2026-12-31)

Status: **Complete locally; owner review pending.** Based on `f2bcaab`. The version stays 0.1.21; it is not tagged.

- **Red run:** the manual run 52853422486 on `f2bcaab` failed: 1,098 of 1,100 app tests; `Choosing_quickly_always...` and `A_click_on_a_comment_in_the_PDF...` found no box around the comment ("no layout 326 1261").
- **Cause, a fault in Fyltrix:** `PdfPageOutline` took the room around the pages for a fixed 14 and 10 pixels. It grows and shrinks with the zoom, and is that size only at 100 %. In narrow viewers the page height and width then didn't agree, and Fyltrix drew no box and didn't understand clicks. Opened at 11 window widths from 900 to 1,040 pixels, the old code failed at every one. It wasn't seen before because the checks were made in wide windows, and because the older way through Windows' accessibility interface often helped out.
- **Fix:** the room scales with the zoom (5.25 points above and below, 3.75 at the sides), checked against the size the viewer tells from 50 to 133 %. The few pixels that stay empty when the viewer rounds its zoom down are allowed for. In wide windows below 100 % the box is slightly more exact, too. A viewer that hasn't laid out its pages yet is waited for.
- **New test:** opens Compare at those 11 widths and compares the box with the size the viewer tells; it fails on the old code.
- **Tests:** the related groups three times each, all passed (204 results).
- **Full set on this state:** app 1,094 of 1,101; updater 136, packaging 39, installer 10, release 14, all passed. Failed: the Compare window 50 pixels off centre (known on this PC); two 30-second waits for the PDF viewer (`Both_panes_use_original...`, `Preview_shows_a_Comments_button...`; passed 4 of 4 repeats on this and the old code); the thumbnail grid (known); `Rename_routes_share... (palette, 160, grouped)`, not repeated yet; and the two `LargeFolderTests` again.
- **Every failing test was followed to its cause (2026-12-31, second part).** No check was removed; two are stricter.
- **Fault, fixed: a selection of many files became one** after sorting, refreshing, grouping or renaming, when the keyboard was used last (the two `LargeFolderTests`; most likely also the thumbnail grid and `Rename_routes_share...`). WPF's list lets the selection follow the keyboard, and Fyltrix moves the keyboard to a row after these. `FolderView.FocusRow` keeps the selection now. New test in Details and thumbnails; it fails on the old code.
- **Fault, fixed: a comment chosen while the PDF viewer was still starting got no box** on a busy computer. Fyltrix gave up after 0.7 seconds; now it waits up to ten while the viewer is starting.
- **Fault, fixed: a PDF that never shows its pages.** Very rarely (once in about 800 quick reloads, with five programs at the same time) the viewer reports a PDF as loaded and lays out no pages; nothing but loading it again helps. `PdfLoadWatch` loads it once more after about eight seconds, not when the file is encrypted (it may be asking for the password).
- **Questions to a viewer** that hang while it replaces its document are given up after three seconds and asked again.
- **Tests that measured something else:** the Compare window "50 pixels off centre" was right: it is moved just as far as needed to stay on the screen, and the test now checks that very place. The palette is measured before it closes itself. Hidden test windows could get the keyboard, so keys typed in other programs ended up in tests: `tools/Test-OnOwnDesktop.ps1` runs the tests on an invisible desktop of their own. 13 tests need the real one (`Trait Desktop=Real`): window placement, holding the mouse, linked scrolling. The last is run again if its positions are wrong *and* somebody used the computer meanwhile.
- **Full set on the final code:** app 1,109 of 1,109, updater 136, packaging 39, installer 10, release 14: all passed, in parallel parts with windows limited to 1,040 x 784; no run was repeated.
- **Not proven:** the recovery on a viewer that is really stuck. It is tested with a simulated one; in about 2,000 more reloads it didn't happen again.
- **Then:** the owner commits, runs the Release workflow again and tags only after it is green.
- **Not checked:** other screen scaling than 100 % with a box on a real screen.

### Release 0.1.21 prepared (2026-12-31)

Status: **Prepared locally. The owner commits, runs the Release workflow, tags, uploads and publishes** ([RELEASING.md](RELEASING.md)). Based on `83d0c06`.

- **Contents:** the redesigned comments sidebar in PDF Compare, the rename box, and the smaller fixes since 0.1.20; see `CHANGELOG.md`. The README describes the sidebar now.
- **Checks:** `Set-ReleaseVersion.ps1` and `Test-Release.ps1` passed. The full test set ran once before the version was set (results in the entry below); after it, 67 related app tests, updater 136, packaging 39, installer 10 and release 14: all passed.
- **Linked scrolling test** (`Native_pdfs_synchronize_both...`): fails now and then on this PC. In 5 more tries each it failed once on this code and twice on the released 0.1.20, so it isn't new. The likely reason was found before 0.1.20: test windows are active for a moment, and a key typed elsewhere on the PC then scrolls the hidden PDF. That would also explain the two `LargeFolderTests` in the entry below, but it isn't proven.
- **Not built here:** start program and installer; this PC lacks the tools, GitHub builds them.

### Rename box, and two buttons less in Compare (2026-12-31)

Status: **Complete locally; owner review pending.** Based on `99768d7`. Last step of the Compare redesign and rename specification.

- **Compare:** "Jump to annotation" and "Copy" are gone from the comment details (owner's wish). Clicking the chosen comment again in the list, or Enter there, goes back to it in the PDF. Its text can still be selected and copied with Ctrl+C or the right-click menu.
- **Right-click in a name being typed** opened the file's menu. Two causes: the list opened its own menu for every right-click, and the press also reached the file's row, which took the keyboard and so ended the rename. Both now leave the name box alone (`FolderView.cs`, `FolderView.Rename.cs`); the menu for text opens, and text, selection and rename stay. In Details and thumbnails.
- **Pointer:** the one for text everywhere in the name, also over the selected part.
- **Menu for text** (`TextMenu.cs`, every text box): Undo and Delete are new. Delete only with a selection. Read-only text has neither.
- **Undo in a name** starts fresh with each rename, because the list uses its rows again for other files.
- Enter, Esc, clicks elsewhere, invalid names and switching tabs or programs already worked as specified and are unchanged.
- **Full test set, once:** app 1,095 of 1,100; updater 136, packaging 39, installer 10, release 14, all passed. The five:
  - Compare window 50 pixels off centre (`MonitorPlacementTests`): known on this PC, also with older code.
  - Keyboard in the thumbnail grid (`Thousands_of_files...`) and linked PDF scrolling (`Native_pdfs_synchronize_both...`): repeated 5 times each on this code and on `99768d7`; both fail now and then on both (grid 2 and 1 times, scrolling 1 and 2 times).
  - Two in `LargeFolderTests`: after sorting, only one file was still selected. Not seen again in 13 repeats on this code and 13 on `99768d7`. **Cause unknown**; the code for sorting and selecting wasn't changed.
- **Not checked:** a real mouse on a real screen (events were raised in off-screen windows).

### PDF Compare: the box and clicks went to the wrong window (2026-12-31)

Status: **Complete locally; owner review pending.** Based on `200fdae`, together with the entry below. Reported by the owner: jumping between PDF and list wasn't reliable, and the box appeared in the preview of the main window instead of in Compare.

- **Cause:** all viewers of Fyltrix share one browser. The page of a PDF was looked for by its address alone, so with the same PDF in the main window's preview, that one could be taken: the box was drawn there, and clicks in Compare were worked out with its scroll position. No test had the same PDF open twice.
- **Fix** (`PdfPageOutline.AttachAsync`): only the page inside this very viewer. A new test opens both PDFs in two other viewers each, before and after Compare, and clicks; it fails with the old code.
- **Two more reasons for "sometimes not":** (1) before working out a click, Fyltrix asked Windows where the page area is, which it doesn't always say; it isn't needed. While a viewer is still fitting its pages its measures don't agree; that is waited for now. Pages narrower than the viewer (sidebar hidden, wide screen) are supported the same way. (2) Choosing quickly, or changing the document at the same moment: an older request removed the newer box. Boxes are numbered now; new test with 25 quick rounds.
- **The Preview pane** uses the same way to find a comment, no longer the accessibility interface first.
- **Checked** with the real main window (off-screen) previewing `cv.pdf`, Compare beside it, and copies of the owner's two PDFs: every comment clicked, with the sidebar open and hidden, three rounds: 132 of 132 right, at most 0.1 seconds, no box in the preview.
- **Tests, only related ones:** all passed in the last rounds.

### PDF Compare: one bold box around the chosen comment (2026-12-31)

Status: **Complete locally; owner review pending.** Based on `200fdae`. Asked for by the owner after step D: the highlight should be easier to see, like the dashed box after a click in the PDF, and it felt inconsistent.

- **Why it felt so:** after a click in a PDF the viewer draws a black dashed box of its own; from the list there was only our thin green line. That box also stayed on the comment clicked before when another one was chosen in the list, so two looked chosen. Choosing itself was right in 44 of 44 tries (every comment of two PDFs of the owner, from the list and by clicking).
- **Now** the same box for both ways: black and white dashes on the comment's edge, where the viewer draws its own, and a green ring around it. It lights up briefly when a comment is chosen, unless animations are off in Windows.
- **Always one box:** the viewer drops its own only for a click, so it is given one on the grey edge beside the pages, without moving the mouse or taking the keyboard, and only after the user has clicked in that PDF. Not when the page is scrolled sideways: there may be paper at the edge. Only the active document has a box; it is there again when one comes back to it, as in the owner's design.
- **Clicks:** also between the marked lines of a comment and on its whole box, with Shift or Ctrl, and slow or slightly shaky ones (up to 5 pixels). The viewer took all of these for the comment, the sidebar didn't.
- **Tests, only related ones:** all passed in the last rounds except one, once: linked scrolling not ready after 30 seconds with four groups at the same time. Repeated 15 times under load: passed. The log showed the viewer itself starting up to 12 seconds late, no hang. New: a picture test that the viewer's box goes and only one is left.
- **Seen in the real window** on the owner's second monitor with copies of the owner's two PDFs (deleted afterwards).

### PDF Compare, step D: click in the PDF, and the design on a real screen (2026-12-31)

Status: **Step D complete locally; owner review pending.** Based on `b58878e`. Step E (rename box) and then the full test set are left.

- **Both ways** (owner's wish): a click on a comment in a PDF, on its words or on the small note icon above them, chooses it in the sidebar, which opens if it was hidden. The page doesn't move. This is the one exception to "a click in a PDF doesn't change the active document". Any other click, selecting text and double-clicks change nothing. Only in Compare.
- **Place of a comment by calculation:** the viewer goes on telling where its pages were before it was resized, until it is scrolled. Compare now works the layout out from the measured size of all pages, in two ways that must agree (`PdfPageOutline.Model`), and only otherwise asks the viewer. Proven in pictures of the real viewer after scrolling, zooming and resizing. No more waiting for the viewer in long documents.
- **The sidebar takes its room before the PDFs load:** before, they were fitted to the wide window and then cut off at the side.
- **Seen on the owner's second monitor** with a separate test window (1920 x 1080, 100 %), with copies of two PDFs of the owner and with a sample like the one in the design (Arabic, Bengali, Chinese, Danish, French, German, Italian, Polish). Photographed and measured against both screenshots: the edges of toolbar, headers, tabs, search, list and buttons are within about 2 pixels, colours the same or a few steps apart. The owner's files are byte for byte the same.
- **Corrected:** text 13 instead of 12, filled green check box, colour of Copy and of the search box, line spacing in the details, and in a narrow sidebar the date ran into the position and Copy fell below Jump.
- **Keyboard:** all buttons of Compare are reached with Tab, have a ring then, and names for screen readers.
- **Differences that stay:** the viewer's own toolbar (other buttons in this version of WebView2); the folder button in the headers (chosen by the owner); the line between the PDFs 4 wide instead of 2; selected text in the details is tinted light blue instead of white; the comment icon in Jump. Text is drawn by Windows and differs slightly from the design's font.
- **Not checked on a screen:** other scaling than 100 %, light theme, a screen reader; clicks with a real mouse (messages were sent to the test window only).
- **Tests, only related ones:** all passed in the last rounds.

### PDF Compare, step C: comment details; the outline is part of the page (2026-12-31)

Status: **Step C complete locally; owner review pending.** Based on `071f4b0`. Steps D (visual match, languages, narrow windows, on a screen) and E (rename box) are not started.

- **Outline inside the page** (`PdfPageOutline.cs`; the owner's idea, after the window above the viewer lagged): the viewer shows a PDF as one long page that scrolls like a web page. An empty frame laid over the comment there moves with the text and grows with it when zooming. The PDF and its file are not touched, nothing is read from the page, only numbers are handed over. It uses WebView2's public DevTools protocol, but how the viewer is built inside is Microsoft's: if a later version doesn't allow it, the window of step B takes over by itself.
- **Measured in pictures of the real viewer** (off-screen): black blocks with a comment exactly on them; the frame is 0 to 6 pixels around the block before and after scrolling and zooming, also in the very next picture after a scroll. The file is byte for byte the same. This is a permanent test.
- **Details** (`CompareCommentDetails.cs`): author, date, whole text and replies as selectable text with the usual text menu; Copy for the whole comment, Ctrl+C for what is selected; Previous and Next with the position; Jump to annotation. At most a little more than half of the sidebar's height; a long text scrolls, the buttons stay. Missing details leave no gap.
- **With a search,** Previous and Next go through what it found ("2 of 7 found"). A chosen comment the search doesn't list stays shown.
- **No card above the PDFs any more** in Compare. If the place wasn't found exactly, the details say so. The Preview pane keeps its card.
- **Each text runs the way its language does,** in the list and in the details, by its first letter; the window stays as it is.
- **Found and fixed:** a PDF with a page that has nothing on it: no comment in it could be found, because the viewer says such a page reaches to the end of the document. Searching for a number found all comments of that page; now only "page 3" means a page.
- **Limit found:** a PDF in which every page is empty except for comments gives no page positions; then only the page is shown.
- **Tests, only related ones:** with new ones for the details (15) and the outline (1). All passed except `TextMenuTests.Commands_are_available...` in one round (it needs the keyboard focus; five of five when repeated). The clipboard is replaced in tests.
- **Visual verification on a screen: NOT VERIFIED** (step D).

### PDF Compare, step B: two documents, compact list, lasting outline (2026-12-31)

Status: **Step B complete locally; owner review pending.** Based on `079c166`. Steps C (details), D (visual match, languages) and E (rename box) are not started.

- **List** (`CompareCommentList.cs`): a line per comment with its kind and number of replies, below page headings, in the order of the page as displayed; comments without a position come last, no place is guessed. A click on the line shows the comment (owner's wish; no Show button), a second click goes back to it. Arrow keys, Home, End, Page Up and Down, Enter.
- **Search** in the document's text, authors, replies, kind and page; every word must be found. Upper and lower case don't matter, accents and vowel signs do. Esc clears it first, then closes the window.
- **Active document:** green tab, green line and tint in its header. Chosen with the tab or the header, never by a click or scrolling in a PDF.
- **Belongs to the document:** selection, search and place in the list. **Swap** moves the viewers instead of loading both PDFs again, so zoom and page stay, too. Page groups can't be folded, as in the owner's screenshots.
- **Outline** (`PdfAnnotationHighlight.cs`; owner's wish after step A): it stays until another comment is chosen, also when the card is closed. The viewer reports its position only about every 85 ms while a page moves, so the outline would trail behind; it is hidden while the page moves and shown at the comment again about a quarter of a second after it rests. Cut off at the viewer's edge; hidden when zoomed wider than the viewer, where its place isn't certain. Now a window that belongs to Fyltrix, no longer above other programs. In the Preview pane it also stays, until the card is closed.
- **The card is never on the comment:** right, left, below or above it. It goes in step C.
- **Found and fixed:** a question to a viewer that is being closed can hang for up to half a minute and held up all later ones, very likely the cause of "reveal finished" on GitHub. Every comparison and search now has its own thread. A comment chosen before the PDF is shown waits for it.
- **Tests, only related ones:** 70 in the last round for linked scrolling, recovery, themes and annotations; before that the new list tests four times at once with the sidebar, preview and position tests, 115 of 115. With 1,500 comments: 16 rows made, choosing 46 ms, search 71 ms.
- **Visual verification on a screen: NOT VERIFIED** (step D).

### PDF Compare, step A: comments in a sidebar (2026-12-31)

Status: **Step A complete locally; owner review pending.** Based on `8b95f17`. The owner's design (two screenshots) is built in five steps: A layout, B tabs and list, C details, D visual match and languages, E rename box. B to E are not started.

- **Sidebar:** `CompareCommentsSidebar.cs`, a column of its own at the right, 344 wide, resizable (at least 240) and collapsible. It never covers a PDF. By itself it opens only when there are comments, and gives way in a window narrower than 880; the Comments button always opens it. Width and open or closed are remembered: `CompareComments`, `CompareCommentsWidth` (new settings; none renamed or removed).
- **In it for now** the two lists as they were, one at a time behind a tab. Steps B and C replace them. Choosing a comment still shows the card and the outline.
- **Toolbar:** Side by side / Text diff, Swap, Sync scrolling at the left; Comments with the number of both PDFs at the right. File names are in the PDFs' headers; there, a folder button chooses a different file. The text diff has no such headers, so names and choosing stay in the toolbar. Below 900 only icons, with tooltips.
- **Green in Compare in every theme** (the owner's choice), with the greys of the chosen theme: `Theme.ReviewLook`, four new colours. The owner's Amber theme gives the greys of the screenshots.
- **Kept:** the Preview pane has its Comments button and popup as before. One test demanded that Compare has no permanent comments panel (decision of 2026-11-03); it now checks the sidebar, which replaces that decision.
- **Home icon:** with sidebar icons in the theme's colour, Home was always grey. It now has that colour, also in its tab.
- **Tests:** at the owner's request only related ones until all steps are done: 126 of 126 (PDF compare and comments, preview recovery, sidebar, settings, themes): seven new, two changed. Pictures without the documents in all six themes: the PDF viewer can't be captured off-screen.
- **Visual verification on a screen: NOT VERIFIED,** planned for step D, where the owner allowed a test window.
- **Differences from the screenshots so far:** no active look of the PDF headers yet (B); the line between the PDFs is 4 wide instead of 2, so that it can be grabbed.

### Linked scrolling of PDFs is ready at once (2026-12-31)

Status: **Complete locally; owner review pending.** Based on `6dd1e1f`, for the version after 0.1.20.

- **Cause of the red runs on GitHub, seen on this PC:** the scroll link signed on and off for accessibility events. That sometimes held its thread for 2 to 6 seconds each time, and every following comparison waited for it, up to the tests' 30 seconds. While it hung, sleeping windows of Windows Settings (three threads, two seconds each) did not answer. Alone, signing on took 3 ms even with Settings asleep, so what exactly triggers it is not known.
- **Fix:** no events any more (`NativePdfAccess.Look`). The position is read about seven times a second, 25 times while something moves or right after a key or mouse button; not while minimised. One reading takes 0.14 ms. The wheel is mirrored as before. Documents that become ready late (password) are looked for every two seconds.
- **Measured:** released at most 51 ms after closing, before 4 to 6 seconds.
- **Finding a comment** in a viewer that has just opened: it could give up while the viewer still ignored scrolling. For up to 3 seconds it now goes on until the comment is in view. Under load (five copies at once) it found 375 of 375; before the change it failed about once in 100, also with the code of 0.1.19.
- **Tests:** two full rounds before the last change, only to finding comments: application 1,033 and 1,034 of 1,036, updater 136, packaging 39, installer script 10, release scripts 14. After it, the PDF and preview part again: 108 of 108. Failures of the full rounds: finding a comment (fixed since) and `MonitorPlacementTests` (compare window 50 pixels off centre; command palette on the second monitor). The first fails with the old code, too; the second was not compared. Two new tests.
- **Not verified:** scrolling with the scroll bar or keyboard on a real screen; the other side may follow up to 0.15 seconds later than before.

### Release 0.1.20 published (2026-12-30)

Status: **Published by the owner as Latest at 17:41 UTC.** Tag `v0.1.20` at `b45c53e`. 0.1.19 was never published; its contents are in 0.1.20.

- **Runs:** the manual run 52798040600 was green, 1,034 of 1,034 application tests. The tag run 52800845609 failed at first on one test and was green when the owner ran it again, 1,034 of 1,034.
- **Checked before signing:** checksums and provenance of ZIP and Setup for this tag and commit, ZIP contents, version and notes.
- **Checked after publication:** six files; manifest and signature are byte for byte the signed ones; the package digests match the manifest; the public check offers 0.1.20 to 0.1.17 and 0.1.18, and reports 0.1.20 as up to date.
- **Open, first for the next version:** the test that failed (`NativePdfCompareTests.Both_panes...`, linked scrolling not ready after 30 seconds). Likely reason, not proven: a new Compare window waits until Windows has released the scroll link of one closed before. It can delay linked scrolling in the application and fail a release run again.
- **Open for the owner:** the first update with the new button, from the installed 0.1.18 to 0.1.20.

### Release 0.1.20: two more tests that depended on luck (2026-12-30)

Status: **Complete locally; owner review pending.** Based on `7409567`. Only tests changed; the version stays 0.1.20 and is not tagged yet.

- **Why:** the manual run 52793794934 on `7409567` failed on two tests, 1,032 of 1,034 passed. Both PDF tests that had failed before passed; the comment one took 1.0 second instead of about 12.
- **`DownloadTests.Ticked_downloads...`** expected "Downloading" at one moment while the slow computer was still at "Connecting". It now waits for "Downloading"; a download paused by mistake still fails it.
- **`ArchiveFixtureTests.Encrypted_zip...` (zipcrypt):** this old encryption checks a password with one byte, so one wrong password in 256 is only found out from the data. Tried with 3,000 wrong passwords: 11 got that far; Fyltrix reported an error each time and left no file. The test now accepts this case and checks exactly that; before, it did not cover it.
- **Tests:** both groups (33 tests) passed five times at once; the rare case also forced with 900 wrong passwords. The other suites were not run again, as the application did not change.
- **Open:** in that rare case the message says the archive may be damaged, not that the password is wrong.

### Release 0.1.20: comments in PDFs are found at once (2026-12-30)

Status: **Complete locally; owner review pending.** Based on `33b003a`. The version stays 0.1.20; it is not tagged yet.

- **Why:** the manual run 52788165918 on `33b003a` failed on `PdfCommentsUiTests.Preview_shows_a_Comments_button...` ("reveal finished", 30 seconds). `PdfCommentSyncTests`, fixed before, passed there.
- **Two faults in Fyltrix, both fixed.** (1) Finding a comment shared one thread with the scroll link of Compare. Releasing that link after closing a Compare window took Windows 4 to 6 seconds here, and a comment chosen meanwhile waited. It now has its own thread (`NativePdfAccess.cs`). (2) Windows can report no position for a page out of view. All pages were then refused, and Fyltrix gave up after 8 seconds although the page with the comment had a position (`NativePdfLocator.PagesMatch`, with a new test).
- **Measured here:** the failed test takes 1.3 seconds instead of 12.5, and the comment is found. All earlier green runs on GitHub needed about 12 seconds, too. What filled the rest of the 30 seconds on GitHub was not recorded; a slower release there is the likely reason.
- **Tests:** full set on a copy, windows limited to 1040 x 784: application 1,032 of 1,034, updater 136, packaging 39, installer script 10, release scripts 14. All 106 in the part with PDF and preview tests passed; the PDF comment tests also ran four times at once: the test that failed on GitHub passed all four, `PdfCommentsListTests.Reopening_the_list...` (a known random one) failed in one. The two failures of the full set: `DriveUsageRefreshTests.A_volume_arriving...` passed 5 of 5 when repeated; `MonitorPlacementTests.Dialogs_and_tool_windows...` (compare, not maximized) fails every time on this PC now, by 50 pixels, also with the code from before web folders, which passed it earlier. The cause on this PC is not known; it passed in the GitHub run.
- **Open:** the release of the scroll link itself still takes Windows some seconds. A Compare window opened right after another was closed may get its scroll link later.

### Release 0.1.20 prepared, superseding the failed v0.1.19 tag (2026-12-30)

Status: **Prepared locally. The owner commits, runs the Release workflow, tags, uploads and publishes** ([RELEASING.md](RELEASING.md)). Based on `79fb1e7`.

- **Why not 0.1.19:** its manual run 52777242340 passed, but the tag run 52779794624 failed twice on one test, `PdfCommentSyncTests.Native_pdfs_synchronize...` ("External native input driver timed out", at the first scroll). No draft was made and nothing was signed. The tag `v0.1.19` stays unused, like `v0.1.11`; the notes moved to 0.1.20.
- **The test:** a small PowerShell program scrolls the PDF in place of a user. Its 10 seconds included PowerShell's own start. Now the start has 30 seconds, scrolling 10, and a helper that hangs is started again (three times at most). It reports its steps, so a next failure shows where it stopped. Where the time went on GitHub is not known. What is checked about Fyltrix is unchanged, except that the wait for the release of the scroll link after closing went from 10 to 30 seconds: it always takes about 6.
- **A fault found in Fyltrix and fixed** (`NativePdfAccess.cs`): in the comparison of two PDFs, a click on a comment was lost when that PDF was still moving, or was taken back by a late report of the earlier position. New check in the same test; it fails on the old code.
- **Tests:** at the owner's request only this test was run. After the fix 19 of 19: 17 under load (five and six copies at the same time, windows limited to 1040 x 784) and 2 with normal windows; also once with a helper made to hang. **The other suites were not run with this change**; the Release run on GitHub does that. `Set-ReleaseVersion.ps1` and `Test-Release.ps1` passed.
- **Open:** (1) While this test scrolls, its hidden windows briefly become the active window. A space typed elsewhere at that moment scrolls the hidden PDF by one page; this explains the earlier local failures with 81% instead of 37%. It can still happen on a PC in use, not on GitHub. (2) With six copies at once, before the last fix, one test program ended with a stack overflow inside Windows' accessibility code, without Fyltrix code in its call list; four or five others stopped receiving scroll messages in the same round. Not seen again in the 19 runs. Cause not known.

### Release 0.1.19 prepared (2026-12-30)

Status: **Prepared locally. The owner commits, runs the Release workflow, tags, uploads and publishes** ([RELEASING.md](RELEASING.md)). Based on `a2d58b5`.

- **Contents:** web folders with playback and downloads, the download manager, the browser add-on, closing during file work, the one-row toolbar, the Home icon. Notes: `CHANGELOG.md`, 0.1.19. `Set-ReleaseVersion.ps1` and `Test-Release.ps1` passed. 0.1.19 is unused online; the latest release is 0.1.18.
- **Last change before the release:** an installed copy takes over the browser connection from a copy that was only tried out (the owner's Chrome is connected to the local build).
- **Tests with version 0.1.19 and windows limited to 1040 x 784:** application 1,031 of 1,033, updater 136, packaging 39, installer script 10, release scripts 14. The two depend on the keyboard focus (TextMenuTests.Selection_and_caret…, new among the random ones, and the known ThumbnailGridTests.Thousands_of_files…); both passed 5 of 5 times when repeated, as on the code of 0.1.18. The self-contained application was published and reports 0.1.19.
- **New tests looked through** for what depends on the computer. The check for Windows' house icon is limited to normal Windows; GitHub uses Windows Server.
- **Only the Release run on GitHub can check** the start program and the installer; the uninstaller part for browsers (`LeaveBrowser`) is compiled there for the first time.
- **Settings:** three new: `BrowserClicks`, `BrowserClickTypes`, `BrowserHoldKey`. None renamed or removed. Start program, updater, workflow and signing are unchanged.
- **The first update with the new button:** from 0.1.18 to 0.1.19 in the installed copy; still to be seen by the owner.

### The window can close while files are copied or deleted (2026-12-30)

Status: **Complete locally; owner review pending.** Based on `ab93339`. The owner wants it as in File Explorer. Copying stays with Windows; no worker program and no transfer list (decided against on the same day, as was high contrast; cloud storage is put off).

- **Closing the window** during a copy, move, delete, undo, extraction or compression hides it without a question. Windows' progress window stays. Fyltrix ends by itself when everything is finished. Before, closing was refused for copies and deletes, and cut off extractions.
- **Started again meanwhile,** the same window comes back.
- **Questions and errors** still come: a name that is there already is asked about in a window of its own in front.
- **With downloads or shares running as well,** the question about those stays; "stop" then stops only them.
- **Unchanged:** an update and the end of Windows still wait for file work.
- **Real program on a hidden desktop:** closed 0.4 s after a copy of 3 GB began; the copy went on for 52 s, is identical, and the program ended by itself.
- **Tests:** `BackgroundFileOperationTests`, `BackgroundDeleteTests` changed from "closing is refused" to the new behaviour, with a name question while the window is closed. Full run: application 1,032 of 1,033, updater 136, packaging 39, installer script 10, release scripts 14, all passed but the known random PdfCommentSyncTests.Native_pdfs_synchronize.
- **Not verified:** on a screen, with Windows' progress window; an error while the window is closed.

### Browser add-on for Chrome, Edge and Brave (2026-12-30)

Status: **Complete locally; owner review pending.** Based on `db572c0`. How it works, limits and what the stores need: [BROWSER_ADD_ON.md](BROWSER_ADD_ON.md).

- **The owner's choices:** cookies of the site for that download only, never saved; the folder is asked for each time; all downloads with an off switch (the owner left this one open, the recommended way was taken).
- **Nothing gets lost:** Fyltrix asks the server first whether it gets the same file; only then the browser gives its own download up.
- **Settings > Downloads** connects each browser. The registry is the truth for the connection. The uninstaller removes the entries (`LeaveBrowser`).
- **In real browsers,** invisible and with an empty profile, against a real Fyltrix on a hidden desktop: in Edge 159 and Brave 159, each alone, a file behind a sign-in cookie came to Fyltrix and the browser kept nothing; a file made for a form stayed with the browser. Chrome 159 doesn't let a program load an add-on, so there it wasn't tried.
- **Tests:** `BrowserTests` (10): messages, the same file or not, cookies and redirects, the question, several at once, after a new start, the program of the browser, registration in a place of its own, Settings. Full run with windows limited to 1040 x 784: application 1,020 of 1,023, updater 136, packaging 39, installer script 10, release scripts 14. The three: a count of the settings categories (corrected, passes), ChoiceCardsTests.Arrow_keys (4 of 4 when repeated), and PdfCommentSyncTests.Native_pdfs_synchronize, which also failed on the code before web folders when both ran side by side: of 2 runs of the PDF tests each, single random failures in 2 on this code and 1 on the old.
- **After the owner's first try:** in their Chrome only the first of two steps was done, and Settings said "Connected". It now says that the add-on isn't in the browser yet, leads through the second step with buttons that copy the address and the folder, and says "Works" when the add-on has answered. The download manager's button is always in the toolbar, and it is in the Tools menu. In the list, highlighted and ticked are the same now and can be let go with the mouse. **Fixed:** Brave looks in the place of Chromium, not in one of its own; the first test in Brave had passed only because the one in Chrome ran at the same time. After that: full run, application 1,023 of 1,024 (the known PdfCommentSyncTests.Native_pdfs_synchronize failed), updater 136, packaging 39, installer script 10, release scripts 14; after the correction for Brave `BrowserTests` 9 of 9 and both real browsers again.
- **The owner uses it in Chrome;** right-click > Download with Fyltrix works there. Added at their wish: **a click on a link to a video or music** comes to Fyltrix, as with Free Download Manager; **Alt held down** leaves it to the browser; both are in Settings > Downloads (three new settings: `BrowserClicks`, `BrowserClickTypes`, `BrowserHoldKey`). **The download manager is a table** after the owner's picture of Free Download Manager: name, size, status, speed, added or remaining, server; the total speed green in the middle at the top; its buttons only while several are selected, and a right-click menu with everything. There is no Upload column: nothing is uploaded. Real clicks in Edge 159 and Brave 159: a click, Alt + click, a file Fyltrix can't get, and (Edge) switched off. Full run after that: application 1,030 of 1,031, updater 136, packaging 39, installer script 10, release scripts 14; the one, PdfCommentsListTests.Reopening_the_list (known to fail at random), passed 3 of 3 times when repeated. Afterwards one word changed ("Queued"); `DownloadTests` 28 and `BrowserTests` 10 passed.
- **Not verified:** clicks in Chrome; on a screen, with Fyltrix coming to the front; a real site with a sign-in; the uninstaller (Inno Setup isn't on this computer; the release check on GitHub compiles it).

### Open anyway, several downloads at once, the tab's name and icon (2026-12-30)

Status: **Complete locally; owner review pending.** On top of the parts below; nothing of web folders and downloads is committed yet.

- **A server without a valid certificate** can be opened after a question (the owner's decision "b"; their document of the same day said certificate checks must not be switched off, so nothing is skipped without asking). Only for the folder the user is looking at, only that certificate of that server, only until Fyltrix is closed.
- **Download manager:** a tick box for each download and for all. The bar has Start, Pause, Stop, Remove from list, Delete files (Recycle Bin, asked before) and Clear finished, as icons with their names on hover (the owner's wish); this last change came after the full run, `DownloadTests` passed. A file that can't be deleted stays in the list.
- **The tab is called "Download manager"** and has a green cloud with an arrow; the Downloads folder keeps its blue arrow.
- **Tests:** a local server with an expired certificate: refused, asked once, accepted, another certificate of the same server refused again; ticked downloads in every action. Full run with windows limited to 1040 x 784: application 1,013 of 1,014, updater 136, packaging 39, installer script 10, release scripts 14, all passed but one: PdfCommentSyncTests.Native_pdfs_synchronize (known to fail at random since Stage 0.5) passed 8 of 9 times when repeated, and 6 of 6 on the code before web folders.
- **Not verified:** the question with `ftp.ctgfun.com` itself, on a screen.

### Downloads: folder choice, names, background, the default player (2026-12-30)

Status: **Complete locally; owner review pending.** On top of the download manager; nothing of web folders and downloads is committed yet.

- **Download is in the toolbar,** at its end after Share, only in web folders, for everything selected. The preview beside the files has no Download button any more; the player's own window keeps it. Every Download asks for the folder, once for all; "Download to…" became the same thing and is gone.
- **Names that are there already:** replace, keep both, skip, cancel, also "for all". A replaced file goes to the Recycle Bin when the new one is complete; if it can't go, both are kept. Folders can't be replaced.
- **After closing the window** (the owner approved a background program): the existing background mode of sharing is used, not a second program. Less can go wrong: nothing has to be handed over, and an update knows only one program. Downloads end with that process.
- **Unfinished downloads are kept on the disk** and go on at the next start, also after a restart or a crash.
- **Double-click plays in the default player** (the owner's is PotPlayer, recognised on this computer), Space in Fyltrix.
- **The toolbar stays in one row** (`ToolbarRow.cs`). What has no room is at the top of the … menu, with icon and name; New, Sort, View and Tools are submenus there. In a web folder Download always keeps its place.
- **Fixed on the way:** leaving a video at the moment it had loaded could have ended Fyltrix (only since web folders, never released); pausing at the moment the connection broke off could count as failed.
- **Tests:** `DownloadTests` (20), `WebFolderTests` (36): the toolbar, names, a new start after closing and after a power cut (a file whose end is zeros), damaged lists, closing with each answer, coming back from the background. `ToolbarRowTests` (2): widths from 560 to 1040. Full run with windows limited to 1040 x 784: application 1,002 of 1,002, updater 136, packaging 39, installer script 10, release scripts 14, all passed.
- **After the full run,** when three addresses didn't open for the owner: server names are accepted without http://, and a refused certificate is explained. `ftp.ctgfun.com` lists its files, but its certificate had expired minutes before (2026-12-30, 18:25); `10.90.90.195` is a streaming website; `172.16.50.7` opened (the installed 0.1.18 can't). `WebFolderTests`, `DownloadTests`, `BreadcrumbTests` and `PlacesTests` passed; the full run wasn't repeated.
- **Not verified:** the icon next to the clock, the real start while another copy is in the background, PotPlayer with a real film, the Recycle Bin, a restart of Windows.

### Download manager and the Home icon (2026-12-30)

Status: **Complete locally; owner review pending.** On top of web folders, not committed yet. From the owner's document of 2026-12-30: the download manager with its limit of four, and the toolbar's progress button.

- **The owner's decision on that document:** web folders stay. It asked for FTP and SFTP addresses only, and no lists read from web pages, which would have ended them.
- **One engine for all downloads** (`Core/Web/Downloads.cs`): menu, copy and paste, dragging, and the preview's button. Places are given under one lock, so there can't be a fifth.
- **States:** waiting, connecting, running, stopping, paused, finished, failed, cancelled. "Finished" is said when the file has its final name and its size is the one the server gave. There is no checksum to compare: servers don't offer one.
- **The Downloads tab** and a toolbar button that is there only while there are downloads. A percentage is shown only when all sizes are known.
- **Closing Fyltrix asks first** and then removes unfinished files. Install and restart waits for downloads.
- **Changed from the first version of web folders:** a download can't be undone with Ctrl+Z any more; it could have deleted a film that had finished meanwhile.
- **Home** has the icon of Windows' Home with "Windows icons" in the sidebar, instead of a folder (Windows 11; the line icon of a house before). Web favourites keep the star; Windows would give the browser's icon.
- **Tests:** `DownloadTests` (12): 1, 4, 5, 20 and 100 files with at most four active, counted in the engine and at the server; a paused, cancelled, failed and finished one each make room; 600 random changes from four threads; folders; closing; the tab with its buttons. Full run: application 990 of 993, updater 136, packaging 39, installer script 10, release scripts 14. The three failures were expectations of tests: one more toolbar button, one more command, and connections counted at the test server, which notices a paused one a moment later. Corrected; those classes passed, the downloads three times in a row. The program itself was not changed after the full run.
- **Not done from the document:** a Download button in the toolbar that asks for the folder, and the question Replace / Keep both / Skip (a file with the same name is kept, the new one becomes "name (2)"); downloads that go on after closing or come back after a restart (needs the separate worker, not approved); FTP and SFTP.
- **Not verified:** on a screen; several gigabytes; a real loss of the network.

### Web folders (2026-12-30)

Status: **Complete locally; owner review pending.** Based on `395a75d`. The owner chose web folders before SFTP and FTP: the two servers they use list their files as web pages. Use, limits and technical notes: [WEB_FOLDERS.md](WEB_FOLDERS.md).

- **The owner's choices:** paste the address in the address bar; videos play from the server; a download as well.
- **A web folder is a read-only place like an archive:** tabs, Back and Forward, the address bar's parts, two sides, Favourites, filter, sorting and views work as for other folders. What can't work there isn't offered.
- **No outside library, no new setting.** Three new commands of the right-click menu can be hidden in Settings.
- **Tried on the owner's two servers** (reading only, off-screen): a folder of 1,006 films was read in 57 ms, others in 4 to 10 ms. Five videos (MP4 and MKV, 720p and 1080p) played with sound 0.6 to 2.7 s after opening, the first one including the start of the player; jumping took 0.6 to 1 s. One small file was downloaded.
- **Tests:** `WebFolderTests` (37) with a server of their own on this computer: pages of nginx, Apache, h5ai and IIS, addresses, names, broken and silent connections, a file that changes meanwhile, cancelling, menus, paste, drop, playing. Full run with windows limited to 1040 x 784, while the owner built Fyltrix on the same computer: application 977 of 981, updater 136, packaging 39, installer script 10, release scripts 14. The four failures (PDF comment position, archive browsing, numbered renaming, thumbnail keyboard) passed when repeated alone. Side by side, the largest part of the application tests gave 625 of 626 on this code and 587 of 589 on the code before, with only the known palette test failing on both; single failures of the renaming test (a file in use by another program) also came on the code before.
- **Fixed after the owner's first try:** youtube.com was shown as folders (about, ads, press…). The rule for start pages took any website's links. A page must now be recognisable as a list of files; start pages count only in a private network; a refused address leaves the folder shown. Checked with YouTube, Wikipedia, GitHub, nginx.org and example.com (refused), the owner's two servers, Apache's archive and nginx's downloads (open). Tested again with the download manager, see above.
- **Not verified:** on a screen with the real mouse and keyboard; full screen; subtitles beside a video on a server; a film with sound the built-in player can't decode; VLC (not installed here); a download of several gigabytes; https servers.

### Release 0.1.18 published (2026-12-30)

Status: **Published by the owner as Latest at 10:21 UTC.** Tag `v0.1.18` at `f54f8d3`.

- **Runs:** the manual run 52724908819 and the tag run 52726661447 were green on that commit, each with 944 of 944 application tests, including the two PDF tests that had timed out locally. The changed uninstaller compiles.
- **Checked before signing:** checksums and provenance of ZIP and Setup for this tag and commit, ZIP contents, version and notes.
- **Checked after publication:** six files; manifest and signature are byte for byte the signed ones; the package digests match the manifest; the public check offers 0.1.18 to 0.1.16 and 0.1.17, and reports 0.1.18 as up to date.
- **Open:** the owner's update from inside the installed 0.1.17, and a real uninstall that gives folders back.

### Release 0.1.18 prepared (2026-12-30)

Status: **Prepared locally. The owner commits, runs the Release workflow, tags, uploads and publishes** ([RELEASING.md](RELEASING.md)). Based on `4b8e485`.

- **Contents:** tabs (order, pin, reopen, own window), shortcuts of one's own, tabs and sidebar with the keyboard, delete and undo in the background, one button for updates, very large folders, instant search, Fyltrix as the program for folders. Notes: `CHANGELOG.md`, 0.1.18. `Set-ReleaseVersion.ps1` and `Test-Release.ps1` passed. 0.1.18 is unused online; the latest release is 0.1.17.
- **Tests with version 0.1.18 and windows limited to 1040 x 784**, as on GitHub's computers: application 942 of 944, updater 136, packaging 39, installer script 10, release scripts 14. The self-contained application was published and reports 0.1.18.
- **The two failures are timeouts:** `NativePdfCompareTests.Both_panes_use…` (new among the random ones) and `PdfCommentsListTests.Reopening_the_list…`, while three test programs ran at the same time. Both classes then passed 3 of 3 times alone. The code for PDF previews and Compare is unchanged since 0.1.17. If the Release run shows one, run it again.
- **New tests looked through** for what depends on the computer (menus of Windows, installed programs, screen size, drives, short paths): nothing found.
- **Only the Release run on GitHub can check:** the start program and the installer. This computer has neither the C++ tools nor Inno Setup. The uninstaller part that gives folders back (`GiveFoldersBack`) is compiled there for the first time; compiling doesn't show that it works.
- **Settings:** six new: `PinnedTabs`, `TabsAfterUpdate`, `Shortcuts`, `SearchIndex`, `SearchIndexAdded`, `SearchIndexRemoved`. None renamed or removed. Workflow and signing are unchanged.
- **Good to know:** the update to 0.1.18 still runs with the old window of the installed version, so other Fyltrix windows have to be closed first; the notes say so. Install and restart with the new button is possible from 0.1.18 on.

### Screen check before 0.1.18 (2026-12-30)

Status: **Complete; committed by the owner as `57e0f9d`. Win+E left out.** Based on `99fabd5`. The owner allowed one test with the real mouse and keyboard.

- **Folders work.** With the registration switched on in Settings, a folder opened by another program was in Fyltrix, in front, after 0.41 s; with Fyltrix minimized after 0.33 s. A folder opened inside File Explorer came, too. "explorer <folder>" still opened File Explorer. Switching off removed every entry.
- **Win+E does not work on this computer** (Windows 11 25H2, build 26200). The entry was the same as other file managers write, but Windows went on opening File Explorer, also 25 seconds later and after a restart of File Explorer, which the owner allowed. This way does not work there. **The owner decided to leave Win+E out;** its switch, code and uninstaller part were removed before any release.
- **Shortcuts of one's own and the keyboard work:** Ctrl+Shift+K chosen in Settings pinned and unpinned a tab; Tab, arrows, Enter and Esc in the tabs and the sidebar.
- **Deleting in the background works:** 15,000 files, permanently, in 5.4 s; the question came first, the window answered all the time, and Fyltrix had the keyboard again 0.7 s after the end.
- **Fixed: Install and restart would have refused in every installed copy.** The small start program of an installed copy runs as long as its window, has the same name, and was taken for another window that doesn't answer (`CopyLink.IsLauncher`). It would have cost 0.6 s for each folder opened, too. The earlier update test had started the window directly. Repeated through the start program, with two windows: a successful update and a refused close, both right.
- **Fixed: no file was selected after a delete** when the folder was read again while the question was open. The list compared items instead of paths.
- **A mistake of the test:** the first simulated Shift+Del arrived as Del, and the test's own folder went to the real Recycle Bin. Only that folder was taken out again; the test now can't reach the Recycle Bin.
- **Tests, with windows limited to 1040 x 784:** application 944, updater 136, packaging 39, installer script 10, release scripts 14, all passed. After Win+E had been removed, again: one PDF comments test failed (finding R12) and passed three times when repeated; all others passed.
- **Not verified:** undo of a delete from the Recycle Bin on a screen, the uninstaller.

### Fyltrix as the default file manager (2026-12-30)

Status: **Committed by the owner as `99fabd5`; Win+E was removed afterwards, see above.** Based on `fed4522`. Roadmap Phase 6. How it works, limits and recovery: [DEFAULT_FILE_MANAGER.md](DEFAULT_FILE_MANAGER.md).

- **Settings > Navigation > Default file manager** (the owner's decision): one switch for folders from the desktop and other programs, one for Win+E. Both are off at first. Windows' registry is the truth, so there is no new setting in the settings file.
- **For this user only,** without administrator rights. What was chosen before is kept and put back; a later choice for another program is left alone.
- **A folder opens as a tab** in the window used last, or in the tab that shows it already. A window with an open question, or one being updated, is passed over.
- **Nothing is left behind:** the uninstaller gives folders and Win+E back first. A portable copy that was moved corrects its entries at its next start; Settings warns about moving or deleting it.
- **Limits:** Win+E uses an entry Microsoft doesn't document. "Show in folder" of other programs, the Recycle Bin and the windows for opening and saving stay with Windows. Folders double-clicked inside File Explorer open in Fyltrix.
- **Hidden desktop, real program:** with a window open the folder was handed over in 0.21 to 0.25 s; without one Fyltrix was there after 1.3 s.
- **Tests, with windows limited to 1040 x 784:** `FolderAppTests` (15), in a place of their own in the registry. Application 942, updater 136, packaging 39, installer script 10, release scripts 14, all passed.
- **Not verified:** the real registration on a desktop, Win+E itself, the window coming to the front, and the uninstaller. The installer script could not be compiled here (Inno Setup is not installed on this computer); the release check on GitHub compiles it.

### Instant search with an index of names (2026-12-30)

Status: **Complete; committed by the owner as `fed4522`.** Based on `dd4f429`. Roadmap Stage 4A.

- **What it does:** Fyltrix remembers the file names in the user's Desktop, Documents, Downloads, Pictures, Music, Videos and favourites (the owner's choice). A search there no longer goes through every folder on the disk.
- **It can't give outdated results.** The index only says in which folders a name matches; those are then read as always. Name, size, date and whether a file still exists are those of now. All other conditions of the advanced search work on top of it.
- **It follows changes** that Windows reports. When some were missed, the folders are read again. At each start they are read again in the background; until then the names from the last time give first results and the search on the disk adds the rest.
- **Searched on the disk as before:** other folders, regular expressions, searches without a name, hidden files unless they are shown, and folders behind links.
- **Settings > Search > Instant search:** on or off, add and remove folders, read again, and how many names are known. Three new settings: `SearchIndex`, `SearchIndexAdded`, `SearchIndexRemoved`; none renamed or removed.
- **Privacy:** only names, only on this computer, in `%LocalAppData%\Fyltrix\SearchIndex\names.bin`. Switching it off deletes the file.
- **Left out, with the reason shown:** network and removable drives, external USB disks (watching one would keep it from being removed safely), missing folders, and more than 1,000,000 names in all. A favourite that is a whole drive has to be added by hand.
- **It keeps nobody from renaming folders.** Windows refuses to rename a folder while one inside it is watched, so folders are watched from the top, just below the drive or the user's profile.
- **Not used:** the change journal of NTFS. It would save reading the folders at the start, but reading them takes well under a second here, and it needs more rights or gives incomplete answers.
- **Measured** ([PERFORMANCE_BASELINE.md](PERFORMANCE_BASELINE.md), section 14): the owner's folders 97 ms before, 1 to 2 ms now.
- **Tests, with windows limited to 1040 x 784:** `NameIndexTests` (11): random folders with every kind of pattern, upper and lower case, hidden files; files and folders created, renamed, moved, replaced, hidden and deleted; restart; damaged file. Application 927, updater 136, packaging 39, installer script 10, release scripts 14, all passed. `ThumbnailGridTests.Thousands_of_files…` had failed once in an earlier run (finding R12, not about this work).
- **Not verified:** a real external disk, the page on a screen.

### Very large folders without a pause (2026-12-30)

Status: **Complete; committed by the owner as `dd4f429`.** Based on `8fee4f5`. Roadmap Stage 4B; finding R9.

- **Sorting left the window's thread** (`FolderView.Sorting.cs`). A folder being read is sorted where it is read; one already shown, from 3,000 items on, is sorted beside the window, which keeps the old order until the new one is ready. Very large folders are sorted in four parts at once.
- **The rules of the order did not change;** a test compares every column, direction and grouping with the earlier code.
- **The last choice wins:** another column, grouping, folder or refresh chosen meanwhile is used. The selection is the one at the moment the new order shows.
- **Thousands of selected files** no longer make sorting or refreshing slow: the list knows where each item is (`FileItemList.cs`), and the old selection is cleared before the list is replaced.
- **Less work in the window:** filter and groups are applied once instead of twice; files that are not cut are not repainted.
- **Fixed on the way:** sorting while a search was running lost the results found after it.
- **100,000 files:** the longest wait went from 0.39 to 0.07 s when opening, 0.57 to 0.06 s when sorting by name, 22 to 0.35 s when sorting with half of them selected. All numbers: [PERFORMANCE_BASELINE.md](PERFORMANCE_BASELINE.md), section 13.
- **Settings:** none new, renamed or removed.
- **Tests, with windows limited to 1040 x 784:** `LargeFolderTests` (10); application 916, updater 136, packaging 39, installer script 10, release scripts 14, all passed.
- **Not verified:** a very large folder on a screen, a network folder.

### One button for updates, and nothing to close by hand (2026-12-30)

Status: **Complete locally; owner review pending.** Committed by the owner as `8fee4f5`, together with the keyboard work below. Roadmap Stage 3C.

- **One place, one button:** Settings > Updates shows the state, what is new, and a button for the next step: Check for updates, Download, Install and restart, or Cancel. The separate update window is removed. The notice above the files has the same button. Tools > Check for updates opens the page and looks at once.
- **Nothing to close or switch off by hand:** Install and restart waits for running file operations (it can be cancelled meanwhile), pauses automation, closes tool windows and every other Fyltrix window, and restarts.
- **It asks only what nobody else can decide:** unsaved Settings changes, and whether active shares may end. Unsaved changes in the image editor stop it with an explanation.
- **Several windows:** running copies ask each other over a private pipe (`CopyLink.cs`), open to the same Windows user only. A copy that can't answer (an older version, another user, not responding) stops the update before anything closes. Before, a second window made the update fail after the first had closed. This covers finding R7 for updates started in Fyltrix; the updater's own check by name stays as the last safeguard.
- **All tabs come back** in one window, also those of other windows and also when "restore tabs" is off. New setting `TabsAfterUpdate`, true for that one start; none renamed or removed.
- **When nothing was installed,** Fyltrix goes on, automation too, tabs of windows that had already closed open here, and the page says why.
- **Install on exit** keeps its strict rules, and now waits until the last Fyltrix window closes.
- **Unchanged:** signing, verification, staging, the hand-over, the health trial, the rollback (`src/Fyltrix.Updates`, `src/Fyltrix.Launcher`).
- **Tests, with windows limited to 1040 x 784:** application 906, updater 136, packaging 39, installer script 10, release scripts 14, all passed. `UpdateLifecycleTests` was rewritten for the one button (19 tests); the strict-close tests are unchanged.
- **Complete updates with the real program on a hidden desktop,** in a copied layout without an installer, own settings, a throwaway signing key, and a second window open: a successful update restarted the new version with the tabs of both windows; a failed health trial stayed on the old version; an updater that can't start, and a window that refuses to close, left Fyltrix open.
- **Not verified:** an update of the owner's installed copy, which is possible only from 0.1.18 to a later version. The update **to** 0.1.18 still runs with the old window of 0.1.17.

### Tabs and sidebar with the keyboard (2026-12-29)

Status: **Complete locally; owner review pending.** Based on `11e6137`. The keyboard half of finding R10; a high-contrast mode is the other half and still open.

- **Tab** reaches the row of tabs and the sidebar, each as one stop, and returns to the row that had the keyboard last. A frame in the accent colour shows it, only when the keyboard is used.
- **In the tabs:** Left, Right, Home, End move; Enter or Space opens; Del closes; Down or Esc goes to the files. **Ctrl+Tab and Ctrl+Shift+Tab** switch tabs from anywhere, as before.
- **In the sidebar:** Up, Down, Home, End move; Enter or Space opens; Ctrl+Enter opens in a new tab; Left and Right fold and unfold a section, Left on a place goes to its section; Esc goes to the files.
- **The menu key or Shift+F10** shows the menu of the tab or place.
- **No key acts on the files selected in the list** while a tab or the sidebar has the keyboard: Del there can't delete them.
- **Screen readers** get the name, the kind (tab, button, list item), "selected", "pinned", "open" or "closed", and can press them.
- **Code:** `ChromeRow.cs`, `MainWindow.Keyboard.cs`. No setting is new.
- **Tests, with windows limited to 1040 x 784:** `KeyboardAccessTests` (6) and, for the first time, the 7 of deleting and undoing in the background, all passed. Application 894 of 895, updater 135 of 136, packaging 39, installer script 10, release scripts 14. The two that failed, `PlacesTests.This_PC_shows_each_drive…` and `ApplyTests.Exit_install_commits…`, are not about this work and passed 5 of 5 and 3 of 3 times when repeated; another program was using the processor heavily.
- **Not verified:** real keys on a screen, and a real screen reader.

### Deleting and undoing in the background (2026-12-29)

Status: **Complete; committed by the owner as `11e6137`.** When it was written no test was run, as the owner asked; all were run with the next step, see above. Based on `e3158c0`. The small part of roadmap Stage 3A that the owner chose; a separate process that goes on after Fyltrix closes, and a list of jobs, are not part of it.

- **Copying and moving** already ran in the background. Now deleting (Recycle Bin and permanently), undoing, and removing duplicates do too, on a thread of their own as before for copies. Windows' own progress and questions stay. They have no owner window any more, as for copies: Windows would block the owner while they are open.
- **What the user decides comes first:** the question before a permanent delete and all checks are as before.
- **Undo right after a delete** waits for that delete and undoes it, never an older step. If nothing went to the Recycle Bin, nothing is undone.
- **Undo is strictly one step at a time.** A step that fails stays, and is the one tried again, even if something newer was added meanwhile. Undoing a rename is immediate, as before.
- **The same files are not deleted twice** while they are on their way out; others can be.
- **When a delete is done** the next item is selected as before, unless the user has selected something else, is typing or renaming, or shows another folder.
- **During a long delete** the preview doesn't open a file that is about to go; it would keep it from being deleted.
- **Closing** waits for deletes and undo as it does for copies; so does an update.
- **Tests:** `BackgroundDeleteTests` (7) with a folder of the test instead of the Recycle Bin; two tests of `MultiFileOperationsTests` now wait for the undo of a move.
- **To do before a release:** check on a screen that Windows' progress window and its questions come to the front and give the keyboard back.

### Shortcuts of your own (2026-12-29)

Status: **Complete locally; owner review pending.** Based on `7052697`. Roadmap Stage 2C.

- **Settings > Shortcuts:** 33 commands of Fyltrix's own can have the keys the user wants, or none: click, press the keys, Apply. Among them are 9 with a default (Compare files, preview pane, hidden files, two folders…) and 24 that had no shortcut before (Tags, Batch rename, Folder sizes, Pin tab, terminal…). One can be reset, or the whole page.
- **The usual Windows shortcuts stay as they are (the owner's decision):** 23 commands with 28 shortcuts, as in File Explorer, such as Ctrl+C, F2, Del, Alt+Left, F5, Ctrl+T and Ctrl+Shift+1. They are listed but can't be changed, no other command can take their keys, and a settings file changed by hand can't do it either.
- **Refused, with the reason:** keys of Windows, Ctrl+Alt (AltGr), Enter, Esc, Tab, arrows, single letters, and for commands that also work while typing the keys text needs. Keys of another of Fyltrix's commands are taken over only after a question.
- **One table** (`Shortcuts.cs`) decides what keys do; menus, tooltips and the palette read the same table. It replaces the rules that were written out in the window.
- **Nothing changed for anyone who changes nothing:** a test compares every key with every combination of Ctrl, Shift and Alt with the earlier rules. Two intended differences, both corrections: **Ctrl+Shift+F** opens the advanced search, as the menus say (it went to the search box), and **AltGr** types its character instead of running a Ctrl shortcut or switching tabs.
- **Settings:** one new, `Shortcuts`; none renamed or removed. Keys are saved by name, independent of language and keyboard. What can't be read counts as not chosen. Changes show in other open windows.
- **Import and export** were not built; the roadmap asks for approval first.
- **Tests:** `ShortcutTests` (28). With windows limited to 1040 x 784: application 882 (one test still expected nine Settings pages; corrected and run again), updater 136, packaging 39, installer script 10, release scripts 14.
- **Not verified:** real keys on a screen, other keyboard layouts, a screen reader.

### A tab in a window of its own (2026-12-29)

Status: **Complete locally; owner review pending.** Based on `05f118b`. Second and last part of roadmap Stage 2B; renaming tabs was left out by the owner.

- **How:** drag a tab out of the row (a label follows the pointer; back into the row or Esc cancels), right-click > Move to new window, or the command palette. The window opens under the pointer, inside the work area and in the scale of that monitor, as large as the one the tab came from.
- **What moves along:** one or both folders, Back and Forward, sorting and selection. Undo stays with the window where the change was made.
- **A window of its own is a copy of Fyltrix by itself** (`--moved-tab`, `MainWindow.MoveOut.cs`, `MovedTab.cs`): closing or a crash of one doesn't touch the other, and 0.1.17 made settings and tags safe for several copies.
- **A tab can't get lost on the way:** it closes in the old window only after the new one shows it. If that doesn't happen within 20 seconds, it stays.
- **Not moved:** a pinned tab (unpin it first), Settings, the only tab of a window.
- **The next start** brings back the tabs, position and size of the window the tabs were in. A window opened for a tab leaves nothing for it, or closing it last would replace the whole session with one tab.
- **Automation rules run in one copy only.** Before, every running copy ran them, on the same files. When that copy closes, another takes over within five seconds; rules changed in one copy reach the one that runs them.
- **Shares:** each copy writes only its own shares to `shares.json`. Before, any copy that closed rewrote the whole file, and a second one showed running shares as paused. The file has a new field, `ProcessId`; older versions ignore it.
- **Update checks** are made by the original window only.
- **Settings:** none new, renamed or removed.
- **Tests:** `MoveTabTests` (7), and one of `OtherCopiesTests` rewritten for the new automation behaviour. With windows limited to 1040 x 784: application 852 (one new test assumed a wider window; corrected and run again), updater 136, packaging 39, installer script 10, release scripts 14. The real program, started for a tab that no longer exists, ends by itself without a window.
- **Checked on the owner's screen (2026-12-29, committed as `0cf520f`)** with separate copies, their own settings and test folders. **It found a bug:** a quick drag downwards never began, because the tab took hold of the mouse only after it had seen the pointer move over itself. This also affected reordering in `05f118b`. **Fixed after the commit:** the tab holds the mouse from the press on; `TabManagementTests` has a test for it. Afterwards all checks passed: the label, back into the row, Esc, the new window under the pointer and in front (after 1.2 s), folders, Back and the selected file, the theme following, two folders from the menu, the windows staying open after the first one closed, and the 29 earlier checks of tabs and dragging.
- **Also fixed after the commit:** what was pasted or dropped was sometimes not selected, when Windows reported the change while the folder was being listed. Found by a test that failed once; older than this work.
- **Tests of the corrected code**, with windows limited to 1040 x 784: application 854 of 854, updater 136, packaging 39.
- **Not verified:** a second monitor (only one is connected), and the installed copy starting a second one.
- **Not done:** dragging a tab into another window.

### Tabs: order, pinning, reopening; and where a drop goes (2026-12-29)

Status: **Complete locally; owner review pending.** Based on `8bc076c`. First of two parts of roadmap Stage 2B. The owner wants all of 2B except renaming tabs, and asked for the highlight. Moving a tab to a window of its own is the second part, not started.

- **Where a drop goes:** while files are dragged over the list, the folder under the pointer is marked in the accent colour, in details and thumbnails, as the sidebar already did. If they would go into the folder shown, the list has a frame. Nothing is marked where a drop does nothing.
- **Fixed on the way:** dragging a file over another file of the same folder showed "move", though nothing would happen. Ctrl still makes a copy there.
- **Order:** tabs can be dragged. The others make room; the order changes when the button is let go, Esc puts the tab back. "Move tab left" and "Move tab right" are in the command palette. They have no shortcut: Ctrl+Shift+PgUp and PgDn extend the selection in the file list.
- **Pinned tabs** (right-click a tab) stay at the left with a pin and their name, have no close button, and ignore Ctrl+W, middle click and "Close other tabs"; "Close tab" in their own menu closes them. They open at every start, also when restoring tabs is off. One whose drive isn't connected is remembered for the next start.
- **Reopen closed tab:** Ctrl+Shift+T, the tab menu or the palette. It comes back where it was, with both folders, Back and Forward, and its pin; up to 25, until Fyltrix is closed. Before, Ctrl+Shift+T opened a new tab, the same as Ctrl+T.
- **Settings:** one new, `PinnedTabs`; none renamed or removed. An older version opens the same tabs, unpinned.
- **Code:** `MainWindow.Tabs.cs`, `FolderView.cs`, a colour `Drop` in each theme.
- **Tests:** `TabManagementTests` (9). With windows limited to 1040 x 784: application 845, updater 136, packaging 39, installer script 10 and release scripts 14 passed. Pictures of the highlight, pinned tabs and a tab being dragged were looked at.
- **Checked on the owner's screen (2026-12-29)** with a separate copy, its own settings and test folders: dragging tabs, Esc, pinning, closing and reopening, the highlight in details and thumbnails, dropping, cancelling, and opening a tab under what is dragged. All 29 checks passed.
- **Not verified:** dragging in from another program; many tabs that need scrolling while one is dragged.

### Release 0.1.17 published (2026-12-29)

Status: **Published by the owner as Latest at 16:07 UTC.** Tag `v0.1.17` at `be3a78c`.

- **Runs:** the manual run 52555185019 and the tag run 52557458190 were green on that commit, the manual one with 836 of 836 application tests, including the menu test that had failed once locally.
- **Checked before signing:** checksums and provenance of ZIP and Setup for this tag and commit, ZIP contents, version and notes.
- **Checked after publication:** six files; manifest and signature are byte for byte the signed ones; the package digests match the manifest; the public check offers 0.1.17 to 0.1.15 and 0.1.16, and reports 0.1.17 as up to date.
- **The owner's update from inside the installed 0.1.15 worked** (2026-12-29, 22:13, checked read-only): `current.json` names 0.1.17 and 0.1.15 as the previous version; three seconds after the start the taskbar pin and the Start menu shortcut pointed to the new logo file, with the same target as before; settings are there. The owner did not install 0.1.16. Whether the taskbar shows the new logo is for the owner to see.

### Release 0.1.17 prepared (2026-12-29)

Status: **Prepared locally. The owner commits, runs the Release workflow, tags, uploads and publishes** ([RELEASING.md](RELEASING.md)). Based on `624ad24`.

- **Contents:** several running copies no longer undo each other's changes, and two folders side by side. Notes: `CHANGELOG.md`, 0.1.17. `Set-ReleaseVersion.ps1` and `Test-Release.ps1` passed. 0.1.17 is unused online; the latest release is 0.1.16.
- **Tests with version 0.1.17 and windows limited to 1040 x 784**, as on GitHub's computers: application 835 of 836, updater 136, packaging 39, installer script 10, release scripts 14. The self-contained application was published and reports 0.1.17.
- **The one failure:** `MenuInventoryTests.Submenus_open…` (Light, Large): the menu had closed by itself during the test, while four test programs ran at the same time. Cause unknown. It then passed 10 of 10 times on this code and 10 of 10 on the code before two folders side by side, partly in parallel again. If the Release run shows it, run it again.
- **New tests looked through** for what depends on the computer (menus of Windows, installed programs, screen size), the cause of the failed first runs of 0.1.14 and 0.1.16: nothing found.
- **Settings:** two new, `SecondFolders` and `SideSplit`. None renamed or removed. Launcher, updater, Setup and workflow are unchanged.
- **Good to know:** while a copy of 0.1.16 or older still runs beside 0.1.17, that one can still overwrite the settings.

### Two folders side by side (2026-12-29)

Status: **Complete locally; owner review pending.** Based on `d6f0748`. Roadmap Stage 2A. The owner chose from three clickable mock-ups: an address bar on each side, set per tab, both folders back after a restart, and **no new buttons for copying or moving**: the existing commands act on the side with the focus.

- **On and off:** the "Two folders side by side" button left of Settings, Ctrl+Shift+D, or the command palette. The side in use stays; the other folder is remembered for the next time.
- **The side with the focus** has a frame in the accent colour. It is the window's current folder, so toolbar, menus, shortcuts, sidebar, status and preview act on it as they do for one folder. Copy on one side, click the other, Paste. A click or the keyboard changes sides; F6 does too.
- **Each side has its own** folder, history, address, search and filter, selection, sorting, view and scroll position. A folder refreshing by itself never takes the focus from the other side.
- **Dragging** between the sides works as between folders in File Explorer: moved on the same drive, copied to another, Ctrl and Shift choose. What arrives is selected.
- **Width:** drag the line between them, double-click it for halves. The Name column gives way down to 150 px so that date, type and size stay in view, unless the user sized it. The preview gives way when there is no room.
- **With one folder nothing moved**; the row above it is the same one.
- **Settings:** two new, `SecondFolders` and `SideSplit`; none renamed or removed. An older version reads the file and opens the left folders. Each window keeps its own.
- **Fixed on the way:** folders were refreshed as if every tab were one, which failed when a copy, move or undo ended while a Settings tab was open.
- **Code:** `MainWindow.Sides.cs`; the address row and search box, which existed once, now exist per side.
- **Tests:** `TwoSidesTests` (12). Application 836, updater 136, packaging 39, installer script 10 and release scripts 14 passed. 103 of the application tests also with windows limited to 1040 x 784. Pictures of the window with one and two folders were looked at.
- **Time to open a window** with 200 files, two runs of 13 each: 186 and 206 ms before, 187 and 174 ms after.
- **Checked on the owner's screen (2026-12-29, committed as `df60b91`)** with a separate copy, its own settings and test folders, and a clipboard inside the test: clicks and F6 change sides and take the keyboard along; copy, cut and paste with keys and buttons; dragging across, with Ctrl, and onto a folder; right-click; a rename ended by a click on the other side; search; Ctrl+L; the preview following; the line between the sides; new tab and back; off and on again. All 32 checks passed.
- **Not verified:** Back and a part of the address clicked on a screen (both work in the automated tests or share code with one side); deleting, which would have used the real Recycle Bin; network folders; very large folders on both sides; a screen reader.
- **Not done:** Compare still takes two files of one side.

### Several running copies no longer undo each other's changes (2026-12-29)

Status: **Complete locally; owner review pending.** Based on `da69aae`. Finding R5 of the audit. The owner chose: other open windows show a change at once, and the copy closed last leaves its tabs and window for the next start.

- **Reproduced first:** merely closing a second copy undid theme, text size, a favourite, a folder's view, a custom action and a saved search of the first. A label set in one copy removed the tags set in the other.
- **Saving puts changes together** (`SettingsMerge`): only what was changed in this copy goes over what is in the file. Lists and folder views are put together entry by entry; a single value changed in both is the one saved last. Copies take turns through a lock file in the temporary folder, never in the settings folder, which an update copies and compares.
- **Open windows follow** (`MainWindow.OtherCopies.cs`): about a quarter of a second after another copy has saved, but not under a dialog, an open menu, a selection being dragged or a name being typed. Choices in Settings that aren't applied yet stay.
- **Each window's own:** tabs, position, size, sidebar width and collapse, preview pane and its width.
- **Tags:** a change is made to what is in the file now, not to what was read at the start.
- **Automation** switched on in one copy does not start in the other open one; switched off, it stops in both.
- **A settings file damaged while Fyltrix runs** is kept as a copy before it is replaced, as at the start.
- **No setting is new, renamed or removed**; the file format is the same.
- **Tests:** `OtherCopiesTests` (20). Application 824, updater 136, packaging 39, installer script 10 and release scripts 14 passed; 95 of the application tests also with windows limited to 1040 x 784. Two separate processes saving 100 times each at once lost nothing.
- **Time for one save** (median, before and after): 0.9 and 2.5 ms; with 5000 folder views 3.7 and 11.7 ms; with two copies saving in turn 0.9 and 8.6 ms, with 5000 views 3.8 and 33.1 ms.
- **Limits:** a copy of 0.1.16 or older running at the same time still overwrites the whole file. Automation rules, New-menu templates and shares have files of their own and are still written whole. If automation is on when two copies start, both run the rules (from the source, not tested).
- **Not verified:** two visible Fyltrix windows on a real screen.

### Release 0.1.16 published (2026-12-29)

Status: **Published by the owner as Latest at 13:06 UTC.** Tag `v0.1.16` at `9819444`.

- **Runs:** the manual run 52523001408 and the tag run 52524968184 were green on that commit. The first manual run had failed in a new test, see below. The changed Setup compiled.
- **Checked before signing:** checksums and provenance of ZIP and Setup for this tag and commit, ZIP contents, version, the new logo in launcher, application and Setup, and the notes.
- **Checked after publication:** six files; manifest and signature are byte for byte the signed ones; the package digests match the manifest; the public check offers 0.1.16 to 0.1.14 and 0.1.15, and reports 0.1.16 as up to date.
- **Open:** the update from inside the owner's installed 0.1.15, which has a taskbar pin, and the logo afterwards.

### Release 0.1.16: first Release run failed in the tests (2026-12-29)

The manual run 52521201406 on `3fcd434` stopped at the test step: 802 of 804 passed, two of the new `MenuInventoryTests` failed. Packaging and the first compilation of the changed Setup were not reached. No tag exists; the version stays 0.1.16.

- **Cause:** the tests compare the file menu with a list recorded on the owner's PC. Windows Server also offers "Run as administrator" for PDF files, and Fyltrix shows it where Windows does. The application is right and did not change.
- **Fixed in the tests:** that command is only compared for a program, where every Windows has it. A menu may have 13 entries (a ZIP where Windows offers the command). All differences are now reported at once.
- **Checked:** 46 menu and shortcut tests here, and again in a copy with small windows where every file type has that command.

### Release 0.1.16 prepared (2026-12-29)

Status: **Prepared locally. The owner commits, runs the Release workflow, tags, uploads and publishes** ([RELEASING.md](RELEASING.md)). Based on `4ece15b`.

- **Contents:** the owner's six steps since 0.1.15: inline rename, copying from previews, the text menu, Settings with cards and a text size, the grouped file menu, and the logo of shortcuts and pins. Notes: `CHANGELOG.md`, 0.1.16. `Set-ReleaseVersion.ps1` and `Test-Release.ps1` passed. 0.1.16 is unused online; the latest release is 0.1.15.
- **Tests with version 0.1.16 and windows limited to 1040 x 784**, as on GitHub's computers: application 803 of 804, updater 136, packaging 39, installer script 10, release scripts 14. `PdfCommentSyncTests`, known to fail at random, failed once and was run again alone. The self-contained application was published and reports 0.1.16.
- **First time in this release:** Setup's shortcuts have an `IconFilename`. Only the Release workflow can compile it; Inno Setup and the C++ tools are not on this PC.
- **Settings:** one new, `TextSize`. None renamed or removed.
- **To check after publishing, on the owner's 0.1.15:** pin Fyltrix, update from inside Fyltrix, then look at the logo of the pin, the Start menu and the desktop. This is also the first real update to a .NET 10 version from another one.
- **Status page corrected:** [ROADMAP_EXECUTION_STATUS.md](ROADMAP_EXECUTION_STATUS.md) still said that the main window was in progress.

### Shortcuts and pins keep the current logo (2026-12-29)

Status: **Complete locally; owner review pending. Takes effect with the next release.** Based on `710eed8`. Last of the owner's six steps. The owner chose this fix and wanted pinned icons corrected too.

- **Logo in a file of its own:** `%LocalAppData%\Fyltrix\Logo\Fyltrix-<hash>.ico`. The name changes with the picture, so Windows can't go on showing the one it remembers.
- **Shortcuts correct themselves:** three seconds after the installed Fyltrix has started, a background thread points its shortcuts in the Start menu, on the Desktop and pinned to the taskbar to that file. This also reaches users who only update from inside Fyltrix.
- **Only the icon is changed**, and only if the shortcut opens this installed copy (also an old pin to `app-<version>`) and shows Fyltrix's own icon. Other programs, portable copies and an icon the user chose are left alone. Target, arguments, folder, hotkey, note and AppUserModelID are kept; if a value doesn't come back as before, the old file is restored.
- **New pins** made from a running window get the logo file too.
- **Setup** takes the icon of its shortcuts from `app-<version>\Fyltrix.exe`, a name that is new with each version. (Planned was the logo file itself; this needs no further file in the installation and has the same effect. Fyltrix changes it to the logo file at its first start.)
- **Unchanged:** launcher, updater, recovery, identities. No icon cache is deleted, Explorer is not restarted. This replaces the earlier rule "no shortcut rewriting" in [WINDOWS_TASKBAR.md](WINDOWS_TASKBAR.md) for the icon only.
- **Windows decides** when the taskbar draws anew. `Fyltrix.exe` itself keeps its old icon in File Explorer and in the list of installed apps until Setup runs.
- **Tests:** 5 new (`ShortcutLogoTests`), with real shortcut files in temporary folders. All passed: application 804, updater 136, packaging 39, installer script 10, release scripts 14.
- **Not checked:** the installed application (it needs a release), a real pin, and compiling Setup: Inno Setup is not on this PC, the Release workflow compiles it.

### Taskbar icon: causes found (2026-12-29)

Status: **Investigated; no code changed. The owner chooses the fix.** Sixth of the owner's six steps. Based on `fbc5e4d`.

- **Installed copy on this PC (0.1.15, by Setup):** launcher, application and Start menu shortcut all have the new logo. There is no taskbar pin and no desktop shortcut.
- **Cause 1, after an update from inside Fyltrix:** shortcuts, pins and the relaunch icon of the window all take their icon from the launcher `Fyltrix.exe` in the main folder. The updater deliberately never replaces that file, so the old logo stays until Setup runs once.
- **Cause 2, the delay the owner saw after Setup:** Setup puts a new icon into a file with the same name. Tested with throwaway files: a program that keeps running, as Explorer does, goes on showing the old icon for that name, also 4 s later and after `SHCNE_UPDATEITEM`; a new process sees the new icon at once. A shortcut that is saved again with an icon file of **another name** shows it at once.
- **Inferred, not measured:** that the taskbar takes the button's icon from the Start menu shortcut with the same AppUserModelID. `SHCNE_ASSOCCHANGED` had no effect in the test, but the test program had no message loop, so this says nothing about Explorer.
- **Already right:** window and class icon, one identity (`Fyltrix.Desktop`) for launcher, application and both shortcuts, separate identities for portable copies.
- **Ruled out as fixes:** deleting the icon cache, restarting Explorer (the owner's order), and replacing the launcher during an update (risk for start, rollback and recovery).

### File menu in groups (2026-12-29)

Status: **Complete locally; owner review pending.** Based on `8569589`. Fifth of the owner's six steps. The owner approved the list of commands and the order before any code changed.

- **Order for files and folders:** icon row; Open and its variants; Copy path; Send to, Compress, Tags and labels, Tools and the user's own Actions as submenus; Show in File Explorer; Properties last. A folder also has Open in (IDEs, Git Bash, File Explorer) and Add to Favourites. Empty space has the same groups.
- **Shorter:** 8 to 12 entries, before up to 17. Heights at normal size: file 327 px (429), folder 327 (505), empty space 287 (404).
- **Nothing is lost:** `MenuInventoryTests` holds every command of 22 menus as the code before the change listed them, with grey ones, and compares. It also hides every action of Settings in turn and checks that this and nothing else goes.
- **How:** the four new submenus are `MenuGroup`s. Commands keep their code, `CommandId`, availability and hiding. A group left with one entry shows that entry instead, with a full caption; an empty one is left out.
- **Changed for users besides the order:** Label and Tags share one submenu, Send to also has Share, the terminal, Git Bash and IDEs stand in Open in without "Open ... here", several IDEs are listed there one below the other, and Delete permanently is last in Tools (Shift+Delete is unchanged).
- **Small screens:** submenus instead of columns, so that commands keep their place. A menu higher than the room now scrolls; before, its end was cut off.
- **Unchanged:** menus inside archives, the sidebar's menus, tab menus.
- **Tests:** 6 new. Tests that looked for captions which are shorter now look for command IDs. 798 of 799 application tests passed; `PdfCommentsListTests`, known to fail at random under load, failed once and was run again alone (see the regression matrix).
- **Menu text 14** (added after `23dd308`, the owner's choice): all right-click and drop-down menus, 12 before; 13 with small and 16 with large text. The menus are therefore a little higher than above: file about 368 px, folder 367, empty space 327. 798 of 799 application tests passed with it; `PdfCommentSyncTests`, known to fail at random, failed once and passed three times alone.
- **Checked on the screen** with the owner's permission, with real mouse and keyboard on a separate copy with sample files: 33 of 33 checks. Submenus under the pointer without running anything, label, compress, copy path, the question before deleting permanently, picture, folder and empty space, Shift+F10 and arrow keys, right and bottom screen edges, a maximized window.
- **Not checked:** display scaling and a second monitor.
- **Known, looks only:** a submenu that opens to the left covers the icons of the menu beside it.

### Settings with cards, and a text size (2026-12-29)

Status: **Complete locally; owner review pending.** Based on `44e12e8`. Fourth of the owner's six steps. The owner chose from three clickable mock-ups: cards, a new text size, and one size setting for tabs, address bar, toolbar and rows as before.

- **Cards** replace the lists for theme, colour, size of rows and bars (Appearance), icons (Sidebar) and the default view (Views). Each shows a small picture of the result.
- **New: Text size** (Small, Normal, Large) for Fyltrix's own windows, menus and tooltips. Date and size columns and the space under thumbnails grow with it. File previews keep their own size.
- **New in Settings: sidebar width** (Full, Icons only). The sidebar's own button still applies at once, also while Settings is open.
- **The pictures can't differ from the window:** `ChoiceSamples.cs` draws them with the palettes of `Theme` and the sizes of `Metrics`, and draws them again when the look changes. The sidebar card shows this PC's own places and Windows' own icons.
- **Keyboard and screen readers:** `ChoiceCards` is a list with one chosen item: arrow keys choose, the name is read out, the picture is not. Cards wrap in a narrow window.
- **Saving:** Apply, Save, Close, the question about unsaved changes, reset, search and live preview work as before. Two things are added to what is previewed: `TextSize` (new setting, Normal by default) and `SidebarCollapsed` (existed). No setting was renamed or removed.
- **Speed**, medians of nine, last commit and now: opening Settings 39 to 44 ms, now 81 to 94 ms; changing the theme with Settings open 124 to 135 ms, now 172 to 178 ms.
- **Tests:** 11 new (`ChoiceCardsTests`). All 793 application tests passed; 47 of them again with windows limited to 1040 x 784. Pictures of all three pages in three looks, and of large text, were looked at.
- **Checked on the screen** with the owner's permission, with real mouse and keyboard on a separate copy: 14 of 14 checks. Theme, colour, sizes, large text, arrow keys, sidebar width and its own button, default view, Discard, Apply and Close.
- **Not checked:** Windows display scaling with large text, and a screen reader.

### Themed right-click menu in the address bar (2026-12-29)

Status: **Complete locally; owner review pending.** Third of the owner's six steps. Made while "Copying from the preview" was still uncommitted; the two share only documentation files.

- **Why it was grey:** a right-click gives the keyboard to the menu. The address bar took that for leaving it and ended the edit, so Cut, Copy and Paste had nothing to work on. Now the edit goes on while its own menu is open. Going elsewhere from the menu ends it as before.
- **Why it did not match:** WPF's own text menu is of an internal type that no theme style reaches.
- **New menu:** `TextMenu.cs`: Cut, Copy, Paste, Select all, with the styles, icons and spacing of Fyltrix's other menus and no colours of its own. The commands are WPF's, so the keyboard, undo and the check for text on the clipboard are unchanged.
- **Selection and caret** stay as they were, and the selection stays visible while the menu is open.
- **For every text box:** search, rename, Settings and dialogs had the same unthemed menu and get this one too. A text box with a menu of its own keeps it.
- **Place:** at the pointer, or under the caret for the Menu key and Shift+F10. Windows keeps it on the screen.
- **Tests:** 7 new (`TextMenuTests`): dark, light and system theme, contrast, empty, selected, read-only and clipboard states, selection and caret, a second right-click, going elsewhere. 781 of 782 application tests passed; `PdfCommentSyncTests`, known to fail at random under load, failed once and was run again alone (see the regression matrix). Pictures of the menu at 100 % and 150 % were looked at.
- **Checked on the screen** in the same way, with the real clipboard: 18 of 18 checks. All four commands, highlighted and empty text, an empty clipboard, undo, Esc, Shift+F10, a second right-click, clicking away, the right and bottom screen edges, and the search box.

### Copying from the preview (2026-12-29)

Status: **Complete locally; owner review pending.** Based on `52eb7bc`. Second of the owner's six steps, widened by the owner from PDF to everything the preview shows.

- **Cause:** a clicked preview has the keyboard without WPF knowing; nothing is focused then. The web view offers each shortcut to the window first, which took it for the file list: Ctrl+C copied the file and the page never got the key. In the same way **Delete deleted the file**, and F2 and Ctrl+X acted on it.
- **Fix:** `MainWindow.OnKeyDown` also looks at where the key comes from (`InPreview`). File shortcuts pressed in a preview are left to the preview. Shortcuts of the window (F5, Ctrl+T, Ctrl+F and so on) go on working there. No script is put into the PDF viewer.
- **Works for:** PDF, text, code, JSON, Markdown, CSV, Excel, Word (.docx), web pages, archive lists. Tables copy without the row numbers and paste into cells.
- **Pictures:** Ctrl+C copies the picture, as the Copy button does.
- **PowerPoint (.pptx):** Windows shows slides as pictures. A **Text** button in the preview's header shows the text of the slides, in order and with tables, to highlight and copy. Without PowerPoint the text is shown instead of "No preview available". `SlideText.cs` only reads the file, with limits on size, and loads nothing from elsewhere.
- **Behaviour to know:** with nothing highlighted, Ctrl+C in a preview copies nothing. Click the file to copy the file.
- **Limits:** types shown by Office's own previewer depend on what that allows. Word's does copy (checked with .rtf); PowerPoint's does not, and an old .ppt has no Text button. A PDF whose author forbids copying stays protected (not tested).
- **Tests:** 5 new (`PreviewCopyTests`); the one for the shortcuts fails without the fix. All 775 application tests passed.
- **Checked on the screen** with the owner's permission, with real mouse, keyboard and clipboard on a separate copy with sample files: highlighting by dragging and Ctrl+C in PDF, text, C#, JSON, Markdown, CSV, web page, .xls, .rtf, .docx and the text of a .pptx; Ctrl+C on a picture; and Ctrl+C in the file list, which still copies the file. All worked. A damaged .pptx shows a clear message.

### Inline rename ends as in File Explorer (2026-12-29)

Status: **Complete locally; owner review pending.** Based on `682b444`. First of six steps the owner ordered in addition to the roadmap, each with its own approval; the roadmap file is unchanged:

1. Inline rename: this entry.
2. Ctrl+C copies highlighted text in every preview, not only PDF: done, see "Copying from the preview".
3. Themed right-click menu in the address bar, and in all text boxes: done, see "Themed right-click menu in the address bar".
4. Visual previews in Settings: done, see "Settings with cards, and a text size".
5. Reorganized file context menu, no command lost: done, see "File menu in groups".
6. Consistent taskbar icon: done, see "Shortcuts and pins keep the current logo". Known: an update from inside Fyltrix keeps the old launcher, whose logo shortcuts and pins show.

What changed:

- **What ends a rename:** Enter, a click anywhere else in the window (also blank space, sidebar, toolbar, title bar), another tab, another folder, closing the tab, and another program all rename. The click then does its normal work. Only Esc never renames.
- **Why it did not work:** only losing the keyboard renamed, and most of the window never takes it. The box's own right-click menu does take it, and renamed too early.
- **A refused name** (not allowed, taken, or file in use) stays in the box to be corrected, instead of being lost. After Enter or a click, also on another tab, a message explains it and the click does nothing else. After Ctrl+Tab or another program there is no message: the box waits, marked red, with the reason as its tooltip.
- **One way out:** `FolderView.EndRename` in the new `FolderView.Rename.cs`. Overlapping events rename once and record one undo step.
- **The list changes meanwhile:** sorting or a refresh goes on with the same file and the typed text. If the file is gone, the status bar says so.
- **Clicking another file** keeps that file selected; the refresh after the rename no longer takes the selection back.
- **Found by the new tests and fixed:** sorting or a refresh during a rename took the keyboard from the box, which would have renamed at once, half typed.
- **Tests:** 14 new (`InlineRenameTests`). All 770 application tests passed. Rename, templates, marquee, title bar and appearance tests (115) also passed with windows limited to 1040 x 784. Updater, packaging and installer tests were not run: nothing there changed.
- **Checked on the screen** with the owner's permission, with real mouse and keyboard on a separate copy with sample files: 26 of 26 checks. Blank space, another file and folder, another program by click and Alt+Tab, Esc, a taken name, tabs by click and Ctrl+Tab, clicks and the right-click menu inside the box, title row, toolbar, and thumbnails.
- **Limit:** closing the whole window with a refused name still in the box drops that name; the file keeps its old one.

### Release 0.1.15 published (2026-12-29)

Status: **Published by the owner as Latest at 10:07 UTC.** Tag `v0.1.15` at `b513c7f`.

- **Runs:** the manual run 52491477892 was green on that commit. The tag run 52493724620 failed first because `MediaUiTests.Avi_plays_in_the_native_media_foundation_player` did not open its video within 15 s; the owner's re-run was green.
- **Signing key** restored from the encrypted backup after the PC reset, and compared with the pinned public key.
- **Checked before signing:** checksums, provenance of ZIP and Setup for this tag and commit, ZIP contents, versions, the new logo in launcher, application and Setup, and the notes.
- **Checked after publication:** six files; manifest and signature are byte for byte the signed ones; the public check offers 0.1.15 to 0.1.13 and 0.1.14, and reports 0.1.15 as up to date.
- **Open:** a real update of an installed 0.1.14 from inside Fyltrix. This PC has a fresh installation of 0.1.15, made with Setup.

### Release 0.1.15: first Release run failed in the tests (2026-12-29)

The run on `e605f35` (52484035532) stopped at the test step. Its test names need a GitHub sign-in, so the cause was found by limiting test windows to 1040 x 784 here, as on the runner's small screen: two new tests assumed a larger window.

- `Tabs_shrink_to_fit_before_they_scroll_and_grow_back` now adds tabs until they get narrow, instead of always ten.
- `Settings_replaces_the_folder_parts_keeps_the_sidebar_and_leads_back` compares the page with the window, not with 900.
- The application did not change. No tag exists; the version stays 0.1.15.
- After the PC reset the signing key has to be restored from `D:\Fyltrix-Key-Backups` before signing.

### Release 0.1.15 prepared; display scaling checked (2026-12-29)

Status: **Prepared locally. The owner commits, runs the Release workflow, tags, uploads and publishes** ([RELEASING.md](RELEASING.md)). Based on `cac279f`.

- **Contents:** everything since 0.1.14: .NET 10, reliability fixes, the new window design with colours and sizes, Settings in a tab, the new logo. Notes: `CHANGELOG.md`, 0.1.15. `Set-ReleaseVersion.ps1` and `Test-Release.ps1` passed.
- **Display scaling:** with the owner's permission Windows was set to 125 % and 150 % and back to 100 %. Main window, menus, command palette, Settings, resizing, maximizing and full-screen video were checked on a separate copy with real input, and the scale was changed while Fyltrix was open. All passed. One label in Settings was cut off by a character; fixed.
- **Found while testing, and fixed:** files selected while a folder refreshed in the background were deselected again, because the refresh restored the selection from when it began (`LoadAsync`).
- **Test corrected:** `An_open_window_looks_the_same_as_one_opened_in_that_look` depended on whether its window was the active one.
- **Not checked here:** the native launcher, the package and Setup (no C++ tools or Inno Setup on this PC; the workflow builds them), a real update from 0.1.14, and a second screen.

### New README screenshots (2026-12-29)

Status: **Complete locally; owner review pending.** Based on `cac279f`.

- All six screenshots were taken again with sample files, `themes.png` is new, and the title picture shows the present window. How: [docs/screenshots/README.md](screenshots/README.md).
- New `readme` mode in `Fyltrix.PlacementProbe` (test tool, not shipped), so they can be taken again for a release. The application did not change.
- The README names 0.1.15 as the version they show.
- The sample files are still in `D:\Demo`: a safety check blocked their removal. They can be deleted.

### Stage 1C — new logo (2026-12-29)

Status: **Complete locally; owner review pending.** Based on `77b1e0d`.

**Owner decision:** "White folder, green branch": an F whose top is a folder with its tab, with a green branch, on a very dark rounded square. Chosen from five first ideas and several rounds of variations.

- **`tools/LogoGen` draws it** on a 64 x 64 grid and writes `Fyltrix.svg`, `Fyltrix-small.svg` (up to 24 px: a plain branch without its point), the PNGs and `Fyltrix.ico` with the same names and sizes as before.
- **Used by** the application, its windows, the notification area, About, the launcher, Setup and the README, all from the same files. The large README picture has the new logo too; the application window in it, and the other screenshots, still show the old design.
- **Unchanged:** taskbar identity, shortcut and installer IDs, update signing, file names.
- **Known limit:** an update from inside Fyltrix does not replace the root launcher (by design: its hash is checked). Start menu, desktop and pinned icons then keep the old logo until Setup is run once; the running application shows the new one. Windows may also show a cached icon for a while.
- **Not checked:** a trademark search, and the native launcher and Setup, which this PC can't build (CI does).
- **Tests:** new `App_icon_shows_the_logo_at_every_size`. The stored fingerprint of the icon in `RebrandingTests` was updated for this approved change. App 754, updater 136, packaging 39, installer script 10 and release script 14 tests. In the full app run one PDF comment position test failed once (see the regression matrix); its repeats passed.

### Stage 1B — Settings tab checked on a real screen (2026-12-29)

Status: **Complete locally; owner review pending.** With the owner's permission, real mouse and keyboard input on a separate copy with its own settings. Based on `2e1cc79`.

- **Checked:** every category, arrow keys, search, mouse wheel, live preview, working in other tabs meanwhile, Ctrl+H, Enter in the file list, closing with changes (tab button, Esc, Discard, Keep editing, closing Fyltrix), Apply, Save, reset, an invalid value, Ctrl+W, middle click, moving the window, a 540 x 420 window, and the light theme.
- **Found and fixed. The first two are older than the redesign:**
  - "Start in" was always blank and could not be typed into: the style for lists had no text box.
  - Tick marks were white, so in the light theme they could not be seen.
  - In a very narrow window, lists were cut off on the right.
  - An error message stayed after the value had been corrected.
- **Tests:** new `The_start_folder_can_be_seen_and_typed`. `Fyltrix.Tests` 753 of 753 in one run, in four parallel parts; after the fix for the error message, the Settings tests were run again.
- **Open:** 125 % and 150 % scaling, and a second screen.

### Stage 1B — Settings as a tab (2026-12-29)

Status: **Complete locally; owner review and a check on a real screen are pending.** Based on `bff0753`. The scaling and second-screen checks of Stage 1A stay open.

**Owner decision:** the sidebar stays while Settings is shown; address bar, toolbar and preview are hidden.

- **Tabs hold content, not folders** (decision D1): `ITabContent`, implemented by `FolderView` and `SettingsPage`. `MainWindow.View` is null while Settings is shown, so no command can act on a folder that isn't visible.
- **`SettingsWindow` became `SettingsPage`** with the same controls, checks and saving code. Categories are a list on the left, or one row on top when there is little room. The search box is in the row of the address bar. [Comparison with the window](SETTINGS_PARITY.md).
- **Settings no longer blocks Fyltrix**, so it can change while the page is open. `Sync` takes over such changes before every preview and save; the user's own unsaved changes stay.
- **Closing** the tab or Fyltrix asks about unsaved changes. Installing an update asks only when there are any, then closes the tab.
- **A sidebar place** opens in the folder tab used last. Closing Settings returns there.
- **Tests:** new `SettingsTabTests`, with all 53 settings of 0.1.14. All 752 `Fyltrix.Tests` passed, in four parallel parts; in the last run one PDF comment test timed out once (see the regression matrix) and then passed 11 of 11 repeats.
- **Speed**, against `bff0753`, median of 3 runs: startup to listed 1717 / 1764 ms, opening a folder 123 / 128 ms, a folder of 20,000 files 252 / 290 ms. The single runs overlap (247 to 299 against 268 to 299 ms for the large folder).

### Stage 1A, step 6 — checked on a real screen (2026-12-29)

Status: **Points 1 to 14 of the [checklist](STAGE_1A_ACCEPTANCE.md) pass; scaling, a second screen and the owner's own impression are open.** Run with real mouse and keyboard input on a separate copy with its own settings.

Found and fixed:
- The window could be made 136 x 113 px small. The smallest size is now 540 x 360; the search box gets narrower and the preview gives way first.
- Dragging the top-right corner did nothing: the Close button took the click. The outer 6 px of the corner now resize (not when maximized).
- Esc in a full-screen preview also cleared the file selection, so the preview was empty afterwards.
- A folder in the sidebar was not marked while files were dragged over it.

**Tests:** `Fyltrix.Tests` 742 of 742, in four parallel parts.

### Stage 1A, step 6 — folder icons at startup; preparing the check on a real screen (2026-12-29)

Status: **Fixes complete locally; the on-screen check by the owner is pending** ([checklist](STAGE_1A_ACCEPTANCE.md)).

- **Some folders had a line icon after a start** (owner report). Windows' first icon calls in a process fail when several threads make them at once, which tabs reopened together do. Reproduced in 10 of 10 new processes with three threads. `ShellInfo` now makes calls by file type one at a time and doesn't remember a failure. File type names had the same fault.
- **Test:** `Tabs_reopened_together_all_get_their_icons` starts new processes; it fails on the old code.
- **Found while rendering small windows, and fixed:** in a narrow window the preview pushed itself and the Settings and Preview buttons outside the window; it now gives way, and the chosen width is kept. Two white lines where a list's scroll bars meet are gone, and so is the dotted line around the file list.
- **Palette test:** another program took the focus 48 ms after closing, sooner than the test allowed for. It now checks that Fyltrix was active at that moment, instead of using a time limit.

### Stage 1A follow-up — Apply in Settings, live colours and sizes (2026-12-29)

Status: **Complete locally; owner review and on-screen checks pending.** Owner request; same change set as the Name column below.

- **Settings has Save, Apply and Close.** A line above them lists what isn't applied yet ("Colour: Blue → Amber"), or what was applied. Closing with changes left (button, X or Esc) lists them, and what was already applied, and offers Save, Discard or Keep editing (`SettingsWindow.Changes.cs`).
- **Preview:** theme, colour, size, extensions, hidden files, tab icons, sidebar, toolbar and default view show at once in the main window. Everything else (updates, scripts in previews, archive limits, startup, menus, search) takes effect on Apply or Save.
- **A preview is never saved.** Until Apply, any save of the settings writes the applied values (`AppSettings.AppliedValues`). Apply checks every page before it writes anything.
- **Theme, colour and size no longer need a restart.** `Theme.Change` replaces the styles in one step and repaints the open windows. Templates look colours up by name. Open previews change colour without reloading.
- **Not live:** state colours in rows of tool windows that are already open (such as Batch rename) follow when their list refreshes. "Same as Windows" is read when Fyltrix starts or the look changes.
- **Tests:** all 740 `Fyltrix.Tests` pass (four parallel parts; one part run again after correcting a test). New: `SettingsApplyTests`. A window changed while open is pixel-identical to one opened in that look, for two looks. Two existing tests were adapted: styles are now one nested dictionary, and a test closes Settings with an invalid value on purpose.
- **Speed**, `34a942d` against this version, median of 3 runs: startup to listed 1771 / 1808 ms, opening a folder 125 / 111 ms, a folder of 20,000 files 302 / 241 ms. These differences are within the variation between runs. Changing the look took about 145 ms in a small test window.

### Stage 1A follow-up — fixed Name column width (2026-12-29)

Status: **Complete locally; owner review pending.** Owner request after step 5 (committed as `34a942d`).

- The Name column starts at 300 px (`Metrics.NameColumnWidth`) and changes only when the user drags it. It no longer stretches with the window (`FitNameColumn` removed). When the columns don't fit, the list scrolls sideways.
- **Tests:** `Name_column_starts_at_300_and_changes_only_when_the_user_drags_it` replaces the test of the stretching column.

### Stage 1A, step 5 — colours and sizes; tab close button; random test failures (2026-12-29)

Status: **Complete locally; owner review and on-screen checks pending.** Based on `1894080`.

- **Colours:** blue (default), green and amber, each dark and light (`ThemeColour`, `Theme.Use`). Warnings and the multicolour icon colours are shared. Preview pages get the same colours: `PreviewServer` appends them to `viewer.css`, and the toolbar's active button and the audio waveform follow them.
- **Sizes:** Compact, Default, Comfortable (`Density`, `Metrics.Use`): file rows 26, 34 or 42 px, with matching sidebar rows, title bar, address, toolbar and status bar. Default is unchanged.
- **Settings > Appearance** has both next to Theme. All three apply at the next start. New settings `Colour` and `Density`; nothing was renamed or removed.
- **Tab close button:** a 22 px box and a brighter cross under the pointer, visible on the active tab and on a tab that is itself highlighted (style `FlTabClose`).
- **Two tests that failed at random:** both were test problems, not faults in Fyltrix. In the palette test another program took the focus after the palette had closed; that attempt is now repeated, up to four times. It still fails if Fyltrix itself loses activation. The custom-action test read a file that `cmd` was still writing; it now waits.

**Tests:** `Fyltrix.Tests` 734 of 734 in four parallel parts, including six new ones in `LookTests` (contrast in all six palettes, saving, row heights, close button, preview colour). The other test projects were not run again: their sources did not change.

**Not verified:** a real screen. The images were rendered off-screen. Speed was not measured again; listing and selection code did not change.

**Next (needs owner approval):** step 6, on-screen acceptance.

### Stage 1A follow-up — Explorer-style tabs, toggle position, icon styles (2026-12-29)

Status: **Complete locally; owner review pending.** The owner chose each point from options; based on `0cfbf17`.

- **Tabs** as in File Explorer: they start at the top edge; the active one has the colour of the address row and curves into it. The others are names on a darker strip, with thin dividers and a box under the pointer (`PaintTabs`). Only the tabs and buttons take clicks, so the strip around them still moves and resizes the window.
- **Sidebar toggle:** at the right end of the first section title, without a row of its own; above the icons when collapsed. It scrolls with the list when the open sidebar is longer than the window.
- **Sidebar rows** are 28 px high and icon-bar rows 32 px (24 and 28 felt cramped).
- **New setting `SidebarIcons`** (Settings > Sidebar > Icons): theme colour (default), multicolour, or Windows icons. Windows' icons load in the background; line icons show until then, and where Windows has none.
- **Tests:** icon styles, contrast of all icon colours in both themes, toggle position, tab position and colours.

### Stage 1A follow-up — tab widths and sidebar spacing (2026-12-29)

Status: **Complete locally; owner review pending.** Owner feedback after steps 1 to 4 (committed as `62a3ba4`).

- **Tabs** share the width: 200 px while there is room, then narrower together, down to 96 px. Only then do they scroll and does the list of all tabs appear. Below 130 px, only the active tab and the one under the pointer show a close button.
- **Sidebar:** less space around the toggle button, titles, rows, drive bars and icon-bar lines. Rows are 24 px high (were 27), icon-bar rows 28 px (were 30).
- **Tests:** new `Tabs_shrink_to_fit_before_they_scroll_and_grow_back`.

### Stage 1A, steps 3 and 4 — the rest of the main window (2026-12-29)

Status: **Complete locally; owner review and on-screen checks pending.** Done together with steps 1 and 2 after the owner noted that the window did not yet look like the approved design.

**Change (blue palette, dark and light):**
- New colours in `Theme`; `viewer.css` uses the same ones, so previews match. Scroll bars now follow the theme.
- Tabs are rounded and centred in a 44 px title bar. The address and search boxes are rounded fields on the window background.
- The toolbar, file list and preview are one rounded panel (`FramePanels`). Sort and View always show their labels.
- File rows are 34 px high (were about 24). Column lines appear only under the pointer; the sorted column is bold.
- The Name column takes the free width until the user drags it. 72 px to the right of the columns stay empty for the folder menu and for dragging a selection.

**Tests:** `Fyltrix.Tests` 724 tests. The last parallel run had 723 passes; the failure was the load-sensitive palette test in the regression matrix, which then passed alone twice.

**Not verified:** a real screen (window snapping, full-screen preview, scaling, two monitors). Fewer rows fit than before; the Compact density in step 5 brings that back.

**Next (needs owner approval):** step 5, colours (green, amber) and density.

### Stage 1A, steps 1 and 2 — design groundwork and collapsible sidebar (2026-12-29)

Status: **Steps 1 and 2 complete locally; owner review and on-screen checks pending.** Stage 1A as a whole is in progress.

**Owner decisions (2026-12-29):** design direction **A, "Quiet panels"**, in three colours (blue, green, amber), each dark and light; blue stays the default. Decisions D1-D4 of the audit are approved. The owner also specified the collapsible sidebar, with reference images.

**Step 1 - shared sizes and command IDs (no visible change)**
- `UI/Metrics.cs`: the sizes the main window is built from. The colours and densities will be added in later steps.
- `UI/CommandId.cs`: every built-in menu item has a permanent ID. Hiding and availability use the ID, not the caption (audit R8).
- Extra toolbar buttons are still saved by the 0.1.14 palette caption, which is now the command's ID, so saved settings and rollback are unaffected. Buttons for commands whose caption changes (Undo, hidden files, preview) now keep working. Settings lists those under one fixed name.
- Check: renders of the old and new build are identical, pixel for pixel, in dark and light.

**Step 2 - collapsible sidebar**
- `UI/MainWindow.Sidebar.cs` replaces sidebar code that was spread over three files. One list of sections and places is drawn in full or as a 48 px rail of icons; clicks, middle-click, context menus and drag-and-drop are the same code.
- A button at the top, in the same place in both states, and a palette command (also available as a toolbar button). The change takes 180 ms, or none when Windows animations are off.
- The rail has tooltips (drives: name, used, free and total) and lines instead of titles.
- The row of the open folder is now marked. When a folder is listed more than once, only the first row is.
- Kept while toggling: folder, tab, selection, and scroll position; in thumbnail views the first row in view is kept.
- New setting `SidebarCollapsed`. The open width is remembered separately; its default is 240 (was 230) for profiles without a saved width.
- Section titles are now in sentence case with a line below, as in the reference. Folding and Clear are unchanged.

**Tests:** `Fyltrix.Tests` 723/723 (new: `CommandIdTests` 3, `SidebarTests` 7), `Fyltrix.Updates.Tests` 136/136, `Fyltrix.Packaging.Tests` 39/39, installer builder 10/10, release tooling 14/14.

**Not verified:** the animation, hover and tooltips on a real screen; real drag-and-drop onto the rail; other display scalings than the 150 % render; the animation's smoothness in very large folders.

**Known:** sidebar rows still can't be reached with the keyboard, as before (audit R10). The rest of the window followed in steps 3 and 4.

### Stage 0.6 — reliability fixes (2026-12-29)

Status: **Complete locally; owner review and on-screen checks pending.** CI for Stage 0.5 passed on `9193a18` (tests, native launcher, Setup).

**R1 — large selections**
- Up to 32 selected items are checked at once, as before. Larger selections are checked in the background: whether every file exists and can be read. Until that is done, commands are treated as available. Existence is still checked again right before a command runs, with one folder listing instead of one request per file.
- Changed in one case: Copy on a large selection can run before the read check has finished. Windows then reports a file it can't read, as it already did for Cut.
- A selection restored after a refresh or sort, or made by a command, is applied and reported as one change (`FolderView.SelectTogether`). It used to be reported once per file.
- Deleting from a large selection no longer searches the whole selection for every file in the folder.

**R2 — undo**
- A failed undo stays available. The message offers **Try again**, **Skip this step** and **Close**. Skipping reaches older steps when one can never work.
- Another try repeats only what failed. Originals that were already restored are left alone.

**R3 — settings**
- An unreadable `settings.json` is copied to `settings.unreadable-<date>.json` before anything can replace it, and Fyltrix says so at startup. If it can't be copied, it is not overwritten.
- Failed saves are logged and shown in the status bar; the Settings window stays open and shows the reason. Short file locks are retried.
- The file format is unchanged.

**Tests that could hang:** all message boxes go through `Dialogs.Message`. In tests an unexpected one is answered automatically and fails the test.

**Tests:**
- New `ReliabilityTests` (13). With the fixes reverted, 11 fail; the other 2 guard existing behaviour.
- `Fyltrix.Tests` 713 tests: the last parallel run had 712 passes. The failure was the load-sensitive palette test listed in the regression matrix; its whole group (377) then passed alone.
- `Fyltrix.Updates.Tests` 136/136, `Fyltrix.Packaging.Tests` 39/39, installer builder 10/10, release tooling 14/14.
- Two existing tests were corrected: one failed when run just after midnight, one closed a real message box from a background thread.

**Performance:** Select All on 10,000 files takes 31–34 ms (was 0.76–20 s). See `docs/PERFORMANCE_BASELINE.md`, section 12.

**Not verified:** the new messages on a real screen; network folders; Undo with the real Recycle Bin.

**Next (needs owner approval):** Stage 1A. Suggested commit: `fix(reliability): keep large selections responsive and protect undo and settings`.

### Stage 0.5 — .NET 10 upgrade (2026-12-28)

Status: **Complete; CI passed on `9193a18` (tests, native launcher, Setup). Owner acceptance pending.**

**Change:** all 12 projects target .NET 10 (LTS). No feature, setting, update protocol, installer identity or signing change.
- `Fyltrix.csproj`: `CETCompat=false`. Since .NET 9, apps opt in to hardware stack protection, and Windows may end the process when a loaded native library is not compatible. Fyltrix loads third-party shell and preview handlers, so this keeps the .NET 8 behaviour. Turning it on is a separate decision; it needs a newer CPU to test.
- `SettingsWindow.cs`, the probe and two test files: `ThemeMode` is now qualified, because WPF added its own `ThemeMode`. The saved setting is unchanged.
- CI uses the `10.0.x` SDK. `publish.ps1`, `New-ReleaseSigningKey.ps1` and current documents were updated.
- The roadmap now contains stages 0.5 and 0.6 (owner approval 2026-12-28).

**Verified:**
- Every project builds with 0 errors.
- `Fyltrix.Updates.Tests` 136/136, `Fyltrix.Packaging.Tests` 39/39, installer builder 10/10, release tooling 14/14.
- Self-contained payload publish: runtime 10.0.16, CET flag off, 225.5 MB unpacked (0.1.14: 213.7 MB). Within the limits of the 0.1.14 updater. No Fyltrix file is missing. It was not launched.
- No known vulnerable packages.

**Final verification (quiet computer):**
- `Fyltrix.Tests` **700/700** in one complete pass of the four groups.
- `PdfCommentSyncTests.Native_pdfs_synchronize_both_directions...` is an existing flaky test, not a regression: in alternating repeats it failed 2 of 8 times on .NET 8 and 0 of 8 on .NET 10. It also failed once in 3 other .NET 10 repeats.
- Benchmarks against .NET 8 in alternating order (`docs/PERFORMANCE_BASELINE.md`, section 11): mostly level. Startup is about 0.15 s slower because of code compilation at launch; a precompiled test build closed the gap. Not enabled; owner decision.

**Open (owner or CI):**
- The native launcher and Setup: not built. The C++ build tools and Inno Setup are not installed on this PC, so CI must confirm them.
- Real update from 0.1.14 and all on-screen checks: owner acceptance.

### Modernization roadmap Stage 0 — audit and baseline (2026-12-28)

Status: **Complete; owner review pending.** No production code changed. No later stage is authorized.

**Reports:**
- `docs/ROADMAP_EXECUTION_STATUS.md`: stage tracker, start here for the roadmap
- `docs/ARCHITECTURE_AUDIT.md`: components, 13 findings (R1-R13), proposed decisions (D1-D10), dependencies, Phase 1 readiness
- `docs/FEATURE_REGRESSION_MATRIX.md`: features, tests, manual checks, test results
- `docs/PERFORMANCE_BASELINE.md` and `docs/STAGE0_BENCHMARK.json`: measurements, method, gaps

**Tests (source `90155679`, SDK 10.0.405, runtime 8.0.34):**
- `Fyltrix.Tests`: 699/700 in the first full run. A second run of 469 of the tests had 2 other failures. Every test passed in at least one run, and the three failing ones passed when repeated alone. No single run was fully green.
- `Fyltrix.Updates.Tests` 136/136, `Fyltrix.Packaging.Tests` 39/39, installer builder 10/10, release tooling 14/14.

**Most important findings:**
- R1: selecting many files freezes the window (Select All: about 1.4 s for 1,000 files, 14-20 s for 10,000).
- R2: a failed Undo loses the undo step.
- R3: an unreadable `settings.json` is silently replaced by defaults.
- R4: removing or renaming a setting would make the updater's trial run reject the new version.
- R13: .NET 8 has been out of support since November 2026.

**Added:** `tests/Fyltrix.PlacementProbe/ScaleBench.cs` and one dispatch line in `Program.cs` (opt-in benchmark, not part of the application).

**Not done:** any check on a real desktop, cold startup, network and USB drives, `tests/installer/verify_*.py`, a real update.

**Toolchain:** the PC was reset in December 2026. .NET SDK 10 and the .NET 8 Desktop Runtime were reinstalled; `gh` and FFmpeg are not on PATH.

**Next (needs owner approval):** decide the open items in the audit, section 6. Suggested commit: `docs(audit): establish Fyltrix architecture and regression baseline`.

### Release 0.1.14 published (2026-11-30)

The owner published `v0.1.14` as Latest at 11:16:58 UTC. Read-only checks by the agent:
- **Assets:** 6, with no draft or pre-release flag.
- **Signed metadata:** the uploaded `Fyltrix-release.json` and `.sig` digests and downloaded bytes equal the locally signed files.
- **Verification:** the update tool's `verify` checked the published release record (authenticated API), the published manifest and signature, and the pinned public key. It reported no failure for both the ZIP and Setup.
- **Not yet done:** the public-feed `check` for an installed 0.1.13 was rate-limited (unauthenticated GitHub API, retry after 12:09 UTC). It is still to be repeated.

**Owner acceptance:** update an installed 0.1.13 in-app (close Settings first; 0.1.13 has the old behaviour), then confirm that settings are preserved and that previews and Compare work.

### Release 0.1.14 draft verified and signed locally (2026-11-30)

Status: **The signed metadata was handed to the owner for upload and publishing. The agent did not upload or publish anything.**

**Tag and runs:**
- `v0.1.14` is at `6677e22`, both locally and on the remote.
- The manual run 46402880745 and the tag run 46404285515 were green on that commit; the tag run passed all 12 steps.
- The earlier manual run 46401537752 on `8a60324` failed for test-only reasons (see the preparation entry).

**Draft:**
- **Assets:** a stable draft (https://github.com/imamulkadir/Fyltrix/releases/tag/untagged-f73a88f99dbae9a5814a) with exactly the 4 expected assets.
- **Checksums:**
  - ZIP `0bb9d4d5…3035` (88,158,445 bytes) equals its `.sha256` and GitHub's digest.
  - Setup `d2ffea71…67b7` (62,755,735 bytes) equals its `.sha256` and GitHub's digest.
- **Provenance:** `gh attestation verify` (repository, workflow, `refs/tags/v0.1.14`, commit, no self-hosted runners) exited with 0 for both packages.
- **ZIP contents:**
  - `UPDATE_PROTOCOL` is the unchanged 36-byte token.
  - `current.json` names 0.1.14.
  - `app-0.1.14/Fyltrix.dll` ProductVersion is `0.1.14+6677e223364ff5332ced128251563511d57a9507`.
- **Notes:** the draft notes equal the `## [0.1.14]` changelog section.

**Signing:**
- The runbook's sign-only script ran once. It was adapted to reuse the already-downloaded draft files (slow link); they were re-verified through the same checksum and attestation gates.
- The signing tool was built from a clean `git archive` of the tag and signed with the pinned key in `%LocalAppData%\Fyltrix-Signing`. The draft assets were unchanged during signing.
- Output, in `%TEMP%\Fyltrix-release-0.1.14-5b888865c0374133a6fe3e5afdf5c812\signed`:
  - `Fyltrix-release.json`: 327 bytes, sha256 `db31830364b1f9a7f7569241e973525d78b6950258a6d1ec75e12a517509080b`
  - `Fyltrix-release.json.sig`: 88 bytes, sha256 `6eb680eda6678bc478f73f9c3371ef69efb5e9109941821f744155f469588fef`

**Owner:** upload the two files to the draft, then publish it as Latest.

### Release 0.1.14 preparation (2026-11-30)

Status: **Prepared locally; owner commit, push, manual workflow run and tag pending.**

**Release state checked:**
- 0.1.13 is the published Latest release.
- Remote tags end at `v0.1.13`, so `v0.1.14` is unused.
- `git log v0.1.13..HEAD` (8 feature commits plus one docs commit) is fully covered by the notes.

**Preparation:**
- `CHANGELOG.md`: the Unreleased notes moved to `## [0.1.14] - 2026-11-30`. They note that the Install and restart fix applies to updates installed from 0.1.14 on, because the running version performs the update.
- `tools/Set-ReleaseVersion.ps1 -Version 0.1.14` changed the three version fields in `src/Fyltrix/Fyltrix.csproj`.
- `tools/Test-Release.ps1 -Tag v0.1.14` passed.

**Local CI replica (Release configuration):**
- Tests:
  - `Fyltrix.Tests` **700/700**
  - `Fyltrix.Updates.Tests` **136/136**
  - `Fyltrix.Packaging.Tests` **39/39**
  - installer builder tests **10/10**
  - release tooling tests **14/14**
- **Builds:**
  - `Publish-Layout.ps1 -Version 0.1.14` produced `Fyltrix-0.1.14-win-x64.zip` (SHA-256 `81ba147c04d1eceaf13762e9c2573ec5f9389d512749ab3fb2871ae1c18e2ca6`).
  - The Production installer was compiled; Setup was never run.
  - Both builds use the pre-commit source, so the hash is not the release's.
- **ZIP checks:**
  - `UPDATE_PROTOCOL` is the unchanged 36-byte token.
  - `current.json` names 0.1.14.
  - The payload's ProductVersion is `0.1.14+<commit>`.
- **Manual workflow run 46401537752 failed** on the prep commit `8a60324` (no tag was pushed). 3 `RunAsAdministratorTests` failed (697/700) because the hosted `windows-2025` runner registers the `runas` verb for `.pdf`, likely through an installed PDF reader. File Explorer offers Run as administrator there too, so the app behaved correctly; the tests had wrongly assumed `.pdf` never qualifies. Fix: the negative cases now use an unregistered `.fyltrixdoc` type. `RunAsAdministratorTests` passed 9/9 locally. Owner: commit, push and run the manual workflow again before tagging.
- Note: under Windows PowerShell 5.1, `Publish-Layout.ps1` needs `-OutputRoot` when it is started via a relative path from Git Bash, because `$PSScriptRoot` is empty in that parameter default.

### Navigation Stage 2 — File Explorer-style breadcrumb address bar (2026-11-30)

Status: **Implemented and verified with automated tests; owner check of the real interaction (mouse, keyboard, menus on screen, monitors/DPI) pending.**

**Found:** the address bar was a plain TextBox (`MainWindow._address`). Ctrl+L, Alt+D and F4 focused it, Enter navigated through `FolderView.NormalizePath` (environment variables, "This PC", drive letters), and Escape restored the path. There was no breadcrumb support.

**Change:**
- **New `src/Fyltrix/UI/BreadcrumbBar.cs` (display only):**
  - **Parts:** one button per part; the current folder is in semibold.
  - **▸ menus:** a ▸ after each part that can list its folders. Rows are data (`FolderEntry`), so menus with thousands of folders create only the visible rows.
  - **Overflow:** a custom panel moves parts behind **…** when they don't fit. Middle parts go first, then This PC. The current folder is shortened with an ellipsis before the drive is moved there.
  - **Typing:** a click on empty space switches to typing.
  - **Keyboard and screen readers:** parts and ▸ are Tab stops, with an accent border on keyboard focus and screen-reader names. Hidden parts are not Tab stops.
- **New `src/Fyltrix/UI/MainWindow.Address.cs`:**
  - **Parts:** `CrumbsFor` builds them without disk access: This PC › drive (the sidebar's name, e.g. "Local Disk (C:)") › folders. A UNC path starts at `\\server\share`. Parts inside an archive have no ▸.
  - **Navigation:** goes through the tab's own `Navigate`, so Back/Forward history is kept.
  - **▸ listing:** one level only, in the background, cancelled when the menu closes or another ▸ opens. Inaccessible folders are skipped, hidden ones are listed only when shown, and names are in File Explorer order. A folder that can't be read says so.
  - **Edit mode (the existing TextBox):** Enter navigates (unchanged validation) and returns to breadcrumbs. An invalid path keeps the text, and Escape cancels.
  - **Focus:** focus moving elsewhere in Fyltrix abandons the edit without navigating. Switching to another app keeps it.
  - **Tabs:** switching tabs while typing drops the edit, so it can never navigate the other tab.
- **`MainWindow.cs`:**
  - layout uses `BuildAddressBar`
  - `UpdateAddress` rebuilds the parts only when they changed
  - Ctrl+L, Alt+D and F4 call `EditAddress`
  - `KeyModifiersForTest` hook added
- **Other files:** `MainWindow.Palette.cs` (the "Focus address bar" command) and `MainWindow.DriveUsage.cs` (drive names arriving later refresh the parts).

**Tests:** new `BreadcrumbTests` (11):
- parts for local, root, UNC, Unicode and archive paths
- clicking parts, with Back/Forward
- Up, Navigate and This PC updating the parts
- ▸ subfolders (one level, no hidden, natural order, current part marked, sibling navigation), no folders, and the This PC drive list
- 3000 subfolders in the background, and an inaccessible folder
- a stale listing dropped
- overflow at 1000 px (drive and current folder kept, "…" lists hidden parts nearest first and navigates); at 700 px (current folder kept, drive reachable through "…"); and parts coming back when wider
- Ctrl+L, Alt+D, F4, and a click on empty space vs. on a part
- Escape restoring the path
- Enter with a typed path and an environment variable, and an invalid path kept
- tab switching while typing
- search results label, and archive parts
- keyboard and screen-reader names

Renders: `breadcrumbs`, `breadcrumbs-150`, `breadcrumbs-overflow`, `breadcrumbs-narrow`. Full application suite: **700/700**.

**Not verified:**
- ▸ and "…" menus opening on screen; tests build and choose them without showing popups on the desktop
- light theme rendering
- multiple monitors and DPI changes on a real desktop
- network shares
- renaming the current folder's ancestor while it is shown (the parts are rebuilt from the tab's path after any navigation)

Files:
- `src/Fyltrix/UI/BreadcrumbBar.cs` (new), `src/Fyltrix/UI/MainWindow.Address.cs` (new)
- `src/Fyltrix/UI/MainWindow.cs`, `src/Fyltrix/UI/MainWindow.Palette.cs`, `src/Fyltrix/UI/MainWindow.DriveUsage.cs`
- `tests/Fyltrix.Tests/BreadcrumbTests.cs` (new)
- `README.md`, `CHANGELOG.md`, this file, `docs/IMPLEMENTATION_STATUS.md`

### Shell Stage 1 — Send to → Desktop (create shortcut) (2026-11-30)

Status: **Implemented and verified with automated tests; owner check on the real Desktop pending (automated tests never write there).**

**Found:** Fyltrix had no Send to menu. Known-folder and shell-link interop existed only in pieces (`AppSettings.DownloadsFolder`, and the read-only `IShellLinkW` in `Elevation`).

**Change:**
- **New `src/Fyltrix/Core/DesktopShortcuts.cs`:**
  - **Desktop location:** `SHGetKnownFolderPath(FOLDERID_Desktop)`, so redirected and OneDrive desktops work, with a test override.
  - **Shortcuts:** genuine `.lnk` files written through `IShellLinkW` + `IPersistFile` on Fyltrix's STA shell thread. Files get their folder as the working directory; folders have none.
  - **Existing shortcuts:** an existing `.lnk` is cloned as itself (Load/Save, not resolved), so a broken shortcut stays as it was.
  - **Names:** "Report - Shortcut.lnk"; a shortcut is sent under its own name. Free names "(2)", "(3)"… are reserved with `FileMode.CreateNew`, so an existing desktop item is never overwritten.
  - **Verification:** each new link is read back and kept only if it points exactly at its original. A path longer than Windows shortcuts can store is reported, and no wrong link is left.
  - **Failures:** each item succeeds or fails on its own (missing source, no permission, too long), and the error is explained.
- **New `src/Fyltrix/UI/MainWindow.SendTo.cs`:**
  - runs off the UI thread
  - Ctrl+Z (`CreatedUndo`) removes the created shortcuts
  - tabs showing the Desktop refresh
  - the outcome goes to the status bar: success, partial ("Created 2 of 3… Couldn't create 'x': reason"), or none; no dialogs
- **Context menu (`MainWindow.cs`):** a **Send to** submenu with **Desktop (create shortcut)** before Copy path:
  - for real files and folders, multi-selection in selection order, and search results
  - not for archive entries or drives
  - not in the icon row
- **`MainWindow.Customize.cs`:** the new `sendto` id makes the submenu hideable in Settings.

**Tests:** new `SendToDesktopTests` (9), all against a temporary Desktop. They cover:
- file, folder, executable, an existing shortcut and a broken shortcut
- target and working directory read back through IShellLink; the original byte-for-byte unchanged
- duplicate names (an existing file and a folder of the same name kept), several items in order
- Unicode names, spaces, partial failure (a missing source)
- a very long path (reported, nothing left behind)
- a Desktop denied by ACL (reported, nothing left behind)
- the real Known Folder resolution (read-only)
- the context menu with a redirected Desktop and status lines, the undo entry, hiding in Settings, no Desktop available
- archive entries and drives not offered

Full application suite: **689/689**.

**Not verified:** a real OneDrive Desktop, a network/mapped-drive target, and creation on the owner's real Desktop. These need a manual check.

Files:
- `src/Fyltrix/Core/DesktopShortcuts.cs` (new), `src/Fyltrix/UI/MainWindow.SendTo.cs` (new), `src/Fyltrix/UI/MainWindow.cs`, `src/Fyltrix/UI/MainWindow.Customize.cs`
- `tests/Fyltrix.Tests/SendToDesktopTests.cs` (new)
- `README.md`, `CHANGELOG.md`, this file, `docs/IMPLEMENTATION_STATUS.md`

### UI reliability Stage 3 — Details icons and thumbnail reliability (2026-11-30)

Status: **Implemented and verified with automated tests; owner check of real default-program icons pending.**

**Owner decision:** in Details, image files show their thumbnail. PDFs and videos show the icon of the program that opens them (no real thumbnail). Everything else, audio included, shows its file-type icon. Tiles are unchanged.

**Change:**
- **New `src/Fyltrix/Core/OpeningApp.cs`.** It finds the opening program through Windows' association API (executable icon, or a Store app's registered logo); nothing is launched.
  - Generic hosts or no default program give the file-type icon instead.
  - Results are cached per extension for 2 minutes.
- **`src/Fyltrix/UI/ThumbnailImage.cs`:**
  - uses the program icon for PDF and video Details rows
  - follows a late `Icon` change on its item, subscribing only while loaded

**Investigation (see `docs/UI_RELIABILITY_INVESTIGATION.md` §3):** a stale thumbnail after a change in place was refuted by test. The late-icon placeholder is fixed. Recycled-row identity is verified.

**Tests:** new `DetailsIconTests` (5); full application suite **680/680** (after making `DriveUsageRefreshTests` immune to a real window activation, which had added one extra query once under full-suite load; isolated runs passed 3/3 before the fix).

Files: `src/Fyltrix/Core/OpeningApp.cs` (new), `src/Fyltrix/UI/ThumbnailImage.cs`, `tests/Fyltrix.Tests/DetailsIconTests.cs` (new), `docs/UI_RELIABILITY_INVESTIGATION.md`, this file, `docs/IMPLEMENTATION_STATUS.md`, `README.md`, `CHANGELOG.md`.

### UI reliability Stage 2 — live drive storage in the sidebar (2026-11-30)

Status: **Implemented and verified with automated tests; owner acceptance with real drives pending.**

**Root cause (confirmed):** the sidebar's drive figures were read only when the sidebar was first built or when This PC loaded. Nothing refreshed them after file operations or device changes, and there was no periodic check. See `docs/UI_RELIABILITY_INVESTIGATION.md` §2.

**Change (`MainWindow.DriveUsage.cs`):**
- **Triggers:** a debounced refresh (750 ms, one background query) after:
  - copy and move, including both drives of a cross-drive move
  - delete
  - a change in any shown folder (`FolderView.ContentChanged`)
  - a volume arriving or leaving (`WM_DEVICECHANGE`)
- **Reconciliation:** about once a minute while the window is visible and not minimised.
- **Bounded queries:** one query at a time; per-drive volume queries are shared while still running, so a hung drive holds at most one thread.
- **Slow drives:** a drive that doesn't answer in time keeps its last figures.
- **No rebuild for figure changes:** the figures update in place.
- **Volume APIs only:** `DriveInfo` is used, and no drive or folder is enumerated.

**Tests:**
- new `DriveUsageRefreshTests` (8) with simulated drives
- `PlacesTests` unchanged and passing
- full application suite **673/673**

**Known limitations:**
- Changes by other programs in folders that aren't shown appear at the next reconciliation (up to about 1 minute).
- A sustained stream of changes in a shown folder postpones the debounced refresh until it pauses; the reconciliation still runs.

**Owner follow-up (same day):** refresh **immediately** (no 750 ms wait) after paste, copy/move, delete and undo, and when switching back to Fyltrix (at most once per 5 s). Fyltrix has no uninstall action, so a program uninstalled in Windows Settings shows on return to Fyltrix. A request made while a query is answering now re-queries straight after it. Tests: `DriveUsageRefreshTests` 10/10 (added: delete refreshes immediately, activation refresh throttled; the move test now proves immediacy). Full application suite: **675/675**.

Files:
- `src/Fyltrix/UI/MainWindow.DriveUsage.cs` (new)
- `src/Fyltrix/UI/MainWindow.cs`
- `src/Fyltrix/UI/FolderView.cs`
- `src/Fyltrix/Core/FileItem.cs`
- `tests/Fyltrix.Tests/DriveUsageRefreshTests.cs`
- `docs/UI_RELIABILITY_INVESTIGATION.md`, this file, `docs/IMPLEMENTATION_STATUS.md`, `CHANGELOG.md`

### UI reliability Stage 1 — Install and restart closes Fyltrix's windows (2026-11-30)

Status: **Implemented and verified with automated tests; owner acceptance of the real modal Settings path and a real installed update pending.**

Investigation: `docs/UI_RELIABILITY_INVESTIGATION.md`, covering all three reported issues (update restart, drive storage refresh, List/Details thumbnails). Stages 2 and 3 await approval.

**Root cause (confirmed):**
- Settings is a modal dialog owned by the main window, and the Update window is opened from it.
- `UpdateCloseProblem()` refuses while any owned window is open, so Install and restart answered "Close other Fyltrix dialogs and tool windows first."

**Change:**
- After confirmation, `MainWindow.CloseWindowsForUpdateAsync` checks work first, then closes Fyltrix's windows:
  - **Active work:** jobs, writes, pastes, transfers, automation and sharing still refuse, with the reason shown, before any window closes.
  - **Image editor:** one with unsaved changes is kept open and explained.
  - **Settings:** saved through its own validation, or closed without saving, as the user chose in the confirmation (Save settings and install / Install without saving settings / Cancel).
  - **Other windows:** closed normally; a window that refuses to close stops the update.
- The existing strict `UpdateCloseProblem` / `TryCloseForUpdate` check, handover, signing, health check and rollback are unchanged.
- The Settings note and the "Download verified" message no longer tell the user to close windows first.

**Tests:**
- New `UpdateLifecycleTests` (10):
  - save / don't save / cancel with Settings open
  - Settings validation failure
  - tool windows closed with the existing confirmation
  - declined confirmation
  - active job and automation refusals
  - unsaved image edits
  - a window that vetoes closing
  - the strict close is not weakened
- Results: new tests 10/10; full application suite **665/665**; `Fyltrix.Updates.Tests` **136/136**; `Fyltrix.Packaging.Tests` **39/39**.

**Known limitations:** install on safe exit still skips installation while a tool window is open (documented follow-up). The real modal Settings loop is covered by reasoning and the non-modal path only; it needs manual acceptance.

Files:
- `src/Fyltrix/UI/MainWindow.UpdateShutdown.cs`
- `src/Fyltrix/UI/UpdateWindow.cs`
- `src/Fyltrix/UI/ImageToolsWindow.cs`
- `src/Fyltrix/UI/SettingsWindow.Updates.cs`
- `src/Fyltrix/Core/ManualUpdateSession.cs`
- `tests/Fyltrix.Tests/UpdateLifecycleTests.cs`
- `docs/UI_RELIABILITY_INVESTIGATION.md`, `docs/MANUAL_UPDATES.md`, this file, `docs/IMPLEMENTATION_STATUS.md`, `README.md`, `CHANGELOG.md`

### Context menus Stage 3 follow-up — Paste icon only when there is something to paste (2026-11-30)

Status: **Implemented and verified with automated tests; owner re-check pending.**

**Owner request:** with nothing to paste, the Paste icon shouldn't appear in the context menu.

**Change (`MainWindow.ActionBar.cs`):**
- The Paste action is added to the icon row only when the clipboard holds pasteable files or an image (`_clipboardFiles || _clipboardImage`), as in Windows 11.
- When something is pasteable but the destination can't take it (e.g. a read-only folder), Paste is still shown, disabled, so the reason stays visible.
- On a folder's background, where Paste is the only icon, there is no row at all when nothing can be pasted, and no orphaned separator.

**Tests:**
- `ContextActionBarTests`:
  - with clipboard files: five icons and the background shows Paste, enabled
  - with an empty clipboard: Cut, Copy, Rename, Delete for files and folders, no row on the background, and "New folder" first
  - hidden-actions case updated
- `BackgroundMenuTests`' folder-menu check accepts the background row only as "Paste" (or no row).
- Menu-related groups: **97/97**. Full application suite: **655/655**.

Files: `src/Fyltrix/UI/MainWindow.ActionBar.cs`, `tests/Fyltrix.Tests/ContextActionBarTests.cs`, `tests/Fyltrix.Tests/BackgroundMenuTests.cs`, `README.md`, `CHANGELOG.md`, this file, `docs/IMPLEMENTATION_STATUS.md`.

### Context menus Stage 3 — Windows 11-style icon row (2026-11-30)

Status: **Implemented and verified with automated tests and rendered screenshots; live keyboard focus movement and real menu interaction need owner acceptance.**

**Existing behavior:**
- Cut, Copy, Paste into folder, Rename, Delete and Delete permanently were vertical menu entries in `MainWindow.BuildContextMenuCore`, enabled through `ApplyMenuAvailability` and hideable by header ids (`ContextMenuActions`).
- The background menu had a vertical Paste.
- Archive and drive menus have their own entries.

**Implementation:**
- `src/Fyltrix/UI/ContextActionBar.cs` (new), the reusable row:
  - A non-highlighting `MenuItem` (template = header only, `StaysOpenOnClick`) whose header is one horizontal `StackPanel` of focusable 40×34 icon `Button`s using `Theme.Icon` glyphs and the theme's button style (hover, pressed, disabled, focus).
  - Each button has a tooltip, an accessible name and help text; tooltips also show on disabled buttons.
  - A click closes the menu, then runs the action. The Shift state is read **at the click** (`Modifiers` is injectable for tests), so a stale modifier can't make a delete permanent.
  - Left/Right move between icons; reaching the row moves focus to its first enabled icon.
  - `Buttons(menu)` is exposed for tests.
- `src/Fyltrix/UI/MainWindow.ActionBar.cs` (new):
  - `AddActionBar` inserts the row plus a separator at the top and **leaves out actions hidden in Settings** (same ids: cut, copy, paste, rename, delete); with none left, there is no row.
  - `BackgroundActions` is Paste only, into the shown folder.
  - `ItemActions` is Cut, Copy, Paste, Rename, Delete in that order. All use the existing handlers (`CopySelection`, `Paste`/`PasteInto`, `RenameSelection` with single inline or multi numbered rename, `DeleteSelection`) and the existing `Availability` state.
  - Paste on a single folder pastes **into** it (the former "Paste into folder" rule and its writability check, tooltip "Paste into '<name>'"); otherwise it pastes into the shown folder.
  - Delete recycles; Shift+click goes to `DeleteSelection(permanent: true)` with its existing confirmation.
- `MainWindow.BuildContextMenuCore`:
  - The vertical Cut, Copy, Paste into folder, Rename and Delete entries are removed from item menus, and the vertical Paste from the background menu; they're in the row now.
  - **Delete permanently** stays in the list (keyboard users and discoverability), plus a separator before Copy path.
  - Archive-content and drive menus are unchanged and have no row.
- No configuration migration was needed: hidden-action ids are reused.

**Tests:**
- New `ContextActionBarTests` (5):
  - order and contents for one file, two files, a folder and mixed selections: exactly Cut, Copy, Paste, Rename, Delete in one horizontal row at the top with a separator; old vertical entries gone; Delete permanently, Open and Properties present; focusable buttons with tooltip and help text
  - availability (Paste disabled until the clipboard has files); background has Paste only and is enabled by clipboard data
  - commands: Copy fills the clipboard; Paste on a folder goes into it; Paste on a file goes into the shown folder and copies, never moves
  - Delete recycles with no confirmation; Shift+click asks first, deletes nothing when declined and deletes permanently when confirmed
  - hidden actions are omitted; with all five hidden there's no row and no leading separator
  - UI Automation: each icon is a Button with a name; enabled icons are keyboard-focusable, the disabled Paste isn't; Invoke closes the menu and then runs Copy
- Existing tests that used the vertical entries as their "menu" route now use the icon row: `BackgroundMenuTests`, `MarqueeSelectionTests`, `MultiFileOperationsTests` (Cut/Delete via the row, "Delete permanently" still a menu item), `NumberedRenameUiTests`, `SettingsCustomizationTests` (+ hidden Paste leaves no row), `ToolbarBehaviorTests`. The menu-related groups passed **114/114**.
- New tests passed **5/5 in three runs**. Full application suite: **655/655**.

**Visual verification:** real menus were rendered off-screen to PNG (session scratchpad `menus/`):
- item menu for an .exe at 100% and 150% (dark)
- folder menu (dark)
- background menu (dark)
- item menu in the light theme

Each shows a compact single row with even spacing, a dimmed disabled Paste, no clipping and no extra menu width, followed by the existing entries.

**Not verified:**
- moving real keyboard focus with arrows/Tab into the row on screen (the tests don't activate windows)
- hover/pressed visuals live
- the System theme and multi-monitor placement

Files: `src/Fyltrix/UI/ContextActionBar.cs` (new), `src/Fyltrix/UI/MainWindow.ActionBar.cs` (new), `src/Fyltrix/UI/MainWindow.cs`, tests (`ContextActionBarTests.cs` new, `MainWindowUiTests.cs` helpers, six updated suites), `README.md`, `CHANGELOG.md`, this file, `docs/IMPLEMENTATION_STATUS.md`.

Suggested commit: `feat(ui): add Windows 11-style context menu action toolbar`.

### Context menus Stage 2 — Open Git Bash here (2026-11-30)

Status: **Implemented and verified with automated tests; a real Git Bash window was deliberately not opened in tests (owner check).**

**Investigation (this PC, read-only):**
- Git for Windows 2.51.0, machine-wide: `HKLM\SOFTWARE\GitForWindows\InstallPath` = `C:\Program Files\Git`.
- Explorer integration: `HKCR\Directory\shell\git_shell\command` = `"…\git-bash.exe" "--cd=%1"`; `Directory\Background\shell\git_shell\command` = `"--cd=%v."`.
- `git` wasn't on this shell's PATH, so PATH alone isn't a reliable signal, and git.exe alone doesn't mean Git Bash exists.

**Implementation:**
- `src/Fyltrix/Core/GitBash.cs` (new):
  - `Locate()` accepts only an existing `git-bash.exe`. It tries, in order:
    1. `GitForWindows\InstallPath` (HKLM 64-bit, HKLM 32-bit, HKCU per-user)
    2. Git's `git_shell` Explorer commands
    3. `git.exe` on PATH mapped back to its root (`…\cmd`, `…\bin`, `…\mingw64\bin`)
    4. standard folders (Program Files, Program Files (x86), the per-user `%LocalAppData%\Programs\Git`, Scoop)
  - `Launcher` is cached for 5 minutes, so menus don't scan and installs/uninstalls are still noticed.
  - `IsSupportedFolder` accepts only existing drive-letter folders (local or mapped). UNC and `\\?\` device paths, relative paths and files are excluded; Git Bash start-up in UNC folders isn't verified.
  - `StartInfo` uses `UseShellExecute = false`, the folder as working directory, and **one** `ArgumentList` entry `--cd=<folder>`, with a drive root as `C:\.` (Git's own `%v.` convention). No shell in between and no concatenation.
- `MainWindow`:
  - **Open Git Bash here** in the folder-background menu (after "Open terminal here") and on a single folder item (after its IDE entry), only when installed and supported; never in archives or virtual locations.
  - `OpenGitBash` starts exactly one process; failures are logged and shown in the status bar.
  - `StartProcessForTest` hook.
- **Command palette:** "Open Git Bash here" under Tools, for the selected folder or else the current one.
- `ContextMenuActions`: new `gitbash` id (hideable).
- Existing terminal and IDE actions are unchanged.
- Fyltrix never installs or configures Git and writes no registry.

**Tests:** new `GitBashTests` (13):
- parsing Git's registered commands (quoted, spaces/parentheses, unquoted, empty, malformed)
- mapping PATH git.exe to an install root (cmd, mingw64\bin; unrelated git.exe rejected)
- real discovery on this PC returns an existing git-bash.exe when Git for Windows is registered
- supported-folder rules (temp folder and drive root yes; missing, UNC, `\\?\`, relative, file, empty no)
- launch arguments for names with spaces, Unicode, parentheses and `& ; % ^`: one structured argument, no shell, empty `Arguments`; drive root → `C:\.`
- menus via a stand-in launcher: the background opens the shown folder, a folder item opens that folder, exactly one process per click; nothing for a file; hideable; absent when not installed; the terminal action is unchanged

Results: new tests 13/13; Git Bash, run-as, context-menu, background-menu, customization, palette and main-window suites 34/34; full application suite **650/650**.

**Not verified:** a real Git Bash window opening in the right folder (owner check), UNC behavior (excluded by design), and Scoop or per-user installs on another PC.

Files: `src/Fyltrix/Core/GitBash.cs` (new), `src/Fyltrix/UI/MainWindow.cs`, `src/Fyltrix/UI/MainWindow.Palette.cs`, `src/Fyltrix/UI/MainWindow.Customize.cs`, `tests/Fyltrix.Tests/GitBashTests.cs` (new), `README.md`, `CHANGELOG.md`, this file, `docs/IMPLEMENTATION_STATUS.md`.

Suggested commit: `feat(shell): integrate Git Bash into context menus`. **Stage 3 (horizontal toolbar) awaits approval.**

### Context menus Stage 1 — Run as administrator (2026-11-30)

Status: **Implemented and verified with automated tests; a real UAC launch has not been exercised (needs owner approval).**

**Existing behavior:** the item context menu (`MainWindow.BuildContextMenuCore`, filtered by `FilterMenu` and enabled by `ApplyMenuAvailability`) had Open, Open with…, Quick view and so on, but no elevation. Fyltrix didn't invoke the Windows `runas` verb anywhere. `Native` already had `AssocQueryString` and `ShellExecuteEx`.

**Investigation (read-only registry query on this PC):**
- These types register a `runas` verb: `.exe` (exefile), `.bat`, `.cmd`, `.msc` and `.cpl`.
- These don't: `.msi` (only `runasuser`), `.ps1`, `.vbs`, `.js`, `.reg`, `.com` (here), documents and archives.
- `.lnk` (lnkfile) has none itself. Explorer offers the action when the shortcut's target has one, and ShellExecuteEx with `runas` on a `.lnk` elevates the target with the shortcut's arguments and working folder.

**Implementation:**
- `src/Fyltrix/Core/Elevation.cs` (new):
  - `HasRunAsVerb(ext)` uses `AssocQueryString(ASSOCSTR_COMMAND, ext, "runas")`, Windows' own association data, so there's no hardcoded list. The result is cached per extension for 2 minutes, which keeps menus instant while still noticing installs and uninstalls.
  - `CanRunAsAdministrator(path)` requires a single existing file. For a `.lnk`, it reads the target with `IShellLinkW.GetPath` (no resolve or search, no UI or network), requires the target to exist, and checks its verb. Broken, corrupt, folder, URL and packaged-app shortcuts are excluded.
  - `RunAsAdministrator(path, owner)` calls `ShellExecuteEx` with `lpVerb = "runas"`, `SEE_MASK_NOASYNC | SEE_MASK_FLAG_NO_UI`, and the owner window. A program starts in its own folder; a shortcut supplies its own.
  - `Explain(error)` gives short, friendly reasons.
- `MainWindow`:
  - Adds **Run as administrator** right after "Open with…" for a single file (not folders, drives, virtual or archive entries) when it qualifies.
  - The launch runs on the existing shell STA thread (`FileOps.RunOnShellThreadAsync`), so Fyltrix keeps painting while the UAC prompt is up.
  - Results go to the status bar: started; "administrator permission was declined" for `ERROR_CANCELLED` (1223, no dialog); otherwise a friendly reason, plus a diagnostics INFO entry with the extension only.
  - `RunAsAdministratorForTest` and `RunAsTask` are test hooks.
- `ContextMenuActions`: new `runas` id, so the action can be hidden in Settings like the others. Existing saved hidden-action lists are unaffected.
- **Security:** only the user's explicit click triggers a launch. Windows' UAC decides; Fyltrix is never elevated. No registry writes, no command-line construction, no custom elevation.

**Tests:** new `RunAsAdministratorTests` (9):
- verb detection: exe/bat/cmd yes; pdf/txt/zip/png no
- a program with spaces, Unicode, parentheses and `&` in its name qualifies; a document, folder or missing file doesn't
- shortcuts: to a program yes; to a document, to a folder, broken, or corrupt no
- the menu shows the action for a single exe or lnk only, never for a pdf, a multi-selection or the background; it sits directly after "Open with…"
- launch via the hook with the shortcut path itself and a non-zero owner window; status texts for success, declined (1223) and not found (2)
- hiding via the `runas` id

Results: new tests 9/9; context-menu, background-menu, customization, main-window and run-as suites 21/21; full application suite **637/637**.

**Not verified:** a real UAC prompt and elevated start, declining a real prompt, a standard-user credential prompt, and MSIX/advertised shortcuts (excluded, because they have no file target).

Files: `src/Fyltrix/Core/Elevation.cs` (new), `src/Fyltrix/UI/MainWindow.cs`, `src/Fyltrix/UI/MainWindow.Customize.cs`, `tests/Fyltrix.Tests/RunAsAdministratorTests.cs` (new), `README.md`, `CHANGELOG.md`, this file, `docs/IMPLEMENTATION_STATUS.md`.

Suggested commit: `feat(shell): add run as administrator context action`. **Stage 2 (Git Bash) awaits approval.**

### Release 0.1.13 draft verification and local signing (2026-11-15)

Status: **Draft verified and metadata signed locally; owner upload/publication pending.**

- **Commit and runs:** owner committed `d1a4dbb` ("prepare v0.1.13") and pushed it. Manual run 43686508739 on `d1a4dbb` passed (confirmed before tagging). Annotated tag `v0.1.13` (`85d48ea`) points at `d1a4dbb`, and tag run 43687128862 succeeded in every step.
- **Sign-only adaptation of `Complete-Release.ps1`** (runbook in `docs/RELEASING.md`):
  - It checked master, HEAD = tag, the remote tag, `Test-Release`, a stable draft with exactly four assets, the checksum sidecars and `gh attestation verify --deny-self-hosted-runners` for both packages.
  - It built the signing tool from a clean `git archive` of `v0.1.13` and signed with the pinned key; no upload.
  - Workspace: `%TEMP%/Fyltrix-release-0.1.13-f31cd30ebc644ed1905bb65aa7d963d7`.
- **Packages:**
  - ZIP: 88,125,054 bytes, SHA-256 `a60422b3ee073048fe945509a4be4ecf773414a69578269d3baf83fce4039ed2`.
  - Setup: 62,688,264 bytes, SHA-256 `83d31433b5f17976f5ec495bc6eaee081c667a75f63f1cfee203dd0c872a8275`.
- **Signed metadata:**
  - `Fyltrix-release.json`: 327 bytes, SHA-256 `6b92adfca50f7acba749787a588c919a57d5b3b0fbc2f938c7106c3ebfe2a27a`; sizes and hashes match the draft.
  - `Fyltrix-release.json.sig`: 88 bytes, SHA-256 `c82f67bfecebd6e99eef27261d295ca881992623e8e0e81584e1b8bfad433aee`.
- **ZIP contents:**
  - 500 entries; `UPDATE_PROTOCOL` byte-identical (`Fyltrix.Update/1\nFileLens.Profile/1\n`); `current.json` → 0.1.13.
  - `Fyltrix.dll` ProductVersion `0.1.13+d1a4dbb…` contains the background file operation, comment reveal and preview recovery strings and `fyltrix.example`, and no `filelens.app`.
- **Release notes:** the draft body equals the `[0.1.13]` changelog section.
- **Not done by the agent:** nothing was uploaded, published or installed.

Next owner action: upload the two signed files to the draft, then publish; then request post-publication checks.

### Release 0.1.13 preparation (2026-11-15)

Status: **Prepared locally; owner commit/push/manual run/tag/sign/publish pending.**

- **Published state:** `v0.1.12` is Latest. No `v0.1.13` tag exists. `master` = `origin/master` at `1e8055b`, which contains `acc3260` (background file operations), `7445127` (PDF comment threading/card) and `1e8055b` (exact reveal plus comments-list fixes).
- **`CHANGELOG.md`:** Unreleased moved to `[0.1.13] - 2026-11-15`. The background copy/move change was missing from the notes and has been added under Changed.
- **Version:** `Set-ReleaseVersion.ps1 -Version 0.1.13` set Version/FileVersion/AssemblyVersion. `Test-Release.ps1 -Tag v0.1.13` passed.
- **Checks on this source:**
  - Release configuration: updater **136/136**, packaging **39/39**, installer guard 10/10, release tooling 14/14.
  - Application suite **628/628 twice** on the identical code (only the version changed afterwards).
  - No local package build this time; GitHub builds, attests and drafts the official packages.
- **Not verified:**
  - on-screen acceptance of background transfers and PDF comment reveal
  - a real 0.1.12 → 0.1.13 update

Suggested owner commit: `chore(release): prepare v0.1.13`.

### PDF comments list keeps its place after Show (2026-11-15)

Status: **Fixed and verified with automated tests; owner re-check pending.**

**Owner report:** after **Show**, the PDF scrolled to the comment and outlined it, but the Comments list then sat at its last item instead of where the user was.

**Root causes (traced in a reproduction test):**
1. Every reopen re-read the PDF (`Toggle` → `ShowFile`). That emptied the list and refilled it. A virtualized `ListBox` refilled after an empty reset re-anchors at its maximum offset, i.e. the end: 37/38 of 40/41 items in the trace, from a pure layout pass.
2. A first fix remembered the position on the list popup's `Closed` event. WPF raised that event late (`Popup.DestroyWindow` from a dispatcher timer), after the next document had loaded and while the list was at its transient end position, so it saved the wrong offset.

**Fix (`PdfCommentsPanel`, `PdfCommentsFlyout`):**
- Reopening re-reads only when the file's last-write time or size changed (`IsCurrent`).
- Re-reading the same document keeps the old items on screen until the new list arrives; a new document still starts empty.
- The position is tracked from the user's own actions:
  - scroll changes of the list's own scroller with unchanged extent and viewport (layout re-anchoring is ignored)
  - the selected or shown comment's stable id
- It is restored after layout, and again at `ContextIdle`, with a synchronous `UpdateLayout`. The comment is matched by id after a re-read. A new document scrolls to the top.

**Two related bugs found while stabilizing the test (same deferred-WPF timing family):**
- **Comment count could stay missing:** `PdfCommentsPanel` cancelled its read on `Unloaded`. The panel lives in the list popup, whose unload WPF raises late after the list closes, so closing the list and quickly selecting another PDF discarded that PDF's read (button left as plain "Comments"). The `Unloaded` cancellation is removed; owners stop loading on dispose and each new document supersedes the previous read.
- **Comment card could close by itself:** the card used capture-based `StaysOpen = false`, so the list popup releasing capture just after the card opened could close the card and cancel its reveal. The card now stays open until deliberately dismissed: Close, Esc, another comment, a document/window change, or any click elsewhere in the Fyltrix window (`PreviewMouseDown`). Clicks in the PDF keep it open, so it can be read while scrolling. A regression assertion covers the outside-click close.
- A test-only artifact was also removed: the list test wrote PDFs into the folder the test window browses, so the listing refreshed and cleared the directly driven preview. The PDFs now live in a separate folder.

After these fixes, `PdfCommentsListTests` + `PdfCommentsUiTests` (+ `PdfAnnotationTests`) passed **20/20 consecutive runs**; before them, timeouts occurred in about 1–2 of every 10–15 runs.

**Tests:** new `PdfCommentsListTests`, 40/41 comments:
- scroll to the middle, Show comment 20, reopen → same offset, same first visible row, comment 20 selected
- file changed on disk → re-read, `c20` selected, same first row
- another PDF → top, nothing selected

It **failed before the fix** (selection lost, then end-of-list positions) and passed **6/6 consecutive runs** after it. Suite results: PDF group 52/52; full application suite **628/628 in two consecutive runs** (after the related fixes below).

Files: `src/Fyltrix/UI/PdfCommentsPanel.cs`, `src/Fyltrix/UI/PdfCommentsFlyout.cs`, `src/Fyltrix/UI/PdfAnnotationPopup.cs`, `tests/Fyltrix.Tests/PdfCommentsListTests.cs` (new), `tests/Fyltrix.Tests/PdfAnnotationTests.cs`, `CHANGELOG.md`, this file, `docs/IMPLEMENTATION_STATUS.md`.

Suggested commit: `fix(pdf): keep the comments list position after showing a comment` (or include it in the Stage 3 commit).

### PDF annotations Stage 3 — exact reveal, outline and card beside the comment (2026-11-15)

Status: **Implemented and verified with automated off-screen tests, including all 49 comments of the owner's real PDF; visible on-screen acceptance pending owner approval.**

**Implementation**
- **`NativePdfLocator`** (new): public UI Automation only, on `NativePdfAccess`'s existing MTA worker (`OnWorker`).
  1. **Find the pages.** Pages are found **structurally**: a document whose group children are exactly the PDF's pages, each matching rotation/CropBox-aware proportions within 3%. No localized names or internal ids are used. The scroller is the nearest scroll-capable ancestor document.
  2. **Scroll.** Measure → `ScrollPattern.SetScrollPercent` → re-measure, at most 4 attempts. Each starts from a layout at rest (bounded `WaitUntilStill`), so a superseded animation or a just-loaded viewer can't skew the calculation. It stops when the comment is within 15% of the viewport centre or the document edge prevents more.
  3. **Check and report the level reached:**
     - **Exact:** the comment is vertically in view, the page proportions match, and the page sits centred as laid out (bounds trusted horizontally) with the comment inside the visible width.
     - **Vertical:** vertically confirmed, horizontal not trusted (zoomed wider than the viewer, or bounds lagging a resize).
     - **Page:** layout found but no geometry, or the comment wasn't confirmed in view.
     - **Unavailable:** no layout within 8 s, a mismatch, or cancellation.
  4. **Prewarm** (layout query only) when the Comments list opens, so the first reveal doesn't wait for the browser's accessibility start-up.
- **`PdfAnnotationHighlight`** (new): a click-through outline popup (transparent apart from a 2 px accent border), drawn only for **Exact**. Removed after 2.5 s, on another comment, a document change, a window move/resize/state change, the pane hiding, the card closing or dispose. Never drawn on the PDF.
- **`PdfCommentsFlyout`:**
  - Show opens the card at once ("Finding the comment…") and reveals asynchronously with cancellation and a generation check (`Card.Comment`/`DocumentPath` must still match), so stale results are dropped.
  - Placement and note by level:

    | Level | Card | Outline | Note |
    |---|---|---|---|
    | Exact | beside the comment | yes | none |
    | Vertical | at the comment's height by the viewer edge | no | "Its horizontal position couldn't be confirmed, so it isn't outlined." |
    | Page / Unavailable | top of the viewer | no | names the page and says the position couldn't be confirmed |

  - Page / Unavailable also falls back to Compare's page estimate, and a diagnostics INFO entry (level and reason) is logged.
  - Screen pixels → viewer DIPs via `PointFromScreen` (per-monitor DPI-aware).
- **`PdfCommentsPanel`:** `Request` only raises `CommentRequested`; `RequestPage` is the page-estimate fallback. **`PreviewPane.ShowsNativePdf`** is new.
- **Compare:** `NativeScrolling` → `PreferNativeInput(side)` before a reveal scrolls (otherwise scroll sync pulled the side back to 0% during testing). `NativeScrolled` → `AlignPeerAfterReveal(side)` aligns the peer under the existing sync rules. The card and outline appear only on the chosen side. `NativePdfAccess` gains only these two hooks; its sync paths are unchanged.

**Real document (copy; original SHA-256 `5778cde6…7447` unchanged):** all **49/49 comments revealed Exact** and confirmed in view, visited in scattered order. Median 566 ms; max 3.16 s (the first reveal, during accessibility start-up).

**Tests**
- New `PdfAnnotationRevealTests` (4):
  - every comment of a 4-page fixture (top/bottom notes, highlight, rotated page, cropped page) revealed **Exact** and in view, with on-screen size following the page scale and the highlight outline on its text
  - page data that doesn't match the document → Unavailable with no invented position; no geometry → Page; cancellation → stops cleanly
  - Preview: a quick second choice wins; Exact gives an outline beside which the card sits; the outline disappears after its time; another file removes card and outline
  - Compare: the reveal confirms on the chosen side only
- `PdfCommentsUiTests` now asserts the card's note matches the achieved level.
- During development, reveals failed at Page level in Preview and Compare (a superseded scroll still animating; sync pulling a side back; a first scroll ignored right after load) and once at Unavailable (accessibility start-up longer than 4 s). They were fixed with settle-before-measure, an iterative bounded scroll, the Compare input preference, prewarm and an 8 s bound. Afterwards the reveal tests passed **4/4 in four consecutive runs**.
- PDF/Compare/preview/recovery groups: 58/58, then 57/58; the one failure was the known pre-existing `PdfCommentSyncTests` flake ("native accessibility ready", identical to the untouched `HEAD` failure).
- Full application suite: **627/627**.

**Limits**
- No native note-icon clicks; the viewer exposes no such nodes or events.
- After the user zooms the PDF wider than the viewer, or right after a window resize, the result is Vertical (no outline) by design until on-screen accuracy is verified.
- Tagged PDFs whose accessibility tree differs and older runtimes fall back honestly; only runtime 157 has been tested.
- Visible appearance, DPI scaling and multi-monitor placement have not been seen on screen; owner-approved on-screen acceptance is still pending.

Files:
- `src/Fyltrix/UI/NativePdfLocator.cs` (new)
- `src/Fyltrix/UI/PdfAnnotationPopup.cs` (adds `PdfAnnotationHighlight`)
- `src/Fyltrix/UI/PdfCommentsFlyout.cs`
- `src/Fyltrix/UI/PdfCommentsPanel.cs`
- `src/Fyltrix/UI/NativePdfAccess.cs`
- `src/Fyltrix/UI/CompareWindow.cs`
- `src/Fyltrix/Preview/PreviewPane.cs`
- `tests/Fyltrix.Tests/PdfAnnotationRevealTests.cs` (new)
- `tests/Fyltrix.Tests/PdfCommentsUiTests.cs`
- `README.md`, `CHANGELOG.md`, this file, `docs/IMPLEMENTATION_STATUS.md`, `docs/PDF_ANNOTATION_INTERACTION_INVESTIGATION.md`

Suggested commit: `feat(pdf): reveal and outline selected comments in the native viewer`. **Stage 4 (optional markers) is not planned without separate approval.**

### PDF annotations Stage 2 — comment model, threading and comment card (2026-11-15)

Status: **Implemented and verified with automated tests; on-screen look needs owner acceptance.** Owner approved Stage 2 after the investigation (`docs/PDF_ANNOTATION_INTERACTION_INVESTIGATION.md`), including the real-document test.

**Implementation**
- **`PdfService.ReadComments`:**
  - Keeps every non-Popup annotation with text or that can own a thread, then threads them:
    - `/IRT` replies (including replies to replies) go under their root, oldest first.
    - `/RT /Group` members are merged; Caret + StrikeOut becomes **"Replace text"**.
    - Orphan and cyclic references stay as their own comments, so nothing is lost.
  - New init-only fields on `PdfComment` (existing callers and tests unchanged):
    - `Id`: `/NM`, else object number, else page and position; made unique.
    - `Rect`: normalized; invalid, zero-area or absurd rectangles become null.
    - `Quads`: QuadPoints bounding boxes, combined across a group.
    - `Created`, `Replies`, and `Target` (quads, else rect).
    - Heading counts replies; `RepliesSummary` gives one line per reply.
  - `PdfComments.Pages` holds the visible box (CropBox clipped to MediaBox) and normalized `/Rotate` (multiples of 90; others → 0).
  - Bounds: 20,000 annotations scanned, 10,000 comments, 2,000 quads each, thread depth 32. Read-only, cancellable.
- **`PdfAnnotationGeometry`** (new, pure): PDF point/rect → displayed-page fraction for 0/90/180/270 and crop offsets, `ToDisplay`, and a rotation-aware `MatchesAspect` guard. It's for Stage 3.
- **`PdfAnnotationPopup`** (new): the themed comment card in a WPF `Popup` over the native viewer.
  - Shows type, page, author, date, document name and a location note.
  - The comment and each reply are selectable read-only plain text, scrollable up to 420 px.
  - Closes on Close, Escape, a click outside, another comment, a document change, an owner move/resize/state change, the pane hiding, or dispose.
  - Placed beside a given target rect (Stage 3); otherwise at the viewer's top-right below the native toolbar. WPF keeps it on screen. No `Topmost`; focus stays within Fyltrix.
- **`PdfCommentsPanel`:**
  - "Go to page" becomes **Show**, always enabled, as do double-click and Enter. It navigates by page when native navigation is available (unchanged estimate), then raises `CommentRequested`.
  - Reply lines appear under each item.
  - The status keeps the count and adds the partial-read warning instead of replacing it.
  - Deferred mode `ShowFile(path, load: false)`; exposes `PageGeometry`, `PageHeights` and `HasResult`.
- **`PdfCommentsFlyout`:**
  - Owns one card per document, and choosing a comment closes the list and opens the card.
  - The location note never claims precision: "Scrolled to the comment's page; the exact position isn't marked" in Compare, "Use the PDF's own page controls…" in Preview.
  - `hideWhenEmpty` mode; `ShowDocument` for Preview, which reads PDFs ≤ 30 MB on preview and larger ones when Comments is opened.
- **Preview:** `PreviewPane.FileShown` drives a Comments flyout in the main window's preview header, for PDFs with comments only. Compare's left and right flyouts each have their own card; swap or replace closes stale cards.

**Owner's real PDF (copy; original SHA-256 unchanged, `5778cde6…7447`):** 95 flat entries are now **49 items**: 48 "Replace text" edits, each with its "done" reply, plus 1 sticky note. 46 replies are threaded. All 49 have target geometry and unique ids. Read in 75 ms.

**Tests**
- New `PdfAnnotationTests` (13): threading (replace text, replies, reply-to-reply, orphan, cycle, malformed quads → partial, source hash unchanged), id fallback and duplicate `/NM`, rect normalization/rejection, page geometry for 7 rotation inputs, mapping against the investigation's measured viewer numbers plus every rotation's corners, and the card (content, replies, read-only text, Escape, Close, beside-target placement).
- New `PdfCommentsUiTests` (2): Preview button only for PDFs with comments (count 5, hidden for a comment-free PDF and for text), card follows the file, large-file deferred read on opening; Compare left/right cards own their side's data, and swap closes both.
- A first group run showed an intermittent failure in `PdfCommentSyncTests`. The cause was the new UI test class missing `[Collection("UI")]` (it ran in parallel on the shared UI thread). After the fix the group passed 3/3, and without the new tests both the current and `HEAD` builds passed 3/3.
- PDF/Compare/native-input/preview/recovery suites: **54/54 twice**. Full application suite, 623 cases: run 1 had **622/623**, the one failure being `PdfCommentSyncTests.Native_pdfs_synchronize_both_directions_without_feedback_and_can_be_disabled` ("Native PDF did not reach 19%"). Run 2 had **623/623**. An untouched `HEAD` build's full suite (610 cases) failed the **same test** ("Timed out waiting for: native accessibility ready"), so it is a pre-existing intermittent native-accessibility timing test under full-suite load, not caused by this stage. It was not changed or weakened, and it remains a known flaky test to address separately.

**Not done in this stage:** exact scroll-to-annotation, the highlight, and card placement beside the annotation (Stage 3). No native icon clicks. The on-screen look of the card hasn't been seen; owner acceptance is needed.

Files: `src/Fyltrix/Core/Pdf/PdfService.cs`, `src/Fyltrix/Core/Pdf/PdfAnnotationGeometry.cs` (new), `src/Fyltrix/UI/PdfAnnotationPopup.cs` (new), `src/Fyltrix/UI/PdfCommentsPanel.cs`, `src/Fyltrix/UI/PdfCommentsFlyout.cs`, `src/Fyltrix/Preview/PreviewPane.cs`, `src/Fyltrix/UI/MainWindow.cs`, `tests/Fyltrix.Tests/PdfAnnotationTests.cs` (new), `tests/Fyltrix.Tests/PdfCommentsUiTests.cs` (new), `README.md`, `CHANGELOG.md`, `docs/PDF_ANNOTATION_INTERACTION_INVESTIGATION.md`, this file, `docs/IMPLEMENTATION_STATUS.md`.

Suggested commit: `feat(pdf): thread PDF comments and add contextual comment card`. **Stage 3 awaits owner approval.**

### Stage 1 — Non-blocking file operations (2026-11-15)

Status: **Implemented and verified with automated tests; on-screen behavior needs owner acceptance.** Owner report: during copy/cut/paste the progress window took focus and stayed above Fyltrix, so browsing was impossible until the transfer ended.

**Root cause (from source):**
- Paste and drag-and-drop called `FileOps.Transfer` → `SHFileOperation` **synchronously on the WPF UI thread**, with `hwnd` = the main window (`MainWindow.Transfer`).
- The UI thread was therefore inside the shell call for the whole transfer: no navigation, tabs or preview.
- The shell's progress dialog was owned by the main window, so it was kept above it, and the shell disables the owner during the operation.
- `ConflictDialog.Ask` used `ShowDialog()`, which disables every Fyltrix window.
- Secondary: `JobWindow` (archive extract/compress, PDF, folder compare) was already non-modal but owned (`Owner = owner`, `ShowActivated = true`). An owned window always stays above its owner.

**Fix (smallest change, same shell engine):**
- `FileOps.RunOnShellThreadAsync`: runs the unchanged `FileOps.Transfer` on a dedicated **STA** thread (the shell UI needs one), marked as a foreground thread so process exit never cuts a copy off.
- `MainWindow.TransferAsync` replaces the synchronous `Transfer`.
  - Sources and destination are captured at start, so later navigation, tab or clipboard changes don't affect the running transfer.
  - The owner hwnd is now `IntPtr.Zero`, giving an Explorer-like free-standing progress window that Fyltrix can be brought in front of.
  - Tags, undo, refresh and status run on the UI thread after completion, as before.
  - Failures are logged and reported instead of being lost.
- Paste and `DropFiles` use it; `DropTask` is exposed for tests.
- **Name conflicts:** the shell thread waits on a task while the UI thread shows `ConflictDialog.Prompt` **non-modally**. No nested message loop; other Fyltrix windows stay enabled; closing the prompt = Cancel; nothing is overwritten without a choice. `Ask` (modal) is kept for compatibility.
- **Shutdown:** while `_activeTransfers > 0`, closing the main window is refused with an explanation: wait, or cancel in the progress window. `UpdateCloseProblem` also counts active transfers, so an update never closes Fyltrix mid-transfer. Cancellation remains the shell progress window's Cancel. Undo and cut-clipboard completion logic are unchanged.
- **JobWindow:**
  - not owned
  - `ShowActivated = false`
  - own taskbar button with Fyltrix identity and icon
  - placed once over the starting window with `SWP_NOACTIVATE`/`SWP_NOZORDER`
  - no repeated `Activate`/`Topmost`/`SetWindowPos` calls
- **Not changed:** Delete still calls `SHFileOperation` synchronously (unchanged behavior; not reported). Undo of moves and recycle-bin restore are unchanged.

**Tests:** new `BackgroundFileOperationTests` (5). A transfer is held open on its shell thread by a gate while the test:
- checks that the UI thread pumps, the window stays enabled, the work runs on a separate STA thread, and the active-transfer count is right
- navigates elsewhere and replaces the clipboard
- checks that the update guard reports active work, and that `Close()` is refused (hook instead of a message box) while the window stays loaded

Results that follow:
- The copy lands in the original target, never the folder browsed to.
- A cut completes into its target and keeps the newer clipboard selection.
- The conflict callback runs on the UI thread while the main window stays enabled; KeepBoth never overwrites.
- Drag-and-drop runs in the background.
- `JobWindow` is unowned, not activated, and shows in the taskbar.

`ToolbarBehaviorTests.Png_bytes_are_preserved...` had a wait condition (`Items.Any(Name == "a.txt")`) that a stale target listing could satisfy once paste became asynchronous; it now waits for the source item by full path.

Results:
- new tests 6/6 (with the fixed test) in three repeated runs
- operation suites (`MultiFileOperationsTests`, `ToolbarBehaviorTests`, `SettingsCustomizationTests`, `UpdateShutdownTests`) passed
- full application suite **610/610**
- real `%AppData%`/`%LocalAppData%` Fyltrix folders untouched

**Performance:** the copy engine is unchanged (same `SHFileOperation` call), so transfer throughput is unchanged by design; no benchmark was run. One extra thread is used per running transfer. UI responsiveness during a held transfer is proven by the tests above; screen-level responsiveness during a real large copy is not measured.

**Manual acceptance (owner, not performed):**
1. Paste a large folder.
2. While it copies:
   - click Fyltrix and confirm it comes in front of the Windows progress window
   - browse, open a tab and preview a file
   - Alt+Tab and the taskbar both reach the progress window
3. Cancel in the progress window.
4. Repeat with cut/paste and drag-and-drop.
5. Paste onto an existing name and confirm the prompt works and Fyltrix stays usable.
6. Try closing Fyltrix mid-copy and confirm the explanation appears.
7. Extract a large archive and confirm its progress window can go behind Fyltrix.

Files:
- `src/Fyltrix/Core/FileOps.cs`
- `src/Fyltrix/UI/MainWindow.cs`
- `src/Fyltrix/UI/MainWindow.UpdateShutdown.cs`
- `src/Fyltrix/UI/ConflictDialog.cs`
- `src/Fyltrix/UI/JobWindow.cs`
- `tests/Fyltrix.Tests/BackgroundFileOperationTests.cs` (new)
- `tests/Fyltrix.Tests/ToolbarBehaviorTests.cs`
- `README.md`
- this file and `docs/IMPLEMENTATION_STATUS.md`

Suggested commit: `fix(operations): allow navigation during background file transfers`. **Stage 2 awaits owner approval.**

### Release 0.1.12 draft verification (2026-11-13)

Status: **Draft verified; owner signing/publication pending.** Owner committed `ac23ffc` ("prepare v0.1.12") and pushed it. Manual run 43405510771 on that commit passed. Annotated tag `v0.1.12` (object `8a7185e`) points at `ac23ffc`, and tag run 43406484530 succeeded in every step (validation, tests, ZIP/installer, attestation, draft).

Read-only checks of the stable draft (`gh release download` into a session scratch folder):

- **Assets:** exactly four. `Fyltrix-0.1.12-win-x64.zip` (88,105,583 bytes, SHA-256 `70d3b06a7788804a9fad1017010ccb56cf55abffda7e65f34beec80f323596f9`) and `Fyltrix-Setup-win-x64.exe` (62,662,737 bytes, SHA-256 `2c2c999e2663932f23b1208bb2b5bbfd0250e06064f009f1be546ac82e2e5d61`), plus their `.sha256` files. The hashes match both the checksum files and GitHub's asset digests.
- **Provenance:** `gh attestation verify` passes for both packages. Each is bound to repository `imamulkadir/Fyltrix`, workflow `.github/workflows/release.yml`, ref `refs/tags/v0.1.12`, commit `ac23ffc` and a GitHub-hosted runner.
- **ZIP contents:**
  - 500 entries; `current.json` → 0.1.12.
  - `UPDATE_PROTOCOL` is byte-identical to 0.1.10's `Fyltrix.Update/1\nFileLens.Profile/1\n`, so installed 0.1.10 updaters accept it.
  - `Fyltrix.dll` reports ProductVersion `0.1.12+ac23ffc…`. It contains `fyltrix.example`, the preview recovery strings and `Fyltrix file sharing`, and no `filelens.app`.
  - `Fyltrix.Bootstrap.dll` contains the profile migration marker and mutex.
- **Notes:** the draft body equals the `CHANGELOG.md` `[0.1.12]` section exactly.
- **Local signing:** a sign-only adaptation of `Complete-Release.ps1` kept its gates: master, HEAD = tag commit, remote tag match, `Test-Release`, stable draft with exactly the four assets, checksum sidecars, and `gh attestation verify --deny-self-hosted-runners`. It built the signing tool from a clean `git archive` of `v0.1.12`, because the checkout held only these two uncommitted doc files. The pinned owner key (`%LocalAppData%/Fyltrix-Signing`) was used with `sign-release`, with no upload or publication.
  - `Fyltrix-release.json`: 327 bytes, SHA-256 `441302967f4ca31ef9f1b678603bc991ac6664d24375b4022321046790ea53a5`; its package sizes and hashes match the draft.
  - `Fyltrix-release.json.sig`: 88 bytes, SHA-256 `6401b8ced19d0472842704b9a85c6a59c65311c24d504b0fbeca9ec4419c34e9`.
  - Workspace: `%TEMP%/Fyltrix-release-0.1.12-d6c30ccf8e8d45bbbf1a9ff1c5091168/signed`.
  - Draft assets were unchanged before and after.
- **Not run:** no installer was executed and nothing was uploaded or published by the agent. The owner uploads the two signed files.

Next owner action: run `tools/Complete-Release.ps1 -Tag v0.1.12` with the pinned key (with `-Publish`, or without it to review first). Then request read-only verification of the uploaded manifest/signature and the public feed, and perform the post-publication acceptance: update 0.1.10 → 0.1.12, settings copied to `%AppData%\Fyltrix`, previews/Compare working.

### Release 0.1.12 preparation, superseding the failed v0.1.11 tag (2026-11-13)

Status: **Prepared locally; owner commit/push/manual run/tag/sign/publish pending.** The owner's manual run 43404084382 on `master` at `b4dd020` (feature commits, version still 0.1.10) passed. The owner then pushed annotated tag `v0.1.11` (object `5eee702`) at that same commit before committing the release preparation. Tag run 43405083520 failed in "Validate tag, master ancestry, versions and changelog" (`Get-ReleaseNotes.ps1`: no `0.1.11` section). Build, tests, packaging, attestation and draft were skipped. `gh release view v0.1.11` reports no release, and published latest remains `v0.1.10`. Owner chose to fix forward: `v0.1.11` stays unused, as `v0.1.7` did.

Changes: the `CHANGELOG.md` section is renamed `[0.1.12] - 2026-11-13` (same notes). `Set-ReleaseVersion.ps1 -Version 0.1.12` set Version/FileVersion/AssemblyVersion, and `Test-Release.ps1 -Tag v0.1.12` passed. Code is unchanged from `b4dd020`; the full local CI-equivalent results in the 0.1.11 entry below (605/136/39 tests, 10/14 script tests, ZIP and compiled Production installer) apply to that code. The 0.1.11 local packages in `artifacts/distribution/0.1.11` differ only in version stamping and are not release artifacts.

Owner steps: commit `CHANGELOG.md`, `src/Fyltrix/Fyltrix.csproj`, `docs/RELEASING.md`, this file and `docs/IMPLEMENTATION_STATUS.md` (`chore(release): prepare v0.1.12`), push, run Actions → Release → master, then tag/push `v0.1.12` and complete signing.

### Release 0.1.11 preparation (2026-11-13)

Status: **Prepared locally; owner commit/push/tag/sign/publish pending.** Published latest is `v0.1.10` (read-only `gh` check). Owner committed the feature work as `1bdb353` (preview recovery + `fyltrix.example`) and `b4dd020` (Fyltrix data folders). Release preparation edits (uncommitted): `CHANGELOG.md` (notes moved to `[0.1.11] - 2026-11-13`), `src/Fyltrix/Fyltrix.csproj` (0.1.11 via `tools/Set-ReleaseVersion.ps1`), `docs/RELEASING.md`, this file and `docs/IMPLEMENTATION_STATUS.md`.

Local CI-equivalent verification, Release configuration: `Test-Release.ps1 -Tag v0.1.11` passed. Application **605/605**, updater **136/136** and packaging **39/39** passed. Installer guard (Python) **10/10** and release tooling **14/14** passed. `Publish-Layout.ps1 -Version 0.1.11` built `artifacts/distribution/0.1.11/Fyltrix-0.1.11-win-x64.zip` (88,067,081 bytes, 500 entries, SHA-256 `6e01ed125eb5c679311108efd6b6b5d2c1e5ba0fd18c1a70069cd89fe8c55d0e`, matches its `.sha256`). `Build-Installer.ps1 -Mode Production` **compiled only** `Fyltrix-Setup-win-x64.exe` (SHA-256 `d44c3dc812015ee1716051d25b352dedd2341f471980cddfbddadb64c8d105f5`); it was never run.

Package inspection:
- `UPDATE_PROTOCOL` is byte-identical to the 0.1.10 contract (`Fyltrix.Update/1\nFileLens.Profile/1\n`), so installed 0.1.10 updaters accept it.
- `current.json` → 0.1.11.
- `Fyltrix.dll` FileVersion 0.1.11.0, built from `b4dd020` plus the version change.
- The DLL contains the `fyltrix.example` host and the recovery strings, and no `filelens.app`.
- WebView2 loader and wrappers are present, and `LAYOUT.txt` names the Fyltrix folders.

These local packages are verification artifacts only; GitHub builds, attests and drafts the official ones from the tag.

Not verified: a real update from an installed 0.1.10 (old updater, trial, settings copy, rollback) on Sandbox/real install; a UAC firewall rename; the affected user's PC. The owner declined the Sandbox upgrade test (`tests/installer/verify_apply.py`) for this release on 2026-11-13; the first real 0.1.10 → 0.1.11 update is therefore the owner's post-publication acceptance check.

Suggested owner commit: `chore(release): prepare v0.1.11`.

### FileLens → Fyltrix data folders, error log and firewall rule (2026-11-13)

Status: **Implemented and verified with automated tests on the development PC; real upgrade from installed 0.1.10 not yet exercised.** Owner direction: "everything should be Fyltrix, not FileLens; the error log should be saved under Fyltrix."

- **Data folders:** new shared `src/Fyltrix.Bootstrap/DataFolders.cs` defines `%AppData%\Fyltrix` (settings, tags, templates, automation, shares, sync, `error.log`, crashes) and `%LocalAppData%\Fyltrix` (`WebView2`, `Thumbs`, `ArchiveCache`, existing `Updates`). `AppSettings.Folder`, `PreviewPane.WebDataFolder`, `ThumbnailService.DiskCacheFolder` and `ArchiveBrowser.CacheBase` use it, so `Diagnostics.LogPath` is now `%AppData%\Fyltrix\error.log`.
- **Migration:** on a normal start with the default profile (never in update trials, tests or startup hooks), `DataFolders.MigrateRoaming` **copies** `%AppData%\FileLens` into a temporary sibling, moves it to `%AppData%\Fyltrix`, then writes the `.fyltrix-profile` marker. It is serialized by a named mutex. Links/junctions are not followed. On failure, the legacy folder is used for that session and the copy is retried next start. The legacy folder is only read, so rollback to 0.1.10 keeps working. Local caches are not copied (regenerated); stale entries of dead processes in the legacy archive cache are still cleaned.
- **Updater/installer/tools:** `UpdateApplier.Profile` snapshots `DataFolders.CurrentRoaming()` (Fyltrix once marked, otherwise legacy). Staging, layout validation, signing-key setup, `Fyltrix.iss`, `Build-Installer.ps1` and `Publish-Layout.ps1` protect both Fyltrix and legacy folders. Staging protects only the Fyltrix data subfolders beside its `Updates` root. The installer still never deletes user data.
- **Unchanged on purpose:** the `UPDATE_PROTOCOL` token `FileLens.Profile/1` (installed 0.1.10 updaters accept only that exact text; changing it would block every existing user's update) and detection of legacy `FileLens` process names during update shutdown.
- **Firewall:** rule renamed to `Fyltrix file sharing (TCP port)`. An existing `FileLens file sharing` rule is renamed and narrowed in the same single UAC-approved `netsh … set rule … new name=` call (no duplicate open rule).
- **Manifest:** app assembly identity `FileLens.app` → `Fyltrix.app`.
- **Text:** code comments, the Automation log label, `INSTALLATION.txt`, `LAYOUT.txt` notes and the README storage table now name Fyltrix. Dated notes were added to `INSTALLER.md`, `RELEASE_LAYOUT.md` and `MANUAL_UPDATES.md`.

Tests: new `DataFolderMigrationTests` (copy with legacy byte-identical, fresh install creates no FileLens folder, copy once, interrupted attempt completed, locked-file failure falls back then retries, junction not followed, staging protection). Updated `RebrandingTests`, `ShareServerTests` (rename call), `DownloadTests` (Fyltrix roaming/cache staging refused), `InstallerStartupHook`. Results: updater **136/136**, packaging **39/39**, application **605/605** (all suites, final build). Test isolation fix: the first full run created an empty real `%LocalAppData%`/Fyltrix/Thumbs folder (a pre-existing gap: tests never redirected the thumbnail/archive caches and used to write the real FileLens caches). `TestSetup` now redirects both to the disposable test folder; the empty folder was removed, and the rerun (605/605) left the real Fyltrix/FileLens folders untouched.

Not verified: a real installed 0.1.10 → new version update (old updater + trial + migration) and rollback on a real or Sandbox install; a real UAC firewall rename. Both need owner approval (Sandbox/installer run, elevation prompt).

Suggested commit: `feat(data): store data under Fyltrix and migrate from FileLens folders`.

### Preview reliability: engine recovery and Fyltrix preview origin (2026-11-13)

Status: **Implemented and verified on the development PC; affected-PC and clean-environment acceptance pending.** A user's `v0.1.10` (installer and portable ZIP) previews worked, then stopped; Compare failed too. Investigation (`docs/PREVIEW_RELIABILITY_INVESTIGATION.md`) confirmed by isolated reproduction that `PreviewPane` never recovered a WebView2 engine failure: after a browser-process exit every selection threw `The WebView control is no longer valid because the browser process crashed` (error dialog, pane dead until restart); one failed engine start was cached process-wide (`_envTask`) and per pane (`_failed`), disabling Preview and every later Compare/Quick View; a hung page froze its pane. Packaging was verified correct (published ZIP hash, WebView2 loader/wrappers, all embedded viewer resources). The trigger on the affected PC is **not** known; diagnostics are requested from that machine.

Fix (owner-approved): bounded automatic recovery (browser/renderer exit, unresponsive renderer, 30 s navigation/start watchdog disarmed at content commit; max 3 per 60 s, then a message with **Retry**), safe access to the control (no more unhandled exceptions), self-healing environment cache, retry on file selection, and `Preview engine` log entries (kind, exit code, WebView2 Runtime version, file kind only - no paths/contents). The preview origin moved from `filelens.app` (a real third-party domain) to the reserved, non-resolvable `fyltrix.example` per the owner's "Fyltrix, not FileLens" direction; no origin-scoped data existed. Legacy `FileLens` data folders, update/installer profile contract, firewall rule and manifest identity are intentionally unchanged and need a separate approved migration stage (listed in the investigation report).

Verification: new `PreviewRecoveryTests` 6/6 in three test-host runs; preview/Compare/PDF/media/rebranding suites 61/61; full application suite **597/597** on the final build. Interleaved 100-preview benchmark vs an untouched HEAD export: median 14.8 s before, 14.9 s after, same process count/memory. Updater/packaging/installer suites not rerun (unchanged subsystems). No commit, push, tag, release, installed-app change or real-desktop interaction.

Files: `src/Fyltrix/Preview/PreviewPane.cs`, `src/Fyltrix/Core/PreviewUrls.cs`, `src/Fyltrix/Preview/PreviewServer.cs` (comment), `tests/Fyltrix.Tests/PreviewRecoveryTests.cs` (new), `tests/Fyltrix.Tests/RebrandingTests.cs`, `CHANGELOG.md` (Unreleased), `docs/PREVIEW_RELIABILITY_INVESTIGATION.md` (new), this file, `docs/IMPLEMENTATION_STATUS.md`.

Suggested commit: `fix(preview): recover from WebView2 engine failures and use Fyltrix preview origin`.

Next action: owner review/commit; send the opt-in diagnostic checklist (investigation report, "Remaining Evidence Required") to the affected user; after approval, cross-machine verification with a build of this change, then release preparation (candidate 0.1.11) as a separate stage. **Stop here.**

### Release 0.1.10 uploaded metadata verification (2026-11-05)

Status: **Uploaded assets verified; owner publication pending.** Read-only GitHub checks confirm the existing stable 0.1.10 draft contains exactly the six expected assets. Downloaded `Fyltrix-release.json` (327 bytes, SHA-256 `8757c01d1ae3cfd19a4d157a921475ce776225fa91593823e631492cd421b084`) and `Fyltrix-release.json.sig` (88 bytes, SHA-256 `8b76311c7fc7b2b349307c996a2d02581a2b304965d37faeb715c358125aa211`) are byte-identical to the previously signed local files; both match GitHub sizes/digests. Original four package/checksum asset identities, creation/update timestamps, sizes and digests are unchanged.

Rebuilt only the isolated temporary verifier harness referencing the updater DLL extracted from the actual 0.1.10 ZIP. With default production pinning and the downloaded metadata, both original packages verify; altered manifest bytes and a same-size changed Setup copy are rejected. This uses an explicit offline published-shape draft preview, not a live public feed. Evidence is retained alongside previous checks in `%TEMP%\Fyltrix-release-0.1.10-0196fc54547845608f77c44b3ea38ae0`: `draft-uploaded.json`, `uploaded/`, `uploaded-preview.json`, `uploaded-shipped-verification.json`. No application/full test suite, installer or desktop interaction was run in this stage.

Next action: owner publish the existing stable 0.1.10 draft as latest through GitHub; retain all six assets and the original tag. Then request read-only public-feed verification and perform normal installation/update acceptance with preserved preferences. No publication, upload, Git mutation, asset replacement or installed-app changes were performed by the agent. Modified documentation: `docs/PROJECT_PROGRESS.md`, `docs/IMPLEMENTATION_STATUS.md`, `docs/RELEASING.md`. Suggested commit: `docs(release): record v0.1.10 uploaded metadata verification`.

### Release 0.1.10 draft verification and local signing (2026-11-05)

Status: **Actual draft verified; metadata signed locally; owner upload/publication pending.** The owner reported the tag run green. Read-only checks confirmed clean master/HEAD, local tag and remote peeled tag/master at `34f59e80abaa46ed6bacc2557ba176bfc51a8432` (annotated tag object `ae378cec93c58fd7c4936687b7d6ec35055346b7`). [Successful tag workflow 41995380310](https://github.com/imamulkadir/Fyltrix/actions/runs/41995380310) passed 591 application, 134 updater, 39 packaging, 10 installer-guard and 14 release-tool tests (788 total), then packaged/attested the ZIP and installer. No new full suite was run locally during this verification.

Downloaded all four original draft assets. Their actual sizes/SHA-256 digests match GitHub metadata; strict package checksum sidecars match. `gh attestation verify` succeeded for both packages with the exact repository, release workflow, `refs/tags/v0.1.10`, source digest and GitHub-hosted runner restriction. ZIP: 88,099,433 bytes, SHA-256 `96f9175bce8c8f8b33495641029abe1c34d1a0bbe8ecfac445c04e03b758e73e`. Setup: 62,696,738 bytes, SHA-256 `e6f96c7aa7ca18adf8cfb63baacdf4b8109abb63f60a69ccfa3210c6db67b3a8`.

Built the unchanged owner signing tool in isolation (zero errors/warnings), then used its pinned-key `sign-release` command and the existing owner-local Fyltrix key. A temporary local-only adaptation of Complete-Release retained its source/tag/checksum/provenance/signing gates and omitted its remote upload/publication section; no tracked script changed. Signed output: `Fyltrix-release.json` and `Fyltrix-release.json.sig` under `%TEMP%\Fyltrix-release-0.1.10-0196fc54547845608f77c44b3ea38ae0\signed`.

A standalone temporary check references the actual update-verifier DLL extracted from that tagged ZIP, with its default production pin and no supplied test key. It accepts the signed manifest and both packages; a changed manifest and a same-size changed Setup copy are rejected. The release JSON used for this check is an explicitly labelled offline published-shape preview of the draft, not a live public feed. Original package files remain unchanged. Final read-only inspection confirmed draft state and original four assets identical before/after local work.

Evidence is retained in `%TEMP%\Fyltrix-release-0.1.10-0196fc54547845608f77c44b3ea38ae0`, including draft-before/after JSON, original packages/checksums, signed metadata, isolated signing tool and shipped-verifier result. No Setup/payload was executed, installed copy or preferences touched, Git mutation performed, upload made or release published. Latest public release remains 0.1.9 until owner publication. Files modified in this stage: `docs/PROJECT_PROGRESS.md`, `docs/IMPLEMENTATION_STATUS.md`, `docs/RELEASING.md`.

Next action: owner upload exactly the two signed metadata files to the existing 0.1.10 draft without replacing packages or checksums, keep it a draft, then request uploaded-asset verification before publication. Do not rerun signing to replace generated metadata. Later owner publication and public-feed verification remain separate stages. Suggested documentation commit: `docs(release): record v0.1.10 draft verification`.

### Release 0.1.10 preparation (2026-11-05)

Status: **Prepared locally; owner commit/push, candidate CI validation and tag pending.** The owner reported the Details correction working, pushed the implementation and requested a version update. Clean local `master` and remote `master` both resolved to `34449e598d98fe90a4b46ff5f6ea5a39e7154875` before preparation. Read-only GitHub checks confirm `v0.1.9` is the latest published release and [manual validation 41988557328](https://github.com/imamulkadir/Fyltrix/actions/runs/41988557328) succeeded at that exact base commit: 591 application, 134 updater, 39 packaging, 10 installer-guard and 14 release-tool cases (788 total), plus ZIP/Production installer compilation. That run validated pre-bump 0.1.9 metadata, not the new 0.1.10 candidate.

Moved the completed Unreleased notes into `0.1.10`, dated 2026-11-05, and retained an empty Unreleased section for future work. Release notes cover multi-selection Cut/Delete and cut-clipboard preservation, Explorer-style numbered rename, thumbnail quality/lifecycle/cache scheduling, and compact image thumbnails in Details. No universal thumbnail speedup is claimed; measured limitations remain in THUMBNAIL_PERFORMANCE.md. The existing version helper updated only Version, AssemblyVersion and FileVersion in the application project to 0.1.10 / 0.1.10.0. Application behavior, dependencies, data paths, settings, publish.ps1, signing and workflows are unchanged.

Files modified: `CHANGELOG.md`, `src/Fyltrix/Fyltrix.csproj`, `docs/RELEASING.md`, `docs/PROJECT_PROGRESS.md`, `docs/IMPLEMENTATION_STATUS.md`.

Verification executed for this preparation: Set-ReleaseVersion and Test-Release passed for `v0.1.10`; isolated application Release build succeeded with zero errors and the two existing SettingsWindow nullable/WFAC010 warnings; all 14 release-tool tests passed. Compiled version metadata matches 0.1.10. The 788-case hosted result above belongs to the pushed pre-bump source, not a new local full-suite run. Build outputs are retained under `%TEMP%\Fyltrix-release-prep-0.1.10-20261105`; no production installation or desktop launch was performed.

Next action: owner review, commit and push these five files to master using `chore(release): prepare v0.1.10`, then run Actions > Release > Run workflow on master. Wait for candidate validation to pass before owner-created `v0.1.10` tagging. Tagged packaging/attestation, actual draft verification, local metadata signing, upload and publication remain later owner-approved steps. No commit, push, branch, tag, signing, upload or publication was performed by the agent.

### List/Details image thumbnail correction (2026-11-05)

Status: **Completed locally; owner visual review pending.** Owner feedback identified that the Details name template used only type icons. Reused the existing thumbnail control at 16 DIPs for image files only, with existing asynchronous cache, DPI, recycling and tab-lifecycle handling. Folders, other files and archive entries retain normal icons. Existing row spacing and selection/rename behavior are preserved.

Files modified for this follow-up: `src/Fyltrix/UI/FolderView.cs`, `src/Fyltrix/UI/ThumbnailImage.cs`, `tests/Fyltrix.Tests/ThumbnailGridTests.cs`, `README.md`, `CHANGELOG.md`, `docs/THUMBNAIL_PERFORMANCE.md`, `docs/PROJECT_PROGRESS.md`, `docs/IMPLEMENTATION_STATUS.md`.

Verification: isolated Release build passed with three existing warnings; 31 focused thumbnail cases passed. The UI regression checks cold Details images, grid-to-Details return, actual image aspect ratio and unchanged folder/non-image icon behavior. full application regression: **591 passed, zero failures/skips**, in 3 minutes 33 seconds (`results/details-full.trx`). No desktop input, personal settings, installation, version, clipboard or source images were changed. Existing Stage 3 timings predate this correction; no new Details performance claim. Shared bounded workers and caches are reused rather than adding background threads.

Next action: owner review of image thumbnails in Details at normal row size, folder changes, scrolling and grid switching, then owner-controlled commit/push. Suggested commit: `fix(thumbnails): load image thumbnails in details rows`. Stop for owner review.

### Stage 3: thumbnail quality, scheduling and cache lifecycle (2026-11-05)

Status: **Completed locally; owner review pending.** The owner pushed Stage 2 and approved the final thumbnail stage. Sharp cached vector placeholders replace 6.4x enlarged small icons. Request generations reject stale resize/DPI completions; hidden/unloaded tabs cancel work and release displayed bitmaps. A bounded coalesced queue prioritizes visible tiles over prefetch on the existing three STA workers; larger-cache reuse, type-icon fallback sharing, cancellation-aware FFmpeg and bounded cache maintenance reuse the existing pipeline.

Before application edits, baseline samples/binaries were retained. Final same-harness old/new comparisons use generated images, 5,000 text files, disposable profiles and cloaked windows. Smaller-size reuse: 72/72 hits versus 0/72; final 72-image resize-back median **146.461 ms -> 0.143 ms**. Unique-image cold loading remained similar. Scrolling median was 824.503 -> 920.091 ms over 20 pages, with overlapping ranges; no guaranteed general speedup is claimed. CPU, memory, cold/warm timings, methodology, intermediate corrections and limits are documented in [THUMBNAIL_PERFORMANCE.md](THUMBNAIL_PERFORMANCE.md). Private-byte reductions include explicit service cleanup; they are not a general steady-state RAM percentage promise.

Builds succeed with existing warnings; **31 focused cases pass**, including existing native image/video quality and virtualization cases, coalescing/priority/cancellation/budgets, DPI request math, queued stale callbacks, hidden tabs and a real blocked-FFmpeg cancellation check. Test profiles/data/clipboard are isolated. No physical desktop input, personal-data deletion, real Recycle Bin changes or installed-app replacement. Actual mixed-monitor moves, physical scrolling and broad provider/codec acceptance remain owner checks.

Final full application regression suite: **591 passed, zero failures/skips**, in 3 minutes 32 seconds (`results/thumbnail-stage3-handover-full.trx`).

Stage 3 file list and evidence are in [THUMBNAIL_PERFORMANCE.md](THUMBNAIL_PERFORMANCE.md); README, Unreleased changelog and both progress files are updated. File-operation/rename implementations, installer/launcher/updater/release workflow, dependencies, preferences, version and portable publish workflow remain unchanged. No commits, pushes, branches, tags or releases.

All three requested implementation stages are now implemented and verified locally; owner acceptance remains. Next owner action: review thumbnail appearance, size changes, scrolling and tab/folder returns in a disposable demo folder using the usual development build. Suggested commit: `perf(thumbnails): optimize loading, caching and image quality`. Stop for owner review; no automatic release preparation.

### Stage 2: Explorer-style numbered multi-item rename (2026-11-05)

Status: **Completed locally; owner review pending.** The owner pushed Stage 1 and explicitly approved continuing. Only Issue 2 is active; thumbnail performance/quality remains Stage 3 and has not been changed or benchmarked.

F2, toolbar Rename, context-menu Rename and palette Rename now share a simple common-base-name prompt for multiple real items in the current folder. The selection is captured in actual visible List.Items order, including sorting/grouping/filtering, independently of selection insertion order. Examples are Holiday (1).jpg and Holiday (2).png; each file retains its final extension and its case. Folders have no appended extension; extensionless/dot files retain the existing batch naming convention. Single-item F2 still starts the existing inline editor. Advanced Batch rename remains a separate Tools/context-menu/palette action with its customization identity and implementation unchanged; its misleading F2 hint is removed.

A small read-only NumberedRename planner snapshots sibling names once with case-insensitive comparison. Occupied numbers are skipped, including names held by other selected sources; exact self-names can remain unchanged. This avoids target/source cycles and overwrites, although numbering can contain gaps. All base names, generated component/path lengths, source existence, distinctness and common parent are checked before any mutation. User text is literal rather than an advanced template. Invalid/reserved-name validation follows [Microsoft's Windows naming rules](https://learn.microsoft.com/en-us/windows/win32/fileio/naming-a-file), including COM/LPT superscript device names.

Execution reuses the unchanged BatchRename two-pass engine and BatchRenameUndo; no second executor/undo manager was introduced. Previews release their selected paths before execution. Successful changes retain existing tag updates, selection refresh and undo; rejected/cancelled requests add no undo. The original folder/selection is revalidated after the prompt, and closing/navigation aborts safely. Failed execution reports its errors and the engine's rollback attempt without falsely claiming an unconditional cross-process transaction. Locked-source and late-target-conflict tests prove complete rollback in those exercised cases; rollback/undo cannot guarantee recovery against arbitrary concurrent external changes.

Verification: isolated Release builds succeeded with zero errors and only the existing SettingsWindow/FolderViewTests nullable and WFAC010 warnings. **67 focused cases passed, zero failures/skips** (`numbered-rename-final-focused.trx`), including mixed extensions, folders, case-insensitive existing/selected collisions, unchanged names, literal text, invalid/reserved names, overlong/stale/duplicate/cross-folder inputs, lock and late-target rollback, undo, all four command routes, Details/all four thumbnail sizes, descending/date-grouped visible order, cancellation, navigation and closure during prompting, and the existing Advanced Batch Rename UI smoke. The single-item check starts the existing inline editor and invokes its existing host commit/undo path; no real desktop key input is claimed. Early test compilation/event-driver mistakes were corrected before the final passing run.

Final full application regression suite: **566 passed, zero failures/skips, 3 minutes 24 seconds**, including all 37 new numbered-rename cases and the preserved Stage 1 Cut/Delete, selection, advanced tools, PDF, settings and update-integration cases. TRX: `%TEMP%\Fyltrix-numbered-rename-stage2-20261105\results\numbered-rename-stage2-full.trx`. Test/probe binaries use the conventional temporary directory layout expected by existing monitor-placement tests; no helper-discovery implementation changed. `git diff --check`, new-source whitespace checks and the exact 13-file Stage 2 scope check pass. No unrelated packaging/installer/updater project suite or thumbnail benchmark was rerun.

Tests use disposable files/settings and offscreen WPF windows, with window-scoped prompt/error substitutes for deterministic input and no real clipboard/Recycle Bin access. The shared production prompt component is reused. Actual foreground prompt/physical-F2 acceptance remains an owner check; no user files/preferences, installed copy or portable publish output were changed. No app/update/install/release infrastructure, dependencies or version changes; no Git mutations.

Performance: sibling names are enumerated once per explicit plan and held only for that operation; no per-keystroke filesystem scanning, polling, persistent caches or new background tasks. Execution follows the existing synchronous batch engine. No numerical responsiveness/CPU/memory improvement is claimed; thumbnail cold/warm benchmarks are deferred until Stage 3 approval.

Files: new `src/Fyltrix/Core/Tools/NumberedRename.cs`, `src/Fyltrix/UI/MainWindow.Rename.cs`, `tests/Fyltrix.Tests/NumberedRenameTests.cs`, `tests/Fyltrix.Tests/NumberedRenameUiTests.cs`; modified `src/Fyltrix/UI/MainWindow.Commands.cs`, `src/Fyltrix/UI/MainWindow.cs`, `src/Fyltrix/UI/MainWindow.Tools.cs`, `src/Fyltrix/UI/MainWindow.Palette.cs`, `tests/Fyltrix.Tests/ToolbarBehaviorTests.cs`, `README.md`, `CHANGELOG.md` (Unreleased only), `docs/PROJECT_PROGRESS.md`, `docs/IMPLEMENTATION_STATUS.md`.

Next owner action: review simple multi-item F2/Rename, collision numbering and Ctrl+Z with disposable files; verify single-item inline Rename and Tools -> Batch rename remain familiar. Suggested commit: `feat(rename): add Explorer-style numbered multi-file rename`. Stop for owner review before Stage 3 (thumbnail baseline, quality, priority/cancellation/cache work).

### Stage 1: multi-file Cut/Delete (2026-11-05)

Status: **Completed locally; owner review pending.** Scope follows the owner's three-issue attachment: only Issue 1 is active. Explorer-style numbered rename and thumbnail performance/quality changes are deferred until explicit approval.

Reproduced root cause: command availability required every selected item to pass a DELETE-access CreateFile probe before either Cut or Delete could run. One open file therefore disabled an otherwise valid mixed multi-selection. Three pre-fix keyboard/toolbar/menu regressions failed at this shared gate with their three-item selection still intact. The handlers already used full selection lists; there was no reason to replace Ctrl/Shift/marquee selection. Cut now records valid real paths without requiring immediate delete access; Delete lets the existing Windows Shell operation handle runtime locks/permissions and report failures. Drives, virtual/archive entries and stale/invalid selections remain blocked. Single-item Rename retains its existing stricter gate; numbered multi-rename is not implemented in this stage.

Cut and Delete capture one selection/view snapshot. Permanent deletion retains the default-No confirmation and revalidates the snapshot afterward; changing tabs during confirmation does not redirect the operation. Refresh targets the originating view. Partial deletion status reports actual missing paths/remaining count, and DeleteUndo records only successfully recycled paths. Tests inject window-scoped deletion/restore/confirmation boundaries; normal production paths still use the existing Shell/Recycling code, native progress/error UI and undo implementation.

Also fixed unconditional clipboard clearing after partial/cancelled cut-paste. Transfer returns its existing result, leaving skipped/failed source paths cut and updating their visual state. A newer clipboard selection made during Shell/conflict dialogs is preserved. Existing clipboard history, file-drop/PNG priority and native formats remain intact; no separate clipboard manager or dependencies were introduced.

Verification: Release application/test compilation succeeds with existing SettingsWindow/FolderViewTests nullable warnings and WFAC010 only. Initial focused run: 35 passed. Expanded file/toolbar/marquee/folder selection regression run: **71 passed, zero failed/skipped** (`multi-file-selection-regressions.trx`). New tests cover all three command routes, mixed files/folders, locked input, permanent confirmation/cancel, stale paths, changing tabs, partial deletion/undo, partial and cancelled moves, replaced clipboard contents, and real Shell multi-item move/undo. They use only disposable paths/settings, in-memory clipboard data and an isolated recycle store; they do not alter the owner's clipboard, real Recycle Bin, personal files or settings. The actual production Shell Recycle Bin dialog/ACL-denial UX and physical Ctrl/Shift input remain owner acceptance items; isolated tests do not claim those native visual checks passed.

Final full application regression suite: **529 passed, zero failures/skips, 3 minutes 32 seconds**, including all 18 new multi-file cases and the existing selection, clipboard, PDF, settings and update-integration cases. TRX: `%TEMP%\Fyltrix-multi-file-stage1-20261105\results\multi-file-stage1-full.trx`. Existing placement tests use their conventional temporary test/probe layout under that artifacts root; no helper-discovery code changed. Scoped diff whitespace/new-file checks pass, and the changed-file set is exactly the nine Stage 1 files listed below. No unrelated installer/updater/packaging suite or thumbnail benchmark was rerun because those implementations are untouched.

Performance: no thumbnail or preview changes, background polling, new workers or dependencies. Unneeded DELETE probes are no longer performed for multi-item command states. No numerical speed/CPU/memory improvement or thumbnail benchmark is claimed. Stage 3 must collect its own cold/warm baseline before optimization.

Files modified: `src/Fyltrix/UI/MainWindow.Commands.cs`, `src/Fyltrix/UI/MainWindow.cs`, `src/Fyltrix/UI/MainWindow.Clipboard.cs`, `src/Fyltrix/Core/UndoManager.cs`, new `tests/Fyltrix.Tests/MultiFileOperationsTests.cs`, `README.md`, `CHANGELOG.md` (Unreleased only), `docs/PROJECT_PROGRESS.md`, `docs/IMPLEMENTATION_STATUS.md`. Application version, installer/launcher/updater/release workflow and owner AGENTS.md remain unchanged. No Git mutation, application publish, personal-data migration or desktop input.

Next owner action: review Stage 1 with disposable files using Ctrl/Shift/marquee selection, Cut/Paste, Delete/Undo and Shift+Delete confirmation. Suggested commit: `fix(files): restore multi-selection cut and delete operations`. Stop for owner approval before Issue 2 (simple numbered multi-file rename); thumbnail work remains Stage 3.

### Release 0.1.9 uploaded metadata verified (2026-11-03)

Status: **Ready for owner publication; still a stable draft.** Downloaded both uploaded metadata files from the existing 0.1.9 draft. Manifest (325 bytes, SHA-256 `5d293f29e99ec14041398056d201128b9d9227694a6547931d226970d0e90d54`) and signature (88 bytes, SHA-256 `74b14f266244312f3d419e796ee88a3b9693f9aae3105d0a48e2e62b8db9e4a6`) match the previously signed local bytes exactly and their GitHub sizes/digests. All six expected assets are present. Original package/checksum asset IDs, sizes, digests, timestamps and metadata are unchanged, except GitHub rotated the temporary untagged download URL after the owner saved the draft; that URL change is not a package replacement. Notes match after line-ending/outer-whitespace normalization.

Re-ran the isolated harness against the downloaded metadata using the verifier assemblies actually shipped inside the release ZIP, production pins and no trust override: manifest and both packages passed (`None`); altered metadata was rejected as `InvalidSignature`. The harness models canonical post-publication metadata offline, so public-feed availability remains to be checked after publication. Evidence: `uploaded-metadata-verification.json`, `uploaded-shipped-verification.json`, `draft-uploaded.json` and `uploaded-71b516ff62424c2e8ee0f57be2967379` below `%TEMP%\Fyltrix-release-0.1.9-105e992f951e427190b505f52e802538`.

No application source, packages, signing keys, preferences or user data changed. No new signing, full-suite run, installer execution, remote mutation, commit/push/tag or publication occurred. Only this progress file, `docs/IMPLEMENTATION_STATUS.md` and `docs/RELEASING.md` have documentation updates; earlier uncommitted verification records are preserved. No runtime performance impact or new benchmark.

Next owner action: open the existing Fyltrix 0.1.9 draft, select **Set as latest release**, keep it stable (not prerelease), then **Publish release**. After the owner confirms publication, verify the public feed authenticates 0.1.9 from 0.1.8 and reports up to date from 0.1.9 without installing anything. Owner visual installation/PDF/selection acceptance and independent signing-key backup remain separate checks. Suggested documentation commit: `docs(release): record verified v0.1.9 uploaded metadata`. Stop for owner action.

### Release 0.1.9 draft verified and signed locally (2026-11-03)

Status: **Owner upload pending; draft remains unpublished.** The owner created/pushed annotated `v0.1.9`. Local HEAD, the peeled local tag, remote peeled tag and [successful tag workflow 41645690919](https://github.com/imamulkadir/Fyltrix/actions/runs/41645690919) all resolve to `85554a3f63a6c2a29b060cf22f89ae824b5e2241`. The tag run passed 511 application, 134 updater, 39 packaging, 10 installer-guard and 14 release-tool cases and built/attested both packages. No new full test suite was run locally in this verification stage.

Downloaded the actual four draft assets into `C:\Users\imamu\AppData\Local\Temp\Fyltrix-release-0.1.9-105e992f951e427190b505f52e802538`. All four sizes and GitHub SHA-256 digests match; both package checksum sidecars match their bytes. GitHub provenance verification passed for both packages, restricted to this repository/workflow, exact tag/source commit and non-self-hosted runners. Draft notes match the 0.1.9 changelog. ZIP SHA-256: `359abc7973c278678fe0836479e6e7e5bd749c8c11e21187558aa1f2c5bfe99f`; Setup SHA-256: `30c467f8a4a1ffafabf4403fea6b18a9a888c1fdda9e19425c7d55fedc8fd971`.

Built the existing standalone signing tool from the clean exact tagged checkout (zero errors/warnings), then used its pinned-key `sign-release` mode with the existing protected Fyltrix key. Created only local `signed/Fyltrix-release.json` (325 bytes) and `signed/Fyltrix-release.json.sig` (88 bytes). No key/password was displayed, exported to the workspace or uploaded; existing keys/backups/pins are unchanged.

An isolated temporary harness references `Fyltrix.Updates.dll` and `Fyltrix.Bootstrap.dll` extracted from the actual release ZIP. The shipped verifier accepted the manifest and both packages with its production pinned keys and no trust override (`None` means no verification failure), and rejected altered manifest bytes with `InvalidSignature`. It models canonical post-publication metadata offline; this is not a claim that the draft is available through the public update feed. The first harness attempt exposed the Windows PowerShell UTF-8 BOM in its diagnostic draft snapshot; switching that temporary reader to BOM-aware text loading resolved it, without product/manifest changes. Evidence: `package-digests.json`, `*.provenance.json`, `shipped-verification.json`, draft before/after snapshots and the temporary harness in the workspace.

Rechecked remote assets and notes after signing: unchanged, four assets, still a stable draft. No upload, publication, installer/application execution, user-data modification, Git mutation or new performance benchmark. Only `docs/PROJECT_PROGRESS.md`, `docs/IMPLEMENTATION_STATUS.md` and `docs/RELEASING.md` are changed by this stage.

Next owner action: open `C:\Users\imamu\AppData\Local\Temp\Fyltrix-release-0.1.9-105e992f951e427190b505f52e802538\signed`, upload both metadata files to the existing 0.1.9 draft without replacing the original four assets, save the draft, then request uploaded-byte verification before publishing. Native PDF/selection acceptance and independent signing-key backup remain owner checks. Suggested documentation commit: `docs(release): record verified v0.1.9 draft and local signing`. Stop for owner review.

### Release 0.1.9 preparation (2026-11-03)

Status: **Prepared locally; owner commit/push, candidate CI validation and tag pending.** Latest published release remains 0.1.8. Read-only GitHub verification confirms [manual validation 41641253759](https://github.com/imamulkadir/Fyltrix/actions/runs/41641253759) succeeded on current base commit `675a92ac4df7faa4c5a4bb6f2660325e8d207072`: application 511, updater 134, packaging 39, installer guards 10 and release tooling 14 tests passed; versioned ZIP and Production Inno installer compilation succeeded. That run validated the pre-bump 0.1.8 metadata, not a tagged 0.1.9 package.

Prepared `CHANGELOG.md` section `[0.1.9] - 2026-11-03`, keeping `[Unreleased]` for future work. Notes account for all shipped changes since 0.1.8: existing blank-space marquee selection, native interactive PDF Compare, per-document read-only comment flyouts, native wheel mirroring/comment navigation, independent Compare focus, actual README screenshots, supporting WebView2 SDK update and the IDE copy-completion regression fix. Native note-icon cards and exact frame lock remain explicitly excluded from the promises. Existing owner visual acceptance items, including marquee usability, remain review items rather than new acceptance claims.

Executed `tools/Set-ReleaseVersion.ps1 -Version 0.1.9`; only Version, FileVersion and AssemblyVersion changed in the application project. `tools/Test-Release.ps1 -Tag v0.1.9` passes. A fresh isolated Release build under `%TEMP%\Fyltrix-release-prep-0.1.9-20261103` succeeded with zero errors and the two existing application warnings (CS8602, WFAC010); built assembly/file versions are 0.1.9.0 and product version is 0.1.9 plus base-commit build metadata. All 14 release-tool Python tests passed again. The full application/updater/packaging suites were verified from the successful GitHub base run and were not rerun for these metadata/documentation-only changes. `git diff --check` passes.

Files modified in this preparation: `CHANGELOG.md`, `src/Fyltrix/Fyltrix.csproj`, `docs/RELEASING.md`, `docs/PROJECT_PROGRESS.md`, `docs/IMPLEMENTATION_STATUS.md`. No feature, installer/update logic, signing key, user preferences, personal data, or `publish.ps1 -Run` changes; no application/installer launch, signing, upload, Git mutation or workflow dispatch. No runtime performance change or new benchmark is claimed.

Next owner action: review the five files, commit `chore(release): prepare v0.1.9`, push `master`, then run Actions -> Release -> Run workflow -> master and wait for green. Only afterward create/push annotated tag `v0.1.9` yourself. The tag run creates an unsigned-metadata draft after build/test/provenance checks; use the existing local signing/upload verification process before explicitly publishing. Do not regenerate keys, move old tags or overwrite old assets. Stop for owner review.

### Release validation: IDE copy-completion race (2026-11-03)

Status: **Completed locally; owner push and fresh GitHub validation pending.** The owner's manually dispatched [failed workflow 41638192475](https://github.com/imamulkadir/Fyltrix/actions/runs/41638192475) ran commit `20cc45dfc9589c3b7d80ac273f1bf25dad157036`. Compilation and release preflight succeeded. Exactly one of 509 application tests failed: `IdeIntegrationTests.Launches_the_program_directly_with_the_folder`. It checked destination existence and immediately read the file while Robocopy still held its write handle, producing a sharing-violation IOException. This was a test synchronization race, not a compiler, signing or PDF test failure. The earlier November 2 workflow failure was a different WebView2 initialization timeout; this fix does not claim a universal cure for every possible CI failure.

Changes: the existing launch test now waits, within its original 15-second budget, for the complete expected contents to become readable. Missing/locked/incomplete output is retried locally every 25 ms; wrong contents still fail with a diagnostic. Two regression tests hold a real exclusive writer open and reject readable but incorrect contents. The actual IDE launch, special-character path assertions and workflow failure gates remain intact. Only `tests/Fyltrix.Tests/ContextMenuTests.cs`, this progress file and `docs/IMPLEMENTATION_STATUS.md` are modified. No application code, workflow, dependency, version, settings, user data or publish workflow changes.

Verification: Release compilation succeeds with existing warnings only. All 15 focused IDE cases pass; the actual Robocopy launch passed ten independent fresh-process repeats. Updater tests: 134 passed; packaging tests: 39 passed; Python installer guard tests: 10 passed; Python release-tool tests: 14 passed. Isolated packaging initially could not find its installer source outside the repository; copying the unchanged source fixture into the temporary ancestor layout restored the expected test context without editing packaging code/tests. All results are under `%TEMP%\Fyltrix-ci-copy-race-20261103`. No installer was run or release created.

Final full application Release suite: **511 passed, zero failures/skips, 3 minutes 22 seconds**, recorded in `results/ci-race-release-isolated.trx`. The first full local run passed 509 and failed two pre-existing UI cases (background-tab refresh timeout and thumbnail Shift+Down selection). Both passed together in a focused fresh process and in the final full run. Their intermittency is documented, not claimed fixed by the IDE-test change; no tests were removed, skipped, or wrapped in whole-test retries. The final run was started separately after the other validation jobs completed; concurrent load is a possible contributor, not a proven root cause. The real observed GitHub sharing violation is directly reproduced by the new exclusive-writer regression and addressed by the bounded completion check.

Performance: the wait returns as soon as expected output is readable, with no fixed 15-second sleep and no application polling. The ten real launch checks completed individually in approximately 95-995 ms under concurrent verification load. These are test observations, not an application benchmark.

Next owner action: review and commit the three files, push `master`, then start a **new** Release workflow using **Run workflow -> master**. Re-running the failed old commit will not include this fix. No version bump or new tag is needed for manual validation. No commit, push, tag, workflow dispatch or remote mutation was performed. Suggested commit: `test(ci): wait for completed IDE launch copy`. Stop for owner review.

### Native PDF wheel synchronization and comments flyouts (2026-11-03)

Status: **Completed locally; owner review pending.** The owner explicitly chose to retain native WebView2. Plain vertical mouse-wheel input is now mirrored before source dispatch through the supported host-input API, rather than waiting for accessibility notifications. WebView2 SDK changes from 1.0.2903.40 to the minimum stable supporting version, 1.0.3351.48. Other native navigation retains the existing accessibility fallback. Bottom Comments panels are replaced by per-document Comments/count buttons and read-only flyouts; all three current sample notes are readable. Native note icons still do not open full Edge-style cards on the tested runtime; the flyout is the supported Fyltrix presentation, not a claim to repair that browser UI.

Verification: isolated builds succeeded with zero errors and existing nullable/DPI warnings only. Focused verification passed 44 cases; the expanded final comment-navigation regression passed independently, and the **final full application suite passed 509 cases, zero failures/skips (3 minutes 27 seconds)**. Evidence: `%TEMP%\Fyltrix-native-pdf-smooth-20261103\results\native-smooth-complete-full.trx`. Owner-approved isolated desktop testing confirmed three readable notes, native text selection/drag recovery, independent Ctrl-wheel zoom, Sync-off behavior, moved-window geometry refresh and immediate comment navigation after a wheel gesture. Both native page selectors reached page 2. Original PDF SHA-256 values remain unchanged; real clipboard and personal settings were not modified.

Performance: sixteen actual wheel inputs produced exactly sixteen peer dispatches, measured at 0.032-0.129 ms in the recorded burst. A six-second recording of actual native PDF pixels contained 243 sampled frames; motion began within one sampled 33 ms interval for the first burst and in the same sampled frame for the second. Dispatch time is not end-to-end rendering time. A small final settle correction remains possible; exact compositor frame lock, scrollbar/touch smoothness, precision-touchpad hardware and mixed-DPI acceptance are not claimed. No idle scroll polling or new PDF engine was introduced.

Files: exact 15-file stage list and implementation/test evidence in [PDF_NATIVE_SCROLLING_UI.md](PDF_NATIVE_SCROLLING_UI.md). README and the previous PDF report now explain the flyout and superseded bottom-panel behavior. Earlier unrelated marquee/focus changes and owner AGENTS.md edits remain preserved. Existing settings, launcher/updater/installer and `publish.ps1 -Run` are unchanged; no Git mutations were performed.

Next owner action: close the development app, rebuild with the usual `publish.ps1 -Run`, and review physical wheel scrolling plus Comments flyouts. Suggested commit: `fix(pdf): mirror native wheel input and show comments on demand`. **Stop for owner review.**

### PDF comments and synchronized native scrolling - 2026-11-03

**Completed locally; owner review pending.** Side-specific read-only Comments panels expose actual PDF annotation text through existing PDFsharp. Native WebView2 PDFs remain interactive. Optional relative synchronization works bidirectionally with unequal page counts, reload, toggle and cleanup handling. One shared MTA apartment, acknowledgement-serialized native writes and bounded retries address observed runtime action races; no idle scroll polling, browser-internal PDF access, raster replacement or new dependencies are introduced.

Final isolated build succeeds with existing warnings; **27 focused tests and all 492 application regression cases passed** (zero failures/skips; full duration 3 minutes 20 seconds). Five fresh-process native passes cover 15 alternating-side reloads. Earlier failures remain diagnostic history, not the final result. The latest approved desktop sample check passed comments, both scroll directions, independent disabled scrolling, re-enable alignment, page-1 navigation and an actual wheel event; original hashes still match. Exact files, TRX/screenshot evidence, handover smoke result, parser safeguards and remaining limitations: [PDF_COMMENTS_SYNC.md](PDF_COMMENTS_SYNC.md), [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md). Comments use the authorized panel fallback; native icon popups and exact semantic/pixel alignment are not promised. Personal settings, clipboard, deployment infrastructure and the development publish workflow remain preserved. Earlier uncommitted marquee/native-focus work and AGENTS.md owner edits are untouched by this follow-up. Stop for owner review; no Git mutations.

### Native PDF Compare and independent window activation - 2026-11-03

Current source uses original/native WebView2 PDFs in Compare, with native scroll synchronization disabled and explained. Confirmed WPF ownership has been removed while preserving placement, taskbar identity and lifecycle cleanup. Isolated build passed with existing warnings; the final full application suite passed **481 cases, 0 failures/skips**, including existing paused selection tests. Dedicated native/edge/swap tests and existing non-PDF synchronization cases pass. Owner-approved desktop checks confirmed native rendering, visible text selection, independent zoom/page navigation and main/Compare activation with restored/maximized Compare and Alt+Tab. Native Find match results, real clipboard copying, individual taskbar preview selection and mixed-DPI acceptance remain explicitly unverified. See [NATIVE_PDF_COMPARE.md](NATIVE_PDF_COMPARE.md) and [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md). Earlier marquee work is paused/preserved, not part of this new scope; no annotation enhancements, release or Git mutations were performed. Historical PDF image-rendering descriptions below describe earlier versions.

### README actual screenshots ? 2026-11-03

Six actual application captures now populate the README: Details, large icons, Markdown preview, advanced search, batch rename and Toolbar settings. Real 0.1.8 WPF components ran with disposable profiles and demo data in cloaked offscreen windows; the preview uses actual WebView2 capture. Capture/build, image decoding, visual inspection and README rendering/link checks passed. No product code or live settings changed; no new full regression run is claimed. Capture provenance: [screenshots/README.md](screenshots/README.md). See [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

### Release 0.1.8 published; public feed verified — 2026-11-02

The owner published 0.1.8 as the latest stable release. All six public asset sizes/digests match the verified draft. Read-only checks using the existing release tool report 0.1.8 **Available** from 0.1.6 with successful pinned-key verification (`None` means no verification error), and **UpToDate** from 0.1.8. No package was installed. README taskbar instructions and release-status documentation now reflect publication. Real production Setup/pin/grouping and settings-preservation review remain owner actions; screenshots remain optional README work. No new build/full-suite run is claimed for these documentation edits. See [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

### Release 0.1.8 uploaded metadata verified — 2026-11-02

All six actual draft assets are verified. The uploaded manifest/signature were downloaded and match the shipped-verifier-tested local bytes and GitHub size/digests exactly; original packages/checksums are unchanged. Notes differ only by line endings/outer whitespace after draft save. The release remains a stable draft ready for owner publication as latest. No new signing/build/full-suite/installer execution or remote mutation was performed. Public-feed authentication and owner production taskbar/pin review follow publication. See [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

### Release 0.1.8 draft verified and signed locally — 2026-11-02

The actual tag workflow passed all 640 tests on Windows image 20261030.294.1. Actual CI ZIP/Setup sizes, hashes, checksum sidecars and exact tagged provenance passed; shipped versions/layout/licence/hooks were checked. Locally signed metadata passed default production trust in the shipped update DLLs, with tamper rejection. All 997 protected profile/application/key/backup hashes and Git refs match. The release remains a four-asset draft: owner upload of the two locally prepared public metadata files is next, followed by uploaded-byte verification before owner publication. No upload/publication/install/Setup execution was performed. See [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

### Comparison browser-host fixture update — 2026-11-02

Manual 0.1.8 preparation run 41446270527 failed before WebView2 controller readiness. Green/failed runs used different Windows image revisions; exact cause remains unconfirmed and an unchanged private-desktop baseline passed locally. Tests now use deterministic laid-out window sizes, wait for initial controllers before normal mode changes, isolate browser profiles per host, log native state/runtime and separately cover immediate mode switching. All 640 regression cases and 22 final normal/private comparison executions pass locally; 991 protected hashes and Git refs match. Product/workflow/security settings are unchanged. Keep 0.1.8 and validate this new source on hosted master before tagging; no 0.1.8 tag exists yet. The newer failing image still needs confirmation. See [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

### Release 0.1.8 preparation — 2026-11-02

The test-readiness change passed hosted manual master validation on `b9c77e0`. Version/changelog are now prepared locally for 0.1.8, carrying forward the unpublished taskbar/README improvements from 0.1.7. All 639 tests, native layout/both installer builds and private-desktop 0.1.8 Sandbox smoke passed; all 991 protected files and Git refs match. Published/installed 0.1.6 and the failed 0.1.7 tag are preserved. Owner commit/push and hosted validation of the preparation commit are next; no 0.1.8 tag/signing/publication yet. Manual taskbar and responsiveness acceptance remain pending. See [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

### Comparison test readiness hardening — 2026-11-02

The second tagged attempt failed the same Markdown content wait. The comparison test now waits separately for browser startup, expected DOM content and actual layout/scroll hooks, with useful browser state in timeout reports. Production code and existing scroll assertions are unchanged. Three focused runs (30 cases) and all 639 regression cases passed locally; 991 protected file hashes and Git refs match. Hosted confirmation of this test change is pending. The exact prior runner failure remains unproven; do not claim a hosted fix or retry the old tag again. Owner commit/push and manual master validation are next; a later release must use a new version/tag. See [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

### Release 0.1.7 tagged CI investigation — 2026-11-02

The owner's exact preparation commit passed manual CI, then its tagged run failed one comparison-preview content-readiness wait (441/442 application tests passed). No package/draft was created. The same default Release configuration passed all 10 comparison-scroll cases locally, two additional runs of the failing case and the full 442 application suite. Precise cause remains unconfirmed; no source/test/workflow changes or weakened checks were introduced. One owner-triggered retry of the unchanged tagged run is next. This does not claim that hosted CI is fixed or green. See [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

### Release 0.1.7 preparation — 2026-11-02

Version/changelog are prepared locally for the taskbar identity fix and README refresh. All **639 tests** pass against the prepared source. The versioned self-contained layout, NativeAOT launcher and both installer modes compiled; a fresh private-desktop Sandbox install/root launch/identity check/normal exit/uninstall passed at 0.1.7.0. All 991 protected file hashes and Git refs match. The published and installed 0.1.6 remain unchanged. Owner commit/push and hosted validation of the preparation commit are next; no tag/signing/upload/publication was performed. Visual pinning/grouping and production update-through-pin remain manual acceptance checks. See [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

### Windows taskbar identity — 2026-11-02

Taskbar identity/relaunch fix is implemented locally. Shared process/window/installer-shortcut AppUserModelIDs and stable root relaunch properties passed native Sandbox verification; **639 automated tests pass**. All 991 protected file hashes match. The installed/published 0.1.6 is preserved. Real Explorer pinning/grouping, update-through-pin and representative responsiveness review remain owner checks. Benchmark samples were mixed, with cold pre-Main delays in both builds; no performance improvement/equality is claimed. See [WINDOWS_TASKBAR.md](WINDOWS_TASKBAR.md) and [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md). Unsigned executable reputation warnings are separate; no Windows security mechanism was changed.

Release 0.1.6 is now published as latest with all six verified assets. Public-feed checks return Available from 0.1.5 and UpToDate from 0.1.6. The superseded 0.1.3 draft was deleted at the owner's request, retaining its Git tag. All 28 obsolete `D:\Tools\Fyltrix-*` workspaces were removed after preserving recovery material under `D:\Fyltrix-Recovery`; historical evidence paths below are retired. Protected file hashes and Git refs match before/after. The active checkout, live profile and signing keys remain untouched. See [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md) for the cleanup inventory and verification limits.

Last updated **2026-11-01**. Full identity migration is complete: projects, namespaces, assemblies and executable use **Fyltrix**. Legacy storage, preview origin, manifest and firewall-rule identities remain compatible. **441 application tests pass**. The preserved development output is `artifacts\Fyltrix\Fyltrix.exe`; it has not been replaced with this stage's experimental build. See `docs/FYLTRIX_MIGRATION_REPORT.md` for verification and intentional legacy references. Sections below preserve the earlier rounds as history.

Installation/update infrastructure is tracked separately in [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md). Stage 6 adds verified apply, copied-profile health validation, atomic switching, rollback/recovery and owned-file installer cleanup. Latest verification: **134 update tests**, **31 packaging tests**, **441 application tests**, 14 release-tooling tests and 10 installer-builder tests pass (**630 total**). A dedicated Fyltrix public key is pinned and its encrypted owner-local backup is verified; independent off-device backup remains an owner step. Stage 7B adds the manual update dialog; notification-plan Stages 1–3 add Settings > Updates, scheduled checks/notices, optional verified downloads and safe exit installation. Notify only remains the default. Manual installation still asks for confirmation; saving Install on exit opts into the guarded, no-restart exit workflow.

The owner completed the tag/signing/publication workflow for `v0.1.5`, and the public feed authenticates it. Later source features need their own reviewed bootstrap release; existing `v0.1.5` gains no new UI remotely. Stage 3's five private-desktop lifecycle cases pass on isolated Sandbox-marked layouts, using disposable explicit test trust: manual restart, exit commit without restart, health rollback, close veto and worker-start refusal. Two next-start checks distinguish successful installation from retained failed-attempt evidence. Five before/after resource runs show overlapping ranges: startup median 1330.3 to 1324.5 ms, idle private memory 88.2 to 88.0 MB; search/navigation medians were higher and are recorded without claiming every metric improved. Both profile files and all 488 portable-file hashes match baseline. Independent off-device key backup, hosted validation and production installation review remain owner steps. See [SIGNING_SETUP.md](SIGNING_SETUP.md), [RELEASING.md](RELEASING.md) and [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

| Round | What | Status |
|---|---|---|
| Release 0.1.8 uploaded metadata | Exact six-asset set, downloaded metadata byte equality and original package preservation | Passed; stable draft ready for owner publication, then public-feed verification |
| Release 0.1.8 public feed | Published latest stable, six asset sizes/digests unchanged; pinned-key check from 0.1.6 and current check from 0.1.8 | Passed; owner production installation/taskbar/settings review remains |
| README screenshots | Six real UI captures, isolated demo profile, lossless PNGs and live README references | Completed; inspected and validated |
| Release 0.1.8 actual draft/signing | Actual tagged CI provenance/checksums/versions, guarded local signing and shipped default-pin/tamper verification | Passed; two local metadata files await owner upload; release remains draft |
| Comparison browser-host fixture | Fixed viewport, per-host profile, controlled startup and separate fast-switch regression with native diagnostics | 640 regression cases and 22 normal/private focused executions passed locally; hosted image confirmation pending |
| Release 0.1.8 preparation | Carry forward unpublished 0.1.7 work with hosted-validated test readiness; prepare version/notes | 639 tests, both installer builds, 0.1.8 native Sandbox smoke and preservation passed; owner push/hosted validation pending |
| Comparison test readiness hardening | Separate browser/content/layout readiness and timeout diagnostics; original scroll assertions retained | 639 regression cases and 30 focused executions passed locally; hosted confirmation pending |
| Release 0.1.7 tagged CI investigation | One intermittent comparison content wait; exact source unchanged | Local 442 application cases and 12 focused cases pass; owner retry of tagged workflow pending |
| Release 0.1.7 preparation | Dated changelog/version, full regression, isolated native layout and both Setup modes | 639 tests, 0.1.7 Sandbox smoke and preservation checks passed; owner commit/push and hosted validation pending |
| Windows taskbar identity (2026-11-02) | Shared process/window/shortcut identity, stable root relaunch, separate portable/development/Sandbox grouping | 639 tests and fresh private-desktop Sandbox install/launch/uninstall passed; visual pinning review pending |
| Release 0.1.6 publication and workspace cleanup | Live pinned feed checks; obsolete draft removed with tag retained; 28 temporary directories removed after recovery preservation | Passed; production installation review remains an owner action |
| Release 0.1.6 uploaded-asset verification | Exact six-asset set, downloaded signature equality and unchanged packages/notes | Passed; stable draft ready for owner publication; public-feed verification follows publication |
| Release 0.1.6 draft verification | Exact tag/provenance/checksum validation, local pinned signing and shipped-verifier checks | Actual draft verified; signed manifest remains local; owner upload/publication pending |
| Release 0.1.6 preparation | Dated changelog/version, corrected packaged layout description, full validation/build/smoke | Complete locally; 630 tests passed, ZIP/Production Setup compiled, isolated native launch passed; owner commit/push/tag pending |
| Notification plan, Stage 3 | Opt-in safe exit installation, no restart, close-veto/safety preservation and next-start status | Complete locally: 630 tests, five native lifecycle cases plus two follow-up starts, performance/preservation checks; stopped for owner review |
| Notification plan, Stage 2 | Optional automatic download, cancellation, ready notice and authenticated restore after restart | Complete locally: 602 tests, five native scenarios and performance/preservation checks passed; stopped for owner review and Stage 3 approval |
| Notification plan, Stage 1 | Update preferences, delayed checks, persistent notification history and in-app banner | Complete locally; 585 tests and two native startup scenarios passed; stopped for owner review and Stage 2 approval |
| Infrastructure, Stage 7B | Manual update dialog, cancellable verified download and approved close/apply/restart | 565 regression cases and four installed Sandbox scenarios pass; performance/preservation checks passed; owner CI/bootstrap rollout pending |
| Release 0.1.5 verification (2026-11-01) | Actual CI provenance, manifest signature, shipped trust and public-feed verification | Owner published; live check authenticates 0.1.5; manual installation review pending; Stage 7B deferred |
| Release 0.1.5 preparation (2026-11-01) | Carry forward MIT agreement and serialize updater tests sharing system-wide application process names | 552 cases passed; full updater suite passed five consecutive runs; owner hosted validation pending |
| CI settings isolation (2026-11-01) | Serialize folder-view/template tests and isolate the test baseline profile | 20 focused runs (420 executions) and 552 full-suite tests pass; owner hosted validation pending |
| Installer agreement (2026-11-01) | MIT terms packaged with the application; native acceptance before destination selection | Build/package and private-desktop wizard checks pass; Authenticode signing remains separate |
| 1 (phases 0–6) | Archives, New menu/templates, media previews, image tools, batch rename, duplicates, folder sizes, search, tags, PDF tools, conversion, folder compare/sync, palette, automation, sharing, custom actions | Done (`docs/IMPLEMENTATION_REPORT.md`) |
| 2 | Logo, LAN sharing, MKV crash, search box, thumbnail grid, diagnostics, grid icon orientation | Done (`docs/ROUND2_REPORT.md`) |
| 3 | Taskbar icon, sidebar order, Open in IDE, Settings → Context menu | Done; taskbar fix **awaits user confirmation** |
| 3b | Windows 11-style title bar (tabs + caption buttons, Snap Layouts) | Done; Snap flyout / real maximise / multi-monitor **await user confirmation** |
| 3c | Folder (background) menu reachable in full folders + "…" toolbar button | Done |
| 3d | Group by date (Downloads by default; Details and thumbnails) | Done |
| 3e–3f | Tags column → chips; Type column fits values; short type names | Done |
| 3g–3h | Compare: sync scrolling (PDFs drawn page by page); command palette on the app's monitor; Open with via `SHOpenWithDialog` | Done; **Open with placement not automatically verifiable — user to confirm** |
| 3i | Palette click-away no longer drops FileLens behind other apps | Done |
| 4–4b | Icon fills its frame; location icons in tabs; Favourites/Recent management; This PC + sidebar drive usage | Done |
| 5 | Per-folder views | Done |
| 6 | Measured resource optimisation + Settings customisation (8 pages) | Done (numbers in the Round 6 section) |
| 7 | Context-aware commands, clipboard image paste, right-side Preview/Settings, secondary labels and tab close alignment | Done; live Snipping Tool paste awaits the user's check |
| 8 | Compact file-operation icons, Settings before Preview, Share glyph and portable default configuration | Done; 343 tests pass, five-run benchmark comparison recorded |
| 9 | FileLens → Fyltrix branding-only update, identity/data/logo compatibility, portable clean/upgrade checks | Done; 346 tests pass; existing release updated |
| 10 | Project-directory relocation audit and complete README feature guide | Done; 346 tests pass; restore/build/publish and offscreen startup verified; see `docs/PROJECT_RELOCATION_REPORT.md` |
| 11 | Complete project/namespace/assembly/resource migration to Fyltrix with legacy profile and Windows integration compatibility | Done; 354 tests pass; clean rebuild, normal/single-file publish and actual apphost startups verified |
| Infrastructure, Stage 4 | Separate GitHub release discovery, signed manifests, local verification/signing tool | Done; 86 update tests, 28 packaging tests and 354 application tests pass; stopped for Stage 5 approval |
| Infrastructure, Stage 5 | Explicit verified staging, work-preserving close, independent handover readiness | Done; 113 update tests, 361 application tests, 28 packaging tests and nine installer guard tests pass; stopped for Stage 6 approval |
| Infrastructure, Stage 6 | Verified apply, copied-profile health, pointer rollback/recovery and updater-owned uninstall inventory | Done; 128 update, 365 application, 31 packaging, nine builder tests; four installed update scenarios and 17 Inno lifecycle cases pass; stopped for Stage 7 approval |
| Infrastructure, Stage 7A | Tag/changelog release automation, version preparation and owner-local completion | Locally complete; 365 application, 129 update, 31 packaging, 13 release and nine installer guard tests pass; workflow lint and ZIP/Production installer compilation pass; hosted/tag/key validation pending |
| Infrastructure, Stage 7A.1 | Dedicated signing key, public trust pin and encrypted restore-verified backup | Local key/backup/pin verified; 132 update, 365 application, 31 packaging, 13 release and nine installer guard tests pass; owner off-device backup, application integration and hosted validation remain |

## RELEASE 0.1.6 DRAFT VERIFICATION (2026-11-01)

The owner committed preparation as `b4fa289063ab944fb872e6ff317f7c062af337b4`, created/pushed annotated `v0.1.6`, and its tag workflow passed. Actual draft ZIP/Setup passed checksum, size, GitHub asset digest and exact repository/workflow/tag/commit provenance checks. Built the existing tool from clean tagged source and created a production-pin-checked manifest signature locally with the existing dedicated key. No private key/password was displayed/copied/uploaded and no Git/release mutation was performed.

The verifier actually shipped in the ZIP accepts the manifest and both exact packages using its default production trust and rejects modified manifest/package bytes. Verification uses an offline published-metadata preview, not a live published release. Original draft assets/body remain unchanged; signed manifest/signature await owner upload. Both real profile files and all 488 portable files are unchanged. No executable/installer was run and no runtime source changed; full-suite validation comes from the successful actual tag workflow and prior local 630-test run. Evidence: `D:\Tools\Fyltrix-release-validation-0.1.6-20261101-220400`. See [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

## RELEASE 0.1.6 PREPARATION (2026-11-01)

Prepared `0.1.6` with the existing version script and moved completed update features from Unreleased into dated release notes. Corrected the release ZIP's generated `LAYOUT.txt` prose to describe all four update modes and the unchanged Notify-only default. No runtime behavior, workflow, dependencies, trust pins, installer identity or user-data paths changed. Read-only GitHub verification confirms the owner's Stage 3 manual workflow passed for `e4968fc421683a8f9e445346497abc975aa321a8`; `v0.1.6` has not been tagged or released.

**630 tests passed** for the prepared version. Isolated native-launcher/self-contained ZIP build and Production Inno compilation passed. Checksums, file versions, ZIP pointer, licence and test-hook exclusion passed. A separate Sandbox-marked copy launched the actual native root/payload on a private desktop with all test data/caches/clipboard isolated; preview, normal close and preference persistence passed. Neither Production Setup nor the existing development application was run/replaced. Both personal profile files and all 488 portable files remain unchanged. No additional performance run is claimed for metadata/text-only preparation. Evidence: `D:\Tools\Fyltrix-release-prep-0.1.6-20261101-204725`.

No commits, pushes, tags, dispatches, uploads, signing or publication. Owner commit/push and fresh hosted validation precede the owner's tag. Actual attested draft assets do not exist until that tag workflow completes, so manifest verification/signing is pending that prerequisite. Local build outputs must not be uploaded as attested assets. See [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md) and [RELEASING.md](RELEASING.md).

## NOTIFICATION PLAN STAGE 3 (2026-11-01): optional installation on safe normal exit

Enabled the existing Install on exit choice without changing defaults or other settings. Both automatic modes share the verified downloader. The close override waits for all normal Closing handlers, including existing tab/sharing choices and external cancellation, then considers only a ready supported-layout package. It reuses work/dialog/sharing/automation guards, rechecks the opt-in before handover and respects later vetoes. Duplicate close requests cannot start another preparation; a failed attempt keeps the app open and the next close exits without retrying. Background-sharing/tray exit, Windows SessionEnding and previous-attempt evidence skip exit installation. Cached successful/obsolete downloads get an accurate already-installed status; failed attempts retain evidence for review.

The additive `--no-restart` worker flag leaves a successful exit installation closed. Original worker APIs, normal manual restart/notification and rollback remain supported; unknown/duplicate flags are rejected before GUI startup. Exit mode omits post-exit modal failure notifications and retains result/journal evidence. No new dependency, user-data migration/reset, default/version/key/installer/publish change. No automatic installation occurs on startup or download completion.

**441 application + 134 updater + 31 packaging + 14 release-tooling + 10 installer-builder tests passed: 630 total.** Five private-desktop Sandbox lifecycle cases passed with disposable in-memory signing trust, plus successful/rolled-back next-start checks. The actual worker committed or rolled back while preserving test preferences; manual installation still restarted, exit installation did not. Source/default pins remain untouched, and no production private key was accessed. Offscreen Settings screenshot reviewed. Real Windows logoff/shutdown and Production Setup were not executed; SessionEnding suppression is wired and unit-tested. Evidence: `D:\Tools\Fyltrix-exit-stage3-20261101-193328`.

Five before/after resource benchmarks passed with the initialized default scheduler and no concurrent builds/tests or runtime caps. Median startup 1330.3 to 1324.5 ms, idle private memory 88.2 to 88.0 MB, idle CPU 7.8 to 4.68 ms/s; after-work idle median remains zero. Navigation 130.1 to 138.4 ms, 20k listing 280.1 to 278.5 ms, search 240.3 to 267.4 ms; ranges overlap and host noise remains. No speedup/zero-regression guarantee is inferred. The later cache-status-only correction is covered by the final suite/native follow-ups; it is not exercised by the default no-ready-package benchmark. Final hashes match both personal profile files and all 488 portable files. No Git/remote mutation. All three notification-plan implementation stages are locally complete; owner CI/release preparation/production rollout remain separate approval gates.

## NOTIFICATION PLAN STAGE 2 (2026-11-01): optional download, manual installation

Enabled **Automatic download, manual installation** in Settings without changing the Notify-only default. The shared verified session/download pipeline supplies progress, cancellation and a ready banner; it never prepares installation or closes the app automatically. Changing away from automatic download cancels only a transfer owned by the scheduler. Saving an unchanged mode does not restart the timer or interrupt downloads. Failed transfers can be retried manually or at a later scheduled check, without a tight retry loop. Install-on-exit remains disabled and imported values for that future mode act as notify-only.

Updater metadata records only a validated `stage-<id>` leaf name. A supported layout reauthenticates the saved manifest and hashes/validates the ZIP off the UI thread before enabling manual installation after restart. Invalid, missing or obsolete saved packages cannot enable installation; files are retained. Development/unsupported copies leave an installed copy's saved-stage reference intact. Ready packages are not discarded by further checks, and dismissal of their notice persists. Background operations never save/migrate/reset application preferences. No dependency, key, source-version, installer or `publish.ps1` change.

Final application verification covers **414 tests**; the unchanged updater, packaging and Python suites add **188**, for **602 passed**. Five private-desktop native App.Main starts verify Notify only, Manual only, automatic verified download, restored manual-install readiness and tampered-package rejection, with zero automatic installations/popups and preserved custom preferences. Offscreen Settings/ready screenshots were reviewed; the manual install confirmation was declined in UI coverage and created no handover. Self-contained builds passed. An early completion-task race and a later cross-desktop preview-readiness smoke timeout are recorded with their corrections in [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md). Evidence: `D:\Tools\Fyltrix-download-stage2-20261101-180819`. Final performance and preservation observations follow there. No production installation or Git/remote mutation was performed.

Five before/after resource runs passed: idle memory 88.4 to 89.6 MB, managed heap unchanged, idle CPU median unchanged, navigation/listing ranges overlap. Investigated an initial grouped startup increase with three alternating full-benchmark pairs and an actual App.Main comparison (two warm-ups plus five measured starts per build): application startup median 1424.7 to 1247.9 ms, with overlapping ranges. No production code/features were throttled or changed to improve the measurements. Both profile files and all 488 portable files remain unchanged. Timing noise prevents a speedup guarantee; the initial slower benchmark result is retained for review. Stop for owner review and next-stage approval.

## NOTIFICATION PLAN STAGE 1 (2026-11-01): preferences and update notices

Added a ninth **Updates** Settings page with current version, last check, cached verified available version, status and manual actions. Settings tabs wrap locally so the new page remains accessible. Notify only defaults for new/missing values, Manual only cancels scheduling immediately when saved, and existing preferences remain intact. Future automatic-download/install choices stay disabled; imported future values retain their value but safely behave as notify-only. Invalid new preference values fall back independently of other settings.

The shared manual session authenticates releases for a nonmodal, dismissible version banner. A cancellable 60-second startup delay and six-hour schedule respect persisted rate-limit backoff and avoid busy/prepared downloads. Updater-only atomic metadata stores check/notified/available history outside the legacy profile; background checks never save application settings. Unknown/corrupt metadata is left untouched. Health trials do not schedule public checks. No dependency, publish-workflow, source-version or key changes; no automatic package download or installation.

Final verification: **397 application + 133 updater + 31 packaging + 14 release-tooling + 10 installer-builder = 585 passed**, zero final failures/skips. Self-contained compilation passed. Two isolated native App.Main starts verified Notify only versus Manual only, production-pin verification of an offline fixture, banner/dismissal, no download/popup, preview, normal close and preserved preferences. Settings/banner screenshots were reviewed. Initial failed assertions/test-harness diagnostics are retained in progress history; they were corrected before the final passing runs.

Five fresh benchmarks reused the preceding committed runtime's five-run baseline. Median first listing 1377.8 to 1285.7 ms, navigation 133.9 to 127.3 ms, 20k listing 288.7 to 281.8 ms, search 247.9 to 256.9 ms; ranges overlap. Idle private memory 88.3 to 89.8 MB, managed heap 8.6 to 8.9 MB, idle CPU 1.56 to 3.12 ms/s (quantized/noisy); after-work idle CPU median remains zero. This records small measured overhead rather than claiming every metric improved. Both real profile files and all 488 existing portable files are unchanged. Evidence: `D:\Tools\Fyltrix-notifications-stage1-20261101-162426`. Next: owner review; automatic download/manual install requires explicit next-stage approval. No Git writes or remote mutations.

## STAGE 7B (2026-11-01): manual in-app update workflow

Added **Tools → Check for updates** and a matching command-palette entry. A lazy session/dialog checks only on request, verifies the release manifest before offering a download, displays plain-text notes/progress, cancels active work on close, and requires confirmation before installation. Unsupported/development copies use a manual-installer link. Preparation is serialized; the existing jobs/tools/sharing/automation and normal-close cancellation guards remain authoritative. Existing worker invocation stays binary-compatible; optional failure notification requires the exact approved-close token. No new settings key, dependency, startup scheduler, automatic installation, version bump or development publish change.

Final suites pass 377 application, 133 updater, 31 packaging, 14 release-tooling and 10 installer-builder cases. Four actual installed Sandbox flows pass on private desktops: commit with real worker-launched restart, close cancellation, helper-start failure and failed-health rollback. Profiles, preview and uninstall cleanup are checked. Production Setup is compiled only. Five baseline and five updated benchmarks passed with no median regression observed; profile hashes and all 488 portable-file hashes match baseline. Exact initial failures/fixes, remaining owner review/bootstrap/off-device-backup gates and file list are in [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md). The already published `v0.1.5` does not contain this interface.

## RELEASE VERIFICATION (2026-11-01): actual v0.1.5 draft

The owner-run tagged workflow succeeded. Verified both downloaded draft packages against checksum sidecars, GitHub asset digests and repository/workflow/tag/exact-commit provenance. The existing owner-local key signed a manifest locally, and the actual update library from the verified ZIP authenticated it and both packages using its shipped default production pin. Modified bytes were rejected. This used an offline preview while the release was a draft; the owner subsequently published it and live authentication passed. No production installer was run, signing keys exported or remote assets changed. Owner upload/publication/manual installation and Stage 7B application update integration remain separate gates; see [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

## RELEASE 0.1.5 (2026-11-01): updater process-test isolation

Manual GitHub validation of the settings isolation passed on `master` (`94deb091`). Preparing `0.1.5` exposed a second cross-class interference during local updater checks: handover tests start/stop probes named `Fyltrix.exe` while apply tests enumerate those process names system-wide. Both classes now use one nonparallel `Updater processes` collection, isolating the probes and process checks without changing runtime code or weakening assertions. Release notes retain the MIT agreement and both test repairs. See [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md) for the initial failure, repeated verification, remaining owner commit/tag steps and unsigned-Windows-publisher limitation.

## CI SETTINGS ISOLATION (2026-11-01): shared-profile test race

The tagged `v0.1.4` run failed one folder-view persistence assertion before packaging. Folder-view storage and template tests changed the same static `AppSettings.Folder` outside the existing serialized settings/UI collection. A focused local run reproduced the collision in the template test. Both classes now use that existing collection; all test assertions remain intact and unrelated tests retain parallel execution. Test module initialization also creates a unique temporary baseline profile, so restoring a test's previous directory cannot fall back to personal settings. Only that test-created baseline is cleaned up on process exit. Application runtime, release pipeline, signing and `publish.ps1` are unchanged. Verification/evidence and owner next steps are tracked in [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

## SIGNING SETUP (2026-11-01): dedicated owner-local production trust

Created a new Fyltrix P-256 key outside Git under protected Windows permissions, an AES-256-encrypted PKCS#8 backup in the owner's selected folder, and a separately stored random recovery password. Verified backup restore/public identity/signature challenge before pinning only the public SPKI in release policy. The owner-only .NET/PowerShell helper refuses existing, redirected, overlapping, Git and application-data paths and prints no private key/password. No dependency, application version, default preference, existing executable or data location changed.

Built a fresh isolated self-contained/NativeAOT package and compiled Production Setup without running it. Signed the ZIP/installer locally and verified both through the actual packaged library's default pin, without a test override; changed manifest bytes were rejected. Full suites pass; empty-trust tests now supply an explicitly empty set, while configured trust rejects unrelated test signers. No signing material is in Git, build outputs or CI. Independent offline backup, manual application-update integration and first hosted release validation remain pending; see [SIGNING_SETUP.md](SIGNING_SETUP.md) and [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

## INSTALLER AGREEMENT (2026-11-01): MIT acceptance before directory selection

The owner selected MIT like DyanamicEye. Root `LICENSE` is copied as `LICENSE.txt` into application build/publish outputs; Inno's native `LicenseFile` reads the validated versioned payload copy. Interactive Setup shows the agreement first and requires acceptance before directory selection. The actual Sandbox wizard passed private-desktop checks for terms, gating, page order and cancellation without installation. Both installer variants compile; Production Setup was not executed. Existing app behavior, data paths, development publishing and silent-mode behavior are preserved. Existing downloaded installers are unchanged; a subsequent rebuilt release is required.

The compiled installer is Authenticode `NotSigned`. The existing update-manifest key does not establish a Windows publisher identity, and no warning bypass or certificate configuration was added. See [INSTALLER.md](INSTALLER.md) and [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md) for verification and the separate signing limitation. No agent commit, push, tag or publication was performed.

## INFRASTRUCTURE STAGE 6 (2026-11-01): isolated apply and recovery

The existing self-contained payload can host the explicit updater worker before WPF/profile startup. The backend reauthenticates the approved handover, excludes new protocol-aware startups, snapshots live data read-only, extracts only a new payload and validates it through a current-user PID-bound health pipe with copied settings and separate caches/clipboard. It switches the version pointer only after health succeeds. The retained old payload supports exact-pointer rollback and authenticated journal recovery; live settings are never restored or overwritten. The stable launcher remains in place. A small shared Bootstrap library avoids executable-reference publish conflicts without adding dependencies or changing the existing layout namespace.

Inno now shares the startup gate, refuses interrupted transactions, tracks the committed version and supplements its uninstall log with a bounded path/hash inventory for updater-added files. Modified and unknown files remain. Production pins are empty, automatic updates are disabled and `publish.ps1` remains unchanged. Installed Sandbox tests exercise commit, incompatible-settings rollback, interrupted switch/commit recovery, actual restart/preview/preferences, downgrade refusal and inventory cleanup. Full application/update/packaging suites pass. Usage, safety limits and test commands: [APPLY_AND_RECOVERY.md](APPLY_AND_RECOVERY.md). Exact evidence, initial failures, remaining manual checks and the Stage 7 approval gate: [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

## INFRASTRUCTURE STAGE 5 (2026-10-31): manual staging and safe handover

Added separate bounded, authenticated downloads/offline staging and a handover boundary that returns a verified package read lease after normal close approval and launcher/payload exit. The application gains only update-specific shutdown guards and tiny work scopes to avoid interrupting jobs, sharing, automation or writes that outlive tools. Ordinary closing, preferences, dependencies and `publish.ps1 -Run` retain their behavior. A test-only sharing-expiry synchronization fix waits for the existing asynchronous notification/listener completion; sharing logic is unchanged.

All 113 update tests, 361 application tests, 28 packaging tests and nine installer guards passed. Private-desktop checks exercised the final native launcher/WPF payload, actual UI-thread close/atomic approval, a separate readiness helper, current development binaries, and older-payload probe compatibility. Personal roaming-profile and portable-release preservation are recorded externally. No installation, apply, health rollback, production key, update UI or automatic scheduler is enabled. Usage and limits: [MANUAL_UPDATES.md](MANUAL_UPDATES.md); stage evidence and approval gate: [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

## INFRASTRUCTURE STAGE 4 (2026-10-31): release verification

Added a separate .NET 8 library and CLI using built-in HTTP, ECDSA P-256, SHA-256 and ZIP support, reusing the existing launcher layout parser. Checks are explicit and read only; metadata and package checks are bounded, malformed/untrusted releases are refused, and the production public-key pin list remains empty. The owner must supply a Fyltrix-specific public key before production authentication can work. No application startup/settings integration, package download, installation, automatic scheduler, profile migration, or existing-source behavior change was introduced.

All 86 update tests, 354 application tests, 28 packaging tests and nine installer guard tests passed. A disposable-key CLI integration verified the real Stage 2 archive without extracting or installing it; a live check reported no published release. The current x64 development build passed. Protocol, tool usage, limits and ownership requirements: [UPDATES.md](UPDATES.md). Full stage evidence and approval gate: [PROJECT_PROGRESS.md](PROJECT_PROGRESS.md).

## ROUND 11 (2026-10-31): complete identity migration

Renamed `src/FileLens` and both test-project directories to Fyltrix, their project files, namespaces, friend assemblies, application assembly/executable, and icon asset names. Updated publishing, generators, tests, README and current development documentation. The artwork and dependency versions are unchanged. Preserved existing AppData/LocalAppData stores, JSON keys, private preview origin, manifest identity, and firewall-rule identity. Archive cleanup recognizes both executable names; user-authorized firewall setup updates its existing named rule instead of creating a duplicate. No Windows firewall policy was changed during verification.

Local Git checkpoint `6952c6d` and external source/profile/generated-output backups precede the migration. The previously approved restored-tab and Recent-path remapping was applied to three existing destinations under the renamed checkout, with every other preference unchanged. All 354 tests pass; clean rebuild, both development tools, normal/single-file publishing, and actual published-executable startups passed. The `-Run` branch was tested with its launcher redirected to a private desktop, isolated settings, and an isolated clipboard. Detailed inventory, benchmark evidence and remaining Windows firewall/manual checks: `docs/FYLTRIX_MIGRATION_REPORT.md` and `docs/FYLTRIX_MIGRATION_AUDIT.json`.

## ROUND 10 (2026-10-31): project relocation and documentation

Verified the user-confirmed checkout at `D:\Tools\Filetryx`. Archived seven stale generated path caches externally and regenerated build outputs; replaced an obsolete absolute build instruction. Backed up personal settings and, with the user's approval, remapped one restored tab and two Recent entries only where the new destinations existed. No application code, dependencies, compatibility identities, or existing release binaries changed. Restore, all 346 tests, generator/probe builds, a separate self-contained Release publish, and a cloaked main-window startup from a different working directory passed. Details and remaining historical references: `docs/PROJECT_RELOCATION_REPORT.md`.

Rewrote `README.md` from start to end against the implemented menus, settings, preview families, and tools, with feature coverage, dependency limits, defaults, shortcuts, storage, and relative build/test instructions. Local links and section anchors were checked.

## ROUND 9 (2026-10-31): Fyltrix branding with FileLens compatibility identities

The display name and Windows product metadata are Fyltrix. `Core/ProductBranding.cs` takes the cached display name from assembly product metadata. Reviewed UI text, native titles, About, tray/notifications, Settings, sharing footer, viewer title and diagnostics use it. Namespaces, project/assembly/executable names, manifest identity, storage/cache paths, JSON schemas, private preview host and firewall-rule identity stay unchanged. All logo and Office template assets are byte-identical; no app features/defaults were changed.

Source checkpoint: `D:\Tools\Fyltrix-rebrand-backup-20261031-113955-d9174001`. Original portable package: `D:\Tools\Fyltrix-rebrand-work-20261031-b107b3d4\original-package`. Clean and upgraded self-contained packages have identical 488-file layouts. Only `FileLens.exe` and `FileLens.dll` changed; those two files were safely replaced in the existing `artifacts\FileLens` release after verifying backups and absence of a running release. Existing user settings have an unchanged hash. No installer/updater or app shortcut/startup registration was found; no duplicate installation was registered.

Debug/Release/publish builds pass. Full suite **346/346**; three compatibility tests also pass against each actual published package. Legacy JSON values, Favourites/Recent, restored tabs/views, toolbar/menu/IDE preferences, native window titles, embedded logo, viewer title and sharing footer were checked off-screen. Five-run medians before → after: startup 1.341 → 1.212 s, navigation 133.3 → 132.1 ms, 20k folder 274.3 → 270.8 ms, complete search 252.6 → 241.3 ms, working set 146.4 → 145.6 MB, handles 787 both, idle disk operations zero both. These are compatibility measurements, not an optimization claim.

The old `AGENTS.md` instructions were explicitly revoked by the user and were not applied to this task. The workspace was already named `D:\Tools\Filetryx`; it was not renamed. Remaining technical FileLens strings and manual Windows shell/single-file checks are detailed in [REBRANDING_REPORT.md](REBRANDING_REPORT.md), with raw measurements in [REBRANDING_BENCHMARK.json](REBRANDING_BENCHMARK.json) and file/hash checks in [REBRANDING_AUDIT.json](REBRANDING_AUDIT.json).

## ROUND 8 (2026-10-30): compact toolbar and approved portable defaults

- Cut/Copy/Paste/Rename/Delete default to icons only. Settings → Toolbar adds an independent `ShowFileOperationLabels` option, saved and applied on Save. New always retains its label. Existing `ShowSecondaryToolbarLabels` values retain their meaning; imported and saved choices are not migrated or overwritten. Icon dimensions, targets, tooltips and all command availability/execution rules are unchanged.
- Settings and Preview exchange positions in the existing right-docked group: Settings immediately before the rightmost Preview. Existing Share palette extras (`Active shares…` and `Share on this network…`) use the application's `E72D` share-arrow glyph with a Share tooltip; their command titles, callbacks and enablement are unchanged. Other added commands retain their existing Add glyph.
- Read only the portable configuration preferences to establish the baseline; the user's settings file was never written. `Core/ApplicationDefaults.cs` records System theme, both label options off, hidden toolbar ids `newfolder/favourite/explorer/terminal`, and `Active shares…` as the default extra. Other established `AppSettings` defaults remain unchanged. Each settings instance receives fresh mutable lists. Saved/imported properties override initializers normally; missing properties use the defined defaults. The defaults never load a user profile or capture personal paths, tabs, window placement, history, favourites, custom actions or machine-specific IDE paths.
- Restore default toolbar now takes its labels, hidden ids and added commands from a fresh baseline settings instance. It resets that category only, preserving unrelated preferences. Other existing category-specific reset/clear actions retain their scope; no new global reset or duplicate Share action was introduced.
- The initial measured version exposed an existing cost when toolbar extras are present: every toolbar-state update built navigation-place palette entries, querying Recent/known folders and drives even though the toolbar chooser excludes them. Toolbar-state evaluation now uses the same action catalogue without those place entries; the full command palette and action execution retain their navigation entries. The initial five-run search median was 320.2 ms against 199.2 ms before; final measurements follow below.
- Verification: added three `ApplicationDefaultsTests` covering fresh/partial imports, explicit saved overrides, list isolation, persisted label switches, category reset behavior, Share glyph/tooltips/states, and right-side geometry at 1300/700 DIP widths. Updated earlier toolbar expectations for configurable operation labels and the reversed right-side order. An existing automation watcher test raced extraction against moving the original archive; it now waits for both expected outputs, with no automation implementation changes. Screenshots: `%TEMP%\FileLensTests-shots\round8-toolbar-1300.png` and `round8-toolbar-700.png`, inspected off-screen. Debug/Release builds succeed; final full suite **343/343**, no failed/skipped tests. No publishing requested/performed.
- Final benchmark: five sequential Release runs before and five after, same temporary dataset, preview on, cloaked windows and isolated settings/clipboard/WebView2. [`ROUND8_BENCHMARK.json`](ROUND8_BENCHMARK.json) retains all raw runs, final medians and the initial slower runs before the palette fix. Complete 9,330-result search **199.2 → 199.8 ms**, eliminating the initial 320.2-ms result. Navigation **120.3 → 133.2 ms** (roughly one pump/frame interval); 20,000-file folder **269.4 → 293.6 ms** (run medians 253–280 before, 280–320 after); startup **1.176 → 1.254 s**, within the documented ±0.5-s noise. These small timing differences are recorded rather than presented as speedups. Idle app working set **145.9 → 145.7 MB**, handles **786 → 787**, GC heap **8.8 → 8.9 MB**. Idle CPU **1.56 ms/s both**, then **0 ms/s both** after work. Idle disk operations remain **zero**, whole-run writes **1.3 MB both**, hidden preview has **zero WebView2 children both**. Whole benchmark **47.67 → 48.54 s**. No features were capped or throttled.

## ROUND 7 (2026-10-30): toolbar availability, clipboard images, customisation and tabs

- **Shared command availability:** `MainWindow.Commands.cs` evaluates the selection, file existence/effective read/delete access, location and clipboard. Toolbar buttons, selection/background menus, palette entries, added toolbar commands and file shortcuts share these rules; execution rechecks the current state. New/Paste use a background effective directory access check (opens a directory handle, never creates test files), with a navigation version guard. Stale selections from a previous location cannot execute. Copy/Cut/Delete keep multi-selection support, including mixed files/folders; archive Copy and Quick View remain available; search-result file operations remain available. F2 still offers batch rename for multiple items. Disabled controls retain the theme's inactive styling and explanatory tooltips.
- **Quick View/Compare:** Quick View requires exactly one readable file, including the existing unknown-file hex viewer; folders never open it. Shell preview formats require an installed handler. Compare and Ctrl+D require exactly two compatible readable real files. Compatibility belongs to `CompareWindow.Compatible`: text/code families across extensions, image/SVG families, media families, PDF pairs, Word pairs, spreadsheet pairs, or the same registered shell preview handler. Unknown binary files are excluded from text comparison. Folder comparison remains in Tools and the two-folder context menu; Ctrl+D now follows the file Compare button.
- **Clipboard images:** `Core/ClipboardFiles.cs` supplies the native clipboard boundary and PNG writer. `WM_CLIPBOARDUPDATE` refreshes availability; clipboard contention has at most three delayed retries, with no continuous polling. The listener and retry timer are removed/stopped when the window closes. File drops have priority over images, even if the file drop is invalid; no accidental image fallback. Original PNG bytes are validated and copied unchanged. WPF bitmap capture, plus native CF_DIB/CF_DIBV5 fallback, produces lossless PNG. Capture happens on the STA; encoding and writing happen on a worker. `CreateNew` atomically reserves `Screenshot yyyy-MM-dd HH-mm-ss.png`, then numbered alternatives. No overwrite; partial files created by this operation are removed on failure. Paste and Ctrl+V use the same path, record undo and refresh/select the image in tabs still showing the captured destination.
- **Toolbar/layout:** preserved all existing actions; added Sort using `FolderView.SortBy`, and an always-visible Settings gear opening the existing `SettingsWindow`. Preview and Settings occupy a right-docked group; other actions wrap on the left at narrow sizes. Settings cannot be hidden. Settings → Toolbar adds `ShowSecondaryToolbarLabels` (default true); Save applies it immediately and persists it. New/Cut/Copy/Paste/Rename/Delete keep their labels. Secondary icons remain centered with tooltips, automation names and at least 34×30 DIP targets, including added palette commands.
- **Tabs:** 220-DIP headers use Auto / Star / Auto grid columns for icon, ellipsised name and close button. Short and long names reserve the same close-button position; the full path tooltip, overflow scrolling, active/hover styling, mouse handlers and file drop behavior remain intact.
- **Verification:** `ToolbarBehaviorTests` adds 20 cases, including native DIB/DIBV5 pixel conversion, PNG byte equality, bitmap pixel equality, atomic name conflicts, clipboard-format priority, Cut/Paste, message-driven enablement, busy retries, denied write access without probe files, stale selection/shortcut rejection, settings routing, preview toggle, saved labels and tab geometry. Native AVI preview also verifies that read/delete access stays available while the file is previewed. Tests and all placement/benchmark probes use an in-memory/empty clipboard boundary, never the real clipboard. Off-screen screenshots inspected: `%TEMP%\FileLensTests-shots\toolbar-labels.png`, `toolbar-icons-and-tab-close.png`, `toolbar-narrow.png`. Debug and Release builds succeed with existing warnings. Full suite: **340/340**, no failed/skipped tests.
- **Performance:** five sequential Release benchmark runs before and after, preview on, same isolated temporary dataset. Raw runs and medians: [`ROUND7_BENCHMARK.json`](ROUND7_BENCHMARK.json). Median navigation 125.3 → 125.4 ms; 20,000-file folder 296.2 → 297.2 ms; complete 9,330-result search 205.0 → 219.2 ms (one 15.6-ms pump interval); startup to listing 1.125 → 1.201 s (within the established ±0.5-s startup noise); constructor 313.9 → 318.7 ms. First text preview 233.5 → 234.6 ms; first JSON preview 640.2 → 608.4 ms. Initial app working set 145.5 → 146.3 MB, GC heap 9.4 → 9.5 MB, handles 790 → 790. After work, GC heap 10.5 → 10.3 MB; native allocations vary (private memory 143.1 → 148.3 MB, handles 786 → 800), but every run's tab-cycle handles plateau instead of growing. Idle app CPU 0 → 1.56 ms/s initially and 1.56 → 0 ms/s after work; idle disk operations/bytes remain zero, whole-run writes 1.3 MB both, hidden preview releases all WebView2 children both. Whole benchmark 48.10 → 48.28 s. These results show no material responsiveness regression; they are not an optimisation claim.
- **Manual check remaining:** a fresh Snipping Tool capture pasted into FileLens on the real desktop. Native format decoding and notification handling are covered without touching the user's clipboard; the live Snipping Tool/clipboard interaction is deliberately left for the user. Existing taskbar/title-bar/Open-with manual checks remain. No publish was requested or performed.

## ROUND 6 (2026-10-30): resource optimisation (measured) + Settings customisation

**Benchmark** — `tests/FileLens.PlacementProbe bench <dataDir> <out.json>` (Release; PerMonitorV2 like FileLens; DWM-cloaked real MainWindow; own settings + WebView2 folders; data set in %TEMP%\FileLensBench: 200-file folder, 6×320-item folders, 20 000-file folder, 9 330-file tree, 4 preview files). Measures startup phases, idle CPU/IO (10 s, process + WebView2 children via toolhelp), navigation, big folder, search, cold/warm previews, 3–8 tab open/close cycles, preview hidden, whole-run disk I/O. `BENCH_PREVIEW=0` starts with the pane off. Scratch runner: bench.sh/benchsum.py (medians of N runs). CPU time is quantised at 15.6 ms, so idle values of 0–6 ms/s are noise (≈0).

Baseline → final (medians): startup→listed 3.29 s → 2.93 s (pane on; 6 runs 2.64–3.24) and 3.0 s → 1.87 s (pane off); MainWindow ctor 980 → 550 ms; first text preview 831 → 198 ms; warm previews ~250 → ~190 ms; JSON 730 → 522 ms; WebView2 private after previews 553 → 458 MB; preview pane hidden: 6 WebView2 processes / 529 MB → 0 / 0; pane off at startup: 130 MB WebView2 + ~270 MB WS → none; handles 897 → 768; whole-run disk writes 10.9 → 1.3 MB; idle CPU and idle disk ops ≈0 before and after; tab cycles plateau (no leak; GC heap ~13 MB). Navigation (~78 ms), 20k folder (~170–190 ms) and search (~220 ms, complete) unchanged within noise.

Changes: viewer libraries load on demand (`need()` in viewer.js; viewer.html loads only viewer.js); viewer page warmed up when WebView2 is ready; WebView2 starts only when a preview pane becomes visible and is released (`ReleaseEngine`) after the pane is hidden for `PreviewReleaseAfter` (30 s); NativeMediaPlayer (~1 s to build) and the WinForms preview-handler host (~0.2 s) created on first use; `App.Main` installs `DispatcherSynchronizationContext` before building the window (it had come from a WinForms control's side effect — found by a crash in the benchmark); `PreviewPane.Show` returns to the UI thread itself; icons/type names/tags for listings and search batches computed off the UI thread, `ShellInfo` caches locked and bounded (MaxIcons 3000, MaxTypes 2000); background tabs don't re-list on file changes (refresh once when shown); sharing expiry timer runs only while a share is active; search result cap 10 000 → 100 000 (guard only).

**Settings** (`SettingsWindow` pages: Appearance, Navigation, Sidebar, Views, Context menu, Toolbar, Search, Advanced; `SettingsHost` from `MainWindow.SettingsHostFor()`; `MainWindow.ApplySettings()` applies on Save): Theme Dark/Light/System (`Theme.Use` before `Apply`, light palette + viewer CSS `prefers-color-scheme` + title bar; applies at next start), ShowExtensions (`FileItem.DisplayName`), ShowTabIcons, PreviewAtStartup, RestoreTabs, StartupFolder (folder / "This PC" / Desktop), NewTabOpens, ConfirmCloseTabs, ShowQuickAccess/Favourites/Recent, HiddenQuickAccess, collapsible sidebar sections (`CollapsedSections`, `RememberSidebarState`), TrackRecent, RememberFolderViews, DefaultSort(+Ascending), HiddenMenuActions (`ContextMenuActions` catalogue + `FilterMenu`, separators tidied), HiddenToolbarButtons + ToolbarExtras (palette commands by title, `RunCommand`), SearchFinds, FilterWhileTyping; restore-default buttons for context menu and toolbar. No search history exists (stated in Settings). All defaults = previous behaviour.

Tests: `SettingsCustomizationTests` (10), `ResourceTests` (4: engine lazy/release/restart, background tab defers refresh, icon cache bound, markdown highlighting with lazy libs); SearchUiTests and PlacesTests fixed for timing (search can now complete past 10 000; wait for drive items). Light theme render via probe `render Light <dir> <png>`. 320/320.

## ROUND 5 (2026-10-30): per-folder views

- The 5 views (Details, Small/Medium/Large/Extra large icons = 0/48/96/160/256) are now per folder. `AppSettings.FolderViews` (in settings.json, never in the folders): case-insensitive dictionary keyed by `AppSettings.ViewKey` (full path, no trailing separator, "C:" for a drive root; "::thispc", "::search" for This PC and search results). The setter rebuilds with the comparer and normalised keys (no duplicates from older/hand-edited files). `ViewTileSize` is now the **default** (existing global choice carries over). `ViewFor` = own view or default (O(1)).
- `SetFolderView` / `ResetFolderView` / `ResetAllFolderViews`; over `MaxFolderViews` (5000) entries, local fixed-drive folders that no longer exist are pruned (network/removable kept). `MoveFolderViews` on rename in FileLens (`CommitRename`) moves the folder's and its subfolders' views. Moves/renames outside FileLens just leave a stale entry (pruned later); the new path gets the default.
- `FolderView.LocationChanging` (set by `HookView`) runs on every navigation / back / forward / search start / search end before items load, so each folder opens in its view. `SetView` (menu, Ctrl+Shift+1…6, palette) and Ctrl+wheel (`TileSizeChanged`) save for the open folder only and re-apply to tabs showing the same folder (in place: no navigate/reload); other tabs untouched.
- View menu (`BuildViewMenu`) ticks the open folder's view; "Reset this folder's view (default: …)" (enabled when it has one). Palette: "<view> (this folder)", "Reset this folder's view". Settings → General → Folder views: Default view (folders with their own keep it) and "Reset all folder views (N saved)…" with confirmation, saved immediately; closing Settings re-applies views in all tabs.
- Tests `FolderViewTests.cs` (7): keys/case/duplicates/invalid sizes; default vs own + JSON round trip; rename/move + prune (deleted local gone, UNC kept); 100k lookups with 4000 folders; the request's scenario (Projects 48, FileLens 160, Downloads 96, Pictures 256, back/forward, plain = default), other tab, same folder in two tabs updated in place (same Items, same path), different folder untouched, menu tick, Reset this folder; Settings default + reset all (No/Yes), restart from saved settings; rename keeps view. ThumbnailGridTests updated (SetView no longer changes the default). 306/306.

## ROUND 4b (2026-10-30): drive usage in the sidebar

- Sidebar "This PC" rows show the drive's usage bar (4 px, `FolderView.NewUsageBar`, same template/colours as This PC) and "x free of y" under the name; tooltip = exact figures. Drives without usage (no disc, not responding) show the name only.
- `_driveCache` is now `List<FileItem>` from `FolderView.Drives()` (background, `DriveTimeoutMs`); startup shows drive letters immediately (no disk access on the UI thread — the old code read `IsReady`/`VolumeLabel` synchronously) and fills in when the query answers. Opening/refreshing This PC passes its freshly loaded list to the sidebar (`SetSidebarDrives`, on `ItemsLoaded`), so no double query and no polling. Drive names now match This PC ("Removable Disk (E:)").
- Test `PlacesTests.Sidebar_shows_drive_usage_under_each_drive_in_This_PC`. 299/299.

## ROUND 4 (2026-10-30): icon size, location icons, Favourites/Recent management, This PC usage

- **App icon**: measured at 32 px, FileLens drew 27 × 23 (3–6 px empty border) vs Edge/VS Code/IntelliJ 32 × 32, Teams 32 × 24. `tools/LogoGen` now fits the drawing (strokes and round caps included, `GetRenderBounds`) to the canvas with a 3/256 margin, centred; same design. 32 px → 32 × 26; all ICO sizes (16…256) and PNGs regenerated. LogoGen finds `src/FileLens/Assets` by walking up (it used to count `..` and wrote one level too high). Windows may show the old icon from its icon cache for a pinned shortcut until Explorer refreshes it.
- **Location icons**: new `UI/LocationIcons` — one glyph + brush per place (Quick Access list incl. new Music and Videos; Downloads from the known-folder path; drive, This PC, search, archive; plain folders = folder glyph). Sidebar Quick Access and tabs (`Tab.Icon`, set in `UpdateTabHeader`, so it follows navigation) both use it. Favourites star and folder icons in tabs use Accent (the Quick Access colour) instead of the yellow "Star" brush (still used elsewhere as a warning colour). Glyphs are written as `G(0xE8B7)` code points.
- **Favourites/Recent** (`MainWindow.Places.cs`): toolbar star toggles (filled + Accent when the open folder is a favourite; disabled on This PC/search/archives); row menus "Remove from Favourites", "Clear all Favourites…", "Remove from Recent", "Clear Recent…"; section titles have a × (Clear…) action; confirmations via `Dialogs.Confirm`; saved immediately; folders are never touched.
- **This PC**: `FolderView.Drives()` asks each drive on its own task, waits at most `DriveTimeoutMs` (3 s); unanswered drives are listed as "… · not responding" without usage. `FileItem.DriveTotal/DriveFree/HasUsage/UsedFraction/IsLowSpace/UsageText/Tip`. Details: 140 px bar + "x free of y" under the name (tooltip with exact bytes); Tiles: bar under the name, figures in the tooltip. `UsageBar()` uses its own ProgressBar template whose fill is the Foreground (`LowSpaceBrush`: Danger under 10 % free).
- Tests `PlacesTests.cs` (6): tab icon = sidebar icon for every Quick Access place, plain folder, drive, This PC; Favourites add/toggle/remove/clear + persisted + folders untouched; Recent remove/clear + persisted; This PC bar values vs DriveInfo in Details and Tiles (+150 % render); low-space red; DriveTimeoutMs = 0 lists all drives without blocking; every ICO frame fills its width. 298/298.

## ROUND 3i (2026-10-30): palette click-away no longer "minimises" the app

- Cause: `CommandPalette` closed itself synchronously in `Deactivated`, i.e. while Windows was moving activation to the app the user clicked; closing then left no active window (probe: "active: none") and Windows brought another app forward, so FileLens dropped back for a moment. Esc had the same effect (closing the active owned window left nothing active).
- Fix: `Deactivated` defers the close (`BeginInvoke`, Input priority) until the switch is done; `SafeClose` activates the owner first when the palette is still active (Esc, running a command).
- Test `MonitorPlacementTests.Closing_the_palette_keeps_the_app_active` (normal/maximised) via the probe's `paletteclick` scenario: SetActiveWindow inside the probe process (no foreground rights needed, nothing else touched); click away, Esc, run command → the app is active each time. Old code: click away and Esc → "none". `MainWindow.ShowPaletteForTest(created)` hook. Also fixed a race in `TagChipUiTests` (selection set while a refresh was still replacing the items). 292/292.

## ROUND 3h (2026-10-30): sync scrolling fix (PDF), popups on the app's monitor

- User report: sync scrolling "not working". Re-tested with real wheel input (CDP `Input.dispatchMouseEvent` inside WebView2, off-screen): txt/md/cs/json/csv/html/docx/xlsx synced; **PDF didn't** (Edge's PDF viewer is an `<embed>` plugin; nothing can read or set its scroll).
- Fix: Compare panes (`PreviewPane.ReportsScroll`) show PDFs page by page in the viewer (`kind=pdfpages`, `renderPdfPages` in viewer.js): page sizes from `/api/pdfpages`, each page a PNG from `/api/pdfpage?i=&w=` (Windows.Data.Pdf), lazy via IntersectionObserver, − / + / Fit width. Password-protected or damaged → `pdf-native` message → standard viewer. `PdfService` keeps the last 4 documents (≤100 MB) loaded **from a memory copy**, so files are never locked (a test renames the PDF right after Compare). Normal preview still uses Edge's viewer.
- Command palette: was placed with `SystemParameters.WorkArea` (primary monitor) when the app was maximised → opened on the primary screen. New `UI/WindowPlacement.OverOwner(window, owner, top)` positions in physical pixels on the owner's monitor (`IsZoomed` → monitor work area, else DWM extended frame bounds), at the owner's DPI, clamped to that monitor; re-placed on DpiChanged.
- Open with: was `rundll32 shell32.dll,OpenAs_RunDLL` (own process, no owner → primary screen). Now `SHOpenWithDialog(FileLens hwnd, …)`, the API Explorer uses; failure message owned by the window. **Not verified automatically**: Windows 11 shows only a minimised placeholder (`OpenWith.exe`, "Interim Dialog") to a caller that isn't the foreground app and draws the real panel only once it is activated, which a test can't do without stealing focus/injecting input. Needs a manual check.
- Tests: `CompareScrollTests` (theory over 9 file types, wheel both ways, off), `MonitorPlacementTests` via new `tests/FileLens.PlacementProbe` (WinExe, FileLens' PerMonitorV2 manifest — the test host is system-DPI aware and can't change): owner on the real secondary monitor, DWM-cloaked and never activated, maximised via WS_MAXIMIZE + bounds (ShowWindow would activate); palette/dialog/tool window/Compare × normal/maximised. Old palette code fails it (palette at (448,70) on the primary). 290/290.

## ROUND 3g (2026-10-30): Compare – sync scrolling

> Superseded in part by 3h: PDFs **do** sync now (Compare draws them page by page).

- `CompareWindow`: "Sync scrolling" checkbox in the toolbar (on by default, per window, not persisted). Side by side only; disabled in Text diff (one table, always scrolls together). Re-checking lines the right side up with the left.
- `PreviewPane.ReportsScroll` / `Scrolled` / `ScrollTo` / `RequestScrollReport`: after each navigation an injected script (`ScrollScript`) finds the page's main scroller (document, or the largest overflow element such as the viewer's `#root`; sideways-scrolling code blocks are ignored), posts `scroll:x,y` on user scrolls and skips the position the host just set (no ping-pong). Positions are absolute CSS pixels (line N stays next to line N).
- HTML with page scripts off: injected functions run but their event listeners never fire, so the pane polls `__flPos()` every 80 ms (DispatcherTimer) instead; `_scrollMoves` drops polls that raced a host scroll.
- Not synced: PDF (Edge's PDF viewer is an `<embed>` scripts can't reach), images (pan/zoom, not scroll), shell preview handlers (PowerPoint, .msg), native media.
- Test `CompareScrollTests.cs` (Markdown viewer + HTML with scripts off; both directions, off, back on).

## ROUND 3f (2026-10-30): short type names

- `Core/FileTypeNames.Short(path, isDir, shellName)`: table of common extensions → plain names (PDF, Word, Excel, PowerPoint, Text, Markdown, JSON, CSV, ZIP, JPEG, MP4, Python, TypeScript, Shortcut, Application…); "Folder" for folders; other types = Windows' name minus vendor prefixes (Microsoft/Microsoft Edge/Adobe…) and one suffix (Source File, Document, Worksheet, Presentation, File, Archive, Image), else the upper-case extension. Used by `FileItem.LoadShellInfo` (Type column + sort). Tests `FileTypeNameTests.cs`; checked against the user's Desktop/Downloads.

## ROUND 3e (2026-10-30): Tags column removed, Type column fits its values

- Tags column + `SortColumn.Tags` removed. Tags: `FileItem.Tags`/`HasTags`; chips (#tag, rounded, not hit-testable) after the name in `NameTemplate` via `FolderView.TagChips()` (DockPanel HorizontalAlignment=Left so chips follow the name and the name trims first); status bar lists the selection's tags (`MainWindow.OnSelectionChanged`); sidebar Tags section unchanged.
- `FolderView.FitTypeColumn`: Type column width = widest TypeName (FormattedText, cached per name) or header "Type ▲", + 22; on every load, grows with search batches, reset for results.
- Tests `TagChipTests.cs`. Full suite 250/250.

## ROUND 3d (2026-10-30): group by date modified (Downloads by default)

- `Core/DateGroups.cs`: Explorer buckets (In the future, Today, Yesterday, Earlier this week, Last week, Earlier this month, Last month, Earlier this year, A long time ago); week start = culture FirstDayOfWeek.
- `AppSettings.GroupByDateFolders` (default: the real Downloads known folder via SHGetKnownFolderPath FOLDERID_Downloads), `IsGroupedByDate`/`SetGroupedByDate`/`SameFolder`.
- `UI/FolderView.Groups.cs`: WPF CollectionView grouping (`DateGroupDescription`, header "Name (count)" + line, IsVirtualizingWhenGrouping). Sort: group rank first (reversed when sorted by date ascending), then the column sort (`SortItems` → `GroupRankCompare`). Details: WPF grouping. Thumbnail grid: `VirtualizingWrapPanel.GroupKey` (attached, on the ListView) → the panel splits the (group-sorted) items into runs, starts each on a new row under a 38 px heading drawn in OnRender (so headings are background for clicks), keeps virtualization (`Layout`, `Position`, `IndexAtY`, `LastIndexAtY`), and gives group-aware `IndexAbove/IndexBelow` for Up/Down/PageUp/PageDown. `SetViewMode` takes grouping off before the panel switch and re-applies after. Full suite 248/248 (incl. a 3,000-file grouped grid realizing < 200 tiles). Midnight timer regroups. Not for search results, archives, This PC.
- View menu: "Group by date modified" (per folder, persisted) — `MainWindow.GroupByDateMenuItem` / `SetGroupByDate`. `FolderView.SortBy` helper (tests).
- Full suite 247/247 (with the user's FileLens open).
- Test isolation fix: tests and a running FileLens shared `%LocalAppData%\FileLens\WebView2`, so WebView2 never became ready in tests while the user had FileLens open (3 media tests timed out). Now `PreviewPane.WebDataFolder` (settable) and `tests/FileLens.Tests/TestSetup.cs` [ModuleInitializer] points tests at `%TEMP%\FileLensTests-WebView2`. This also explains the earlier "flaky" media timeouts.
- Tests `DateGroupTests.cs` (buckets with fixed dates incl. week/month/year edges; UI: headings, order, in-group sort, header right-click = background, filter, toggle persisted, tiles, date-ascending order).

## ROUND 3c (2026-10-30): background (folder) context menu reachable in full folders

- Cause: Details rows were as wide as the list, so every right-click inside a full list hit a row (`FolderView.ItemAt` → item menu); the folder menu was only reachable below the last row.
- Fix: theme ListViewItem row border `HorizontalAlignment=Left` (row + highlight end at the last column, like Explorer; applies to all GridView lists) and `FolderView.ItemAt(source, pointInList)` treats points right of the columns as empty (uses the event position, not the live cursor; used by left/right/double click and drop target). Grid view: the 3 px tile margins already make gaps background. Right-click selection logic in `SelectForRightClick` (unchanged rules). Fallback: toolbar "…" button (`MainWindow._folderMenuButton`, UIA name "More actions for this folder") → `FolderView.ShowBackgroundMenu` → `BuildBackgroundMenu()` = host menu for an empty selection (same builder → Settings choices apply; selection untouched).
- Behaviour change to note: left-click / double-click / drop right of the columns now act on the folder (clear selection / nothing / drop into the current folder), as in Explorer.
- Full suite 242/242.
- Tests `BackgroundMenuTests.cs` (420-item folder, Details beside rows + mid-scroll + column resize, multi-select kept, Grid gaps, … button menu + hidden New type).

## ROUND 3b (2026-10-30): Windows 11-style title bar (tabs + window buttons on one row)

- `UI/MainWindow.TitleBar.cs`: WPF `WindowChrome` (CaptionHeight 40, system resize border, GlassFrameThickness 0,0,0,1 to keep the DWM shadow, UseAeroCaptionButtons=false), WindowStyle stays SingleBorderWindow → native drag, edge/corner resize, Aero Snap, Win+arrows, Alt+Space, Alt+F4, double-click maximise, system menu. Own caption buttons (46×40, Fluent glyphs, red close hover, UIA names, Maximize/Restore name+glyph follow state). Snap Layouts: HwndSource hook answers WM_NCHITTEST over the max button with HTMAXBUTTON and handles WM_NCMOUSEMOVE/NCMOUSELEAVE (hover, TrackMouseEvent TME_NONCLIENT) and WM_NCLBUTTONDOWN/UP (click → SystemCommands.Maximize/Restore). Maximised: `_frame.Padding = MaximizedInset()` (SM_CXSIZEFRAME + SM_CXPADDEDBORDER via GetSystemMetricsForDpi at GetDpiForWindow; recomputed on StateChanged/DpiChanged). Win11: DWMWA_WINDOW_CORNER_PREFERENCE=round; Win10: 1 px border drawn while not maximised. `TabBarPanel`: tabs scroll, + right after the last tab, overflow "All tabs" list, 48 px always kept as drag area. Preview full screen removes the chrome and restores it after (`MainWindow.Media.cs`).
- Tabs restyled (active = Bg1, joins the address row; inactive transparent with hover; 8 px top corners; UIA name "Tab: …"); active tab scrolled into view after layout.
- Full suite 239/239 (one run had `CustomActionTests.Runs_without_a_shell…` fail under load; passed alone ×4 and in the next full run).
- Tests `TitleBarTests.cs` (WM_NCHITTEST at real points: HTMAXBUTTON/HTCAPTION/HTCLIENT/edges/corners; NC mouse messages; overflow). Not verifiable without the real desktop: the Snap Layouts flyout itself, real maximise on a monitor, moving between monitors with different DPI → user to confirm.

## ROUND 3 (2026-10-30): taskbar icon, sidebar order, IDE integration, context-menu settings — COMPLETE (taskbar fix awaits user confirmation)

Brief (user, 2026-10-30): (1) taskbar icon wrong until the user clicks/minimises; (2) sidebar order Quick access → Favourites → Recent; (3) "Open in IDE" for folders (VS Code, IntelliJ, other detected, custom exe + args), only enabled+configured shown; (4) Settings "Context menu" section: IDE list (enable, add/edit/remove) + checkbox per New-menu file type (visibility only; defaults unchanged; immediate; persisted); (5) paths with spaces/special chars, no duplicate entries, no regressions.

Plan / state (done; full suite 236/236 pass; real-PC detection found VS Code + IntelliJ IDEA 2026.1):
- [x] T1 taskbar icon: cause = the taskbar's WM_GETICON times out while the UI thread is busy right after the window appears, then it falls back to the window-class icon, which WPF leaves empty. Measured with a temporary probe (cross-thread SendMessageTimeout WM_GETICON during off-screen start-up): replies took up to 597 ms (warm, small folder). Fix: `AppIcon.ApplyToHwnd` (GCLP_HICON/GCLP_HICONSM + WM_SETICON at the window's DPI, handles kept for the process) from SourceInitialized in MainWindow and ToolWindow. Test `Main_window_class_carries_the_app_icon_for_the_taskbar`. The real taskbar can't be watched without driving the desktop → user to confirm.
- [x] T2 sidebar order in `MainWindow.RebuildSidebar`: Quick access, Favourites, Recent (+Tags), This PC. Accessor `SidebarSections`.
- [x] T3 `Core/IdeIntegration.cs` (IdeEntry, IdeCatalog: detection of VS Code/Insiders/VSCodium/Cursor/Windsurf/Zed, JetBrains + Android Studio via product-info.json (newest per productCode; Program Files\JetBrains, Program Files\Android, LocalAppData\Programs, old Toolbox apps), Visual Studio (devenv; folder "18" = 2026), Sublime; PATH code.cmd → Code.exe; `Quote` = CommandLineToArgvW rules; `Problem` refuses .cmd/.bat with cmd metacharacters; launch without shell, CreateNoWindow). `AppSettings.Ides`. UI `MainWindow.Ide.cs` (one IDE → "Open in X", several → "Open in IDE" submenu) on folder selection, empty area, sidebar places; palette "Open in X". Detection runs in the background at start (`IdeCatalog.StartDetection`); `SetDetectedForTest` for tests.
- [x] T4 `UI/SettingsWindow.cs` (moved out of CommandPalette.cs): tabs General / Context menu (reorganised into 8 pages in Round 6). IDE list (tick, Add/Edit/Remove custom, Detect again). New-menu list: templates (reuses `FileTemplate.Enabled` in templates.json; only written if something changed) + Windows types (`AppSettings.HiddenNewTypes`). `TrySave` for tests; `OpenSettings` calls `ReloadTemplates()` → applies to the next menu.
- Tests: `tests/FileLens.Tests/ContextMenuTests.cs` (IdeIntegrationTests, ContextMenuUiTests). README updated.
- On this PC: VS Code `C:\Program Files\Microsoft VS Code\Code.exe`, IntelliJ `C:\Program Files\JetBrains\IntelliJ IDEA 2026.1\bin\idea64.exe` (product-info.json present).

## ROUND 2 (2026-10-29): bug fixes and UI brief — COMPLETE (report: `docs/ROUND2_REPORT.md`)

Brief: logo/icon (T1), LAN sharing fix + persistent sessions + tray (T2), MKV crash (T3), search bar gap + recursive search (T4), thumbnail grid (T5), central diagnostics (T6). Final report goes to `docs/ROUND2_REPORT.md`.

| Task | Status | Notes |
|---|---|---|
| T3 MKV crash | **Fixed + tested** | Root cause: `PreviewServer` sent whole files (no Range) → WebView2 in-proc OOM `0xE0000008` (WER events showed the user's crashes, same code/offset; reproduced with a 3.7 GB MKV in scratchpad\bigmedia). Now 206 chunks of 4 MB, HEAD has no body. Also: 0×0 video (MPEG-4 Part 2) falls back to MF; MF open timeout 15 s; empty-file message; "Open in default player" button; stale `media-unsupported` messages carry the src. Tests in `MediaUiTests` (+ `Fixtures/*.mkv`) and `DiagnosticsTests`. |
| T6 Diagnostics | **Done** | `Core/Diagnostics.cs` (error.log rolling 2 MB, crashes\crash-*.txt, token redaction); App hooks AppDomain/TaskScheduler/Dispatcher. |
| T2 Sharing | **Done + tested** (cross-device unverified: this PC's network is Public + Intune `Mdm\PublicProfile\AllowLocalPolicyMerge=0`) | Root causes: link used first adapter = WSL vEthernet 172.20.192.1; random port; no firewall rule; window close stopped share. Now `Core/Sharing/ShareHost.cs` (ShareHost.Current, port 8765+, `/share/<token>/`, sessions w/ `Native.ItemId` identity + `PathOfItemId` after moves, shares.json with DPAPI token, Interrupted→ResumeAsync validates, expiry timer, listener only while needed, LAN bind only while a LAN share is active), `ShareNetwork.cs` (adapter ranking, `ShareFirewall.Check` incl. MDM/GP AllowLocalPolicyMerge, elevated netsh rule private/domain+localsubnet+program+port). UI: `ShareWindow` (existing-session view, Extend/Stop/Resume, address picker, firewall panel), `SharesWindow` (Tools → Active shares), `MainWindow.Sharing.cs` (close → keep in background with tray / stop and exit). Opt-in LAN test: `FL_LAN_CHECK=1` (passed: http://192.168.0.226:8765/share/…). |
| T1 Logo | **Done + verified** (release publish in scratchpad: exe icon matches FileLens.ico pixel for pixel) | `tools/LogoGen` → `src/FileLens/Assets/FileLens.{svg,ico}` + PNG 16–1024. ApplicationIcon in csproj, `UI/AppIcon.cs` (window/tray/About), Tools → About FileLens. |
| T4 Search | **Done + tested** | Recursive search already existed (Enter) but was undiscoverable. New `UI/MainWindow.Search.cs`: unified field (borderless TextBox template inside one Border, icon/hint aligned), clear/stop button, scope switch (`AppSettings.SearchScope`: Subfolders default / CurrentFolder), Ctrl+Enter → new tab, status hint. Tests `SearchUiTests` (brief's D:\Projects example, deep file, folder match, open location, scope, cancel + responsiveness). NOTE: one early test run opened a temp README.md via the shell (my test bug, fixed). |
| T5 Thumbnail grid | **Done + tested** | `FolderView.Tiles.cs` (ViewMode, tile template/style, grid keys, Ctrl+wheel), `VirtualizingWrapPanel.cs` (touch InternalChildren before ItemContainerGenerator!), `ThumbnailImage.cs`, `Core/Media/ThumbnailService.cs` (LRU 192 MB, 3 STA workers LIFO, FFmpeg frame disk cache), `MainWindow.View.cs` (View button, Ctrl+Shift+1–4/6, `AppSettings.ViewTileSize`). Tests `ThumbnailGridTests`. |
| Grid icons upside down / boxed (user screenshots, follow-up) | **Fixed + tested** | `Core/Media/ShellThumbnails.cs`: shell bitmaps come back top-down or bottom-up unpredictably and the header lies → read with `GetDIBits` (negative height = always top-down). Some folder previews are straight alpha (white square) → detect (colour > alpha) and use `Bgra32`. Flattened folder previews with opaque corners (black square) → refetch with `SIIGBF_ICONONLY`. Test `ImageServiceTests.Shell_thumbnails_and_icons_are_never_upside_down`; user's `Desktop\Ticket` rendered correctly at 160/48 px (read-only, off-screen). Cached thumbnails clear on app restart. |
| Close with shares | **Done + tested** | `SharingLifecycleUiTests` (hooks `CloseChoiceForTest`, `NoTrayForTest`). |
| Remaining (optional) | — | Separate search-results window; Explorer "List" view; cross-device share test on a Private network. |

Round 2 summary (2026-10-29, history): **Round 1 and Round 2 COMPLETE, plus the grid-icon follow-up.** 218 tests passed then (two media UI tests timed out once under full-suite load and passed on re-run). Release publish verified in the scratchpad (203 MB, all native deps present, exe icon correct). Reports: `docs/IMPLEMENTATION_REPORT.md` (Round 1), `docs/ROUND2_REPORT.md` (Round 2). README updated. Opt-in tests: `FL_MEDIA` (media sweep), `FL_LAN_CHECK=1` (LAN share). Remaining work is optional: see the "Remaining (optional)" row above, plus a hands-on GUI pass, git init and a real-FFmpeg integration test. The phase tables below are Round 1 history.

## How to build and test

```powershell
# Run these commands from this checkout's project root.
dotnet build src\Fyltrix\Fyltrix.csproj -p:Platform=x64
dotnet test tests\Fyltrix.Tests\Fyltrix.Tests.csproj -p:Platform=x64     # 354 tests, all passing at last run
powershell -ExecutionPolicy Bypass -File .\publish.ps1                     # release build to artifacts\Fyltrix
```

- `tests/Fyltrix.PlacementProbe` (WinExe, FileLens' PerMonitorV2 manifest; built automatically by the test project) is started by `MonitorPlacementTests` (popups on the app's monitor, palette focus). It also has:
  - `Fyltrix.PlacementProbe bench <dataDir> <out.json>` — the resource benchmark (build with `-c Release`; `BENCH_PREVIEW=0` starts with the preview pane off; `BENCH_CYCLES=n` tab cycles). Data set is created once in `<dataDir>\data`.
  - `Fyltrix.PlacementProbe render Dark|Light|System <folder> <out.png>` — the main window in a theme (themes are chosen at process start).

- Local Git checkpoint `6952c6d` records the pre-migration checkout. No remotes were added or changed. The full migration report lists external backups.
- **UI testing rule (from the user):** never drive the real desktop (no SendKeys, mouse or focus stealing; the user may be in meetings). Use the in-process tests: the xUnit `[Collection("UI")]` pattern in `tests/Fyltrix.Tests/StaTests.cs`, with `Sta.Run`, `Sta.ShowOffscreen`, `Sta.Render` (WPF to PNG) and `PreviewUiTests.Host` (WebView2: `Eval`, `Capture`). Point `AppSettings.Folder` at a temp dir. Screenshots go to `%TEMP%\FileLensTests-shots`.
- Tests must not touch the real Recycle Bin, the real clipboard, or bind sockets to all interfaces (that can trigger a firewall prompt).
- Tool quirk: the PowerShell tool sometimes refuses commands whose text contains a quoted backslash (it misreads them as Remove-Item on a system path). Use the Edit tool, or write a .ps1 to the scratchpad and run it. Some UI source files contain icon glyphs as literal private-use characters, not `\u` escapes, so exact-text edits that include glyphs can fail; match around them.

## Architecture (as extended)

- `src/Fyltrix/Core/` — logic, no UI:
  - `Archives/` — `ArchiveService` (list/extract/create with Zip Slip, link, junction and bomb protection; partial files; conflicts; password), `ArchiveFormats`, `ArchiveBrowser` (virtual paths `C:\x.zip\inner`, listing cache, per-process extraction cache in `%LocalAppData%\FileLens\ArchiveCache\<pid>`, MOTW propagation via `ZoneInfo`), `SystemTar` (Windows tar.exe: 7z and AES-ZIP creation; extraction fallback for streamed encrypted ZIPs).
  - `Templates/FileTemplates.cs` — New-menu templates (built-in, custom in `%AppData%\FileLens\templates.json`, plus Windows ShellNew discovery). Office templates in `src/Fyltrix/Templates/blank.*` (generated and validated by `tools/OfficeTemplates`).
  - `Media/` — `ShellProperties`, `ShellThumbnails` (GetDIBits top-down, straight-alpha detection, folder icon fallback), `ThumbnailService` (LRU 192 MB, 3 STA workers, FFmpeg frame disk cache in `%LocalAppData%\FileLens\Thumbs`), `Subtitles`.
  - `Diagnostics.cs` — `error.log` (rolls at 2 MB), `crashes\`, share-token redaction; hooked in `App.cs`.
  - `Imaging/ImageService.cs` — WIC decode with EXIF orientation, downscaled decode, transforms, encoders (WebP through SkiaSharp), EXIF copy.
  - `Pdf/PdfService.cs` — PDFsharp page operations, `Compose`, `ImagesToPdf`; `RenderPage` via Windows.Data.Pdf.
  - `Conversion/Ffmpeg.cs` — locate, presets, arguments, progress, convert (never downloads FFmpeg).
  - `Tools/` — `BatchRename`, `DuplicateFinder`, `FileHasher`, `FolderAnalyzer` (+ treemap), `SearchCriteria`/`SearchMatcher`, `TagStore`, `FolderSync` (+ Baseline).
  - `Automation/AutomationEngine.cs` — rules, store (`automation.json`, `automation.log`), engine.
  - `Sharing/ShareHost.cs` (was `ShareServer.cs`) — persistent token-protected read-only share sessions (port 8765+, `shares.json` with DPAPI tokens, never auto-reactivated); `Sharing/ShareNetwork.cs` — LAN address ranking and read-only firewall/MDM policy check.
  - `Fuzzy.cs`, `OperationProgress.cs`.
- `src/Fyltrix/Preview/` — `PreviewServer` (off-UI-thread, deferral, dispose-safe), `PreviewApi` (`/api/{archive|props|thumb|image}`), `NativeMediaPlayer`, `PreviewPane` (viewer messages, fullscreen).
- `src/Fyltrix/Viewer/viewer.js` — archive listing, image viewer (zoom/pan/rotate/info), animated image player (ImageDecoder), audio card + waveform, video with speed + subtitles, native fallback message.
- `src/Fyltrix/UI/` — `MainWindow` partials: `.Archives`, `.New`, `.Media`, `.Tools`, `.Palette`, `.Automation`, `.Clipboard`. Windows and dialogs: `JobWindow`, `Dialogs` (`DialogWindow`, `ToolWindow`), `ArchiveDialogs`, `TemplatesWindow`, `ImageToolsWindow`, `BatchRenameWindow`, `DuplicatesWindow`, `FolderSizeWindow`, `SearchDialog`, `ChecksumWindow` (+ `TagsDialog`), `PdfToolsWindow` (+ `PdfMergeDialog`), `ConvertWindow`, `FolderCompareWindow`, `CommandPalette` (+ `SettingsWindow`), `AutomationWindow` (+ `RuleEditor`), `ShareWindow`, `SharesWindow`, `CustomActionsWindow`. Round 2 partials: `MainWindow.Sharing` (tray, close-with-shares), `.Search` (unified search box, scope), `.View` (view modes); `FolderView.Tiles`, `VirtualizingWrapPanel`, `ThumbnailImage`, `AppIcon`. Theme snippets cover ComboBox, CheckBox, RadioButton, ProgressBar, Slider, ListBox, PasswordBox, TabControl and submenus.
- `FolderView`: archive mode (`IsArchive`, `CanModify`), `StartSearch(SearchCriteria,label)`, `ShowResults`, colour-label dot, tag chips after the name (the Tags column was removed in 3e).
- `AppSettings` additions: `OpenArchivesAsFolders`, `ArchiveMaxTotalGB`, `ArchiveMaxRatio`, `ArchivePreviewMaxMB`, `SavedSearches`, `RecentFolders`, `FfmpegPath`, `AutomationEnabled`; `AppSettings.Folder` is settable (tests).
- **Added since Round 3** (details in each round's section):
  - Core: `IdeIntegration.cs` (IDE detection/launch), `DateGroups.cs` (date headings), `FileTypeNames.cs` (short type names); `ShellInfo` caches locked + bounded; `PdfService.PageSizes` + memory-copy document cache; `AppSettings`: IDEs, hidden New types, group-by-date folders, per-folder views (`FolderViews`, `ViewKey`, `ViewFor`), theme/appearance/navigation/sidebar/view/menu/toolbar/search settings (Round 6).
  - UI: `MainWindow.TitleBar` (title bar, Snap Layouts hook), `.Ide`, `.Places` (Favourites/Recent, sidebar sections), `.Customize` (`ContextMenuActions` + `FilterMenu`, configurable toolbar), `FolderView.Groups`, `LocationIcons` (one icon per place), `WindowPlacement` (physical-pixel placement on the owner's monitor), `SettingsWindow` (8 pages, `SettingsHost`), `Theme` (dark + light palettes, `Theme.Use`).
  - Preview: `PreviewApi` `/api/pdfpages`, `/api/pdfpage`; `PreviewPane` scroll sync (`ReportsScroll`, `Scrolled`, `ScrollTo`), engine started on visibility / `ReleaseEngine`, native player and WinForms host made on first use; viewer libraries loaded on demand (`need()` in viewer.js), `renderPdfPages`, light-theme CSS.
  - App: `App.Main` installs `DispatcherSynchronizationContext` before building the window; settings load before `Theme.Apply`.
- Packages: SharpCompress 1.0.0, SkiaSharp 3.119.1 (+ NativeAssets.Win32), PDFsharp 6.2.4, QRCoder 1.6.0. TFM `net8.0-windows10.0.19041.0` (min 10.0.17763) for Windows.Data.Pdf.

## Phase status

| Phase | Item | Status |
|---|---|---|
| 0 | Audit, baseline build | Done (baseline built clean; no tests existed) |
| 1 | Archives: extract/create/browse/preview | Done and tested (ZIP, TAR(.gz/.bz2/.xz), GZ, 7z read+create via tar, AES/ZipCrypto ZIP) |
| 1 | New menu + templates + Office docs + ShellNew + native icons | Done and tested (Office files open in the Office preview handlers) |
| 1 | GIF playback | Already worked in WebView2; frame controls added in Phase 2 |
| 2 | Video/audio (WebView2 + native MF fallback), metadata, subtitles, waveform | Done and tested |
| 2 | Image viewer, TIFF/HEIC/RAW rendition, image editor | Done and tested |
| 3 | Batch rename, duplicates, folder sizes, advanced search + saved filters, checksums, tags/labels, recents | Done and tested |
| 4 | PDF utilities | Done and tested |
| 4 | Image batch conversion, FFmpeg audio/video conversion | Done. Image conversion tested end to end; FFmpeg arguments, parsing and error path tested; **real FFmpeg conversion unverified (not installed)** |
| 4 | Folder compare and sync | Done and tested |
| 4 | Command palette (Ctrl+Shift+P) + Settings window | Done and tested |
| 5 | Automation engine (opt-in) | Done and tested |
| 5 | Local sharing (localhost default, LAN opt-in, token, expiry, QR) | Done and tested (LAN binding not auto-tested, to avoid firewall prompts) |
| 5 | Clipboard history, disabled toolbar buttons where not applicable, live recents, drive cache | Done (clipboard history not auto-tested) |
| 5 | Custom actions (user context-menu commands) | Done and tested (`Core/CustomActions.cs`, `UI/CustomActionsWindow.cs`) |
| 6 | Final verification, publish check, docs | Done (`docs/IMPLEMENTATION_REPORT.md`, README) |

## Next steps (in order)

Release 0.1.8 is published as latest, its six public assets match the verified draft, and public-feed pinned verification passed. The owner should install the published Setup to refresh Start Menu shortcuts, unpin/re-pin old taskbar entries, and check launch/grouping plus preserved settings and normal file operations. Confirm Settings reports 0.1.8 as current. Real taskbar/pin acceptance is still pending. Independent off-device signing backup remains owner-controlled. Never replace release assets or move existing tags to include documentation. Never commit, push, merge, tag, publish or create branches; the owner handles Git operations and development uses master exclusively.

Waiting on the user (can't be verified without driving the real desktop):
1. Taskbar icon shows correctly right after start (Round 3).
2. Title bar: Snap Layouts flyout on hover over Maximize, real maximise edges, moving between monitors (Round 3b).
3. Open with… opens over Fyltrix on the secondary monitor (Round 3h; Windows 11 only draws the dialog for the foreground app).
4. Paste a fresh Snipping Tool screenshot using Paste and Ctrl+V (Round 7). Automated tests use an isolated clipboard and cover image formats, pixels, filenames and notifications.

Optional, only if the user asks: an Explorer-style "List" view (the user's per-folder-view brief mentioned List; Fyltrix has Details + 4 icon sizes); live theme switching (now applies at the next start); a separate search-results window; a cross-device share test on a Private network (needs IT to allow it on this PC: Intune ignores local firewall rules on the Public profile); an in-app "Open with" picker (fully testable, but can't set Windows' "Always use this app").

Done (kept for history):
1. Custom actions: `AppSettings.CustomActions` (name, program, arguments with {path}/{paths}/{folder}/{name}, extensions filter, folders yes/no), an "Actions" submenu in the item context menu, a manage dialog (Tools menu), and palette entries. Confirm when saving an action. Run with `ProcessStartInfo` (no shell). Add tests.
2. Phase 6: full test run; `publish.ps1` release build; check the publish folder has libSkiaSharp.dll, the WebView2 loader, and that the app starts (`FileLens.exe --version` isn't supported, so verify by file presence; don't launch the GUI on the user's desktop without asking); write `docs/IMPLEMENTATION_REPORT.md` (audit matrix, completion matrix, dependencies + licences, supported formats, configuration, known limitations, future recommendations); update README (features, keyboard, where things live).

## Known limitations (for the final report)

- Encrypted archive creation: AES-256 ZIP only, through Windows tar.exe (the password goes on tar's command line). 7z creation needs a tar.exe with the 7zip writer (probed at runtime). RAR is extract-only.
- SharpCompress can't decrypt streamed encrypted ZIP entries; these fall back to tar.exe staging (size limit checked from the central directory).
- Folder sizes count hard links per link. Tags don't follow moves made outside Fyltrix ("Clean up tags of missing files" exists). Tags aren't copied with copies.
- FLV usually can't play: Media Foundation has no FLV source. HEVC/AV1 depend on the installed Windows video extensions.
- PDF: new files from encrypted PDFs are saved unencrypted; any edit invalidates signatures (the UI warns); some bookmarks pointing at removed pages are dropped.
- Automation runs only while Fyltrix is open. Sharing is plain HTTP (the warning is shown); stopping happens on window close or expiry.
- WebView2 must be installed (it ships with Edge on Windows 10/11). The preview engine starts when a preview pane is shown and is released 30 s after the pane is hidden, so showing it again then takes ~1 s.
- The theme (Dark/Light/System) applies at the next start. Fyltrix is a single-colour-scheme app until then.
- Compare shows PDFs page by page as images (so both sides scroll together); text in them can't be selected there. Images, PowerPoint and video don't sync.
- Per-folder views and tags follow renames made in Fyltrix; folders moved or renamed elsewhere get the default view (stale entries are pruned when there are more than 5 000).
- Search stops at 100 000 results (a guard against runaway whole-drive searches; the status bar says so).
- "Open with…" placement depends on Windows (SHOpenWithDialog with Fyltrix as owner); not covered by an automated test.
- No search history is kept, so there is nothing to clear (Settings says so).
