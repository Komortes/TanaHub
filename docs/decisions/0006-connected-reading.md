# 0006. Connected reading and local page bookmarks

## Status

Accepted for the Tauri source build. Extends [0005](0005-tauri-client-with-dotnet-sidecar.md).

## Date

2026-12-13

## Context

The [source assessment](../reading-sources-2026-12-12.md) distinguishes a
server, an extension repository and a link to a title. Each has a different
trust model. Catalog IDs and integer chapter progress cannot identify one
translation of a bonus chapter or a particular page. Remote requests can
stall. Base64 images would expand the existing 8 MiB JSON channel.

## Decision

Use an [application service](../../src/TanaHub.Application/Services/IReadingService.cs)
and [typed .NET adapters](../../src/TanaHub.Infrastructure/Reading) for Suwayomi,
Komga and MangaDex. Expose MangaDex chapter credits and links and AniList
streaming links. Send external links to the default browser. Suwayomi and
Komga supply pages to the built-in reader. The user manages server software
and extensions outside TanaHub.

- Only explicit searches, links, chapter requests, connection checks and
  streaming lookups contact providers. Opening a title reads local connection
  state. Catalog requests continue through the existing catalog service.
- Store a mapping from media ID to server, source or language, and external
  edition ID in `reader.db`. Keep provider IDs case-sensitive and use the
  exact chapter ID for a bookmark. Group names and labels are display values.
  Preserve separate bookmarks for multiple editions. Library mutations still
  use the existing tracking commands.
- Use the existing AES-GCM helper with a separate `reader.key`. Keep credential
  fields out of returned connection records, logs and exports. The local key
  and database together allow decryption. Keep the whole profile private.
- Validate a server origin and optional prefix before connecting. Check and
  connect to the same resolved address. Allow private destinations only by
  literal address or loopback through `localhost`. Require consent for HTTP
  on a private LAN. Disable redirect following, proxy use and cookies for
  server adapters. Derive and check page paths against the selected origin.
- Start a separate serialized sidecar session on demand for reader requests
  and episode lookups. Keep the active chapter manifest and one opaque ticket
  in that process. The sidecar emits a bounded [binary response](../../src/TanaHub.Bridge/README.md#reading-and-streaming-links)
  for a page. Rust returns raw bytes to the WebView, which decodes a temporary
  image blob. This keeps local saves responsive and avoids a page cache on
  disk. Only the image CSP gains `blob:`. The WebView has no general fetch
  command, server cookie jar or extension execution permission.

## Local comics and reader preferences

The desktop picker can supply a [CBZ archive](../../src/TanaHub.Infrastructure/Reading/ComicArchive.cs)
for the same reader. The `pick_comic` command accepts no path. Only the
native host can send the selected file to the sidecar via `reading.local`.
The development HTTP adapter and generic desktop RPC reject that method.
Keep a read-only handle for the current session, check the ZIP index before
enumerating entries and read bounded image entries directly. The same
image checks and binary transport apply to local and remote pages.

For a local comic, key a bookmark by the SHA-256 digest of the archive
bytes. This costs a sequential scan at open and survives file moves. It
requires the user to select the file again. Keep the 100 most recently
bookmarked files without names, paths, library entries or remote identities.
For both files and linked editions, add optional view settings and a
relative vertical offset to the existing bookmark payload. Older records
resume at the top of the saved page.

## Consequences

- Opening, scrolling and resuming can only change a local bookmark. Server
  chapters require a reachable provider. A session ends on close, replacement,
  disconnection, application exit or sidecar restart.
- The protocol needs binary framing support in both native and development
  transports. The prepared sidecar smoke test uses a local HTTP fixture,
  verifies page bytes, resumes after restart and checks disconnection. It
  also reopens a renamed local archive after restarting the sidecar.
- A separate process costs memory after first use. Page decoding and nearby
  prefetch are bounded. The reader releases object URLs outside the current
  window. Profiles, protocol and migration checks are documented in the
  [user guide](../reading.md) and [smoke checklist](../smoke-test.md).
- Check provider permissions and terms before distribution, including
  [MangaDex attribution and use conditions](https://gitlab.com/mangadex-pub/mangadex-api-docs/-/raw/main/index.md)
  and [AniList API terms](https://docs.anilist.co/guide/terms-of-use).
  Access to one server or extension does not establish support or distribution
  rights for another.
