# Fyltrix — Your Files. Your Rules.

<div align="center">

<img src="src/Fyltrix/Assets/Fyltrix-256.png" alt="Fyltrix Logo" width="120" />

# Fyltrix

**Your Files. Your Rules.**

_A modern, powerful, and highly customizable Windows file manager that goes beyond traditional File Explorer._

[![Latest Release](https://img.shields.io/github/v/release/imamulkadir/Fyltrix?style=for-the-badge&label=Version)](https://github.com/imamulkadir/Fyltrix/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/imamulkadir/Fyltrix/total?style=for-the-badge&label=Downloads)](https://github.com/imamulkadir/Fyltrix/releases)
[![GitHub Stars](https://img.shields.io/github/stars/imamulkadir/Fyltrix?style=for-the-badge&logo=github&label=Stars)](https://github.com/imamulkadir/Fyltrix/stargazers)

[![License](https://img.shields.io/github/license/imamulkadir/Fyltrix?style=flat-square)](LICENSE)
[![GitHub Issues](https://img.shields.io/github/issues/imamulkadir/Fyltrix?style=flat-square)](https://github.com/imamulkadir/Fyltrix/issues)
[![Platform](https://img.shields.io/badge/Platform-Windows_10_%7C_11-0078D4?logo=windows)](https://github.com/imamulkadir/Fyltrix)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet)](https://dotnet.microsoft.com/)

**[Download Latest Release](https://github.com/imamulkadir/Fyltrix/releases/latest)** · **[Tour in Pictures](#a-tour-in-pictures)** · **[Features](#features)** · **[Shortcuts](#keyboard-shortcuts)** · **[Build from Source](#build-from-source)** · **[Report a Bug](https://github.com/imamulkadir/Fyltrix/issues)**

</div>

---

## Meet Fyltrix

<img src="docs/screenshots/Fyltrix-Thumbnail-1920x1080.png" alt="Fyltrix: Your Files. Your Rules." style="border:4px solid white; border-radius:10px;"/>

Windows File Explorer gets the job done. **Fyltrix is built for everything beyond that.**

Fyltrix is an open-source Windows file manager designed for people who want more control over their files, folders, drives, and workflows.

It brings together multi-tab navigation, rich file previews, advanced searching, file comparison, batch operations, integrated development tools, automation, and extensive personalization in a single desktop application.

Built with **C#, WPF, and .NET 10**, Fyltrix aims to provide a fast, responsive, native Windows experience without unnecessary complexity.

Whether you're a developer, power user, content creator, or simply someone who wants a better file manager, Fyltrix gives you the tools to work your way.

### Why Fyltrix?

- **More than browsing** — Preview, compare, edit, convert, organize, and share files.
- **Built around you** — Customize navigation, toolbar actions, context menus, folder views, and workspace preferences.
- **Developer-friendly** — IDE integration, syntax highlighting, advanced search, command palette, and scripting support.
- **Powerful file operations** — Batch rename, duplicate detection, folder comparison, archive management, and undo support.
- **Native Windows experience** — Modern tabs, familiar interactions, multi-monitor support, and keyboard shortcuts.
- **Privacy-conscious** — Local-first file management, with optional network sharing and automation.

---

## A Tour in Pictures

Real Fyltrix windows with sample files. Jump to what interests you:

**[Main window](#main-window)** · **[Two folders side by side](#two-folders-side-by-side)** · **[Tabs and windows](#tabs-and-windows)** · **[Views](#views)** · **[Previews](#previews)** · **[Compare](#compare)** · **[Right-click menu](#your-own-right-click-menu)** · **[Shortcuts](#your-own-shortcuts)** · **[Appearance](#appearance)** · **[Toolbar and sidebar](#toolbar-and-sidebar)** · **[Search and commands](#search-and-commands)** · **[Archives](#archives)** · **[Tools](#tools)** · **[Automation](#automation-rules)** · **[Sharing](#sharing-on-your-network)** · **[Default file manager](#default-file-manager)**

### Main Window

Tabs, a clickable address bar, a compact toolbar, favourites, color tags, and your drives with the space left on them.

![The Fyltrix main window: three folder tabs, the sidebar with favourites, tags and drives, and a file list with folder icons and tags](docs/screenshots/main-window.png)

### Two Folders Side by Side

Press `Ctrl + Shift + D` to see two folders in one tab. Drag files across, and press `F6` to go to the other side. Each side has its own folder, view, and history.

![Two folders side by side in one tab: pictures on one side, a travel folder on the other](docs/screenshots/dual-pane.png)

### Tabs and Windows

- Drag tabs to reorder them, pin the ones you use every day, and reopen a closed one with `Ctrl + Shift + T`.
- Drag a tab out of the row to give it a window of its own. The window follows the mouse and stays where you let go.
- Drag a tab onto the tabs of another Fyltrix window to move it there.
- Your tabs come back the next time you start Fyltrix, if you like.

### Views

Details, or icons in four sizes with thumbnails of your pictures. Each folder can remember its own view and sorting. Hold `Ctrl` and turn the mouse wheel to change the size.

![A folder of pictures with large icons](docs/screenshots/file-views.png)

### Previews

Press `Ctrl + P` for the preview pane beside the file list, or `Space` for a larger Quick View window.

![The preview pane showing a Markdown file with a table, a checklist and highlighted code](docs/screenshots/preview.png)

PDF files with their comments, code, tables, JSON, pictures, archives, Office documents, audio, video, and [many more](#rich-file-previews):

![Six previews: a PDF, a code file, a table, a JSON file, a picture and an archive](docs/screenshots/previews.png)

### Compare

Select two files and press `Ctrl + D`.

**PDF files**, with the comments of both in a sidebar. Click a comment to go to its place on the page.

![Two versions of a PDF side by side, with their comments in a sidebar](docs/screenshots/compare-pdf.png)

**Text and code**, with every change marked. Show only the changes, or ignore spaces.

![Two versions of a code file with the changed lines and words marked](docs/screenshots/compare-text.png)

**Pictures**, and also Word documents, spreadsheets, audio, and video.

![Two pictures side by side, each with its own zoom](docs/screenshots/compare-images.png)

**Folders.** See what is new, changed, or missing, then bring both sides up to date. Nothing is copied before you have seen the plan.

![Two folders compared: which files are newer, missing or the same, and what would be copied](docs/screenshots/compare-folders.png)

### Your Own Right-Click Menu

Cut, Copy, Rename, and Delete are icons at the top. Less used commands are in submenus, such as **Open in** with File Explorer, Command Prompt, PowerShell, and your code editors.

![The right-click menu of a folder with the Open in submenu](docs/screenshots/context-menu.png)

Choose which commands are in the menu, which code editors it offers, and add **actions of your own** that start any program with the selected files.

![Settings, Context menu: a checkbox for each command](docs/screenshots/settings-context-menu.png)

### Your Own Shortcuts

Give any command the keys you like. The shortcuts you know from Windows, such as `Ctrl + C` and `F2`, always stay as they are. See [all default shortcuts](#keyboard-shortcuts).

![Settings, Shortcuts: commands with their keys](docs/screenshots/settings-shortcuts.png)

### Appearance

**Theme and color.** Light, dark, or the same as Windows, each in blue, green, or amber.

![The Fyltrix window in six looks: dark and light, each in blue, green and amber](docs/screenshots/themes.png)

**Folder icons.** Folders named Music, Invoices, or Travel get a fitting icon by themselves. Choose one of five styles, or the icons of Windows.

![The same folders in five icon styles and with the icons of Windows](docs/screenshots/folder-icons.png)

Right-click a folder and choose **Folder icon** to pick another one:

<img src="docs/screenshots/folder-icon-menu.png" alt="The Folder icon submenu with all icons to choose from" width="260" />

**Drives in the sidebar.** Six looks:

![Six looks for the drives: Details, Simple, Filled row, Cards, Ring and Large ring](docs/screenshots/drive-looks.png)

**Sizes.** Compact, medium, or large rows and bars, and small, normal, or large text.

![The window with compact, medium and large rows](docs/screenshots/row-sizes.png)

**All of it on one page**, with a small picture of each choice. You see the result right away.

![Settings, Appearance: theme, color and sizes as cards](docs/screenshots/settings-appearance.png)

![Settings, Appearance, further down: folder icons and drives as cards](docs/screenshots/settings-appearance-more.png)

### Toolbar and Sidebar

Choose the buttons on the toolbar, and add any other command as a button.

![Settings, Toolbar: the buttons to show, and more commands to add](docs/screenshots/settings-toolbar.png)

Choose the sidebar's icons, places, and sections, or fold it to a narrow bar of icons. Drag your favourites into the order you like, or sort them by name.

![Settings, Sidebar: three kinds of icons, full width or icons only, and the sections to show](docs/screenshots/settings-sidebar.png)

### Search and Commands

Type in the search box to find files by name. **Advanced search** (`Ctrl + Shift + F`) also looks for type, size, date, tag, and text inside files, and saves your filters.

<img src="docs/screenshots/advanced-search.png" alt="Advanced search with fields for name, type, size, dates, text and tag" width="560" />

The **command palette** (`Ctrl + Shift + P`) finds every command, and your folders, too.

<img src="docs/screenshots/command-palette.png" alt="The command palette with the commands found for the typed word" width="640" />

### Archives

Open ZIP, 7z, RAR, and TAR files like folders. Preview what is inside, or drag it out.

![Inside a ZIP file, shown like a folder](docs/screenshots/archive.png)

### Tools

**Batch rename** shows every new name before anything changes.

![Batch rename with a pattern, and the old and new name of each file](docs/screenshots/batch-rename.png)

**Find duplicate files** by their contents, not only by name.

![Duplicate files in groups, with the copies to delete already marked](docs/screenshots/duplicates.png)

**Folder sizes** show what takes up the space.

![Folder sizes as a list and as a map of colored areas](docs/screenshots/folder-sizes.png)

**Edit pictures:** crop, resize, rotate, and save in another format.

![A picture with the tools to rotate, flip, crop, resize and save it](docs/screenshots/image-tools.png)

**PDF pages:** reorder, rotate, remove, split, and merge the pages of PDF files. Right-click a PDF and choose **Tools → PDF tools…**; with several PDFs selected, choose **Merge**. The result is a new file, and the original stays as it is. The text inside a PDF can't be edited.

![The pages of a PDF with the buttons to move, rotate, remove, extract and split them](docs/screenshots/pdf-tools.png)

There is also file conversion for pictures, audio, and video, checksums, templates for new files, and a [download manager](docs/WEB_FOLDERS.md) with an optional [browser add-on](docs/BROWSER_ADD_ON.md).

### Automation Rules

Let Fyltrix move, rename, convert, or unpack new files for you. A dry run shows what a rule would do. Automation is off until you turn it on.

![Three automation rules: sort invoices, pictures to WebP, unpack downloads](docs/screenshots/automation.png)

### Sharing on Your Network

Share a file or folder with a link or QR code that ends by itself. Without your choice, only this PC can open it.

<img src="docs/screenshots/sharing.png" alt="A shared file with its link, QR code and the time left" width="480" />

### Default File Manager

If you like, folders from the desktop and other programs open in Fyltrix, and "Show in folder" in your browser selects the file. File Explorer stays available. See [details and limits](docs/DEFAULT_FILE_MANAGER.md).

![Settings, Navigation: tabs at the start, and Fyltrix as the default file manager](docs/screenshots/settings-navigation.png)

---

## Features

### Modern File Navigation

Move through your files faster with a familiar, flexible interface.

- Multi-tab browsing: create, duplicate, pin, switch, reopen, and close tabs; close other tabs from the tab menu. Closing the last tab closes Fyltrix.
- Two folders side by side in one tab (`Ctrl + Shift + D`); `F6` goes to the other side.
- Drag a tab out for a window of its own, or onto the tabs of another Fyltrix window to move it there.
- Right-aligned tab close buttons, middle-click closing, long-name tooltips, and an overflow tab list.
- Switch tabs by hovering them during a file drag. Drag tabs to reorder them.
- Windows 11-style integrated title bar.
- Back, Forward, Up, and address-bar navigation.
- Quick Access, Favourites, and Recent locations.
- Open servers that list their files as a web page as folders: browse, play videos without a download, and download files or whole folders, four at a time, with pause and resume ([details](docs/WEB_FOLDERS.md)).
- Take over downloads from Chrome, Edge and Brave with a browser add-on ([details](docs/BROWSER_ADD_ON.md)).
- Independent view preferences for individual folders.
- Details, thumbnail, and icon-based layouts.
- Remember previously opened tabs and application state.
- Drive capacity and usage information under This PC and in the sidebar, kept current after file operations, drive changes and a once-a-minute check.
- Support for multiple monitors and per-monitor display scaling.
- Remember window geometry and sidebar/preview pane sizes; resize panes to fit your workspace.
- Open native Properties, Open with, Command Prompt, PowerShell, or the current location in Windows File Explorer.
- Collapse the sidebar to a bar of icons to give files more room; the open folder stays marked.
- Drag Favourites into the order you like or sort them by name, manage Recent entries, and show or hide sidebar sections and Quick Access places.
- Group Details and thumbnail views by modification date; Downloads uses date groups by default.
- Choose 48, 96, 160, or 256-pixel thumbnails, with per-folder sorting and view memory.
- Thumbnail views use sharp vector placeholders, prioritize visible items over prefetch, and reuse larger cached images when reducing icon size. Obsolete requests are cancelled when tiles, views or tabs change; file changes invalidate their cached entries. List/Details rows load compact image thumbnails asynchronously; PDFs and videos show the icon of the program that opens them, and other files and folders their file-type icons.

### Powerful File Operations

Manage files without constantly switching between different tools.

- Cut, copy, paste, rename, move, and delete files.
- Windows 11-style context menus: a row of Cut, Copy, Paste, Rename and Delete icons at the top (Paste only on a folder's background, and only when there is something to paste); Shift+click Delete deletes permanently after confirmation. Less used commands are grouped in submenus: Open in, Send to, Compress, Tags and labels, and Tools.
- **Run as administrator** for programs, batch files and shortcuts to them (where Windows supports it), through Windows' own UAC prompt.
- **File Explorer-style address bar:** clickable path parts, ▸ menus listing each folder's subfolders, "…" for parts that don't fit, and Ctrl+L / Alt+D / F4 (or a click on empty space) to type a path; Enter goes, Escape cancels.
- **Send to → Desktop (create shortcut)** for selected files and folders: real Windows shortcuts on your actual (also OneDrive-redirected) Desktop, never replacing an existing item; Ctrl+Z removes them.
- **Open Git Bash here** for a folder or the current folder's background (also in the command palette) when Git for Windows is installed.
- Cut and delete mixed multi-selections through the toolbar, context menu or keyboard. If a cut/paste move is skipped or only partly completed, pending items remain cut for another attempt.
- Copies and moves (paste and drag-and-drop) run in the background with Windows' own progress window, as in File Explorer: keep browsing, switching tabs and previewing while files transfer, and bring Fyltrix in front of the progress window at any time. Name conflicts are still asked, without blocking the rest of Fyltrix. You can close Fyltrix meanwhile: the transfers go on, and it ends when they are finished.
- Undo supported copy, move, rename, creation, extraction, compression, conversion, and Recycle Bin deletion operations. Permanent deletion cannot be undone. If an undo fails, for example because a file is in use, you can try again or skip that step.
- Press `F2` or choose Rename with multiple items selected to enter a common base name: `Holiday (1).jpg`, `Holiday (2).png`, and so on. Numbering follows the visible order and keeps each file's extension; occupied names are skipped without overwriting files. Single-item Rename stays inline.
- Batch rename with a live plan, templates, padded counters, find/replace or regex, case changes, prefixes/suffixes, extension changes, and conflict detection; optionally include folders.
- Advanced renaming remains available separately under **Tools → Batch rename**, the context menu and the command palette.
- Paste Snipping Tool screenshots and compatible clipboard images as PNG files through Paste or `Ctrl + V`.
- Preserve clipboard PNG bytes where available; otherwise encode lossless PNG. Timestamped screenshot names avoid overwriting existing files.
- File/folder clipboard data takes priority when both files and images are present. Invalid file-drop data does not silently become an image paste.
- Copy selected file paths, the current folder path, or an archive path.
- Manage file-creation templates: add, edit, duplicate, reorder, enable/disable, or restore defaults.
- Built-in templates cover text, Markdown, CSV, JSON, XML, YAML, INI, logs, HTML, CSS, JavaScript/JSX, SVG, Python, C#, PowerShell, shell, SQL, and blank Word/Excel/PowerPoint documents.
- Use supported Windows-registered New-menu types and customize template categories, names, substitutions, line endings, and UTF-8 BOM options.
- Handle naming and transfer conflicts with Replace, Keep both, Skip, or Cancel, including apply-to-all choices and operation progress.
- Recycle Bin integration.
- Drag-and-drop copying/moving to folders and sidebar destinations.
- Session-only clipboard history retains up to 15 copied/cut file sets; restoring a set copies it rather than cutting it.
- A context-menu **Unblock (downloaded-file mark)** command is available for selected marked files.
- Shared availability checks protect toolbar, context-menu, palette, and keyboard commands against unsupported or invalid selections.
- Reach the folder background menu through the toolbar’s **…** button even when the file list is full.

### Rich File Previews

Inspect files without opening separate applications.

| File Type                | Preview Capabilities                                                                                   |
| ------------------------ | ------------------------------------------------------------------------------------------------------ |
| Images                   | Zoom, pan, rotate, metadata, fullscreen                                                                |
| PDF                      | Embedded viewing and page navigation                                                                   |
| Word                     | Render `.docx`, `.docm`, `.dotx`; zoom and fit width                                                   |
| Spreadsheets             | Sheet selection and tables for `.xlsx`, `.xlsm`, `.xls`, `.xlsb`, `.ods`                               |
| JSON family              | Expandable tree and raw content; recognizes JSON, JSONC, GeoJSON, HAR                                  |
| Markdown                 | Rendered and source views                                                                              |
| HTML / XHTML             | Rendered preview; scripts off by default, with an explicit opt-in                                      |
| Code                     | Syntax highlighting                                                                                    |
| CSV / TSV                | Table preview and header-row toggle                                                                    |
| Animated images          | GIF/WebP/APNG playback, pause, frame stepping, and supported speed controls                            |
| Audio                    | Playback, seeking, speed, metadata, album art, and supported waveforms                                 |
| Video                    | Playback, seeking, speed, fullscreen, codec details, nearby SRT/VTT subtitles                          |
| Archives                 | Browse contents and preview entries                                                                    |
| Windows preview handlers | PowerPoint, legacy Word, Outlook messages, RTF, and other formats when a suitable handler is installed; the text of .pptx slides can be shown and copied |
| Unknown binary files     | Text/binary detection and hex preview                                                                  |

Supported image families include PNG, JPEG, GIF, BMP, WebP, ICO, SVG, TIFF, AVIF, HEIC/HEIF, JPEG XR, DDS, and camera RAW formats. Audio/video recognition includes MP4, WebM, MOV, MKV, AVI, WMV, MP3, WAV, OGG, AAC, FLAC, and Opus, among others. Recognition does not guarantee that every codec or stream can be decoded. Some formats require installed Windows codecs, preview handlers, or optional tools; an external-player fallback is available for unsupported media.

Previews use bounded loading: text up to 20 MB, table previews up to 5,000 rows, and reduced processing for large content. In the current source build, PDF comparison uses the same interactive native WebView2 PDF viewer as Preview, preserving text selection and native document controls. A previewed PDF that has comments has a **Comments** button with their number. It opens a read-only list with comment text, author, type and page; choosing a comment scrolls the PDF to it, marks it, and shows the full text with all replies in a small card. In Compare, the comments of both PDFs are in a sidebar beside them, with one tab per PDF and a search. Click a comment in the list to go to it, or click it in the PDF to see it in the sidebar; it is marked with a dashed box that moves with the page, and shown in full below the list, with replies and selectable text. The sidebar can be resized or hidden. Replace-text edits (a strikeout with its replacement) appear as one item. When a comment's exact place can't be confirmed, Fyltrix says how precisely it was located. Comments of very large PDFs (over 30 MB) are read only when Comments is opened.

**Quick View:** Select exactly one supported file and press `Space` to open a larger preview window. Navigate with arrow keys and close with Escape or Space when the viewer is not consuming the key. Folders and multiple selections do not activate Quick View.

### Advanced Search

Find files and folders beyond the current directory.

- Search recursively through subdirectories.
- Instant name searches in your own folders and favourites, with a local index you control in **Settings → Search**.
- Search files, folders, or both.
- Partial-name and wildcard matching.
- Regular-expression searches.
- Filter by extension, size, and date.
- Search supported text-file contents.
- Include hidden and system items when appropriate.
- Save advanced search filters.
- Open search results in new tabs with `Ctrl + Enter`, and stop active searches.
- Filter the current folder while typing, or choose This folder/Subfolders scope for an explicit search.
- Filter by tags and creation/modification dates; run saved searches from the command palette.
- Content search examines supported text files up to 32 MB; search results are capped at 100,000 items.

### Compare Files and Folders

Analyze differences without leaving Fyltrix.

**File Comparison**

- Compare exactly two supported, compatible files. Folders, incompatible files, and other selection counts disable Compare with an explanatory tooltip.
- Side-by-side viewing.
- Text and code differences.
- JSON comparison with key-order normalization.
- Ignore whitespace and show only changes.
- Compare supported images, media, Word documents, spreadsheets, PDFs, and files using the same registered Windows preview handler. Compatible files may have different extensions.
- Swap sides or select replacement files; synchronize scrolling for supported rendered content. Native PDFs mirror ordinary mouse-wheel scrolling into both viewers at the start of the gesture, with relative-position scaling for different document lengths and fallback synchronization for other navigation. Native scrollbar/touch behavior and exact frame timing depend on the embedded viewer. Turn off **Sync scrolling** for independent navigation; zoom remains independent. Images and PowerPoint do not use synchronized scrolling.

**Folder Comparison**

- Compare folder contents recursively or at the top level, optionally including hidden items and content verification.
- Identify missing, changed, or identical files.
- Review differences before synchronization.
- Synchronize in either direction or both.
- Review and override proposed copy, skip, and delete actions; use saved baselines for two-way synchronization.
- Handle conflicts and send deleted or replaced files to the Recycle Bin.

### Archives and Compression

Work with compressed files directly from the file manager.

- Browse ZIP, ZIPX, 7z, RAR, TAR, GZ, BZ2, and XZ archives. Recognize compressed TAR families including TGZ, TBZ/TBZ2, TXZ, TAR.ZST, and TAR.LZ; decoding depends on supported compression methods.
- Preview entries, filter archive contents, copy or drag items out, and extract selected files or entire archives.
- Create ZIP, TAR, TAR.GZ, TAR.BZ2, and single-file GZ archives.
- Password handling for supported encrypted archives.
- Compression settings where supported.
- Enforce extraction/preview size limits, expansion-ratio limits, and checks against unsafe paths and links.
- Configure whether archives open as browsable folders in Settings.

Creating 7z or AES-256 password-protected ZIP archives requires a compatible Windows `tar.exe`. RAR is extraction-only. AES ZIP files may need another archive tool rather than File Explorer to open.

### Developer Tools

Fyltrix includes useful features for software development workflows.

- Open files and folders in supported IDEs.
- Detect VS Code, Cursor, VSCodium, Windsurf, Zed, JetBrains IDEs, Android Studio, Visual Studio, and Sublime Text.
- Add custom IDE executable paths and arguments.
- Integrated syntax highlighting.
- Command palette with `Ctrl + Shift + P`.
- Custom external application actions with extension filters, file/folder applicability, ordering, and `{path}`, `{paths}`, `{folder}`, `{name}` argument tokens.
- JSON, XML, YAML, CSV, and code previews.
- Copy paths and launch folders in development tools.
- Use the palette for commands, templates, saved searches, clipboard sets, Favourites, Recent folders, drives, and typed paths.

### Productivity Tools

Additional tools for demanding file-management tasks.

- Duplicate finder with SHA-256 content verification, multiple scan roots, hidden/subfolder/size/extension filters, keep-copy selection helpers, and Recycle Bin cleanup.
- Disk usage and folder-size analysis with an explorable treemap.
- SHA-256, SHA-512, SHA-1, and MD5 checksums; compare expected values, verify checksum files, copy results, or save `.sha256` files. SHA-1/MD5 are provided for legacy checksum compatibility.
- Batch image conversion to PNG, JPEG, WebP, TIFF, BMP, GIF, and ICO, with available quality, size, lossless WebP, and EXIF options.
- Image cropping, pixel/percentage resizing, rotation, flipping, and undo/reset before saving a new file.
- PDF thumbnails, merging, splitting, page extraction/reordering/rotation/removal, PNG page export, and image-to-PDF composition. Save edits to new files to preserve originals.
- Optional FFmpeg conversion to video presets such as MP4, WebM, MKV, MOV, AVI, GIF, and audio presets such as MP3, M4A/AAC, FLAC, WAV, OGG, Opus. Extract audio, choose quality/resolution/output, and monitor or cancel work. Available encoders depend on the FFmpeg build.
- Tags and color labels in context menus, name chips, selection status, the sidebar, and advanced search. Associations follow supported renames/moves within Fyltrix; Tools can clean missing entries.
- Custom file templates.

### Automation

Create optional rules to automate repetitive file operations.

Supported automation includes:

- Watching folders for new or modified files.
- Moving or copying matching files.
- Organizing files into date-based folders.
- Renaming files automatically.
- Extracting and compressing archives.
- Converting images.
- Running configured external commands.

Automation is disabled by default and runs only while Fyltrix is open. Configure subfolder, extension, wildcard-name, and size filters; trigger on file changes, intervals, or manually. Dry-run planned work and inspect its activity log. The engine waits for files to settle, skips common partial-download names, and avoids repeatedly processing its own outputs.

### Temporary File Sharing

Share files with other devices through temporary links.

- Share files or folders over a local network.
- Generate shareable links and QR codes.
- Configure expiration periods.
- Manage or revoke active shares.
- Use read-only, token-protected HTTP links; choose addresses, extend or stop sessions, and inspect network/firewall diagnostics.
- Keep shares running in the notification area on exit when explicitly chosen, or stop them when closing Fyltrix.
- Protect saved session tokens with Windows-account encryption; interrupted sessions require explicit resumption.
- Keep sharing restricted to the current computer unless LAN access is explicitly enabled.

LAN sharing may require administrator approval for a firewall rule and appropriate network configuration. Organization policy can block access. Cross-device sharing has not been verified in every environment; token-protected HTTP links are not HTTPS transport encryption.

### Fully Customizable Workspace

Make Fyltrix work the way you prefer.

- Light, Dark, and System themes, each in blue, green, or amber.
- Compact (the default), medium, and large sizes for rows and bars; small, normal, and large text.
- Six looks for the drives in the sidebar: Details, Simple, Filled row, Cards, Ring, and Large ring.
- Folder icons by name, in five styles (Flat, Two-tone, Outline, Badge, Tile) or as in Windows; pick another one with a right-click.
- Choices are shown as cards with a small picture of the result.
- Customizable toolbar buttons and labels.
- Your own keyboard shortcuts for any command; the shortcuts of Windows stay fixed.
- Configurable context menu actions, and actions of your own that start any program.
- Per-folder view preferences.
- Quick Access and sidebar customization.
- IDE configurations.
- File-creation template management.
- Search preferences.
- Optional default file manager: folders from the desktop and other programs open in Fyltrix. See [details and limits](docs/DEFAULT_FILE_MANAGER.md).
- Recent and Favourites management.
- Startup and tab restoration preferences.
- Template, automation, custom-action, and sharing management alongside the main Settings pages.

The default toolbar keeps **+ New** as icon and text; Cut, Copy, Paste, Rename, and Delete use icons with tooltips. File-operation labels and secondary labels can be enabled independently. **Settings** stays immediately before the rightmost **Preview** button. Toolbar visibility and extra commands are customizable, with a restore-default option.

Settings opens in a tab, with search across all categories. Changes are kept with Apply or Save; changes to the look, including theme, colour, and size, show at once. Closing with unsaved changes asks first. Defaults include System theme, visible extensions, hidden files excluded, restored tabs, remembered folder views, HTML scripts off, and automation off. Explicit saved preferences take precedence over defaults. When Fyltrix is open more than once, changes to settings, favourites, and tags show in every window; each window keeps its own tabs and size.

---

## Download and Installation

### Latest Published Version

**[View the latest published version](https://github.com/imamulkadir/Fyltrix/releases/latest)** (the version badge above updates automatically).

For the most recent available build, always use:

**[Download Fyltrix — Latest Release](https://github.com/imamulkadir/Fyltrix/releases/latest)**

### Portable Version

1. Open the latest GitHub Release.
2. Download the Windows x64 ZIP package.
3. Extract the archive to your preferred folder.
4. Launch the **root** `Fyltrix.exe`; keep `current.json`, `app-<version>`, and all other package files together.
5. Start exploring your files.

The portable release is self-contained with respect to the .NET runtime. Some preview and conversion capabilities require separate Windows components or optional dependencies.

### Installer Version

The latest published release includes **`Fyltrix-Setup-win-x64.exe`**. To install:

1. Download the Fyltrix setup executable.
2. Launch the installer.
3. Accept the MIT agreement, choose an installation directory, and optionally create a desktop shortcut. Installation is per-user.
4. Start Fyltrix from the Start Menu or desktop shortcut.

**Note:** Use the assets on the selected release page, not GitHub’s source-code ZIP. Older releases may offer different packages. Setup installs the stable root launcher and its versioned payload; do not pin or launch an `app-<version>` executable directly. The desktop shortcut is optional.

**Taskbar pinning:** published installers use a consistent Windows taskbar identity and keep running-window pins on the stable root launcher. To refresh an older installation's shortcuts, install the latest Setup, unpin the old taskbar entry, and pin Fyltrix again from the updated Start Menu shortcut. An in-app update alone does not refresh old shortcuts. See [taskbar verification](docs/WINDOWS_TASKBAR.md) for the remaining manual checks.

Current unsigned builds may trigger Windows publisher or SmartScreen warnings. Only download Fyltrix from its official GitHub repository.

---

## System Requirements

| Component                | Requirement                                                                                                                  |
| ------------------------ | ---------------------------------------------------------------------------------------------------------------------------- |
| Operating System         | Windows 10 version 1809 or later / Windows 11                                                                                |
| Architecture             | x64                                                                                                                          |
| Framework                | .NET 10                                                                                                                      |
| UI Framework             | WPF                                                                                                                          |
| Administrator Rights     | Per-user installation and ordinary operations need none; protected files and optional firewall changes can require elevation |
| WebView2 Runtime         | Required for supported embedded previews                                                                                     |
| FFmpeg                   | Optional for audio/video conversion and fallback video thumbnails; configure in Settings or on PATH                          |
| Windows codecs           | Required for certain image/media formats                                                                                     |
| Windows preview handlers | Optional for PowerPoint, legacy Word, Outlook, and other shell-preview formats                                               |
| Windows `tar.exe`        | Optional for supported 7z and AES ZIP creation                                                                               |

The published portable distribution does not require a separately installed .NET runtime.

---

## Build from Source

### Prerequisites

- Windows 10 version 1809 or later, or Windows 11, x64.
- .NET 10 SDK.
- Git.
- PowerShell.
- Microsoft Edge WebView2 Runtime for embedded previews.

### 1. Clone the Repository

```powershell
git clone https://github.com/imamulkadir/Fyltrix.git
cd Fyltrix
```

### 2. Build the Application

```powershell
dotnet build .\src\Fyltrix\Fyltrix.csproj -p:Platform=x64
```

### 3. Run from Source

```powershell
dotnet run --project .\src\Fyltrix\Fyltrix.csproj -p:Platform=x64
```

### 4. Publish a Portable Build

```powershell
powershell -ExecutionPolicy Bypass -File .\publish.ps1
```

Output:

```text
artifacts\
└── Fyltrix\
    └── Fyltrix.exe
```

For a normal published folder, distribute the complete output directory, not just the executable.

### 5. Publish and Launch

```powershell
powershell -ExecutionPolicy Bypass -File .\publish.ps1 -Run
```

### 6. Run Tests

```powershell
dotnet test .\tests\Fyltrix.Tests\Fyltrix.Tests.csproj -p:Platform=x64
```

The separate updater and packaging suites can also be run with:

```powershell
dotnet test .\tests\Fyltrix.Updates.Tests\Fyltrix.Updates.Tests.csproj
dotnet test .\tests\Fyltrix.Packaging.Tests\Fyltrix.Packaging.Tests.csproj
```

Installer/release-layout packaging is a separate workflow; NativeAOT additionally needs the Windows C++/SDK toolchain and installer compilation needs Inno Setup. The normal `publish.ps1 -Run` workflow is unchanged. For additional development information, see [`docs/`](docs/).

---

## Keyboard Shortcuts

| Shortcut                             | Action                                        |
| ------------------------------------ | --------------------------------------------- |
| `Ctrl + T`                           | New tab                                       |
| `Ctrl + W`                           | Close tab                                     |
| `Ctrl + Shift + T`                   | Reopen closed tab                             |
| `Ctrl + Shift + D`                   | Two folders side by side                      |
| `F6`                                 | Go to the other side                          |
| `Ctrl + Tab` / `Ctrl + Shift + Tab`  | Next / previous tab                           |
| `Ctrl + 1` through `Ctrl + 9`        | Corresponding tab                             |
| `Alt + Left`                         | Back                                          |
| `Alt + Right`                        | Forward                                       |
| `Alt + Up` / `Backspace`             | Parent folder                                 |
| `Ctrl + L` / `Alt + D` / `F4`        | Address bar                                   |
| `Ctrl + F` / `Ctrl + E` / `F3`       | Search box                                    |
| `Enter` / `Ctrl + Enter` in search   | Search / search in a new tab                  |
| `Ctrl + Shift + F`                   | Advanced search                               |
| `Ctrl + Shift + P`                   | Command palette                               |
| `Ctrl + P`                           | Toggle Preview                                |
| `Space`                              | Quick View                                    |
| `Ctrl + D`                           | Compare compatible files                      |
| `Ctrl + C`                           | Copy                                          |
| `Ctrl + X`                           | Cut                                           |
| `Ctrl + V`                           | Paste                                         |
| `Ctrl + Shift + N`                   | New folder                                    |
| `F2`                                 | Inline rename for one item; numbered rename for multiple items |
| `Delete`                             | Delete to Recycle Bin                         |
| `Shift + Delete`                     | Permanent delete                              |
| `Ctrl + Z`                           | Undo supported operations                     |
| `F5`                                 | Refresh                                       |
| `Alt + Enter`                        | Properties                                    |
| `Ctrl + Shift + C`                   | Copy selected paths                           |
| `Ctrl + H`                           | Toggle hidden files                           |
| `Shift + F10` / Menu key             | Context menu                                  |
| `Ctrl + Shift + 1` / `2` / `3` / `4` | Thumbnail sizes: 256 / 160 / 96 / 48 px       |
| `Ctrl + Shift + 6`                   | Details view                                  |
| `Ctrl + mouse wheel`                 | Thumbnail size                                |

You can choose other keys, and give keys to many more commands, in **Settings → Shortcuts**. Shortcuts that Windows and File Explorer also use are fixed.

Shortcuts are context-sensitive and may be handled by focused text fields or embedded viewers.

Image previews also support `+`/`-` to zoom, `0` for fit, `1` for actual size, `R` to rotate, `F` for fullscreen, and arrow keys for previous/next. Supported animations use `K` for play/pause and `,`/`.` for frame stepping.

---

## Updates and Releases

Fyltrix uses GitHub Releases for application distribution and update delivery.

The update infrastructure supports:

- Manual update checks.
- Automatic update notifications and a dismissible in-app banner; **Notify only** is the default, not automatic installation.
- **Settings → Updates** modes: Manual only, Notify only, Automatic download with manual installation, or Automatic download and install on exit.
- Optional installation at a safe normal exit without restarting; active work, tools, sharing, automation, cancelled closing, or Windows session ending prevent exit installation. Install and restart waits for running file operations, pauses automation, closes all Fyltrix windows and restores every tab afterwards; it asks only about unsaved Settings changes and active shares.
- Release notes and version information.
- Signed update metadata and package verification.
- Update recovery and rollback mechanisms.

The current published release includes these update controls; see the [latest release notes](https://github.com/imamulkadir/Fyltrix/releases/latest). Open **Tools → Check for updates**, the command palette, or **Settings → Updates**. Everything is on that page, with one button for the next step: check, download, cancel, or install and restart. Scheduled checks begin after a 60-second startup delay and normally repeat every six hours while Fyltrix is open, respecting server retry delays.

Update availability depends on the distribution and release version. A release-layout ZIP or installed copy must pass the updater’s eligibility checks; flat development/portable publishes and unsupported layouts use the manual-installer path. Downloaded packages are reauthenticated before reuse after restart. Release metadata signatures are separate from Windows executable signing and do not suppress SmartScreen warnings.

**Your settings and personal configurations are intended to remain separate from replaceable application binaries.**

For technical details, see:

- [Update documentation](docs/UPDATES.md)
- [Manual updates](docs/MANUAL_UPDATES.md)
- [Installation and recovery](docs/APPLY_AND_RECOVERY.md)
- [Release process](docs/RELEASING.md)

---

## Privacy and Data

Fyltrix is designed around local file management.

- Everyday file operations run on your computer.
- Automation is optional and disabled by default.
- LAN sharing requires explicit activation.
- Update checks communicate with GitHub when enabled or requested.
- The optional browser add-on gives Fyltrix the address of a download and the cookies of that one site, for that download only; cookies are never saved ([details](docs/BROWSER_ADD_ON.md)).
- Web folders contact only the servers whose addresses you open, without cookies or sign-in. Unfinished downloads go on at the next start.
- Recent history and other application preferences can be controlled through Settings.

Preferences are stored in the Windows user profile, even for portable copies:

| Location                         | Purpose                                                                                                                      |
| -------------------------------- | ---------------------------------------------------------------------------------------------------------------------------- |
| `%AppData%\Fyltrix`              | Settings, tabs, Favourites, Recent, templates, tags, automation, sharing records, synchronization baselines, and diagnostics (`error.log`) |
| `%LocalAppData%\Fyltrix`         | WebView2, thumbnail, and archive-preview caches, the index of file names (`SearchIndex`), the list of unfinished downloads (`Downloads`), plus separate update staging (`Updates`)                                    |

Versions 0.1.10 and earlier used `%AppData%\FileLens` and `%LocalAppData%\FileLens`. On its first start, a newer version **copies** the settings from `%AppData%\FileLens` into `%AppData%\Fyltrix` and then uses only the Fyltrix folders. The old folders are left unchanged, so an older version restored by an update rollback still finds its settings, and nothing new is written there. Once you no longer need to roll back to 0.1.10 or earlier, you may delete the old `FileLens` folders yourself. Moving the checkout or executable does not require a profile migration.

HTML preview scripts are off by default. Previewing network-dependent content or opening external links can contact remote services. Sharing serves selected content from this computer only when requested.

Back up important configuration data before manually editing application files.

---

## Project Structure

```text
Fyltrix/
├── src/
│   ├── Fyltrix/
│   │   ├── Assets/
│   │   ├── Core/
│   │   ├── UI/
│   │   ├── Preview/
│   │   ├── Viewer/
│   │   └── Fyltrix.csproj
│   ├── Fyltrix.Launcher/
│   ├── Fyltrix.Bootstrap/
│   └── Fyltrix.Updates/
├── tests/
├── tools/
├── packaging/installer/
├── docs/
├── .github/
├── publish.ps1
├── CHANGELOG.md
├── LICENSE
└── README.md
```

The project is built primarily with C# and WPF. Additional components support previews, archives, document processing, image conversion, and update management.

---

## Roadmap

Fyltrix is actively evolving.

Areas tracked through project documentation and issues include:

- Improving performance and resource efficiency.
- Expanding file preview compatibility.
- Improving advanced file operations.
- Refining the Windows-native interface.
- Improving installer and update reliability.
- Enhancing user customization.
- Strengthening test coverage and compatibility.

See [Releases](https://github.com/imamulkadir/Fyltrix/releases), [Issues](https://github.com/imamulkadir/Fyltrix/issues), and [Project Progress](docs/PROJECT_PROGRESS.md) for current information.

---

## Contributing

Contributions, feedback, and suggestions are welcome.

If you want to improve Fyltrix:

1. Explore the existing repository and documentation.
2. Check open issues for known problems.
3. Open an issue to discuss a proposed change.
4. Submit a pull request with a clear description and relevant tests.

Please avoid including personal files, credentials, or sensitive information in bug reports or screenshots.

---

## Found a Bug or Have an Idea?

Your feedback helps Fyltrix improve.

- [Report a Bug](https://github.com/imamulkadir/Fyltrix/issues/new)
- [Request a Feature](https://github.com/imamulkadir/Fyltrix/issues/new)
- [Browse Existing Issues](https://github.com/imamulkadir/Fyltrix/issues)

When reporting issues, include your Windows version, Fyltrix version, steps to reproduce, and relevant non-sensitive screenshots or logs.

---

## Support Fyltrix

### Love Fyltrix? Give it a Star!

If Fyltrix makes file management easier for you, consider giving the repository a **GitHub Star**.

It only takes a second, but it makes a real difference:

- Helps more people discover the project.
- Encourages continued development.
- Supports the growth of an open-source alternative to traditional file managers.
- Shows which projects the community finds useful.

**[Star Fyltrix on GitHub](https://github.com/imamulkadir/Fyltrix)**

You can also support the project by sharing it, reporting bugs, suggesting improvements, or contributing code.

Every contribution helps make Fyltrix better.

---

## License

Fyltrix is open-source software distributed under the [MIT License](LICENSE).

Third-party libraries and bundled components retain their respective licenses.

---

<div align="center">

### Fyltrix

**Your Files. Your Rules.**

Built with C# and .NET for Windows.

If you find Fyltrix useful, please consider giving it a star.

[![Star on GitHub](https://img.shields.io/github/stars/imamulkadir/Fyltrix?style=social)](https://github.com/imamulkadir/Fyltrix)

</div>
