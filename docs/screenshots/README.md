# README screenshots

Taken on 2026-12-29 from a Release build of the code for 0.1.15 (new window design, Settings in a tab, new logo), before the version number was raised.

They show the real windows of Fyltrix, with sample files made only for this. `Fyltrix.PlacementProbe readme` opens the windows invisibly
and without activating them, with settings, preview engine and thumbnails in a separate folder. WPF draws the windows into the pictures; the
Markdown page comes from the browser engine (`CapturePreviewAsync`) and is placed where the window shows it. Nothing in the windows is drawn by hand.
"This PC" is folded up, so no drives are listed; the address bar does show the name of the drive with the samples.

| File | What it shows |
| --- | --- |
| `main-window.png` | Main window, three tabs, Details view (1440 x 900) |
| `file-views.png` | A folder of pictures with large icons |
| `preview.png` | A Markdown file selected, with its preview |
| `themes.png` | The same window in four of the six looks: light blue, dark green, dark amber, light green. Four pictures, made smaller and put side by side |
| `advanced-search.png` | Advanced search with example filters; not run |
| `file-tools.png` | Batch rename plan for five sample documents; not carried out |
| `settings.png` | The Settings tab, Toolbar category |
| `Fyltrix-Thumbnail-1920x1080.png` | Title picture: logo, slogan, and `preview.png` made smaller |

Dialogs are shown without the title bar, which Windows draws.

## Taking them again

1. Make a folder with sample files: `Documents` (some `.txt`), `Images`, `Projects`, `Reports`, `Welcome.md`, `Release checklist.md`.
2. Build `tests/Fyltrix.PlacementProbe`, then run
   `Fyltrix.PlacementProbe.exe readme <sample folder> <output folder> <empty profile folder>`.
3. Look at every picture for private names or paths before replacing these files. `look-1` to `look-4` are the parts of `themes.png`.

Never use the owner's own files, settings or clipboard.
