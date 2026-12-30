# Downloads from the browser

The add-on **Fyltrix Downloads** hands what you download in Google Chrome, Microsoft Edge or Brave to the download manager of Fyltrix. Off unless you connect a browser.

## Set it up

1. Fyltrix: **Settings > Downloads**, then **Connect** beside the browser.
2. The page then shows what is left. Open the browser's add-ons page (`chrome://extensions`, `edge://extensions` or `brave://extensions`), switch on **Developer mode**, choose **Load unpacked**, and choose the folder `%LocalAppData%\Fyltrix\Browser\AddOn`. The page has buttons that copy the address and the folder.
3. As soon as the add-on has answered, the page says **Works**. Before that no download comes to Fyltrix.

Step 2 is needed only until the add-on is in the browsers' stores. No program can add it by itself: the browser always asks the user.

## Use

- Each download: Fyltrix comes to the front and asks for the folder. Several at once are one question. Cancel means no download, also not in the browser.
- **Clicks:** a click on a link to a video or music would play it in the browser; it goes to Fyltrix instead. If Fyltrix can't get the file, the link opens as usual. Hold **Alt** while clicking to leave a click or download to the browser. Settings > Downloads has the file types, the key (Alt, Ctrl, Shift or none) and a switch.
- The add-on's button in the browser switches it on and off, and says why the browser kept the last file.
- Right-click a link, picture or video > **Download with Fyltrix**, also while it is switched off.
- If Fyltrix isn't open, it starts.

## When the browser keeps a download

Nothing gets lost: the browser gives its download up only after Fyltrix has taken it. It keeps files that exist only in the page, private windows, files made for a form that was sent, and everything Fyltrix can't get as the same file (another size, a page to sign in, an error).

With another download add-on in the same browser (Free Download Manager, IDM) both want the file. Switch one of them off.

## Technical notes

- **Add-on:** `src/Fyltrix/BrowserAddOn/` (Manifest V3, no outside code). It waits in `downloads.onDeterminingFilename`, before anything is put into the Downloads folder. Firefox has no such event and needs a version of its own.
- **Clicks:** `clicks.js` runs in every page, but does nothing until a link to one of the chosen types is clicked with the plain left button and the page hasn't dealt with the click itself. It reads nothing else of the page. Settings reach the add-on with every answer, when its button is clicked, and at most every ten minutes when a page is opened; the program decides by the newest settings in any case.
- **Connection:** native messaging. The browser starts `Fyltrix.exe` for one message; that process has no window (`Core/Browser/BrowserHost.cs`), hands the offer to the open Fyltrix over the pipe between copies and waits for its decision.
- **Registration:** for this user only, `HKCU\Software\<browser>\NativeMessagingHosts\com.fyltrix.downloads` (`Google\Chrome`, `Microsoft\Edge`, and `Chromium` for Brave, which has no place of its own), pointing to a file that names the program and the add-on's id (`Core/Browser/BrowserLink.cs`). It follows an update at the next start; a copy tried out beside an installed one doesn't take it over. The uninstaller removes the entries of its copy.
- **The add-on's id** follows from the `key` in `manifest.json`. A store gives another id; it then has to be added to `BrowserLink`.
- **Cookies:** the add-on sends those the browser would send to this one address. Fyltrix keeps them in memory for this download, sends them only to the same server, port and protocol, never on with a redirect, and never saves or logs them. The address itself is saved while the download is unfinished; some sites put a temporary permission into it.
- **After a new start** a download that needed cookies fails with "Start it again in the browser"; one that didn't goes on.

## Before it can go to the stores (owner)

A developer account at the Chrome Web Store (one-time fee; Brave uses this store) and at Microsoft Edge Add-ons, a privacy statement for the cookies, pictures, and their review. Then the new ids go into `BrowserLink`, and Settings can open the store's page.
