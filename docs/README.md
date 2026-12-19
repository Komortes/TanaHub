# Documentation

## Current guides

| Guide | Purpose |
|---|---|
| [Project README](../README.md) | Features, setup, commands and repository structure |
| [Start using TanaHub](getting-started.md) | Installation status, first title, imports, exports and troubleshooting |
| [Reading manga and finding episodes](reading.md) | Open local CBZ files, adjust page layouts, resume reading, connect Suwayomi or Komga, choose MangaDex translations or find streaming links |
| [Contributing](../CONTRIBUTING.md) | Development conventions and isolated test profiles |
| [Tauri migration](tauri-migration.md) | Implemented workflows, architecture and native validation limits |
| [Bridge protocol](../src/TanaHub.Bridge/README.md) | Requests, responses and boundary validation |
| [Smoke test](smoke-test.md) | Published installer checks and manual desktop scenarios |
| [Updating TanaHub](updating.md) | In-app updates, artwork cache and signing update packages |
| [Release guide](release.md) | Versioning, packaging, draft releases, checksums and rollback |
| [0.1.6 preview notes](releases/0.1.6.md) | Reviewable release description and known limits |
| [Changelog](../CHANGELOG.md) | Release history and user-facing changes |
| [Security](../SECURITY.md) | Reporting and local-data safeguards |
| [Architecture decisions](decisions) | Decisions and their historical context |

## Working notes and references

Dated reviews and implementation notes capture the state at the time they were written. They are not release verification records:

- [Code review, September 12](code-review-2026-09-12.md)
- [Related-title research](related-titles-research-2026-09-25.md) and [implementation](related-titles-implementation-2026-09-27.md)
- [Interface stability, October 1](interface-stability-2026-10-01.md)
- [UI polish plan, October 4](ui-polish-plan-2026-10-04.md)
- [Reading manga from connected sources, December 12](reading-sources-2026-12-12.md)
- [Playing episodes from connected sources, December 13](episode-sources-2026-12-13.md)
- [Design references](design): image concepts, not screenshots of a released product
- [Autonomous development journal](../AUTONOMOUS_PROGRESS.md): iterations, local checks and remaining work

Generated browser captures belong in ignored `output/`; release packages belong in ignored `artifacts/`.
