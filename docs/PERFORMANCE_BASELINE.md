# Performance baseline (Stage 0)

- **Measured:** 2026-12-28, source `90155679` (0.1.14), Release build, .NET runtime 8.0.34
- **Raw results:** [STAGE0_BENCHMARK.json](STAGE0_BENCHMARK.json)
- Compare later stages only on the same computer, with the same fixtures and commands.

## 1. Main results

| Finding | Numbers |
|---|---|
| **Selecting many files freezes the window** | Select All: about 1.4 s for 1,000 files, 14–20 s for 10,000 |
| Large folders open quickly | 100,000 files listed in 0.9–1.3 s |
| Opening one stalls the window briefly | Longest stall at 100,000 files: 0.7–0.8 s |
| Scrolling does not slow down with folder size | 16–27 ms per page in Details, 30–46 ms in tiles (median, 10,000 and 100,000 files) |
| Live filename search is already fast | 111,000 files in about 0.3–0.5 s, warm cache |
| The window stays usable during a copy | Input waits 50 ms (median), 206 ms at worst |

## 2. Environment

| | |
|---|---|
| CPU, memory | Intel Core i5-8500 (6 cores), 16 GB |
| Drives | C: ADATA SU650 SATA SSD; D: WD10EZEX hard disk |
| System | Windows 11 Pro build 26200, Balanced power plan, one 1920×1080 60 Hz monitor at 100 % |
| Security | Windows Defender real-time protection on, no exclusions added |
| Background load | About 17–19 % CPU from other programs, including the owner's running Fyltrix |

## 3. Method

The tool is `tests/Fyltrix.PlacementProbe`. It opens the real main window hidden from view and never activated, with its own settings, caches and generated files. Benchmarks ran one at a time.

```powershell
$p = 'tests\Fyltrix.PlacementProbe\bin\x64\Release\net8.0-windows10.0.19041.0\Fyltrix.PlacementProbe.exe'
dotnet build tests\Fyltrix.PlacementProbe\Fyltrix.PlacementProbe.csproj -c Release -p:Platform=x64
& $p scale-data   C:\bench\scale C:\bench\data.json            # makes the files once
& $p scale-list   C:\bench\scale C:\bench\list.json 10000      # 1000, 10000 or 100000
& $p scale-search C:\bench\scale C:\bench\search.json
& $p scale-ops    C:\bench\scale C:\bench\ops.json D:\bench    # second drive is optional
& $p bench           C:\bench\std   C:\bench\std.json          # startup, idle, previews, tabs
& $p thumbnail-bench C:\bench\thumb C:\bench\thumb.json
```

Use full Windows paths with backslashes; `bench` and `thumbnail-bench` time out with forward slashes. The `scale-*` commands refuse a folder that holds other files. File operations use the same Windows call as Fyltrix, but silent and without the Recycle Bin.

## 4. Startup, idle and previews

Three runs. The probe starts the window directly, without the launcher.

| Measurement | Runs |
|---|---|
| Process start to first folder listed (warm) | 2.17 / 2.15 / 2.37 s |
| Idle CPU, Fyltrix process | 0–1.6 ms per second |
| Idle CPU, preview engine processes (pane open) | 39–47 ms per second, about 4 % of one core |
| Private memory at start: Fyltrix / preview engine | 102–104 MB / 139–142 MB |
| Private memory after previews: Fyltrix / preview engine | 129–135 MB / 664–667 MB |
| Preview engine after hiding the pane | 0 processes |
| Open a 320-item folder, median per run | 142 / 144 / 158 ms |
| Open a 20,000-file folder, median per run | 317 / 395 / 392 ms |
| Text, code and Markdown preview | 188–427 ms |
| JSON preview | 661–897 ms |
| Tabs: private memory after opening and closing 12, three times | 143–182 MB; no steady growth in managed memory or handles |

## 5. Folder size

Local SSD. 1,000 and 10,000 files: three runs. 100,000 files: two runs. Each value is one run.

| Measurement | 1,000 | 10,000 | 100,000 |
|---|---|---|---|
| Open the folder, median (ms) | 133 / 205 / 221 | 251 / 268 / 250 | 981 / 1,273 |
| Longest input wait while opening (ms) | 204 / 264 / 315 | 283 / 349 / 359 | 716 / 834 |
| Sort by name (ms) | 85 / 133 / 165 | 195 / 221 / 192 | 742 / 832 |
| Filter by typing (ms) | 30 / 52 / 59 | 93 / 91 / 94 | 46 / 53 |
| Page down in Details, median (ms) | not valid ¹ | 20 / 27 / 27 | 16 / 19 |
| Page down in Details, p99 (ms) | not valid ¹ | 46 / 62 / 65 | 32 / 35 |
| Page down in 96 px tiles, median (ms) | not valid ¹ | 30 / 44 / 46 | 32 / 36 |
| Page down in 96 px tiles, p99 (ms) | not valid ¹ | 43 / 77 / 207 | 43 / 56 |
| **Select All (ms)** | **87 ² / 1,419 / 1,447** | **758 ² / 13,710 / 20,076** | **7,400 ² / 8,406 ²** |
| Private memory with the folder open (MB) | 109 (first run) | 108 (first run) | 148 / 164 |

¹ The list ended before 100 pages, so most steps did nothing.
² Files had just been written or checked, which makes the access checks much faster.

**Why Select All is slow.** Every selected file is checked and opened on the UI thread. Those checks alone took 94 s for 100,000 files that had not been touched recently. In an earlier run they took about 73 s, with Windows Defender using CPU at the same time. Two other 100,000-file runs were stopped by a time limit while still in Select All, after more than 70 s in one of them.

**Where opening 100,000 files goes:** listing 75–110 ms, building items about another 110–140 ms, icons and types 244–319 ms (all in the background), name sort 330–428 ms (on the UI thread).

## 6. Search

Three searches each, over 111,000 files in three folders, with a warm cache. The result count was checked against the disk.

| Query | Matches | First result, median | Finished, median (max) |
|---|---:|---:|---:|
| `part42.xml` | 143 | 157 ms | 285 ms (335) |
| `part4` | 12,586 | 24 ms | 371 ms (516) |
| no match | 0 | – | 253 ms (266) |

## 7. File operations

Three runs each: median (min–max). The source files are on the SSD.

| Operation | To SSD | To hard disk |
|---|---:|---:|
| Copy 1,000 × 4 KB files | 4.49 s (4.34–4.54) | 4.47 s (4.29–4.61) |
| Copy one 256 MB file ³ | 0.11 s (0.11–0.95) | 0.15 s (0.13–0.17) |
| Move that folder within the drive | 113 ms (109–151) | 93 ms (89–100) |
| Delete 1,000 files permanently | 529 ms (482–540) | 496 ms (475–559) |
| Extract a ZIP (1,000 small files and 256 MB) | 1.56 s (1.49–2.42) | not measured |

³ This is the time until Windows accepted the data in memory, **not** disk speed.

Small files take about 4.5 ms each on both drives, so the disk is not the limit there. The cause was not isolated.

During 3,000 small-file copies, opening folders took 70 ms (median) and 221 ms at worst.

## 8. Thumbnails

72 generated pictures, three runs.

| Measurement | Runs |
|---|---|
| First load at 256 px | 770 / 1,390 / 411 ms |
| Load again from memory | 0.5–0.6 ms |
| 20 pages of a 5,000-file grid | 755 / 1,719 / 1,608 ms |

These vary too much to detect small changes. Windows' own thumbnail cache was not controlled.

## 9. Not measured

| Item | Why |
|---|---|
| Cold startup | Needs a restart or administrator rights to empty the Windows file cache |
| Startup of the installed app through the launcher | Would start a second copy beside the owner's running one |
| Frame rate on screen | The test window is hidden; page times cover UI-thread work only |
| Recycle Bin delete | Would use the real Recycle Bin |
| True speed of large copies | Needs files larger than memory |
| Network, USB and slow drives | None available |
| Explorer and RustyFiles comparison | Not run |
| Content search, long sessions, GPU use | Not covered by the tools |

## 10. Proposed regression budgets (owner approval needed)

Compare the median of at least three runs on this computer with the machine otherwise idle.

| Measurement | Proposed limit |
|---|---|
| Startup to first folder | 2.6 s |
| Open 10,000 / 100,000 files | 320 ms / 1.5 s |
| Page down, 10,000 files, median: Details / tiles | 35 ms / 55 ms |
| Private memory at start (Fyltrix process) | 125 MB |
| Search 111,000 files | 0.6 s |
| Select All | No limit until R1 is fixed. Target after the fix: 100 ms for 1,000 files, 500 ms for 10,000 |

## 11. .NET 10 comparison (Stage 0.5)

Measured 2026-12-28 on the same computer, with .NET 8 (8.0.34) and .NET 10 (10.0.16) builds run in alternating order. Each value is the median of three runs; two runs for 100,000 files and file operations. Raw results: [STAGE05_BENCHMARK.json](STAGE05_BENCHMARK.json).

| Measurement | .NET 8 | .NET 10 | |
|---|---:|---:|---|
| Startup to first folder | 1.51 s | 1.68 s | **slower, every run** ¹ |
| First thumbnail grid ready | 574 ms | 638 ms | slower ¹ |
| Private memory at start | 100 MB | 99 MB | same |
| Private memory after closing the preview | 140 MB | 152 MB | slightly higher |
| Open 10,000 / 100,000 files | 205 / 1,080 ms | 223 / 992 ms | mixed |
| Sort 100,000 by name / by date | 765 / 248 ms | 615 / 374 ms | faster / slower ² |
| Page down, 10,000 files: Details / tiles | 23 / 35 ms | 24 / 32 ms | same |
| Search, many matches | 380 ms | 364 ms | same |
| Search, no match | 141 ms | 263 ms | slower; within the Stage 0 range (133–266 ms) |
| Copy 1,000 small files | 4.76 s | 4.67 s | same |
| Worst input wait during a copy | 277 ms | 207 ms | better |
| Create a ZIP | 8.9 s | 7.2 s | faster |
| Select All, 10,000 files | 773 ms | 770 ms | same; R1 still applies ³ |

¹ Fyltrix's code is compiled while it starts. In a test build with precompiled code (`PublishReadyToRun`), .NET 10 started in 1.49–1.50 s against 1.61–1.68 s without it, which closes the gap. That build was about 37 MB larger. It is **not** enabled; this is an owner decision. The first launch of a new build took 6–18 s in this test and is left out.
² Cause not isolated. Date sorting is the first sort in each run.
³ The files had just been created and checked, which is the fast case described in section 5.

All values are inside the budgets proposed in section 10.

## 12. Large selections after Stage 0.6

Measured 2026-12-29 on the same computer, .NET 10. Three runs for 1,000 and 10,000 files, one for 100,000. Raw results: [STAGE06_BENCHMARK.json](STAGE06_BENCHMARK.json).

| UI-thread time | Before | After |
|---|---:|---:|
| Select All, 1,000 files | 87 ms to 1.4 s | 13–14 ms |
| Select All, 10,000 files | 0.76 s to 20 s | 31–34 ms |
| Select All, 100,000 files | 7.3 s to over a minute | 284 ms |
| Right-click menu, 10,000 selected | not measured | 115–120 ms |
| Refresh with 10,000 selected | 12 s ¹ | 193–206 ms |

"Before" depends on whether the virus scanner had checked the files recently. ¹ Measured part-way through the fix, with the file checks already moved off the UI thread; the original was not measured.

The proposed Select All budget (100 ms for 1,000 files, 500 ms for 10,000) is met. The file checks still run, but in the background; for 100,000 files they can take over a minute there, and a new selection cancels them.

Known limit: restoring a *partial* selection still slows down with size. Half of 10,000 files is quick (209–251 ms including the listing); a large part of 100,000 was not measured.

## 13. Large folders after Stage 4B

Measured 2026-12-30 on the same computer, .NET 10, before (`8fee4f5`) and after, one directly after the other. Five rounds each in one window; medians, worst value in brackets. New command: `scale-pause <root> <result.json> <1000|10000|100000>`. "Wait" is the longest time an input would have waited; "total" is until the rows are on screen.

100,000 files:

| Action | Wait before | Wait after | Total before | Total after |
|---|---:|---:|---:|---:|
| Open | 393 ms (519) | 65 ms (127) | 708 ms | 550 ms |
| Refresh | 380 ms (489) | 50 ms (110) | 756 ms | 567 ms |
| Sort by name | 569 ms (788) | 63 ms (105) | 567 ms | 359 ms |
| Sort by type | 427 ms (640) | 63 ms (96) | 426 ms | 220 ms |
| Sort by size | 253 ms (379) | 64 ms (109) | 258 ms | 172 ms |
| Sort by date | 96 ms (221) | 63 ms (126) | 98 ms | 94 ms |
| Group by date | 442 ms (645) | 105 ms (151) | 449 ms | 222 ms |
| Stop grouping | 317 ms (318) | 79 ms (95) | 311 ms | 173 ms |

10,000 files: opening waits 54 ms instead of 128 ms, sorting by name 59 ms instead of 88 ms. The other sorts were already short; they gain little (sorting by date takes 78 ms in total instead of 49 ms, because it now goes through the background).

**With many files selected**, WPF looked for each selected file in the whole list. This was the known limit of section 12. 100,000 files, one run, longest wait:

| Selected | Sort before | Sort after | Refresh before | Refresh after |
|---|---:|---:|---:|---:|
| 10,000 files | 3.6 s | 0.17 s | 0.42 s | 0.15 s |
| 50,000 files | 22.1 s | 0.35 s | 4.9 s | 0.32 s |

Scrolling, filtering and Select All did not change. In a single round, scrolling in Details looked slower (11 ms a page before, 18 ms after). Repeating it six times in one window gave 16–18 ms for both versions from the second round on, so this is an effect of the first measurement.

## 14. Instant search after Stage 4A

Measured 2026-12-30 on the same computer: median of five searches each, file system cache warm, and every result compared with the search on the disk (always the same files). New command: `scale-index <root> <result.json> <own | folder>...`; it reads names only and writes counts and times.

| Folders | Names | First reading | Search on the disk | With the index | First result |
|---|---:|---:|---:|---:|---:|
| The owner's six own folders (SSD) | 3,766 | 0.55 s | 95–102 ms | 1–3 ms | 1 ms or less |
| `C:\Program Files` (SSD) | 28,310 | 1.1 s | 151–174 ms | 0.5–3 ms | 2 ms or less |
| Test files, 111,000 in three folders (SSD) | 111,006 | 2.6 s | 71–125 ms | 0.5–3 ms | – |
| The project folder (hard disk) | 8,339 | 0.13 s | 73–83 ms | 0.3–2 ms | under 1 ms |

**Very common names gain nothing in total.** When a large part of all files matches, every folder is read anyway: 6,000 of 28,000 took 82 instead of 157 ms, but 19,000 of 28,000 took 209 instead of 193 ms, and all 111,000 took 354 instead of 213 ms. The first results still show within a millisecond.

The index of the own folders is 226 KB on the disk; with 111,000 names it is 4.7 MB, and the program uses about 14 MB more memory. Reading a whole large tree on the hard disk with an empty cache was stopped after 85 seconds; how much the index saves there was not measured.
