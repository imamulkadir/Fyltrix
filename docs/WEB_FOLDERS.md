# Web folders

Many servers in home and provider networks show their files as a page in the browser. Fyltrix opens such a page as a folder.

## Use

Paste the address into the address bar, for example `http://10.0.0.5/Films/`, and press Enter. An address of numbers or a server name such as `ftp.example.com` needs no `http://`. The star keeps the folder in the sidebar; tabs come back at the next start.

- **Videos and music** play from the server without a download. A double-click opens them in the player they open with on your computer, if it can play from an address: PotPlayer, VLC, MPC, mpv, SMPlayer, KMPlayer, GOM or Windows Media Player. Otherwise, and always with Space, Fyltrix plays them itself.
- **Download** is at the end of the toolbar and in the right-click menu, for everything that is selected. It asks for the folder once and suggests the one chosen last. Copy and paste, and dragging into a folder in Fyltrix, download as well. Whole folders work, too.
- **When a name is there already,** Fyltrix asks: replace, keep both, skip or cancel. A replaced file goes to the Recycle Bin, and only when the new one is complete. Folders are never replaced.
- **Other files** open from a temporary copy (up to 100 MB; larger ones ask for a download). Small ones (up to 32 MB) also show in the preview.
- In a private network (addresses such as 10.x, 172.16.x, 192.168.x) a server's start page gives the folders it leads to, also on other servers of that network.
- **Websites aren't folders.** An address such as youtube.com is refused with a message, and the folder shown stays.

## Downloads

- At most **four** downloads run at the same time; the others wait in the order you asked for them. A whole folder counts as one: its files come one after another.
- The **Download manager** tab lists each with its size, progress, speed, the time left or when it was added, and the server (as far as there is room); the total speed is at the top. Each has a button to pause or go on, and one to cancel or remove it. A right-click has everything, also deleting the file, pausing all and clearing what is finished. While several are selected, buttons at the top (point at one for its name) start, pause, stop, remove or delete them; Ctrl+A or the box at the top ticks all. A click selects one, Ctrl and Shift select more; a click on empty space, or once more on the only selected one, or Esc selects nothing. "Delete files" asks and uses the Recycle Bin. Open it with its button at the right of the toolbar, which also shows the progress, with Tools > Download manager, or from the command palette.
- **Pause** and **Resume** go on where it stopped, if the server can send parts of a file; otherwise the file starts again. **Cancel** removes what has arrived of an unfinished file. **Try again** asks only for what is missing.
- **Remove from this list** and **Clear finished** never delete a complete file.
- Closing the tab changes nothing. When you close Fyltrix while downloads are running, choose:
  - **Continue in the background:** the window closes, Fyltrix stays next to the clock and ends by itself when they are finished. Starting Fyltrix brings the window back.
  - **Stop for now and exit:** they go on when you open Fyltrix again.
- Also after a restart of the computer or a crash they go on at the next start. Paused ones stay paused.
- Each Fyltrix window has its own downloads, and its own four.

## Limits

- Reading only: nothing can be uploaded, renamed or deleted.
- No servers with a password. Searching in subfolders isn't possible, only filtering the open folder. No thumbnails. Lists don't refresh by themselves (F5).
- Sizes in the list are what the page says, often rounded.
- Pasting and dropping work inside Fyltrix, not into other programs.
- Playing needs a server that can send parts of a file. The built-in player leaves out AC-3 and DTS sound; a button then offers the Windows player.
- This isn't FTP or SFTP.

## Which servers

Read from their pages: nginx (also with themes), Apache, h5ai, and Windows' web server (IIS). Others that link each file by its name should work.

## Technical notes

- `Core/Web/WebFolder.cs` reads pages, `WebDownload.cs` copies a file, `Downloads.cs` decides which and when, `WebMedia.cs` passes parts of a file to the player, `UI/MainWindow.Web.cs` has the commands. A path is the address without the slash at the end. No outside library.
- **What counts as a list of files:** the title says so ("Index of", "Directory listing", h5ai), or more than three quarters of all links are named like the file they lead to and most have a date or size beside them. Nothing is searched for beyond the page that was asked for.
- **Pages are only read as text;** nothing in them runs. Only what lies directly inside a folder counts as its contents.
- **Privacy:** no cookies, no sign-in, no details about the user. A user name and password in a pasted address are dropped. Certificates are checked. For one that has expired or belongs to another server Fyltrix says why and asks whether to open it anyway; "No" is the default. A "yes" counts for that certificate of that server until Fyltrix is closed, and is never saved.
- **Names** from a server are changed where Windows doesn't allow them, and can't lead out of the chosen folder. Nothing that exists is replaced without a question.
- **Downloads** carry the mark of files from the internet, so Windows warns before a program runs. A file is `name.xxxxxxxx.part` until it is complete. After a broken connection it goes on where it stopped, if the server confirms that the file is the same; otherwise it starts again.
- **Unfinished downloads** are kept in `%LocalAppData%\Fyltrix\Downloads`, one list for each running Fyltrix (`DownloadStore.cs`). A list may be damaged or changed by hand: entries that point outside their folder are ignored. After a crash only bytes count that Windows has surely written (at each stop and every 128 MB).
- **In the background** it is the same program without its window, as for sharing; there is no second program and no service.
- **The player page** may only ask for addresses the user has opened, by number, so that a previewed page can't reach other servers through Fyltrix.
