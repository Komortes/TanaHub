# Playing episodes from connected sources

**Feasibility review · 13 December 2026**

Some providers can supply the actual video for an episode. For a Russian
dub without a home server, investigate **AniLiberty** first. For a pasteable
source URL, use the **Stremio HTTP add-on protocol**. For a personal collection,
use **Jellyfin**. These options require a player. In the current TanaHub build,
[Where to watch](reading.md#find-an-episode) opens a browser. The
[AniList episode record](https://github.com/AniList/docs/blob/master/docs/reference/object/mediastreamingepisode.md)
gives us a title, site, thumbnail and URL with no media format guarantee.

## What the public API actually returned

I checked the [AniLiberty v1 schema](https://api.anilibria.app/api/docs/v1/)
and made read-only release requests. These results are a point-in-time sample
from one location. Availability and responses may change.

| Release | Episodes returned | Delivery in this sample |
|---|---|---|
| [Frieren](https://aniliberty.top/anime/releases/release/sousou-no-frieren/episodes) · 9542 | 28 of 28 | Each episode had 480p, 720p and 1080p HLS URLs. The 720p playlist for episode 1 returned HTTP 200, an M3U header, 156 segment entries and an end marker. |
| [The Girl Downstairs](https://aniliberty.top/anime/releases/release/aishang-ta-de-liyou/episodes) · 9466 | 22 of 22 | Every episode had a Rutube ID. None had HLS. The release page specifies Rutube playback with ads in supported regions. |
| Sora wa Akai Kawa no Hotori · 10268 | 23 of 24 | All 23 had three HLS variants. The announced count exceeded the list of available episodes. |

I repeated the first two lookups with TanaHub's [.NET HTTP client](../src/TanaHub.Infrastructure/Reading/ProviderHttp.cs)
in a temporary test program. It received both JSON documents and the same
720p playlist as curl, with no redirects, cookies or credentials. A separate
Python client received HTTP 403. The player needs to handle provider refusals.
I fetched only metadata and a text playlist, without downloading or playing any
video segments. Confirm permission to embed each provider's video before
distributing a player.

Use the episode records in `GET /api/v1/anime/releases/{idOrAlias}`. Check
`is_blocked_by_geo`, `is_blocked_by_copyrights`, the provider's player
requirements and each episode's delivery fields. Treat each quality as
optional. Opening and ending objects can have null times. Offer skip controls
only for complete, valid ranges. An ID for a hosted player calls for a link
to that service. Keep existing service links available when playback is denied.

## How a source URL would work

- **A Stremio manifest.** The [protocol](https://github.com/Stremio/stremio-addon-sdk/blob/master/docs/protocol.md)
  advertises resources and supported content types. Read the selected add-on's
  `manifest.json`, resolve a series and the episode's video ID through a
  compatible catalog and metadata provider, then request the `stream` resource
  for that video. An add-on may supply streams only. An AniList title ID
  cannot stand in for every add-on's episode ID. Start with a trusted source
  and a confirmed season match. Accept only supported HTTPS media in
  [stream.url](https://github.com/Stremio/stremio-addon-sdk/blob/master/docs/api/responses/stream.md).
  Send `externalUrl` to the browser. Skip archives, peer-to-peer sources,
  arbitrary request headers and activity callbacks. Treat configured manifest
  URLs as secrets. A manifest is a protocol description and provides no
  guarantee of catalog coverage.
- **A Jellyfin server.** List the user's
  [episodes for a season](https://github.com/jellyfin/jellyfin/blob/master/Jellyfin.Api/Controllers/TvShowsController.cs).
  Request [PlaybackInfo](https://github.com/jellyfin/jellyfin/blob/master/Jellyfin.Api/Controllers/MediaInfoController.cs)
  for the selected item with the client's capabilities. The server can
  [play directly, remux or transcode](https://jellyfin.org/docs/general/post-install/transcoding/).
  This is a useful first player test with a self-created video. It requires
  an existing library and access to that server.
- **An Aniyomi repository.** Its [Android extensions](https://aniyomi.org/docs/guides/getting-started)
  implement [episode and video lookup](https://extension-docs.aniyomi.org/extensions-lib/eu.kanade.tachiyomi.animesource.online/-resolvable-anime-source/index.html)
  in executable code. Supporting them would require a compatible runtime or
  a separate service. Keep repository installation outside the Tauri WebView.

### A live Stremio catalog check

The [Cinemeta manifest](https://v3-cinemeta.strem.io/manifest.json) reported
version 3.0.14 with `catalog`, `meta` and `addon_catalog`. A
[search for Frieren](https://v3-cinemeta.strem.io/catalog/series/top/search=Frieren.json)
matched both the main show and a separate mini-anime from the same year.
The [main show](https://v3-cinemeta.strem.io/meta/series/tt22248376.json)
returned 28 entries for season one, 10 for season two and 27 for season
zero. The [Cinemeta video ID](https://github.com/Stremio/stremio-addon-sdk/blob/master/docs/advanced.md)
for the season premiere was `tt22248376:1:1`. Picking the first video in
the list would select a special. The app should offer the season for
confirmation, check whether a source advertises `stream` and require a
compatible video source for that ID. A Cinemeta URL alone gives a user
episode listings.

## Suggested first implementation

1. Keep **Where to watch** for external links. Add a distinct, opt-in video
   source and **Episodes** action. Offer matches using the existing MAL ID
   when present, with title, year and season for confirmation. Save the
   chosen release and episode IDs. Preserve specials and alternate dubs.
2. Resolve playback at the moment of selection. Return a short-lived session
   handle, available qualities, languages and subtitles. Keep credentials,
   signed URLs and playlists out of exports, logs and permanent history.
   Record a local playback position by episode. Keep logging a watched
   episode explicit as in the manga reader.
3. Use a media pipeline separate from the [page bridge](decisions/0006-connected-reading.md).
   Video needs seeking, parallel segment requests, cancellation and token
   expiry handling. The [current WebView policy](../src/TanaHub.Client/src-tauri/tauri.conf.json)
   also restricts remote media and frames. Restrict each manifest, redirect,
   child playlist, key, subtitle and segment to the permitted source and
   delivery hosts. Never forward a server's authorization to another origin.
4. Test native HLS and [hls.js with Media Source Extensions](https://github.com/video-dev/hls.js#compatibility)
   against an authorized sample on macOS, Windows and Linux. Verify actual
   decoding, seeking, quality changes, subtitle timing, expired sessions,
   an offline source and restricted titles. An API response or a positive
   codec capability check is insufficient to confirm playback.

The live checks covered AniLiberty metadata, one HLS playlist and Cinemeta
metadata. The other options were assessed from their published contracts.
No video source, extension runtime or in-app video player was added in this
review.
