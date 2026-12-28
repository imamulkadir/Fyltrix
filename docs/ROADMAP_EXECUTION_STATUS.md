# Roadmap execution status

Tracks the stages in the [roadmap](FYLTRIX_AGENT_IMPLEMENTATION_ROADMAP.md). The roadmap defines the scope; this file only records progress. A stage may start only when the owner approves **that** stage.

**Current position:** Stage 0.5 is complete locally; the CI build and owner acceptance are pending. **No later stage is authorized.**

| Stage | Title | Status | Date | Source |
|---|---|---|---|---|
| 0 | Audit, baseline, architecture | Complete; owner committed it as `a67d355` | 2026-12-28 | `90155679` |
| 0.5 | .NET 10 upgrade | Complete locally; CI and owner acceptance pending | 2026-12-28 | based on `a67d355` |
| 0.6 | Reliability fixes (R1, R2, R3, test dialogs) | In the roadmap; not authorized to start | – | – |
| 1A | Design system and main window | Not authorized | – | – |
| 1B | Settings as a tab | Not authorized | – | – |
| 1C | Logo | Not authorized | – | – |
| 2A | Dual panes | Not authorized | – | – |
| 2B | Advanced tabs | Not authorized | – | – |
| 2C | Custom shortcuts | Not authorized | – | – |
| 3A | Transfer worker | Not authorized | – | – |
| 3B | Transfer center | Not authorized | – | – |
| 3C | Unified updates | Not authorized | – | – |
| 4A | Indexed search | Not authorized | – | – |
| 4B | Performance optimization | Not authorized | – | – |
| 5A | FTP / SFTP | Not authorized | – | – |
| 5B | Cloud storage | Not authorized | – | – |
| 6 | Default file manager | Not authorized | – | – |

## Stage 0 evidence

- [Architecture audit](ARCHITECTURE_AUDIT.md): components, 13 findings, proposed decisions, dependencies, Phase 1 readiness
- [Feature and regression matrix](FEATURE_REGRESSION_MATRIX.md): features, tests, manual checks, test results
- [Performance baseline](PERFORMANCE_BASELINE.md): measurements, method, gaps
- Tool: `tests/Fyltrix.PlacementProbe/ScaleBench.cs` (opt-in; not part of the application)

## Already done, although older documents list it as missing

`AGENTS.md` describes version 0.1.8 and names marquee selection and PDF comments as the next tasks. Both are in the source with tests, and were released in 0.1.9–0.1.13. `AGENTS.md` was not changed; updating it needs owner approval.
