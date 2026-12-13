# TanaHub bridge

The Tauri frontend talks to the existing C# application and infrastructure through a local stdio process. The bridge uses the same SQLite library, offline catalog cache and settings as the Avalonia app. `TANAHUB_DATA_DIRECTORY` keeps its current meaning: an absolute override of the default application-data `TanaHub` directory. Test runs always set an isolated temporary directory.

This reference describes the current source checkout. Reading, streaming links,
Light/System themes and notification capability handling are unreleased changes.
The published 0.1.4 Preview installers remain unchanged.

Build with `dotnet build src/TanaHub.Bridge/TanaHub.Bridge.csproj`; run the resulting executable or `dotnet src/TanaHub.Bridge/bin/Debug/net10.0/TanaHub.Bridge.dll`. Avoid `dotnet run` in a protocol connection because build messages may appear on stdout.

Send one UTF-8 JSON request per line. Each response starts with one UTF-8 JSON
line. A successful `reading.page` adds a fixed number of raw bytes after that
line. All other responses end at the newline. Requests run in order per process.
EOF exits the process. Diagnostics go to stderr.

```json
{"id":"request-1","method":"library.score","params":{"mediaId":"anilist:154587","score":9}}
```

Success is `{ "id": "request-1", "result": ... }`; failure is `{ "id": "request-1", "error": { "code": "validation_error", "message": "..." } }`. Invalid JSON has `id: null`; malformed input does not terminate the process. Codes are `invalid_request`, `validation_error`, `method_not_found`, `not_found`, `external_service_error`, `storage_error`, `cancelled` and `internal_error`.

| Method | Parameters | Result |
| --- | --- | --- |
| `library.list` | `page=1`, `pageSize=48`, optional `type`, `status`, `search` | Page of library entries |
| `library.get` | `mediaId` | Library entry or `null` when absent |
| `library.lookup` | `mediaIds` (0–50 nonempty strings of at most 200 characters) | `{items:Entry[]}`; current local entries in requested order, duplicate and missing IDs omitted, no remote hydration |
| `catalog.search` | `page=1`, `pageSize=48`, optional `type`, `search`, `sort` | Page of media |
| `media.detail` | `mediaId` | Media |
| `library.add` | `mediaId`, `status=Planning` | Library entry; existing entries are preserved |
| `library.progress` | `mediaId`, `amount=1` | Updated library entry |
| `library.score` | `mediaId`, `score` | Updated library entry |
| `library.status` | `mediaId`, `status` | Updated library entry |
| `library.notes` | `mediaId`, `notes` | Updated library entry |
| `library.remove` | `mediaId` | `{ mediaId, removed }` |

`type` is `Anime` or `Manga`. Statuses are `Watching`, `Completed`, `Planning`, `Paused`, `Dropped`, `Repeating`; persisted `Current` maps to `Watching` and is also accepted as input. Sorts are `Popularity`, `Score`, `Trending`, `Newest`. Personal scores retain the existing integer 0–10 scale; `null` clears the score. Catalog `averageScore` uses 0–100. Notes can be a string or `null` to clear them. Pages are 1–100000, page sizes 1–100, positive progress increments at most 1000000. Progress cannot overflow a signed 32-bit integer.

Page results are `{ items, page, pageSize, totalCount, hasNextPage }`; the catalog can return `totalCount: null`, in which case `hasNextPage` is false.

Media contains `id`, `type`, `title`, `romaji`, `posterUrl`, `bannerUrl`, `format`, `releaseStatus`, `year`, `averageScore`, `totalUnits`, `description`, `genres`. Library entries contain `mediaId`, `mediaType`, `status`, `progress`, `score`, `notes`, `review`, `updatedAt` and nested `media`. Nullable fields remain explicit JSON `null`.

Library listing and mutation responses hydrate from session catalog results, the shared offline cache and local fallback catalog without a network request per entry. Persisted library posters take precedence. Uncached titles remain usable offline with their ID as the title and their persisted poster. Library search matches locally available display titles, romaji, native titles, IDs and notes before pagination. An explicit detail request refreshes metadata through the catalog service, falling back to cached/local metadata or a persisted library entry when offline. Its saved poster is used when catalog metadata has no poster. Adding a previously unknown title may also query the selected remote catalog.

With offline caching enabled, both AniList and MangaDex store search and detail metadata in the shared catalog cache. Opening a previously uncached MangaDex entry online can restore its name for future local searches. When the query matches a different spelling or translation, `library.list` includes the matching name in `matchedTitle`. The full alternative title list stays in the local cache. Mutations omit this query-specific field.

## Expanded application contracts

All fields below use camelCase. Input is limited to 20 MiB per JSON line. Recognition inputs are raw base64, at most 10 MiB decoded; supported MIME types are `image/png`, `image/jpeg`, `image/webp`, and their file signatures must match. Local file paths are never accepted or returned.

Media additionally includes nullable `nativeTitle`, `episodeCount`, `durationMinutes`, `studio`, `chapterCount`, `volumeCount`, plus `characters: [{name,imageUrl,role}]`. Entry additionally includes `tags: string[]`, `customLists: string[]`, `startedAt`, `completedAt` (nullable ISO date/time with an explicit timezone).

| Method | Input | Output |
| --- | --- | --- |
| `home.get` | optional `type` | `{insights,continueItems:Entry[],recentItems:Entry[]}` |
| `home.recommendations` | optional `type`, `limit=8` (1–24) | `{items:Media[],genres:[{name,weight}],notice:string\|null}` |
| `schedule.list` | ISO `from`, `to`, `libraryOnly=false`; positive range at most 31 days | `{items:[{mediaId,title,episode,airingAt,format,releaseStatus,posterUrl,inLibrary,status}],from,to}` |
| `schedule.notify` | today's `from`, `to` range (at most 26 hours) | `{notifiedCount}`; reuses last fetched schedule, library membership, saved notification preference and session deduplication |
| `notifications.support` | none | `{supported:boolean,reason:string\|null}`; read-only platform capability, no preference change or notification |
| `media.related` | `mediaId`, `forceRefresh=false` | `{titles:[{mediaId,title,mediaType,format,relation,source,sourceRelation,aniListId,malId,mangaDexId,year,episodeCount,chapterCount,volumeCount,posterUrl}],notice,isStale}` |
| `library.progress.set` | `mediaId`, `progress` integer 0–2147483647 | Entry |
| `library.review` | `mediaId`, `review` (normalized text up to 4000 characters or null) | Entry; null/blank clears |
| `library.organization` | `mediaId`, optional `tags`, `customLists` (up to 50 strings of 100 characters) | Entry; omitted collection preserved |
| `library.dates` | `mediaId`, optional `startedAt`, `completedAt` | Entry; omitted date preserved, null clears; completion cannot precede start |
| `library.filters` | none | `{tags:string[],customLists:string[]}` |
| `settings.get` | none | Settings |
| `settings.save` | partial editable settings below | Settings |
| `anilist.connect` | optional `clientId`, `clientSecret`; omitted values use saved credentials | Settings; opens existing browser OAuth flow |
| `anilist.sync` | none | `{importedCount,settings}` |
| `anilist.disconnect` | none | Settings; clears account/token, preserves app credentials |
| `recognition.run` | `provider:trace\|art`, `imageBase64`, `mimeType`, `uploadConfirmed:true`, optional `sourceName` | `{provider,matches:RecognitionMatch[],savedAttemptId:string\|null}` |
| `recognition.history` | `limit=50` (1–200) | `{items:RecognitionHistoryItem[]}` |
| `recognition.save` | `provider`, `title`, optional `mediaId` (`anilist:id`), `romaji`, `nativeTitle`, `episode`, `similarity` (0–1), `thumbnailUrl` (HTTP/S), `sourceName` | RecognitionHistoryItem |
| `recognition.remove` | `id` | `{removed}` |
| `library.export` | `format:csv\|malXml` | `{text,fileName,mimeType,exportedCount,skippedCount}` |
| `library.import.preview` | `xml` up to 4 MiB | `{items:Entry[],count}`; first 100 preview entries, full count, no mutation |
| `library.import.apply` | same XML | `{importedCount}`; reuses MAL parser/merge, preserves existing local notes, artwork, dates, review and organization |
| `updates.check` | none | `{currentVersion,isUpdateAvailable,latestRelease:null\|{version,tagName,name,releaseUrl,publishedAt}}` |

`library.list` also supports `tag`, `customList`, and `sort: Updated|Title|Score|Progress`; text search includes tags and custom lists. Sort and search precede pagination. `catalog.search` also supports `genres: string[]`, `seasonYear` (1900–2200), `format`, `releaseStatus`, `countryCode` (two characters), using the existing application query contract.

Insights reuse `LibraryInsightsCalculator`: `totalEntries`, `completedEntries`, `backlogEntries`, `droppedEntries`, `completionRate`, `droppedRatio`, `averageScore`, `episodesWatched`, `chaptersRead`, `estimatedWatchMinutes`, `byMediaType`, `byStatus`. Segments are `{key,count,completedCount,completionRate,averageScore}`; `Current` is presented as `Watching`. Optional home type filters all metrics and collections. The Tauri Home Statistics subpage reuses `home.get`; it does not add a bridge method or call recommendations or schedule methods. Recommendations reuse `LibraryRecommendationBuilder` and exclude all owned titles.

Settings: `{theme,notificationsEnabled,offlineCacheEnabled,recognitionServicesEnabled,preferredSyncSource,aniListClientId,hasAniListClientSecret,hasSauceNaoApiKey,isAniListConnected,aniListUsername,aniListUserId,aniListLastSyncAt}`. Editable fields are theme (`Nebula dark`, `High contrast`, `Light` or `System`), the three booleans, preferredSyncSource (`AniList`, `MyAnimeList`, `MangaDex`), aniListClientId, aniListClientSecret and sauceNaoApiKey. Dark is the UI label for the unchanged `Nebula dark` wire/default value. System remains stored as `System`; the frontend resolves its current palette. A frontend startup cache contains only a confirmed preference and never overrides a later `settings.get`/`settings.save` response. Omitted credentials preserve saved values; empty strings explicitly clear. Secrets and access tokens are never included in outputs, diagnostics, or auth error payloads. The existing encrypted settings service remains responsible for storage.

`notifications.support` reports platform capability, not OS permission or a
guarantee that a notification will be displayed. macOS and Linux return supported;
Windows returns unsupported with an explanation in this build. Missing commands,
permission restrictions and delivery failures can still prevent a supported
adapter from sending a reminder. `schedule.notify` returns zero when notifications
are disabled or the platform is unsupported. Successful notification commands are
counted and deduplicated for the bridge session; a failed command produces
`notification_failed` and is not marked sent, so a later refresh can retry it.
Cancellation remains a cancellation. The current frontend calls this method after
loading Home's All/Anime view or today's Schedule in the local timezone; there is
no background scheduler checking after the application closes.

Completed native update-check history is frontend metadata and adds no fields to
`updates.check`. That bridge method retains its stable-release metadata contract;
the desktop preview updater and installation flow use the Tauri updater.

RecognitionMatch: `{mediaId,title,romaji,nativeTitle,episode,similarity,thumbnailUrl,sourceUrl,author}`. Similarity is 0–1; all fields except title and similarity may be null. Trace results reuse the existing rank/dedupe selector and automatically save the best match. Art results use the optional saved SauceNAO key and can work anonymously; art history is explicitly saved because legacy persistence has no author/source URL fields. Recognition requires `uploadConfirmed:true` for each explicit search. The client shows the selected provider beside its Find matches action; choosing, pasting, or dropping an image does not upload it. The persisted `recognitionServicesEnabled` field remains in the settings contract for the legacy desktop client but does not gate explicit bridge searches and is not changed by them.

RecognitionHistoryItem: `{id,createdAt,provider,sourceName,mediaId,title,romajiTitle,nativeTitle,episode,similarity,thumbnailUrl}`. History omits legacy local source paths. Additional error codes are `unavailable`, `authorization_failed` and `notification_failed`. The existing OAuth flow can last five minutes; the host should isolate it from normal library requests and allow sufficient timeout. No credentials are returned after connection.

## Reading and streaming links

The host starts one extra process on demand for `reading.*` and `media.watch`.
Keep a chapter's requests in the same process. IDs for servers, editions and
tickets come from the bridge. Provider source, title and chapter IDs are
opaque strings. The [TypeScript client](../TanaHub.Client/src/lib/reading.ts)
and [service records](../TanaHub.Application/Services/IReadingService.cs)
define the fields. All request and response keys use camelCase.

| Method | Parameters | Result |
|---|---|---|
| `reading.state` | Optional `mediaId` | `{servers, editions}`, only local data. Omit the ID for connections alone. |
| `reading.connect` | `kind`, `address`, optional `name`, `username` and `password` or `apiKey`, `allowInsecureLan=false` | Server with `id`, `kind`, `name`, `address`, `authentication` and `sources`. Same kind and normalized address retain the ID. |
| `reading.refresh` | `serverId` | Server with refreshed source list |
| `reading.disconnect` | `serverId` | `{disconnected:true}`, deletes the local connection, dependent links and bookmarks |
| `reading.search` | `serverId`, `sourceId`, `query`, `page=1` | `{items, hasNextPage}` with title matches |
| `reading.link` | `mediaId`, `serverId`, `sourceId`, `externalId`, `title` | `{edition, items}` after the chapter request succeeds |
| `reading.chapters` | `editionId` | `{edition, items}` with refreshed chapter metadata |
| `reading.unlink` | `editionId` | `{unlinked:true}`, deletes this mapping and bookmark |
| `reading.open` | `editionId`, `chapterId` | `{ticket, pageCount}` for the active Suwayomi or Komga chapter |
| `reading.local` | Native picker only, `path` | `{title, session, bookmark}` for a selected CBZ. Session contains `{ticket, pageCount}`. |
| `reading.page` | `ticket`, `page` | Binary response described below |
| `reading.bookmark` | `ticket`, `page`, optional `offset` and `view` | `{chapterId, label, page, pageCount, savedAt, offset, view}` for a page already served |
| `reading.close` | `ticket` | `{closed:true}`, releases the matching session |
| `media.watch` | `mediaId` with an `anilist:` anime ID | `{episodes, services}`, each a list of `{title, site, url}` using HTTPS |

Use `Suwayomi` or `Komga` for a server URL. Authentication is `None`,
`Basic` or, for Komga only, `ApiKey`. Credentials are write-only. `MangaDex`
uses `https://api.mangadex.org` without credentials, `catalog` for searches,
and a selected translation code for `reading.link`. Open its chapter IDs at
`https://mangadex.org/chapter/<id>`. No binary session is issued for MangaDex.
Pages are one-based. Provider failures use `provider_error` and an
adapter-authored message. Reading does not write library progress.

The desktop command `pick_comic` takes no path from the frontend. It returns
null on cancellation and sends `reading.local` only after a native file
selection. Both the generic Tauri command and the development HTTP adapter
reject this method. File and server sessions share the page, bookmark and
close commands. Opening another session invalidates the previous ticket.

The integer `offset` is the vertical position in ten-thousandths of the page
height (0–10000). The optional `view` contains `layout` (`scroll`, `single` or
`spread`), `zoom` (50–200 in steps of 25), `rightToLeft`, `coverAlone` and
`gapless`. A bookmark without these fields resumes at the top of the saved
page with the reader defaults.

### Page framing

A successful page reply consists of a line such as
`{"id":"page-3","binaryLength":12345}` followed immediately after its newline
by exactly 12,345 bytes. The bytes may contain line breaks and nulls. There
is no trailing separator. Resume JSON parsing at the next byte. Only
`reading.page` can return a binary header. Failures still use the normal
JSON error envelope with no following body. Reject a mismatched ID, malformed
header, unexpected binary frame, truncated body or length outside 1–16,777,216
bytes. A malformed stream must be discarded.

The host caps JSON responses at 8 MiB. The reader accepts bounded PNG, JPEG
and WebP images. Rust delivers bytes as a Tauri IPC response. The development
adapter uses `application/octet-stream` and `Cache-Control: no-store`.
The WebView receives neither page URLs nor provider secrets from these methods.
See [ADR 0006](../../docs/decisions/0006-connected-reading.md) for the reasoning.
