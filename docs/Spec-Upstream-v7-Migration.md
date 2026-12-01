# Spec: Upstream v7 / .NET 10 Migration

**Date:** 2026-12-01
**Branch:** `upstream-v7`
**Target:** upstream Radarr `v7.1.1` (develop @ `d20831d75`)

## Why

- .NET 8 LTS reached end of support on 2026-11-10. Our self-contained build ships
  the runtime, so the live install stops receiving runtime/Kestrel security patches.
- Node 20 reached end of life in 2026-04. Upstream moved to Node 24.
- Upstream shipped 6.2 → 7.1.1 since our last cherry-pick (2026-05-22): 223 commits
  not yet in `develop` (after excluding 12 patch-equivalent picks).
- Single-user fork: no need for an intermediate 6.x release.

## Approach

1. Branch `upstream-v7` from `develop`.
2. Cherry-pick all outstanding upstream commits **in upstream order** with `-x`
   (keeps provenance). Commits already applied under a different patch-id
   (`559a2980c` .NET 8.0.27, `922687679` MailKit 4.16.0) are skipped.
3. Conflict policy:
   - **Translations (non-`en.json`)**: take upstream.
   - **`en.json`**: union — keep fork keys, add upstream keys.
   - **`package.json` / `yarn.lock`**: take upstream versions, regenerate lockfile
     with `yarn install` at the end.
   - **`.csproj` / `Directory.Build.props`**: take upstream package versions.
   - **Fork hotspots** (`DiskScanService`, import pipeline, Plex/Emby path mapping,
     frontend mappers, auth): resolve by hand preserving fork features
     (PlaceInRootFolder, RefreshMonitoredOnly, UnmonitorOnCutoffMet, scan locking).
   - **Authentication** (OIDC, Trusted Networks, localhost bypass): review
     line-by-line; no fork behaviour should weaken auth.
4. Build with .NET 10 SDK + Node 24; run `NzbDrone.Core.Test`,
   `NzbDrone.Common.Test`, `Radarr.Api.Test` (unit); `yarn lint`.
5. Smoke-test the new build against a **copy** of `radarr.db` on a spare port
   before replacing the live install. Migration 243 (multi-stream media info) is
   one-way — the only rollback is restoring the DB backup.
6. Update `CLAUDE.md` (prereqs: .NET 10, Node 24), `README.md`, `docs/TODO.md`.
7. Release as `v7.1.0.10948-antforge.<N>` (upstream has not published a 7.1.1 build; the version part names the last released upstream base). Shipped as `v7.1.0.10948-antforge.290` on 2026-12-01.

## Rollback

- Keep the .NET 8 SDK installed until the v7 build has run cleanly for a few days.
- Back up `D:\Apps\Radarr\radarr.db` before first launch of the v7 build.
- `develop` is untouched until `upstream-v7` is verified and merged.

## Post-migration machine cleanup (user)

- Uninstall .NET 8 SDK/runtimes (winget) once stable.
- Prune old .NET 10 SDKs; keep `10.0.203` (pinned by Sonarr fork `global.json`)
  or bump that pin first.
