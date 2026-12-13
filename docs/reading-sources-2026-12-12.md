# Reading manga from connected sources

**Feasibility review · 12 December 2026 · Proposal only**

**13 December follow-up.** The Tauri source build now supports connected
reading. See the [user guide](reading.md) and [implementation decision](decisions/0006-connected-reading.md).
The assessment below records the original options and estimates.

Reading inside TanaHub is feasible. For a choice of sites behind one URL, start
with an **optional Suwayomi Server connection**. The user manages extensions on
that server. TanaHub lists its sources, opens an edition and remembers the page.
The local library works independently. A first experiment should use one known
server, one authorized source and one title. No account or running server should
be needed for existing tracking features.

If the priority is immediate reading without running a server, test a **direct
MangaDex adapter** after confirming its distribution terms. If users already own
a library of books on a server, **Komga** is the more natural first choice.

## What kind of URL does the user have?

| Input | Meaning and proposed behavior |
|---|---|
| Suwayomi server URL | Connect to the user's running instance. Show installed sources and languages. A server with no sources needs setup on that server. |
| Extension repository URL | A directory of software for a particular reader. [Mihon](https://mihon.app/docs/guides/getting-started) installs extensions from repositories. [Suwayomi](https://github.com/Suwayomi/Suwayomi-Server/blob/master/docs/Getting-Extensions.md) can manage compatible extensions. [Aidoku](https://github.com/Aidoku/Aidoku#features) has its own WebAssembly system. These formats are not interchangeable. Give setup guidance for supported servers. |
| A specific title link | For a recognized domain, parse its ID locally, then ask the user to confirm the edition. For other domains, offer to open the link externally. A public title page alone provides no reliable chapter or page contract. |
| Komga server or OPDS feed | Browse an existing library with permission. For Komga, use its [REST API](https://komga.org/docs/openapi/komga-api/) and check [page streaming access](https://komga.org/docs/openapi/book-pages/). A generic OPDS feed needs separate capability checks for page streaming or supported book downloads. |

An eventual TanaHub source-list URL could import **data only**. A versioned list
could suggest supported adapter names, display names and server origins. Preview
the entries and ask the user which ones to connect. Reject unknown adapter types.
This offers a single paste-and-choose interaction without installing executable
code. It cannot add support for a new website by itself.

## Experience in TanaHub

1. **Settings → Reading sources → Add server**. Choose the adapter, paste the
   server URL, test the connection, then choose sources and preferred languages.
   Distinguish invalid URL, authentication required, incompatible version, offline
   server and no installed sources. Keep the existing catalog preference separate.
2. **Manga details → Find chapters**. Search only the selected source after an
   explicit action. Offer matches with cover, language, author and edition. Ask
   for confirmation, especially for similarly named titles, remakes and sequels.
   In a later step, allow browsing the source directly from Discover.
3. **Chapters → Read**. Show chapter label, translator or group where supplied,
   date and language. Distinguish missing translations from connection errors.
   Keep external-only chapters as clearly labeled links. Offer another source
   without erasing the previous bookmark.
4. **Resume** reopens the edition, chapter and saved page. Start with a vertical
   reader, fit-to-width, zoom, keyboard navigation, page retry and Back to the
   same chapter row. Load nearby pages on demand and cancel when leaving.
   Keep **Log chapter** a separate action. A finished chapter can offer a
   confirmed progress update. Opening a page, skipping to an extra, rereading or
   changing translations must never silently advance the tracker.

## Evidence and integration costs

### Suwayomi for multiple sources

For example, someone running the [official container locally](https://github.com/Suwayomi/Suwayomi-Server#docker)
can enter `http://localhost:4567` with its default port. Use the actual server
base URL for other installations. Repository URLs belong in the server's
[extension settings](https://github.com/Suwayomi/Suwayomi-Server/blob/master/docs/Getting-Extensions.md).
A new server may have no sources at all. Show a setup hint in this case.

The [server API guide](https://github.com/Suwayomi/Suwayomi-Server/blob/master/CONTRIBUTING.md)
describes the Android compatibility layer and GraphQL over POST at
`/api/graphql`. Prefer GraphQL because that guide flags the legacy REST API for
deprecation. The official WebUI uses the following operations at the inspected
revision. Start compatibility tests against the published
[v2.4.2373 release](https://github.com/Suwayomi/Suwayomi-Server/releases/tag/v2.4.2373)
or a supported successor. Verify the schema and authentication flow for that
build, including its CSRF cookie requirement if using form login.

| Step | Evidence in the official client |
|---|---|
| List available sources | [`sources`](https://github.com/Suwayomi/Suwayomi-WebUI/blob/fa1a4900ee71769a866123b2a15a0dfc97ce8ba7/src/lib/graphql/source/SourceQuery.ts) |
| Search and paginate a source | [`fetchSourceManga`](https://github.com/Suwayomi/Suwayomi-WebUI/blob/fa1a4900ee71769a866123b2a15a0dfc97ce8ba7/src/lib/graphql/source/SourceMutation.ts) |
| Fetch the edition and chapters | [`fetchMangaAndChapters`](https://github.com/Suwayomi/Suwayomi-WebUI/blob/fa1a4900ee71769a866123b2a15a0dfc97ce8ba7/src/lib/graphql/manga/MangaMutation.ts) |
| Resolve the ordered pages of a chapter | [`fetchChapterPages`](https://github.com/Suwayomi/Suwayomi-WebUI/blob/fa1a4900ee71769a866123b2a15a0dfc97ce8ba7/src/lib/graphql/chapter/ChapterMutation.ts) |

Several fetches are GraphQL mutations. The server may fetch and store data.
Explain that search text and reading requests go to that server and its selected
source. Keep library sync, server read flags, extension management and downloads
out of the initial integration. A separate server moves the responsibility for
trusting and updating extensions to its operator. Source availability, login
requirements and breakage still depend on each service.

### Direct MangaDex for a server-free option

The [feed](https://gitlab.com/mangadex-pub/mangadex-api-docs/-/raw/main/04-chapter/feed.md)
supports a manga ID and translated languages. For hosted pages the
[delivery guide](https://gitlab.com/mangadex-pub/mangadex-api-docs/-/raw/main/04-chapter/retrieving-chapter.md)
describes short-lived image locations, page order, quality variants, refresh
after failures and success/failure reporting for third-party delivery nodes.
Never send authentication headers to those image servers. Include the reporting
traffic in privacy disclosures and tests.

Before distribution, verify the current
[MangaDex acceptable use policy](https://gitlab.com/mangadex-pub/mangadex-api-docs/-/raw/main/index.md).
It requires MangaDex and group credit, honoring group removal requests for
reading clients, and restricts ads and paid services. This affects the product
and its support process. The existing macOS
[transport](../src/TanaHub.Infrastructure/Catalog/MangaDexCurlHandler.cs)
only permits specific public metadata paths. Feed, page manifests, delivery
hosts and reporting need their own narrowly scoped handling.

The catalog check exposed a practical difference between clients. Direct WebKit
image requests received HTTP 403 for some public covers. The existing
[desktop cache](../src/TanaHub.Client/src-tauri/src/artwork.rs) fetched and
reused both sample covers once it sent the application's name and version.
Test chapter delivery separately. Cover access proves nothing about page access
or permission to retain a chapter.

### Local library and access boundaries

- [Catalog search and details](../src/TanaHub.Application/Services/IMediaCatalogService.cs)
  already [route by preference and title ID](../src/TanaHub.Infrastructure/Catalog/RoutedMediaCatalogService.cs).
  [Title details](../src/TanaHub.Client/src/lib/components/TitlePage.svelte)
  can open external catalog links. Keep those pathways working. Add a separate
  reading-source interface for connection checks, available sources, edition
  lookup, chapters and page resolution. Use a typed adapter per supported API.
- Store a user-confirmed mapping from a local media ID to a connection, source,
  edition ID and language. Keep provider IDs opaque and case-preserving. Save
  per-edition chapter ID, display label, page index and timestamp in SQLite.
  Labels like `12.5`, extras and duplicate translations cannot be represented by
  [integer library progress](../src/TanaHub.Domain/Models/UserMediaEntry.cs),
  which also starts a planned title on its first positive update. Keep bookmarks
  separate and reconcile missing or changed chapters explicitly.
- Use the [.NET bridge](../src/TanaHub.Bridge/README.md) for metadata, IDs and
  bookmark commands. The [Tauri host](../src/TanaHub.Client/src-tauri/src/lib.rs)
  serializes sidecar requests and caps a response at 8 MiB. Keep binary data out
  of that channel. Have one native adapter own authentication and stream bounded
  page files to a dedicated temporary cache. Give the WebView opaque handles via
  a scoped protocol, never provider secrets or a general URL fetch command.
  Preserve the [WebView policy](../src/TanaHub.Client/src-tauri/tauri.conf.json)
  and the [cover cache allowlist](../src/TanaHub.Client/src-tauri/src/artwork.rs).
- Validate origins, DNS results and redirects. Default to HTTPS, with an explicit
  exception for a chosen local endpoint. Never forward credentials to a different
  origin. Keep keys out of logs, browser storage and exported lists. Limit file
  sizes, decoded dimensions, retries, concurrent requests and cache lifetime.
  Disconnect should revoke local access and purge temporary pages. See
  [OWASP's URL validation guidance](https://cheatsheetseries.owasp.org/cheatsheets/Server_Side_Request_Forgery_Prevention_Cheat_Sheet.html)
  and [Tauri capabilities](https://v2.tauri.app/security/capabilities/).
- Verify each provider's permission to display, cache and redistribute pages.
  Respect access restrictions and use external links when embedding is unavailable.
  Check the existing [AniList API terms](https://docs.anilist.co/guide/terms-of-use)
  separately before release, including the limits on competing trackers and bulk
  collection. A catalog entry does not grant reading rights.

## Scope, estimate and decision

Rough engineering estimate for one developer working on the current Tauri client
with a test server, a permitted sample title and one authentication method.
These are planning ranges, excluding provider approval or release review time.

| Increment | Effort | Exit condition |
|---|---:|---|
| Connection experiment | 2–3 working days | Confirm the target schema and credentials, search one source, list chapters and render a sample page through a bounded native path. Verify denial and timeout behavior. |
| One-source desktop MVP | 8–14 additional working days | Include connection settings, manual linking, chapter and language selection, a vertical reader, saved page, explicit progress, failure recovery and desktop checks. |
| Another documented adapter | 4–8 additional working days | Reuse the reader, add provider-specific access, mapping, attribution, error handling and contract tests. Re-estimate if its policy or delivery model differs substantially. |

Proceed past the experiment only if the sample source permits the intended use,
the server can deliver pages without exposing credentials, and a disconnected
server leaves local search and tracking responsive. Exercise wrong credentials,
an empty source, a missing translation, two versions of chapter 12, an extra
chapter, an interrupted page load, restart and disconnect. Confirm that a saved
page never changes ratings, chapter totals or dates by itself.

This assessment used source code and published documentation. Live checks
covered public catalog metadata and cover art from AniList and MangaDex.
No extensions were installed, no Suwayomi or Komga instance was connected and
no chapters were downloaded. Offline downloads, a general extension runtime,
website scraping, bidirectional sync and video playback are outside this estimate.
