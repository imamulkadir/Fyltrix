# Fyltrix as the default file manager

Off unless you switch it on: **Settings > Navigation > Default file manager**. A double-click on a folder on the desktop, and programs that open a folder, then use Fyltrix. Folders you double-click inside File Explorer stay in File Explorer.

A folder opens as a tab in the Fyltrix window you used last, or in a tab that shows it already. Without an open window Fyltrix starts.

## What stays with Windows

- Right-click > **Open**, Win+E, the File Explorer icon on the taskbar, and `explorer` in the Run window open File Explorer.
- "Show in folder" of other programs (it asks File Explorer directly to select a file), the Recycle Bin, Control Panel and other places that are not folders on a drive.
- The windows for opening and saving files.

## Folders inside File Explorer

A double-click (or Enter) on a folder or drive in a File Explorer window opens it in that window, as without Fyltrix. It takes about a quarter of a second longer, because Windows starts Fyltrix first, and Fyltrix hands the folder back. To open a folder from there in Fyltrix, right-click it and choose **Open in Fyltrix**. On Windows 11 this is under **Show more options**.

Until 0.1.21 such folders opened in Fyltrix.

## If folders don't open any more

This can happen when a portable copy was moved or deleted while it was chosen. Starting Fyltrix from its new place corrects the entries. The uninstaller removes them by itself. Without Fyltrix, press Win+R, enter `cmd`, and run:

```bat
reg delete "HKCU\Software\Classes\Directory\shell" /ve /f
reg delete "HKCU\Software\Classes\Drive\shell" /ve /f
```

This gives folders back to File Explorer. If you had chosen another file manager before Fyltrix, choose it again there.

## Technical notes

- Everything is written for the current user only, below `HKCU\Software\Classes`; no administrator rights, no service, no hook, no change to File Explorer. Code: `src/Fyltrix/Core/FolderApp.cs`.
- **Folders:** a command `Fyltrix.Open` below `Directory\shell` and `Drive\shell`, made the default one. This is how Windows documents a default command for a file type.
- **Win+E is not offered.** Other file managers replace the command of `CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}\shell\opennewwindow`, which Microsoft doesn't document. On Windows 11 25H2 (build 26200) it had no effect on 2026-12-30, also after File Explorer had been restarted. Watching the keyboard instead is ruled out by the roadmap.
- **Inside File Explorer:** Windows starts the same command wherever the double-click was. `ExplorerWindow.cs` looks whether a File Explorer window is in front and exactly this folder is selected in it, and lets that window go there (`Shell.Application`, documented; no hook, nothing installed in File Explorer). Several folders opened together get a window each. If File Explorer doesn't answer within two seconds, Fyltrix opens the folder.
- **Two commands:** the default one, "Open (as with a double-click)", and `Fyltrix.Here`, the menu entry "Open in Fyltrix", which never goes to File Explorer. Who had chosen Fyltrix before gets the second one at its next start.
- **Not followed:** File Explorer's option to open each folder in its own window, and Ctrl with a double-click.
- What was there before is kept beside it (`Fyltrix.Before`) and put back when the choice is switched off or Fyltrix is uninstalled. A choice made for another program in the meantime is left alone.
- Windows starts `Fyltrix.exe --open "<folder>"`. It hands the folder to a running window over the same private pipe the updater uses, then ends.
- While an update is being installed (some seconds), opening a folder shows that Fyltrix can't start yet.
