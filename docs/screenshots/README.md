# README screenshots

Taken on 2027-01-01 from a Release build of the code for 0.1.22, which was published as 0.1.23.

They show the real windows of Fyltrix, with sample files made only for this. `Fyltrix.PlacementProbe readme` makes the samples (`ReadmeSamples.cs`), opens the
windows invisibly and without activating them (`ReadmeShots.cs`), with settings, preview engine and thumbnails in a separate folder. WPF draws the windows into the
pictures, at 1.5 times their size so they stay sharp; web pages and PDFs come from the browser engine and are placed where the window shows them. Nothing in the
windows is drawn by hand. The drives in the sidebar are made up, and paths of code editors are shortened to `%LocalAppData%`, so nothing of the computer is shown.

| File | What it shows |
| --- | --- |
| `main-window.png` | Main window, three tabs, Details view (1280 x 800) |
| `dual-pane.png` | Two folders side by side in one tab |
| `file-views.png` | A folder of pictures with large icons |
| `preview.png` | A Markdown file with its preview |
| `previews.png` | Six previews: PDF, code, table, JSON, picture, archive |
| `compare-pdf.png`, `compare-text.png`, `compare-images.png`, `compare-folders.png` | Comparing; nothing was synchronized |
| `context-menu.png`, `folder-icon-menu.png` | The right-click menu of a folder with Open in, and its Folder icon submenu |
| `command-palette.png` | The command palette |
| `archive.png` | Inside a ZIP file |
| `themes.png` | The window in all six looks |
| `folder-icons.png`, `drive-looks.png`, `row-sizes.png` | The choices under Appearance, put side by side |
| `settings-*.png` | Settings: Appearance (top and bottom), Context menu, Shortcuts, Toolbar, Sidebar, Navigation |
| `advanced-search.png` | Advanced search with example filters; not run |
| `batch-rename.png` | Batch rename plan for the sample documents; not carried out |
| `duplicates.png`, `folder-sizes.png`, `image-tools.png`, `pdf-tools.png`, `automation.png` | Tools with the sample files; nothing was deleted or saved, and no rule ran |
| `sharing.png` | A share for this PC only, which ended right after the picture |
| `Fyltrix-Thumbnail-1920x1080.png` | Title picture: logo, slogan, and `preview.png` made smaller |

Dialogs are shown without the title bar, which Windows draws.

## Taking them again

1. Build `tests/Fyltrix.PlacementProbe` in Release.
2. Run `Fyltrix.PlacementProbe.exe readme <new sample folder> <output folder> <empty profile folder>`. The sample folder must not exist yet or be empty; its path
   is in the pictures, so choose a short one such as `D:\Harbour`, and delete it afterwards.
3. `log.txt` in the output folder must end with `done` and have no line with `FAILED`.
4. Look at every picture for private names or paths before replacing these files.
5. Make the title picture from the new `preview.png`: `Fyltrix.PlacementProbe.exe title <present title picture> <preview.png> <src/Fyltrix/Assets/Fyltrix-512.png> <new title picture>`.

Never use the owner's own files, settings or clipboard.
