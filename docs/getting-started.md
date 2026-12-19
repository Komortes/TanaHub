# Start using TanaHub

TanaHub keeps your library on your computer. You do not need an account, an AniList developer application or a recognition API key to browse titles and track progress.

## Install or run

Download **TanaHub 0.1.5 Preview** from the [release page](https://github.com/Komortes/TanaHub/releases/tag/v0.1.5). Use the package for your OS and architecture. Packaged builds include the .NET runtime; you do not need Node, Rust or a .NET SDK.

- **Apple Silicon macOS 15+:** open the `.dmg`, then drag TanaHub to Applications. The preview is ad-hoc signed and not notarized. If Gatekeeper blocks it, attempt to open it once, then use **System Settings → Privacy & Security → Open Anyway** for TanaHub if you trust this download. Do not disable Gatekeeper globally. Intel Macs are not included in this preview.
- **Windows x64:** run the `.exe` installer. It is unsigned, so SmartScreen may warn about an unrecognized app; **More info → Run anyway** is available when allowed by your system policy. WebView2 may be downloaded during setup if missing.
- **Linux x64:** install the `.deb` with `sudo apt install ./TanaHub-0.1.5-linux-x64.deb`, or mark the `.AppImage` executable with `chmod +x TanaHub-0.1.5-linux-x64.AppImage` and launch it. On Ubuntu 22.04, install `libfuse2` if needed. To run without FUSE, use `./TanaHub-0.1.5-linux-x64.AppImage --appimage-extract-and-run`.

If the AppImage reports a missing `libEGL.so.1` or `libGLESv2.so.2`, it
needs the host's graphics libraries. On a minimal Ubuntu 22.04 desktop,
install them with `sudo apt install libegl1 libegl-mesa0 libgles2 libgl1 libgl1-mesa-dri`.
The DEB installs its dependencies through APT.

Each platform has a `SHA256SUMS.txt` asset for [verifying downloads](release.md#signing-and-validation-limits).
We tested startup and editing on Apple Silicon. The [automated desktop checks](smoke-test.md#published-packages)
run on Windows Server 2025 and Ubuntu 22.04 x64. Windows 10 and 11,
SmartScreen prompts and older Linux distributions remain unverified.

For platform-specific help, see [Apple's Gatekeeper instructions](https://support.apple.com/en-us/102445) and [AppImage's FUSE troubleshooting](https://docs.appimage.org/user-guide/troubleshooting/fuse.html).

Before using an existing library, close the app and [back up its data](#export-and-backup).

To run from a development checkout, install [the requirements](../README.md#requirements), then from the repository root:

```sh
node scripts/check-environment.mjs
cd src/TanaHub.Client
npm ci
npm run desktop:dev
```

You can also run `npm run doctor` from `src/TanaHub.Client`. It checks Node, SDK selection through `global.json`, Rust and Cargo, and gives installation guidance when a tool is missing. OS build prerequisites are a separate requirement; the doctor does not claim that a native compiler, Linux libraries or Windows build tools are ready.

## Your first title

1. Open **Discover**, select Anime or Manga, and search for a title. Catalog access needs an internet connection. AniList is the default source for both types; MangaDex is an optional source for manga in Settings.
2. Open the title and choose **Add to library**. New entries start in Planning.
3. In **Your tracking**, use **+1 episode/chapter** or type a progress value and choose **Set progress**. Your first positive progress moves a new Planning title to Watching or Reading. You can also choose the status yourself; paused, dropped and completed titles keep their chosen status.
4. Open the rating control, choose a score and save it. Notes, reviews, organisation and tracking dates also have explicit Save actions; typing a draft does not save it.
5. Return to **My library**. All shows anime and manga together. Each collection remembers its own search and media type when you switch sections.

TanaHub keeps unsaved notes, reviews, tags, lists, dates and progress drafts in the same window across page changes and reloads. Save or discard a draft explicitly. Drafts are not part of a library backup and are not guaranteed after closing the window.

Tracking is saved locally. Catalog and recognition providers can fail or apply rate limits without deleting your library. Previously loaded catalog data is available through the offline cache when enabled; titles not yet cached still need a connection.

## Using the library and reader

- **Episode and chapter tags** show totals in Discover. Saved cards combine
  progress and total, for example **EP 12/25**. A dash means the catalog
  has no confirmed total.
- **My library → Open CBZ** opens a comic on this computer without an
  account or server. Choose **Reader settings** for scrolling, single pages
  or spreads. Select the same file again to return to your place.
- **Chapters** on a manga lets you choose a MangaDex translation or connect
  Suwayomi or Komga for the built-in reader. **Resume** remembers your place
  and settings per edition. Use **Log +1** to change the library count. See
  the [reading guide](reading.md) for server URLs, shortcuts and local data.
- **Where to watch** on an AniList anime lists services and individual
  episodes where available. Links open in the browser.
- **Save from a cover.** Click the **+** in Discover to add a title to
  Planning. Right-click the plus or focus it and press **Down Arrow** to choose
  a different starting list. Click anywhere else on the cover to open details.
- **Change lists.** Click a saved cover's symbol in Discover or the status
  beside your rating in My library. A bookmark means Planning, a play symbol
  or book means Watching or Reading, and a check means Completed. Pause,
  slashed circle and repeat symbols mark Paused, Dropped and Rewatching or
  Rereading. Use the arrow keys to navigate, **Enter** to save and **Escape**
  to cancel. Changing the list leaves your progress and rating intact.
- **Adjust covers.** Open Display or Filters to change the cover width for
  the grid and its smaller list thumbnails. The reset arrow restores the
  standard sizes of 170 and 68 pixels. Grid covers can shrink in narrow windows.
- **Search** in My library or Discover with **Cmd+K** on macOS or **Ctrl+K** on
  Windows and Linux. **Enter** focuses the first result or recovery action.
  **Escape** clears the text. My library also matches original titles and
  translations supplied by MangaDex. A matching alternative name appears below
  the usual title. If a library filter excludes your title, use
  **Search all saved titles** to keep looking locally. **Search in Discover**
  submits the displayed text to the indicated catalog and keeps your media type.
- **Filters** shows tags and custom lists when available. Collapse the panel to
  see the active filters and remove each one separately. In narrow windows,
  use the status or collection menu in place of the tabs. Discover shows the
  current provider. Select its name to reach **Settings → Catalog source**.
  With MangaDex selected, **All** and **Manga** return manga from MangaDex,
  and **Anime** uses AniList.
- **Offline cache** now keeps MangaDex metadata across restarts. If an older
  entry still shows an ID, enable this setting and open the title once online
  to retrieve its name.
- **Progress** on Home names the next episode or chapter. Use **+1** beside
  the progress count on a shelf to record one unit. A check mark means that
  the known total has been logged. You still choose when to mark a title
  Completed. These controls only record progress.
- **Statistics:** open **Home → Statistics** for library metrics and breakdowns by
  media type and status. Watch time is an estimate. Home and Statistics share the
  Anime/Manga/All titles filter. **Back to Home** returns to the same Home context;
  browser Back and Forward also work. Statistics does not add a navigation item.
- **Appearance:** **Settings → Theme** offers System, Dark, Light and High contrast.
  System follows your operating system's appearance. Later starts apply your last
  confirmed choice while settings load. A failed save keeps the previous choice.
- **Episode reminders:** Settings checks platform support before enabling the
  Notifications switch. Checks happen when Home loads or refreshes with **All
  titles** or **Anime** selected, or when today's Schedule loads or refreshes. No
  background checks run after you close TanaHub. macOS and Linux are supported;
  Linux requires `notify-send` and a desktop notification service. Windows
  reminders are unsupported in this build. Your OS
  notification settings still apply. If a reminder fails, refresh Home or Today in
  Schedule to retry; if the availability check fails, use **Retry reminder check**.
- **Update check history:** desktop **Settings → About TanaHub** shows Last attempt,
  Last successful check and Check status. Completed check history survives a
  restart when browser storage is available. A failed check keeps the previous
  successful-check time; a download or installation error remains separate from
  the check result.
- **Update reminders:** choose **Remind in 24 hours** on an available update to
  pause that version's notice. Settings shows the deadline and keeps Download
  update available. A different version appears immediately. Expiry only shows
  the notice; downloading and installation remain explicit actions.

## Bring an existing list

From an empty library, **Import a list** opens **Settings → Your library data** directly. Otherwise open that section in Settings yourself.

- **MAL XML:** choose a MyAnimeList XML export, review the preview, then explicitly import it. Choosing a file alone does not apply the import.
- **AniList:** connecting an account is optional. Expand **How to connect AniList**, configure your own AniList application and connect through your browser. **Import from AniList** asks for confirmation before changing local entries. This imports data from AniList; local changes are not sent back.

Both imports can replace progress, status, scores, notes and tracking dates for matching titles. Reviews, tags and custom lists are preserved. Other local titles are retained. Review the confirmation before proceeding.

MAL XML imports retain titles and episode/chapter totals supplied by MAL XML, including offline and after restarting. An import matches an already tracked title when its local metadata has the same MAL ID and media type, preventing duplicates when reimporting an export. Existing duplicates are not removed automatically.

## Export and backup

**Export CSV** creates a readable copy of the library. TanaHub does not import CSV. **Export MAL XML** creates an exchange file for titles with a MyAnimeList mapping; the export reports skipped titles without that mapping.

For a complete backup, close TanaHub and copy its entire `TanaHub/` app-data folder, including SQLite files, settings and the local encryption key. If you set `TANAHUB_DATA_DIRECTORY`, back up that directory instead. Do not share the backup: it contains your personal data and encrypted credentials together with their key.

## Keep TanaHub up to date

Versions 0.1.3 and newer check for updates in the background at startup. When a newer version is available, choose **Download update**, then **Install and restart** in the notice above the current page. **Later** hides it until the next launch. Settings also provides a manual check; in 0.1.2 use **Settings → Check for updates** to acquire the latest preview. Save your drafts first. The signed application package replaces the current version and keeps your library. On Linux, this requires the AppImage; DEB installations use the package manager. See [updating TanaHub](updating.md).

## If something does not work

| What you see | What to do |
|---|---|
| No matching titles | Reset filters, check Anime/Manga/All and clear the search. |
| Library or settings could not load | Use Try again. Avoid importing or editing data until the library is readable. |
| No native sidecar in browser development | Run `npm run prepare:bridge`, then `npm run dev`; desktop startup prepares it automatically. |
| Missing SDK, Rust or Cargo | Run the doctor and follow the reported installation step. Restart the terminal after installing tools. |
| Recognition needs an image | Choose a supported image under 5 MB, then explicitly choose Find matches. The selected image is sent to the named provider. |
| Updating an older preview | In 0.1.2 use Settings → Check for updates. In 0.1.0/0.1.1 install the latest preview once. Linux DEB uses the package manager; AppImage supports in-app updates. |

For a reproducible bug, include the version/commit, OS, architecture and steps in a [bug report](https://github.com/Komortes/TanaHub/issues/new/choose). Remove credentials and personal data from attachments.
