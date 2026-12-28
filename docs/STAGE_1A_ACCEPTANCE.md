# Stage 1A, step 6: check on a real screen

For the owner. About 15 minutes. Automated tests can't see a real screen, so these points need a person.
Close the running Fyltrix, rebuild, and start it. Write OK, or what is wrong; a screenshot helps.

## 1. Start (2 min)

| # | Do this | Expect | Result |
|---|---|---|---|
| 1 | Open the same folder in three tabs, close Fyltrix, start it again. Repeat three times | Every folder has the yellow Windows icon | |
| 2 | Look at the file list right after the start | No dotted line around it | |

## 2. Settings (4 min)

| # | Do this | Expect | Result |
|---|---|---|---|
| 3 | Settings > Appearance: try each theme, colour and size | The main window changes at once. Nothing keeps the old colour | |
| 4 | Do the same with a PDF, then a text file, open in the preview | The preview stays open and matches | |
| 5 | Change the colour, then press Close | A question lists the change. Discard brings the old colour back | |
| 6 | Change the colour, press Apply, then Close | No question. The colour stays after a restart | |

## 3. Window (4 min)

| # | Do this | Expect | Result |
|---|---|---|---|
| 7 | Point at Maximize; choose a snap layout | The Windows layout menu appears and works | |
| 8 | Drag the window by the empty part of the tab row; double-click it | It moves; it maximizes and restores | |
| 9 | Resize from every edge and corner, down to the smallest size | All edges work. The preview gets narrower; Settings and Preview stay visible | |
| 10 | Open 15 tabs, then close some with their close button | Tabs get narrower, then a list button appears. The close button is highlighted under the pointer | |
| 11 | Preview a video, use full screen, leave it | The window comes back as it was | |

## 4. Sidebar and files (3 min)

| # | Do this | Expect | Result |
|---|---|---|---|
| 12 | Collapse and expand the sidebar; point at its icons | A smooth move; names in the tooltips | |
| 13 | Drag a file onto a folder in the sidebar, open and collapsed (use a test file) | The folder is marked, and the file arrives there | |
| 14 | Drag the edge of the Name column; hold the left button on empty space and drag | The column changes width; files are selected | |

## 5. Scaling and a second screen (2 min; skip what you don't have)

| # | Do this | Expect | Result |
|---|---|---|---|
| 15 | Windows Settings > Display: set the scale to 125 %, then 150 % | Text and icons are sharp, nothing is cut off | |
| 16 | Move the window to a screen with another scale; open Settings and Ctrl+Shift+P there | Both open over the window, at the right size | |

## Already checked without a screen

- All six colour and theme combinations: text and icons have enough contrast.
- Rendered in the room that 150 % and 200 % scaling leave on a 1920 x 1080 screen, in all three sizes, in Details and with medium and large icons.
- A window changed while open is identical to one opened in that look (two looks compared).
