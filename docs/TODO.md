# TODO — Radarr Fork

Tracking deferred items, known debt, and planned work.

## Deferred from Code Review 260313

### Parked
From docs/Code-Review-260313.md
- [ ] **F18**: Config snapshot reads to prevent mid-operation config changes

### Out of Scope

- Full TODO/FIXME/HACK audit (~1000 markers across codebase)
- Upstream notification embed-building duplication refactor
- N+1 query optimization sprint across all repositories
- React types 18 to 19 migration
- ESLint 8 to 10 migration
- FontAwesome 6 to 7 migration

## Follow-ups from the upstream v7 migration (2026-12-01)

- [ ] Uninstall .NET 8 SDK/runtimes once v7 has run stable for a few days (`winget uninstall Microsoft.DotNet.SDK.8`)
- [ ] Investigate 4 failing tests believed pre-existing: `UpgradeMediaFileServiceFixture` (2, also fail on upstream code), `NewznabCapabilitiesProviderFixture.should_not_throw_on_xml_data_unexpected` (order-dependent), `MoveFolder_should_rename_caseinsensitive_folder` (drive-letter case on Windows)
- [ ] Configure Allowed Hosts in General settings (new upstream v7 health warning)

## CI and releases

GitHub Actions is enabled again. `ci.yml` is manual-only (gates run locally) and builds Release (see the item below); `release.yml` builds and attaches the Windows x64 package.

- [x] **Release workflow** — `.github/workflows/release.yml`: tag push or `workflow_dispatch` (optional `tag`),
  builds win-x64 (backend + tray app + UI) on windows-latest via `build.sh`, uploads `Radarr.<tag>.windows-core-x64.zip` + `.sha256`,
  attaches to the release (draft created if missing). No installer (Inno Setup) or win-x86 — add if wanted.
- [ ] **Declare expected logs in tests** — in a Debug build, `LoggingTest` fails any test that
  logs a Warn/Error it did not declare. 3 tests do: `UpgradeMediaFileServiceFixture` (2, warn
  "existing movie file missing from disk") and `NewznabCapabilitiesProviderFixture.should_not_throw_on_xml_data_unexpected`.
  Look at each — is the log legitimate? — then add `ExceptionVerification.ExpectedWarns(n)` /
  `ExpectedErrors(n)`. Once done, CI can go back to `-c Debug`.

## Feature Ideas

- PlaceInRootFolder: warn user before toggling if existing movies would be affected
- Scan progress indicator in UI (percentage of movies scanned)
- Bulk API endpoint for TMDb metadata refresh
