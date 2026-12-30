# Fyltrix as the default file manager

Off unless you switch it on: **Settings > Navigation > Default file manager**. The two choices are independent.

| Choice | What it does |
|---|---|
| Open folders in Fyltrix, from the desktop and other programs | A double-click on a folder or drive, and programs that open a folder, use Fyltrix |
| Open Fyltrix with Win+E | Win+E opens Fyltrix's start folder |

A folder opens as a tab in the Fyltrix window you used last, or in a tab that shows it already. Without an open window Fyltrix starts.

## What stays with Windows

- Right-click > **Open**, the File Explorer icon on the taskbar, and `explorer` in the Run window open File Explorer.
- "Show in folder" of other programs (it asks File Explorer directly to select a file), the Recycle Bin, Control Panel and other places that are not folders on a drive.
- The windows for opening and saving files.

Folders you double-click *inside* File Explorer open in Fyltrix, too: Windows doesn't distinguish them from folders on the desktop.

## If folders don't open any more

This can happen when a portable copy was moved or deleted while it was chosen. Starting Fyltrix from its new place corrects the entries. The uninstaller removes them by itself. Without Fyltrix, press Win+R, enter `cmd`, and run:

```bat
reg delete "HKCU\Software\Classes\Directory\shell" /ve /f
reg delete "HKCU\Software\Classes\Drive\shell" /ve /f
reg delete "HKCU\Software\Classes\CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}" /f
```

This gives folders and Win+E back to File Explorer. If you had chosen another file manager before Fyltrix, choose it again there.

## Technical notes

- Everything is written for the current user only, below `HKCU\Software\Classes`; no administrator rights, no service, no hook, no change to File Explorer. Code: `src/Fyltrix/Core/FolderApp.cs`.
- **Folders:** a command `Fyltrix.Open` below `Directory\shell` and `Drive\shell`, made the default one. This is how Windows documents a default command for a file type.
- **Win+E:** the command of `CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}\shell\opennewwindow`. Microsoft doesn't document this; other file managers use it. **On Windows 11 25H2 (build 26200) it had no effect in a test on 2026-12-30:** Win+E went on opening File Explorer, 1, 10 and 25 seconds after switching it on. Whether it works after File Explorer restarts or the user signs in again is not known yet.
- What was there before is kept beside it (`Fyltrix.Before`) and put back when the choice is switched off or Fyltrix is uninstalled. A choice made for another program in the meantime is left alone.
- Windows starts `Fyltrix.exe --open "<folder>"`. It hands the folder to a running window over the same private pipe the updater uses, then ends.
- While an update is being installed (some seconds), opening a folder shows that Fyltrix can't start yet.
