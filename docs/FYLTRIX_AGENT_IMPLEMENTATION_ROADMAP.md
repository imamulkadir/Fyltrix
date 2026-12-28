# Fyltrix — Agent-Ready Modernization & Expansion Roadmap

> **Status:** Proposed implementation contract; no implementation authorized merely by reading this file.  
> **Owner approval:** Required before each stage, before risky desktop/system actions, and before any release.  
> **Target project:** `D:\Tools\Fyltrix` (`https://github.com/imamulkadir/Fyltrix`)  
> **Reference product:** Files (Files Community) for visual design principles; RustyFiles for selected feature ideas and performance methodology.  
> **Primary objective:** Modernize the Windows file manager **without losing, silently altering, degrading, or skipping any existing functionality**.

---

## 0. Non-negotiable instructions to all implementing agents

1. **Read `AGENTS.md` first and follow it.** Then read `README.md`, `CHANGELOG.md`, `docs/PROJECT_PROGRESS.md`, `docs/IMPLEMENTATION_STATUS.md`, relevant architectural/design reports, source, and tests. This roadmap supplements but does not replace repository policies. Where instructions conflict, stop and ask the owner.
2. **Investigate current source before planning or editing.** This document describes goals, not proof that a feature is absent or broken. The repository may have advanced since the roadmap was written. Identify existing implementations, overlap, and code ownership before changing anything.
3. **Never skip or remove existing features to simplify implementation.** Do not silently remove menu actions, view types, file-operation semantics, keyboard shortcuts, previews, integrations, settings, accessibility, or supported workflows. If a change genuinely requires a behavioral tradeoff, document it and obtain explicit approval *before* implementation.
4. **No autonomous Git mutations.** Do not create branches or worktrees, commit, push, pull/rebase, merge, tag, publish releases, reset, stash, or discard changes. Work on the currently approved `master` checkout; inspect status and preserve all user/uncommitted edits. Provide a suggested Conventional Commit message after each stage; the owner performs Git actions.
5. **Do not modify the owner's personal files or settings during tests.** Use disposable fixtures, isolated settings/cache roots, isolated build outputs and safe test directories. Never run the actual installer/updater, elevated commands, shell-replacement experiments, real-cloud mutations, or desktop-controlling UI tests without approval.
6. **No implicit scope expansion.** Implement **one stage only**, prove acceptance, report, **STOP**, and await owner approval before continuing. A stage can be subdivided if risk requires. The owner may change order explicitly.
7. **Do not equate builds with feature acceptance.** Automated unit/integration tests, visual Windows interaction checks, and performance measurements have distinct evidence requirements. Never claim a test ran or a visual check passed without evidence.
8. **Architecture before cosmetics.** Maintain responsiveness, bounded memory/CPU, crash safety, correct cancellation, reliable persistence, security, and Windows 10/11 compatibility. Avoid invasive rewrites unless a measured or demonstrated problem warrants them and the owner approves.
9. **Prefer shared services over parallel implementations.** Reuse the established navigation, file-operation, preview, thumbnail, command, settings, updater, diagnostic and Windows Shell services.
10. **No feature may ship with a known critical data-loss, security, update-recovery, or regression defect.** Block the stage, describe the issue and propose a remedy rather than hiding it.

### Definition of **preserve current functionality**

Every existing behavior is presumed part of the compatibility contract, including undocumented behavior found during audit. Each stage must maintain a versioned **feature and regression inventory** with tests or manual acceptance references. “Still compiles” is not sufficient. Any changed behavior must be documented and approved.

### Files maintained by the implementing agent

Create or update within the repository, only when authorized and without overwriting existing content:

- `docs/ROADMAP_EXECUTION_STATUS.md` — authoritative stage tracker (proposed, approved, in progress, verified, blocked; dates, source revision, evidence).
- `docs/FEATURE_REGRESSION_MATRIX.md` — pre-change inventory of existing features, tests and manual checks, updated each stage.
- `docs/PERFORMANCE_BASELINE.md` — reproducible local benchmark methodology and measured results, with environment and raw evidence paths.
- `docs/PROJECT_PROGRESS.md` and `docs/IMPLEMENTATION_STATUS.md` — existing project status files, updated after each authorized stage.
- `README.md` / `CHANGELOG.md` — only when user-facing features actually change; preserve historical information.

Do not modify `AGENTS.md` unless explicitly authorized. Do not overwrite other agents' work.

---

## 1. Intended product direction and approved preferences

**Product:** Fyltrix — “Your Files. Your Rules.” A Windows 10/11 x64 file manager based on C#, .NET 8 and WPF.

**Selected principles:**

- **UI first:** Files-inspired visual structure — integrated tabs, compact address/breadcrumb bar, restrained toolbar, clean collapsible sidebar, rounded/bordered file panels, consistent spacing and typography. Use as a reference, **not a pixel-for-pixel reproduction** or copied proprietary brand assets.
- **Settings in an application tab:** No separate modal Settings window as the primary experience. Searchable, logically grouped, accessible, with live previews where safe. Rewrite UI if justified, **not** the persisted settings contract without migration.
- **Preferred logo inspiration:** The owner likes a **minimal bright-green connected/link/flow symbol centered on a very dark rounded-square background** (reference image previously shared). This is **inspiration, not final approved artwork**. Produce distinct original concepts, test recognizability at 16/24/32/48 px and light/dark environments, and request selection before replacing official assets.
- **Independent background transfers:** Closing the main Fyltrix window should not force cancellation or require waiting for large copy/move jobs. Operations should continue safely under an independently managed worker with discoverable status; a deliberate **Exit completely** must use a safe confirmation policy.
- **Smooth updates:** One coherent, user-approved install/restart handover, automatically closing ordinary Fyltrix windows when safe, protecting active transfers, and preserving signing/verification/recovery/rollback.
- **Performance:** Establish reproducible baselines before changing UI architecture; improve measured bottlenecks rather than rewriting WPF purely on speculation.

**Selected RustyFiles-inspired features (all must be addressed, none omitted):**

1. Dual-pane explorer.
2. Advanced tabs: reorder, detach, pin, rename and reopen.
3. Reproducible performance benchmark suite.
4. Persistent, fast indexed filename search.
5. Advanced transfer manager: pause/resume, queues, speed caps and optional verification.
6. FTP/SFTP browsing and transfers.
7. Cloud locations: Google Drive, Dropbox and OneDrive (secure user opt-in).
8. Remappable keyboard shortcuts.
9. Optional default file-manager integration (supported Windows paths / Win+E where feasible, with reversibility).

**Out of scope unless subsequently approved:** replacing the Windows desktop/taskbar/Start menu, an experimental full shell replacement, cross-platform rewrite, AI-generated facsimile UI, forced cloud accounts, ads or telemetry, and wholesale replacement of native WebView2 PDF rendering.

---

## 2. Mandatory Stage 0 — Audit, baseline, and architecture feasibility (do this first)

**Goal:** Establish an evidence-backed map of existing behavior and measurable performance *before implementing Phase 1*. This is a prerequisite, **not permission to start UI implementation**.

### 0A — Repository and feature inventory

- Record repository revision, version, build configuration, branch, dirty files and toolchain. Inspect current `AGENTS.md` and docs.
- Inventory all current capabilities (section 10 below) by feature, command entry points, keyboard access, data/persistence contract, known tests and manual checks.
- Trace navigation/tab state, window ownership, Settings persistence, context menus, file operations, previews, PDF annotations, thumbnail pipeline, update protocol and launcher, shell integrations, archives, search, automation and sharing.
- Identify which previously requested fixes are **already implemented** and which need owner acceptance; do **not** reimplement merely because they appear in old requests.
- Document non-functional guarantees: startup, large-folder responsiveness, memory, accessibility, offline behavior, failure handling, recovery, supported Windows/DPI conditions.
- Record major risks, coupling, migration requirements, and current tests that may not cover them.

### 0B — Repeatable benchmark baseline

- Build a safe benchmark harness against disposable fixtures for **cold/warm startup**, folder enumeration **1K/10K/100K files**, large-directory selection/scrolling (including p50/p95/p99 frame/UI latency where measurable), thumbnail readiness/cache behavior, file search first/final results, copy/move/delete (small batches and large files), archive extraction, CPU, private working set, idle usage, and responsiveness during transfers.
- Test a representative mix of HDD, SSD, unavailable/slow volumes or emulations **only where available**; do not invent devices or results.
- Use the **same hardware, data, warm-up strategy and measurement boundaries** when comparing with Windows Explorer / RustyFiles. Their public benchmark numbers are external claims, not Fyltrix measurements.
- Ensure fixtures and benchmark processes cannot modify personal files or user configuration. Report test CPU, OS, storage, build mode, raw logs and statistical treatment.
- Establish regression budgets based on measured baseline and owner approval. Do not assert arbitrary targets as achieved.

### 0C — Architecture decisions to present for approval

- A shared **location/provider abstraction** for local paths, shell/virtual folders, archives, FTP/SFTP and cloud, without requiring provider-dependent behavior inside every UI component.
- A shared **pane/tab/session state model** to allow navigation, independent views, file operations, tab types (folder, Settings, future special tabs) and restoring workspace state.
- A common **command registry** for toolbar, context menu, palette and keyboard shortcuts with availability checks.
- A **background transfer service protocol**: isolation, IPC, status queries, conflict prompts, cancellation, staged recovery, shutdown coordination and update handover.
- A **Settings UI/controller separation** with backward-compatible versioned settings and migrations.
- A safe **update lifecycle coordinator** preserving existing signed manifest, verified downloads, staging, health gate and rollback.
- A search-index approach compatible with non-NTFS fallback and opt-in/exclusions.

**Stage 0 exit:** Audit, feature matrix, baseline, architecture decision record, prioritized risks and test plan reviewed by owner. **STOP for approval.**

---

## 2A. Stages 0.5 and 0.6 — platform and reliability (added with owner approval, 2026-12-28)

Both follow Stage 0 and precede Phase 1. Findings R1–R13 are described in `docs/ARCHITECTURE_AUDIT.md`.

### Stage 0.5 — .NET 10 upgrade

- Move every project, CI, build scripts and current documentation from .NET 8 (out of support) to .NET 10 LTS. No feature or UI changes.
- Review the official .NET 9 and .NET 10 breaking changes that apply to Fyltrix.
- Repeat all test suites and the Stage 0 benchmarks on the same computer.
- Keep settings, update protocol, installer identity and signing unchanged.

**0.5 exit:** All suites pass, no unexplained performance regression, payload publish works, CI builds the native launcher and Setup. **STOP.**

### Stage 0.6 — Reliability fixes

- R1: selecting many files must not freeze the window; commands keep their current availability rules.
- R2: an Undo that fails stays available for another try.
- R3: an unreadable `settings.json` is kept, not silently replaced; failed saves are reported.
- Tests must not be able to hang on a modal error dialog.

**0.6 exit:** Each fix has a test that fails without it; Select All meets the approved budget; full regression suite passes. **STOP.**

---

## 3. Phase 1 — Cohesive UI, Settings and branding (**FIRST implementation priority**)

The UI must be modernized **without reducing navigation functionality**. Design dual-pane support upfront, but do not silently treat Phase 2 dual-pane functionality as delivered.

### Stage 1A — Visual design system and main window

- Define reusable tokens/components for spacing, typography, elevation/borders, radii, focus, selection, buttons, icon treatment, light/dark/system themes and density **Comfortable / Default / Compact**.
- Modernize integrated tabs/title bar, actionable breadcrumb/address bar, back/forward/up, minimal context-sensitive toolbar, sidebar groups (Home, Pinned/Favourites, Drives, Cloud where connected, Network, Tags), main file surface and status bar.
- Match Files-inspired structural clarity, but retain Fyltrix identity and differentiated functionality; **do not copy Files assets or code**.
- Plan space for one or two panes, resizable preview, search/results, archive entries and future provider-specific banners without layout instability.
- Retain keyboard and screen-reader behavior, per-monitor DPI, narrow windows, Windows 10/11 focus/taskbar behavior, active operations, touch targets and reduced-motion preferences where supported.
- Refactor incrementally; snapshot original UI behaviors and preserve controls. Validate light/dark theme screenshots, scaling and minimized/maximized state.

**1A exit:** Owner-approved visual design, working UI, full navigation regression suite, real Windows visual acceptance. **STOP.**

### Stage 1B — Settings as a first-class tab

- Replace Settings *presentation*, not settings semantics: use an application tab with category navigation, search, optional real-time previews, clear description/dependency/validation/error states, reset and optional restart-required indicators.
- Preserve every existing settings category, setting key/value/default, validation, profile migration, customization (toolbar, context menu, shortcuts as currently supported), download paths, themes, preview options, automation, update preferences and advanced options.
- Keep Settings tab separate from filesystem folder paths/history; ensure multiple windows/tabs and app restarts cannot corrupt Settings state. Define one-tab vs multiple-tab policy explicitly.
- Preserve committed versus pending changes, including Cancel/Apply semantics if present; avoid auto-saving half-completed edits. Ensure tab can be closed without losing changes, using appropriate confirmation when necessary.
- Integrate Updates into Settings tab and allow the update coordinator to close this tab automatically after approval and safety checks.
- Verify opening Settings does not block transfers, navigation or Compare; test Settings while tab switching, closing, restarting, restoring state, and during updates.
- Full rewrite is permitted **only if** incremental reuse fails clean architecture/UX criteria, with a migration/rollback plan approved first.

**1B exit:** Feature-by-feature settings parity matrix, storage/migration regression passes, UI accessibility and Windows behavior proven. **STOP.**

### Stage 1C — Original logo exploration and controlled brand migration

- Use the user's uploaded green linked-flow-on-dark reference as **aesthetic inspiration**. Create 3–5 distinct **original** geometric mark candidates, not a literal appropriation of another brand's logo.
- Show variants at 16/24/32/48/64/128/256/512 px, taskbar, title bar, dark/light background, installer, splash, GitHub and promotional context.
- Verify silhouette, contrast, antialiasing and recognizable small-size simplified version; do not use a low-resolution bitmap as the master.
- **Do not replace branding until the owner chooses a candidate.** Then generate/maintain clean vector master, PNG sizes and ICO, and update all branding references consistently.
- Preserve application identity / Windows taskbar grouping / installer upgrade associations where necessary; update branding tests and docs.

**1C exit:** Owner-selected design, all outputs integrated and visually verified, no app-identity regression. **STOP.**

> Phase 1 is first in implementation priority; Stage 0 benchmarking must precede it. Within Phase 1, execute 1A → 1B → 1C unless owner explicitly revises the order.

---

## 4. Phase 2 — Navigation, dual panes, advanced tabs and customizable shortcuts

### Stage 2A — Dual-pane browsing

- Two separately navigable, resizable panes with independent location, selection, sort/group/view, scroll, search/filter scope, breadcrumbs and navigation histories.
- Explicit **active-pane** targeting for every command, context menu, destination, status bar, preview and keyboard shortcut; visually indicate focus clearly.
- Support drag/drop, direct Copy/Move to other pane, conflict handling, cross-drive operations and folders/archives **only where supported** by underlying location provider.
- Keep single-pane mode fully functional. Persist pane configuration safely; preserve existing tab/session behavior.
- Maintain independent preview behavior and existing Compare / folder sync; do not mix up left/right comments, file operation targets or selection.
- Test stale async results, rapid switching, multi-window, network failures, ACL issues and large-folder virtualization.

**2A exit:** Full existing single-pane parity plus two-pane acceptance and no misdirected file operations. **STOP.**

### Stage 2B — Advanced tab management

- Drag to reorder; detach to a new Fyltrix window; pin; rename/display custom labels; close/reopen recently closed tabs; duplicate tabs; maintain tab history.
- Define move/copy semantics of detach and preservation of active pane, Settings tab, virtual locations and in-progress previews.
- Maintain keyboard/mouse tab behaviors, overflow menus, hover-on-drag navigation, state restoration, window focus and multi-monitor placement.
- Pinned tabs must have predictable close/restore behavior; custom labels must not overwrite actual filesystem names.

**2B exit:** Cross-window and restart tab invariants tested, including crash/recovery fixtures. **STOP.**

### Stage 2C — Custom keyboard shortcuts

- Build on the existing command registry rather than hardcoding duplicate input routes. Support remapping file operations, navigation, tab/pane, preview, search and tools.
- Detect collisions with existing Fyltrix accelerators and system-reserved shortcuts; offer per-command reset, reset-all, search, import/export only if approved.
- Preserve default shortcuts and existing behavior for users without overrides; persist mappings with version-compatible migrations.
- Verify modifiers, focus-sensitive text controls, virtual views, accessibility and keyboard layouts. Prevent dangerous permanent delete shortcuts from bypassing safety confirmation.

**2C exit:** Command parity and conflict tests pass; owner approves. **STOP.**

---

## 5. Phase 3 — Independent background operations and seamless update lifecycle

> **Critical:** This phase can cause data loss if incorrectly implemented. No fake pause/resume, unverified resume offsets, or forced shutdown of active file operations. Require independent test fixtures and explicit owner approval for real desktop/update acceptance.

### Stage 3A — Transfer service architecture and independently managed worker

- Map current Windows Shell file-operation engine/progress/conflicts/undo, and identify operations that can safely move to a worker and those that must retain Windows Shell delegation.
- Design a separate managed worker process (or equivalently isolated service) that can continue **after all main Fyltrix windows close**. Make lifetime and executable version compatibility explicit.
- IPC protocol: authenticated/local-user scoped connection, job ID, immutable sources/destination snapshot, state/progress, errors, safe conflict-response messages, cancel, reconnect, lifecycle and telemetry-free diagnostics.
- UI: compact operation indicator and Transfer Center accessible on reopening, system notification/tray if needed. Avoid blocking browsing with modal progress windows.
- Distinguish **Close window**, **Exit completely**, **Stop all operations**, logout/shutdown, update pending, and crash. Never claim work survives Windows shutdown without proven persistence/recovery guarantees.
- Validate path/collision handling, permissions, volume removal, network disconnect, clipboard changes, duplicate requests, concurrent jobs, conflict decisions, partial moves, disk full, and app/worker restart.
- Preserve existing operation semantics, Recycle Bin, undo/redo and progress; if an operation cannot be safely isolated, explain before changing it.

**3A exit:** Closing main UI leaves a validated active job progressing and visible on reopen, with safe complete-exit policy. **STOP.**

### Stage 3B — Advanced Transfer Center

- Implement bounded job queue, explicit concurrency limits, per-job pause/resume **where safely supported**, cancel, retry, bandwidth limits, progress/throughput/ETA, history and optional post-copy verification.
- Define pause as pausing I/O without losing correctness. For restart-resume, prove integrity of partial target data; otherwise mark as restart-from-beginning and provide safe cleanup.
- Conflict dialogs must not prevent unrelated navigation, nor accidentally answer the wrong job; support replace/skip/keep both/apply-to-all according to existing file-operation behavior.
- Verification must be optional, accurate about cost, and fail visibly on mismatch; never silently treat a checksum mismatch as success.
- Jobs should not race with tabs, navigation, Settings or worker version changes. Avoid unbounded queues, threads, disk writes and memory use.

**3B exit:** Verified transfer state machine, corruption/cancel tests, long-copy UX and performance evidence. **STOP.**

### Stage 3C — Unified update workflow

- Preserve existing signed release metadata, integrity verification, staging, stable launcher, health checks, rollback and per-user data isolation.
- UX: detect/download/verify quietly when configured → “Update ready” → **Install and Restart** → safely coordinate Settings/tab/Compare/Preview and other ordinary windows → stop/defer incompatible work → updater handover → verified install → restart correct version and restore supported workspace.
- Handle active workers: define explicit protocol for finishing, deferring or coordinating transfer jobs before changing binaries; do not terminate active transfers silently or install an incompatible worker over running state.
- Ensure no manual closure of Settings or Update UI, no duplicate UAC/prompt loops, no false installation success, no duplicate application instances, and clear cancel/failure recovery.
- Test installed vs portable distribution separately according to actual supported update model; rollback and version migration must remain valid.

**3C exit:** Safe, repeatable updater handover with windows open and with active jobs, test and owner-approved Windows acceptance. **STOP.**

---

## 6. Phase 4 — Search and targeted performance optimization

### Stage 4A — Persistent indexed filename search

- Keep existing advanced recursive search (name, wildcard/regex, content, dates, size, tags) working. Indexed name search is an acceleration layer, **not a feature-reducing replacement**.
- Index filenames/paths/metadata as needed, with privacy-aware default scope, user-controlled exclusions, rebuild/delete-index options, bounded background resource usage and progress/status.
- Investigate NTFS USN Journal incremental updates and supported permissions; provide fallback for non-NTFS, removable/network/remote/cloud paths. Validate renames, moves, deletes, junctions, symlinks, unavailable drives, duplicate names, ACLs, system paths and stale index repair.
- Prevent indexing sensitive hidden/system locations contrary to explicit user preferences. Avoid mandatory cloud search, account sign-in or transmission of file metadata.
- Measure first-result/final-result latency and index startup/update cost. Results must be accurate and indicate if index is incomplete.

**4A exit:** Correctness tests, documented fallback, accurate measured speed, no regression to advanced search. **STOP.**

### Stage 4B — Profile-driven optimization

- Re-run Stage 0 scenarios on identical hardware/fixtures. Profile critical path before changing implementation.
- Prioritize UI-thread stalls, WPF virtualization/container recycling, large-folder enumeration, sorting/filtering, thumbnail request scheduling and cache invalidation, WebView2 resource lifetime and idle background CPU.
- Transfer improvements only where safe, with proof on both small-file batches and large files. Never bypass Windows filesystem semantics or compromise durability for benchmark scores.
- Monitor p50/p95/p99, memory, CPU, disk and responsiveness; document regressions as well as improvements. Performance changes must keep existing results and user semantics.

**4B exit:** Owner-approved benchmark delta with no unexplained regression outside agreed budget. **STOP.**

---

## 7. Phase 5 — FTP/SFTP and cloud storage as native locations

**Architectural prerequisite:** Provider abstraction from Stage 0, navigation/tab integration from Phase 2, worker+transfer semantics from Phase 3. Do not scatter remote-specific cases across each UI handler.

### Stage 5A — FTP / SFTP explorer

- Treat remote servers as named, discoverable locations in sidebar/tabs/panes, with navigation, refresh, upload/download, supported rename/move/delete/create and clear capability indicators.
- Use secure credential storage, safe per-user scope, host-key verification for SFTP, secure defaults and explicit warnings for plaintext FTP. Do not ignore TLS/host-key verification failures.
- Handle disconnect/reconnect, partial upload cleanup, network latency, path encoding, permissions, large files, symlinks, transfer progress, cancellation, retries and conflicts.
- Preserve local-only usability when remote locations are unavailable; never block main UI thread.

**5A exit:** Disposable local SFTP/FTP test-server integration, security review, failure-case tests, owner approval. **STOP.**

### Stage 5B — Cloud storage locations

- Offer Google Drive, Dropbox and OneDrive through a reviewed provider/API integration or a clearly disclosed rclone-based optional adapter, following owner decision.
- User opt-in; tokens/credentials stored securely, minimally scoped, revocable and never logged. No forced sign-in to use local Fyltrix.
- Map provider capabilities accurately (virtual folders, pagination, metadata, revisions, server-side copy/move, upload conflict semantics, quotas, rate limits, eventual consistency, sharing links and offline/disconnect).
- Integrate with transfer manager and provider abstraction; distinguish placeholders or cloud-only files from locally cached files.
- Test with mocks and controlled test accounts. **No real cloud write/delete/upload without owner approval.**

**5B exit:** Provider-by-provider capability matrix, safe authentication, integration tests, data-safety validation. **STOP.**

---

## 8. Phase 6 — Optional Windows default-file-manager integration

- Research documented/supported Windows mechanisms for folder launching, `Win+E`, supported shell verbs/protocols and optional default file manager behavior on each supported OS build.
- **Do not claim** Windows supports one universal default-explorer switch. Do not use brittle forced shell replacement, Explorer termination, Winlogon shell changes or global hooks just to imitate Explorer.
- Provide opt-in with explicit capabilities and limitations, a reversible registration/unregistration path, recovery instructions, compatibility for other apps' folder-opening workflows and proper installer/uninstaller cleanup.
- Do not hijack Open/Save common dialogs unless separately researched and approved as an additional project.
- Test only in an isolated VM or safe test profile with owner approval for registry/system effects.

**Phase 6 exit:** Supported OS-specific integration demonstrated, reversible, with explicit limitations and no regression to ordinary Explorer. **STOP.**

---

## 9. Cross-stage dependency and order rules

| Order | Stage | Must be in place before starting | Owner sign-off |
|---|---|---|---|
| 0 | Existing-behavior audit, performance baseline, architecture | Repository policies | Required |
| 0.5 | .NET 10 upgrade | Stage 0 | Approved 2026-12-28 |
| 0.6 | Reliability fixes (R1, R2, R3) | 0.5 | Required |
| 1A | UI design system / main window | Stage 0, 0.5, 0.6 | Required |
| 1B | Settings tab / parity-preserving migration | 1A | Required |
| 1C | Logo candidates and approved brand migration | 1A design tokens; owner selects final logo | Required |
| 2A | Dual panes | 1A; pane-state design from Stage 0 | Required |
| 2B | Advanced tabs | 2A state contract | Required |
| 2C | Custom shortcuts | Shared command map | Required |
| 3A | Independent worker | Stage 0 file-operation protocol | Required |
| 3B | Transfer center | 3A | Required |
| 3C | Seamless updates | 1B, 3A/3B lifecycle protocols | Required |
| 4A | Indexed search | Stage 0 baseline; search compatibility plan | Required |
| 4B | Performance optimization | Stage 0 baseline; relevant preceding implementations | Required |
| 5A | FTP / SFTP | Provider model; 2A; 3A/3B | Required |
| 5B | Cloud providers | 5A provider learnings; secure credential model | Required |
| 6 | Default file manager | Navigation and lifecycle stabilized | Required |

Do not jump to the next phase just because the previous stage compiles. Stage 1A is the **first feature implementation**, but Stage 0 audit is mandatory ahead of it. Design the UI to anticipate eventual dual panes while implementing the approved stages separately.

---

## 10. Mandatory existing-feature preservation matrix

Create a more detailed inventory from the actual repository. At minimum validate these feature families after every stage that touches their dependencies:

| Area | Existing Fyltrix behaviors to preserve |
|---|---|
| Navigation | Tabs, back/forward/up, clickable breadcrumb/address editing, drives, favourites, recent/Quick Access, search results, startup state restoration, multi-monitor placement, grouping and per-folder view settings |
| Views | Details/List, thumbnail/icon modes, sort/filter/group, correct file-type icons, visible thumbnail prioritization, virtualization, selection/marquee, hover/focus, date grouping |
| File operations | Cut/copy/paste, multi-selection, drag/drop, recycle/permanent delete (Shift+Delete safety), undo, numbered rename and advanced batch rename, conflicts, progress and cancellation, external clipboard, image clipboard paste |
| Windows Shell | Context-action icon row, full vertical context menu, Run as administrator, Git Bash, Send to Desktop .lnk, Properties/Open with, current default Explorer interoperability |
| Previews | Images/zoom, media and subtitles, documents, Markdown, code/JSON/CSV, archives, shell preview handlers, hex, Space Quick View, preview lifecycle and WebView2 recovery |
| PDF / Compare | Native PDF text selection/search/zoom, annotation extraction, comments list/popups, annotation navigation/fallbacks, PDF Compare on each side, sync scroll, text diff, folder comparison/synchronization |
| Productivity | Advanced search, templates, duplicate finder, folder analyzer/treemap, checksums, PDF/image/media tools, tags, custom actions, palette, automation and dry-run |
| Sharing / Networking | Local HTTP tokenized LAN share/expiry/revoke, optional firewall handling; no unexpected inbound exposure |
| Settings / Appearance | All persisted settings, themes, custom toolbar/context menus, folder preferences, shortcuts, user profile/data migration, Window state, update preferences |
| Updater / Packaging | Signed release manifest, package verification, stable launcher, versioned payloads, installer/portable semantics, install-and-restart handover, health checks, rollback, signed metadata and data preservation |
| Accessibility / Reliability | Keyboard navigation, screen reader names, dark/light/system theme, high DPI, error reporting, cancellation, offline behavior, avoid UI-thread blocking, correct resource disposal |

For each stage, mark every relevant row: **unchanged and tested / changed and tested / manual test pending / blocked / not applicable with reason**. A relevant row cannot be silently omitted. Maintain at least one end-to-end regression sweep for the whole application before any release.

---

## 11. Quality gates and tests (mandatory at every stage)

### Before coding

- Confirm owner approval for **that stage** and the currently intended acceptance criteria.
- Confirm source revision, dirty worktree and existing tests. Identify invariants; write reproduction cases and failing tests for defects where feasible.
- Confirm no required feature is being deleted or downgraded.

### During implementation

- Use smallest safe changes, shared services, explicit ownership, cancellation, bounded concurrency, resource disposal and responsive UI scheduling.
- Add tests for positive cases, invalid input, cancellation, conflict, races, stale UI state, partial failure and recovery.
- For migrations, verify old settings/state survives and downgrade/rollback behavior is understood.
- Ensure every asynchronous action targets the correct tab/pane/location/operation, including after navigation and window closure.

### After implementation

1. Build application and affected test projects using **verified repository-supported commands** and isolated build outputs as needed.
2. Run focused new/modified tests, existing affected suites, update/installer/packaging tests when touched, then the full applicable regression suite.
3. Complete visual Windows acceptance for changed UI at supported DPI/theme/window sizes, with owner approval if testing touches active desktop. Offscreen or screenshot tests do not equal real interaction testing.
4. Run relevant performance scenarios against Stage 0 results; disclose any regression and investigate before acceptance.
5. Run accessibility and keyboard verification for changed controls.
6. Update all relevant documentation and matrix entries, including evidence paths and actual test counts. Do not invent passing results.
7. State any remaining blocker, unverified environment requirement or rejected approach explicitly.
8. **STOP. Await owner review, manual Git operation and approval before continuing.**

### Automatic stage blockers

Stop if any of the following occurs: data loss/corruption risk; incorrect file operation source/destination; loss of undo or safe delete; unauthorized credential exposure; false update success; broken rollback; major UI deadlock; broken native PDF selection/preview; persistent settings loss; inaccessible core keyboard workflow; substantial measured performance regression without owner-approved tradeoff; unhandled system-shell change; or failing mandatory tests.

---

## 12. Agent response template after **every stage**

```markdown
## Stage [ID] — [Title]
Status: Proposed | In progress | Implemented; pending manual verification | Verified | Blocked
Source revision: [hash]
Working tree before / after: [summary; unrelated edits preserved]

### Root cause / baseline / goals
[What actually existed and what was changed. No fabricated claims.]

### Implementation
[Important design choices, what was reused, migrations, safety controls.]

### Files changed
[Exact list and purpose.]

### Feature regression matrix
[Relevant families: verified / pending / blocked; evidence.]

### Verification
- Builds: [exact commands + results]
- Focused tests: [actual counts]
- Full tests: [actual counts]
- Manual Windows UI acceptance: [done with evidence / pending]
- Performance comparison: [hardware, fixtures, measurements / not run]
- Security/data integrity/recovery checks: [evidence]

### Known limitations and follow-ups
[Honest gaps.]

### Docs updated
[Paths.]

### Suggested Conventional Commit
`type(scope): description`

### Required owner decision
[Specific approval or blocker.]

STOP — Do not start the next stage without explicit approval.
```

---

## 13. How an AI implementation agent should begin

**First instruction to any coding agent:**

> Read `AGENTS.md` and this roadmap completely. Verify the actual `D:\Tools\Fyltrix` source, inventory working functionality and tests, inspect current Git status without mutating it, then execute **Stage 0 only**: repository/feature audit, reproducible benchmark baseline, and proposed architecture. Create accurate planning/status documents, report risks and findings, and **STOP for owner approval**. Do not change production behavior, begin UI implementation, install or update the application, control the desktop, or perform any Git mutation. Once approved, start Phase 1 Stage 1A; subsequent stages require fresh approval.

---

## 14. Final release acceptance (after all approved stages)

A major Fyltrix modernization is acceptable only if:

- [ ] Stage 0 baseline, architecture and feature inventory exist and are auditable.
- [ ] Files-inspired UI is coherent and accessible across all primary screens.
- [ ] Settings works in an application tab, all existing preferences/settings preserved.
- [ ] Final original Fyltrix logo is explicitly owner-selected and consistently deployed.
- [ ] Dual-pane navigation and advanced tab workflows pass correctness tests.
- [ ] Remappable keyboard shortcuts do not break defaults or system safety.
- [ ] Background transfers survive closing the main UI without corrupting work.
- [ ] Transfer queues, pause/resume, throttling and verification behave truthfully and safely.
- [ ] Updates install/restart smoothly with all required windows coordinated and rollback intact.
- [ ] Indexed search is fast, correct, configurable and has a reliable fallback.
- [ ] No unexplained performance regressions versus recorded baseline.
- [ ] FTP/SFTP and cloud providers are opt-in, secure, responsive and safe on partial failures.
- [ ] Default file-manager integration is optional, supported, reversible and tested in isolation.
- [ ] All pre-existing features from Section 10 remain present and work as before unless the owner approved a specific change.
- [ ] No personal files/settings were changed during tests without approval.
- [ ] Automated tests, manual Windows UI checks, update/rollback checks and performance evidence are documented.
- [ ] No unauthorized commit, push, branch, merge, tag or release was performed.

**Guiding rule: Existing Fyltrix capabilities are assets to preserve, not obstacles to remove. Advance in small, verified, owner-approved stages.**
