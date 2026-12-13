# Reading manga and finding episodes

These features are in the current Tauri source build. The published 0.1.4
Preview predates them. [Run from source](../README.md#run-from-source) to try
them. The library and catalog work without a reading connection.

| What you have | Where to start | Where the content opens |
|---|---|---|
| A local CBZ comic | **My library → Open CBZ** in the desktop app | The TanaHub reader, offline |
| A manga name or MangaDex title link | **Chapters → Use MangaDex** on a manga with no connected sources | MangaDex in your browser |
| A Suwayomi server with sources | **Settings → Reading sources → Add source → Suwayomi** | The TanaHub reader |
| A Komga comics library | **Settings → Reading sources → Add source → Komga** | The TanaHub reader |
| An anime with an AniList ID | **Where to watch** on the title | The streaming service in your browser |

## Open a comic on this computer

1. In **My library**, choose **Open CBZ** and select a `.cbz` file. No account,
   server or catalog match is required. The picker is available in the
   desktop app only.
2. Read and close the comic. Use **Open CBZ** to select the same file next
   time. TanaHub remembers your place and reader settings even if you rename
   or move it. Repacking or editing the archive creates a different bookmark.

Use an ordinary, unencrypted, single-volume ZIP with a `.cbz` extension.
Pages are JPEG, PNG or static WebP images, sorted by path with numbers in
order (2 before 10). The archive can contain up to 2,500 pages, 5,000 total
entries and a 2 MiB index, with a 512 MiB file limit. ZIP64, CBR and PDF
are unsupported. The reader skips hidden files and macOS resource metadata.

The reader opens the selected file read-only. It does not import the comic
into your tracked library, extract files, upload pages or write to the
archive. The profile keeps a fingerprint and a bookmark for the last 100
distinct comics. It stores no file paths or names for them.

## Start with MangaDex

1. Open a manga in Discover or My library. Choose **Chapters**. If a provider
   is already present, use **Add source** in the edition search. If you see a
   list of chapters first, choose **Link another edition**.
2. Select **MangaDex → Use MangaDex**. No server or login is required.
3. Search by name or paste a link such as
   `https://mangadex.org/title/58be6aa6-06cb-4ca5-bd20-f1392ce451fb`.
   MangaDex titles already have their link filled in. Click **Search**.
4. Open **Translations** on the intended title. Pick a language such as
   **Russian · RU**, then **Link edition**. Different translations can coexist.
5. Filter by chapter or group, reverse the order or show more results. Click a
   chapter to open it on MangaDex. The group is credited when the feed supplies
   its name. Availability can vary by translation and publisher.

TanaHub uses [MangaDex's feed](https://gitlab.com/mangadex-pub/mangadex-api-docs/-/raw/main/04-chapter/feed.md)
for public chapter information, limited to safe and suggestive works. The
website handles page delivery. TanaHub cannot see which page you read there.

## Connect a server for reading in TanaHub

1. Start a server that you control or have permission to use. Check that the
   title opens in its web interface.
   - [Suwayomi Server](https://github.com/Suwayomi/Suwayomi-Server#downloading-and-running-the-app)
     can expose multiple sources through one address, for example
     `http://localhost:4567`. Manage languages and compatible
     [extension repositories](https://github.com/Suwayomi/Suwayomi-Server/blob/master/docs/Getting-Extensions.md)
     in Suwayomi. A repository's `.json` URL is for Suwayomi's settings.
     TanaHub does not install extensions. Use no authentication or HTTP Basic.
     Form login is unsupported.
   - [Komga](https://komga.org/docs/category/official-methods/) serves your
     comics, for example at `http://localhost:25600`. Enter a Komga API key
     or select **Username and password (Basic)** and enter the account email
     and password. The account needs library access and permission to
     [stream book pages](https://komga.org/docs/openapi/book-pages/).
2. In **Settings → Reading sources → Add source**, choose the matching
   provider. Enter the server's base URL including the port and any path
   prefix. Keep credentials in the separate fields. Give the connection a
   short name if you use several servers. Choose **Connect server**.
3. Open a manga and choose **Chapters**. Pick a provider, then the source or
   library. The language filter appears when several languages are available.
   Use an alternative spelling if needed. **Search** sends the query to the
   chosen server. The server may query its upstream source and cache results.
4. Verify the match and choose **Link edition**. **Link another edition**
   keeps existing links and bookmarks. Use **Linked edition** to switch.
   The chapter list refreshes when opened. The refresh button checks again.

## Use the reader

Open **Reader settings** in the top bar. Settings apply as you change them.

- **Scroll** stacks pages vertically. Turn on **Join pages without gaps** for
  webtoons and long strips.
- **Single page** fits one page in the window at 100%.
- **Two pages** pairs consecutive pages. Turn off **Show the first page
  alone** to pair pages 1 and 2. A narrow window temporarily shows one page.

In the last two modes, choose **Left to right** or **Right to left**. Tap
the outer edge for the next or previous page, or swipe when the page fits.
To zoom, use the top bar. Drag an enlarged page to pan. Tap the center to
hide or show the controls. Moving the pointer brings back the restore button.

| Action | Keyboard or control |
|---|---|
| Turn a page or spread in the chosen direction | **← / →** |
| Scroll a little | **↑ / ↓** |
| Read the next or previous screen | **Space / Shift + Space** on the page, or **Page Down / Page Up** |
| Jump to the first or last page | **Home / End** |
| Go to a page | Drag the slider and release, or enter a page number and press **Enter** |
| Zoom out, in or reset | **− / + / 0** (50% to 200%). Clicking the percentage resets zoom. |
| Pan left or right | **Shift + ← / →** |
| Previous or next connected chapter | **[** and **]** |
| Hide or show controls | **F** |
| Close settings, restore controls or go back | **Esc** |

**Page saved** confirms a local bookmark. It includes the page number, your
vertical position within a long page and the reader settings. **Resume**
reopens the saved chapter for the selected edition. If a chapter disappears
or gets shorter, TanaHub warns you before replacing your place. Retry a
failed page with its button. On a spread, both images must load before the
reader saves the new page.

**Next chapter** and **Log +1** are separate. On the last page of a tracked
title, **Log +1** records one chapter using the usual library rules. Check
the displayed change first. Extras, different translations and Komga books
may have different numbering. Scrolling, switching editions and opening
external links leave the library counter unchanged.

## Find an episode

Open **Where to watch** on an AniList anime. TanaHub requests
[streaming services and episode links from AniList](https://github.com/AniList/docs/blob/master/docs/reference/object/media.md)
when you choose this action. Search by episode number, title or service.
Some titles have only a service link or no links at all. The browser handles
playback, login and any regional or subscription requirements. Record watched
episodes yourself. The [video source review](episode-sources-2026-12-13.md)
covers services that can supply an actual stream. This build has no in-app
video player.

## Manage access and local data

- Use HTTPS for remote hosts and a valid certificate. For a service on this
  computer, use `localhost` or a loopback address. For a private LAN use its
  IP address. Unencrypted LAN HTTP requires confirmation because it exposes
  credentials and requests to the network. Redirects are blocked. Enter the
  final base URL. Avoid putting tokens in the address or display name.
- **Refresh** in Settings reloads the sources or libraries available to the
  account. **Reconnect** checks replacement credentials at the same address
  and keeps links. A failed check leaves the previous connection intact.
- **Unlink** removes one edition and its bookmark. **Disconnect** removes a
  provider and all of its local edition links and bookmarks after confirmation.
  Both actions leave your tracked library and the remote books intact. Revoke
  a server-issued key on that server if needed.
- The profile stores connections, edition links and bookmarks in `reader.db`.
  Credentials are encrypted with a local `reader.key`. Anyone with both files
  can decrypt them. Keep both private when backing up the closed app. CSV,
  MAL XML and AniList import do not transfer these records.
- Page images are held in memory during reading. Server chapters require a
  live connection. There is no offline chapter download or server progress
  sync. The reader accepts PNG, JPEG and static WebP pages up to 16 MiB,
  40 megapixels and 32,768 pixels on either side. An edition can list up to
  5,000 chapters and a chapter up to 2,500 pages.

If a newly configured server is empty, check the selected user's access and
that indexing has finished. For Suwayomi, check its sources and languages.
For an unavailable page, refresh the chapter list and try the same chapter
in the server's web interface. When reporting problems, include the server
version and the step that failed. Omit credentials, private URLs and profile
files.
