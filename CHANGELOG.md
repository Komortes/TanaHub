# Changelog

Changes are recorded here for each release.

## [0.1.6 preview](https://github.com/Komortes/TanaHub/releases/tag/v0.1.6) — 2026-12-19

### Fixed

- On Windows, an in-app update now reopens the [custom profile](docs/updating.md#custom-windows-profiles) selected with `TANAHUB_DATA_DIRECTORY`. Launching from a normal shortcut later still opens the usual library.

## [0.1.5 preview](https://github.com/Komortes/TanaHub/releases/tag/v0.1.5) — 2026-12-13

### Added

- Catalog cards show episode or chapter totals in a small tag. Saved cards include progress in the same tag. The chapter list shows page counts where available.
- [Open CBZ](docs/reading.md#open-a-comic-on-this-computer) in My library reads local comics offline. Select the same file again to resume, even after moving it.
- The [reader](docs/reading.md#use-the-reader) supports continuous scrolling, gapless strips, single pages and two-page spreads in either direction. It remembers your zoom and position within a page. Hide controls with **F** and move between pages with the slider, keys or gestures.
- Connect Suwayomi or Komga and link separate editions to a manga. Change chapters inside the reader. **Log +1** is optional.
- MangaDex title links and name searches offer translation selection and credited chapter links. On AniList anime, **Where to watch** lists available streaming services and episodes. These links open in your browser.
- In Discover, click the small **+** on a cover to save to Planning. Right-click it or press Down Arrow to choose the starting list. Click the saved icon or a status in My library to change lists in place.
- Display shows the cover width for the selected layout and has a reset button.
- Press Cmd+K or Ctrl+K in My library and Discover to focus search, Enter to reach the results and Escape to clear. After a local miss, **Search in Discover** sends the title to the displayed catalog only when chosen.
- Discover shows which catalog handles the selected media type and links directly to the source setting. Empty searches can keep the title while widening the search or choosing a different catalog.
- A dedicated Statistics page under Home, with shared anime/manga filtering, local library metrics, charts and direct/back/forward navigation. Home keeps current titles and recommendations first.
- Light and System appearance choices. System follows OS changes without rewriting the saved preference; existing Dark and High contrast settings remain supported.
- Settings shows the latest update-check attempt, result and successful check time. Completed history survives restart/offline checks; automatic startup failures remain quiet elsewhere.
- Settings checks desktop reminder support and explains availability before enabling Notifications. Unsupported platforms keep the saved preference without offering a non-working switch; failed checks have an explicit retry.
- Available updates offer Remind in 24 hours for that version, including across restarts. Settings keeps the download available and shows the deadline; another version or a manual check/download overrides the reminder.

### Fixed

- Quick progress and rating changes keep loaded pages when filter membership and the selected sort allow it. Starting a planned title keeps keyboard focus in the filtered collection.
- Home shows committed progress and ratings even when the next dashboard refresh fails. Reaching a known total disables the increment without changing the saved status.
- WebKit can save two cleared dates and keeps Tab inside a modal. Pagination errors and removal confirmations stay in view on narrow screens.
- The Apple Silicon build avoids an intermittent .NET startup crash that could prevent the desktop library from loading.
- The desktop artwork cache identifies TanaHub when requesting covers. MangaDex rejected requests without an application name.
- With the offline cache enabled, MangaDex titles keep their names after a restart. Open an older entry online once to restore missing details.
- Resetting an empty Library or Discover filter returns keyboard focus to search instead of losing it when the reset button disappears.
- An empty Anime/Manga filter is distinguished from an empty library; Reset filters restores All saved media types.
- Loading more titles or retrying a partial page preserves keyboard position at the first new title, with safe fallbacks for empty or overlapping pages and no focus theft after navigation.
- Clearing date drafts keeps focus in the date editor without saving or moving the keyboard position to removal actions.
- Related-title Refresh and Try again keep keyboard focus on the section heading; late responses preserve later focus and navigation.
- Opening removal confirmation focuses Keep title and scrolls it into view in narrow windows; cancelling restores the original removal control without changing the library.
- Schedule retry focuses its persistent heading while loading and preserves later timezone choices and navigation.
- Download completion and failed installation keep keyboard users on the next usable update action in Settings and the startup notice, respecting later focus and navigation.
- Failed installation in Settings scrolls its retry action into view after the error message expands, including narrow windows.
- Failed pagination shows its error and a single Retry where Load more was, preserving loaded cards and retrying the same page.
- Recognition-history refresh preserves successful concurrent saves and deletions while including newly fetched rows.
- Cancelling or completing MAL XML import restores keyboard focus to the import control; failed imports remain usable for retry.
- Recognition ignores image paste while title details are open and discards clipboard requests from a previous visit, including delayed failures after Back.
- Choosing a newer recognition image or clearing the source cancels pending clipboard results and errors, so delayed paste cannot undo the latest choice.
- Clearing Library or Discover search returns keyboard focus to the search input after restoring the results.
- Retrying an initial Library, Discover or Home load transfers focus to the page heading before loading; delayed responses preserve later keyboard choices and navigation.
- Reminders count only accepted notification commands. Failed sends remain retryable, unsupported Windows sends return zero, and hung notification helpers are bounded and cleaned up.
- Saved appearance applies before settings finish loading, avoiding a dark startup flash for Light/System. Failed saves and unavailable browser storage preserve a usable, confirmed preference.

### Improved

- Compact catalog captions keep their height after adding a title. The shelf, tracking panel and schedule share status icons. A lighter outline keeps artwork visible on hover.
- Library filters remain visible and individually removable when collapsed. Compact menus keep every status reachable, and search placeholders follow the chosen grid or list layout.
- Local search also matches titles in their original script and alternative translations supplied by MangaDex.
- Discover keeps search text when switching collections. Genre, season and ordering controls reflect the active catalog's capabilities.
- Cards put the progress marker next to the increment and separate personal ratings from community scores. Home names the next episode or chapter to log.
- A missing cover shows the same initial and muted book colour on the shelf, Home and the title page.
- Quieter graphite and paper surfaces put cover art first. Navigation separates library browsing from secondary tools and keeps readable labels and usable targets on narrow windows.
- Home starts with in-progress titles and episode/chapter actions. A separate Statistics view keeps the dashboard focused, with quieter charts and compact activity rows.
- Title pages distinguish tracking controls, reading and supporting facts. Genres and metadata use plain text; cover-viewer focus and compact poster sizes are preserved.
- Library and catalog covers sit on a flat shelf with aligned captions and plain status labels. List view uses row separators and covers no longer lift or zoom on hover.
- Collection filters use quiet tabs; Discover presets share the controls row when space allows. Search has a clearer boundary and primary controls have larger targets.
- Settings calls the default theme Dark while preserving saved preferences. The native window starts with the same graphite background as the interface.
- Schedule uses a timetable with aligned times, day separators and quiet range tabs. Scrollable status/range controls reserve enough room for keyboard focus outlines.
- Recognition emphasizes image choice and explicit search. Empty matches, result cards and saved history use a quieter hierarchy while retaining upload instructions and all actions.
- First-use messages explain the empty state and the next action directly. Home title captions align their first line for short and long names.
- Cover, rating, detail and update dialogs share a neutral backdrop that follows the theme instead of the old purple tint.

## [0.1.4 preview](https://github.com/Komortes/TanaHub/releases/tag/v0.1.4) — 2026-10-21

### Fixed

- Hidden catalog/library cards stop taking new image-loading slots while a title is open. Visible artwork loads next, and returning to the collection resumes its covers without exceeding four concurrent loads.
- Refreshing related titles retries failed covers, including when their image URL has not changed.
- Enlarged covers retain a usable loading frame and offer Retry cover after a failure. Shared header/original failures keep the viewer open; retry and dismissal preserve keyboard focus.
- Background title-detail refreshes no longer dismiss an enlarged cover when its original image URL is unchanged.

### Improved

- Small title-header covers now choose thumbnails or previews according to their rendered size and screen density. Enlarge still loads the original.

### Maintenance

- Updated Vite to 8.3.3 for upstream development-server and launch-editor security fixes.

## [0.1.3 preview](https://github.com/Komortes/TanaHub/releases/tag/v0.1.3) — 2026-10-19

### Added

- Automatic background update checks once per supported desktop app launch. An accessible in-app notice offers download, explicit installation/restart and Later; network failures stay quiet during startup.
- Shared updater state keeps downloads available across navigation and in Settings, without duplicate startup checks or interrupting keyboard focus.

## [0.1.2 preview](https://github.com/Komortes/TanaHub/releases/tag/v0.1.2) — 2026-10-19

### Added

- Signed in-app updates with separate download/install steps, progress, version-bound signatures and restart. Supported by macOS, Windows and Linux AppImage; DEB uses the package manager.
- A 256 MiB persistent artwork cache with bounded downloads, expiry, eviction and saved-image fallback when refresh fails.
- Signed update manifests, local/optional CI signing and publication of preview/stable update feeds after a complete release is published.

### Improved

- Thumbnail/preview/original cover selection follows rendered size and screen density. Offscreen artwork waits for scrolling, and concurrent image loads are limited to four.
- Failed smaller images fall back to the original; loading is shared by covers, banners, characters and related titles.

Older 0.1.0/0.1.1 previews require a one-time installation to acquire the updater. See [0.1.2 notes](docs/releases/0.1.2.md) and [updating TanaHub](docs/updating.md).

## [0.1.1 preview](https://github.com/Komortes/TanaHub/releases/tag/v0.1.1) — 2026-10-19

### Fixed

- The first episode/chapter starts Watching/Reading for a new Planning title, so Home reflects the activity immediately.
- Unsaved notes, reviews, tags, lists, dates and progress survive navigation and reloads in the same window, with explicit Save/Discard actions.
- Add/progress actions restore usable keyboard focus, including failed writes and the final episode/chapter.
- MAL XML previews show imported names; names and episode/chapter totals survive offline restarts. Imports match known MAL IDs and media types instead of duplicating tracked titles.
- Failed imported-metadata writes leave the library unchanged and can be retried. Singular title/episode/chapter labels are corrected.
- Settings explains stable-only update checks and provides access to preview downloads.

No database schema change is required. See [the 0.1.1 preview notes](docs/releases/0.1.1.md) for packages and validation limits.

## [0.1.0 preview](https://github.com/Komortes/TanaHub/releases/tag/v0.1.0) — 2026-10-19

### Added

- First-use guidance, direct import entry point, keyboard skip link, page heading focus, labelled compact navigation and build-environment doctor.

- Tauri 2 and Svelte 5 desktop client backed by a self-contained .NET JSON stdio sidecar.
- Home, Library, Discover, Schedule, Recognition and Settings pages; full title details with characters and related titles.
- Episode/chapter tracking, scores, notes, reviews, tags, custom lists and editable start/completion dates.
- AniList import, MyAnimeList XML exchange, CSV export, local catalogs and recognition history.
- Browser, native transport and sidecar regression coverage alongside the .NET tests.
- Release version consistency checks, platform asset checksums and a workflow that prepares draft prereleases after CI.

### Fixed

- AniList Client ID drafts lost during unrelated preference saves, and a new ID incorrectly allowed to reuse the old ID's saved secret.

- Native macOS select controls ignoring field sizes and rendering as compressed system menulists.

- Manga hidden by the default library filter, collection searches lost on navigation and media-type filters carried between collections.
- AniList import looked like two-way sync and applied changes without explaining replacements. Import now requires confirmation; catalog settings distinguish supported providers from legacy MyAnimeList preferences.

- Progress overflow and aggregated statistics above the signed 32-bit limit.
- Lost drafts, overwritten manual tracking dates and invalid date chronology.
- Failed-page retries, stale collection results and actions enabled after library loading failures.
- Title navigation losing underlying filters, recognition results or keyboard focus.
- Library identity matching for provider IDs and organisation names with Unicode casing differences.

### Compatibility

- Existing SQLite storage and application services are retained. Avalonia remains runnable during migration.
- The macOS Tauri client requires macOS 15+ on Apple Silicon. Windows/Linux x64 packages have automated build and core checks; interactive validation is pending.
- Preview binaries use ad-hoc macOS signing and unsigned Windows packaging. Real OAuth, recognition uploads and native import/export dialogs need final native checks.

See [the preview notes](docs/releases/0.1.0.md) for distribution details.
