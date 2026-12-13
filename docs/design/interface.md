# TanaHub interface direction

The interface is a personal anime and manga library. It serves someone returning
for the next episode or chapter, finding a title, or recording a thought after
watching. Current titles and progress take precedence over collection statistics.

This document describes the current development branch. Its interface and feature
changes are unreleased; published 0.1.4 Preview installers remain unchanged.

## A personal shelf

The product's vocabulary is a library, a watchlist, a volume, a season, a bookmark,
a next episode and a private note. Cover artwork supplies most of the colour.
The surrounding interface uses warm graphite, paper-coloured text, quiet rules
and a small bookmark accent. Keep the existing logo recognisable.

The signature is a progress bookmark: a narrow marker next to the episode/chapter
position, repeated on the collection shelf, Home and the tracking panel. It
should connect the screens through actual tracking information, not decoration.

## Hierarchy

- Home starts with in-progress titles and their next-episode/chapter action.
  Its Statistics button opens `#home/statistics`, with Back to Home and normal
  browser history. Statistics shares Home's Anime/Manga/All filter; returning
  restores the entry point and retained Home context. Keep the six global
  navigation destinations rather than adding a seventh compact-navigation item.
  Statistics reads the local summary without recommendations or airing checks.
- The collection is a shelf of covers and captions, rather than a grid of raised
  containers. List view uses row separators. Titles and quick actions keep aligned
  baselines, including long names and unknown totals.
- Home, My library and Discover form the main navigation. Schedule and Recognize
  are secondary tools. Settings sits apart on desktop and remains directly
  accessible in compact navigation.
- Filters use compact tabs and clear selected states. Reserve enclosed controls
  for text entry, menus and actions. Metadata must not resemble clickable filters.
- A title page keeps tracking close to its cover and identity. Reading, editing
  and supporting metadata use distinct levels rather than identical panels.

## Interaction contract

Preserve routes, existing accessible names, keyboard restoration and explicit
Save/Discard behavior. Do not reset filters or drafts as part of a visual change.
Do not hide a destructive operation in a hover-only affordance.

Use system fonts for native reading and navigation. Use tabular figures where
positions, scores or times are compared. Keep normal text readable without the
high-contrast theme; preserve that theme and reduced-motion support independently.
Existing persisted theme values remain compatible even if display labels change.

### Collection interactions

Keep local and catalog searches independent. A local miss must offer a local
way to recover. Name the destination before transferring a term to Discover
or another provider. Use the same source routing as the bridge. Only present
filters that the selected catalog can apply.

When a different spelling or translation matches a local search, keep the
usual title and show the matching name below it. Associate that name with
both the cover and title for screen readers. Clear it with the query.

Enter in the search field moves to the first result or recovery action, even
when the request is still in flight. A newer query or a deliberate focus
change cancels this movement. Keep focus in the active dialog or title page.
At compact widths switch to a status or collection menu before tabs overflow.
Keep the selected tag and list visible when their editor is collapsed.

In Discover, place the library action in the top right of the cover. The
small circle has a 44px target and a separate focus ring. The rest of the
poster opens details. Keep captions aligned before and after a save. Using
the pointer keeps the cover in place, while a keyboard quick add can lead
straight to the first progress action.

Use the same glyph for each status on the shelf, tracking panel and schedule.
Pair colour with an icon and a readable name. The status menu marks the last
confirmed choice and writes only on selection. A failed save keeps the old
state. Keep removal in the title page's confirmation flow.

Pair the bookmark with the increment. Preserve the difference between an
unrated title and a zero rating. Keep the saved status independent from a
fully logged progress count. On Home, identify the next unit to log and use
the committed value while refreshing the summary.

Give the episode or chapter count a compact, noninteractive tag. Use a single
fraction on a tracked card, keep the full unit in its tooltip and leave the
increment as a separate button. Use a dash for an unknown total. A fully
logged count can be green even when the person has chosen another status.

### Reading and external content

Offer Chapters on manga and Where to watch on supported anime. Keep source
selection separate from the catalog preference. Name the provider before
sending a search. Mark external links with an outward arrow and explain
where they open. Show group and language information when available.

Keep the chapter label, page number and navigation visible until the reader
hides the controls. A center tap, F or Escape brings them back. Keep the
restore button reachable by keyboard when it fades. In a spread, match the
page order, buttons, slider, arrows and edge gestures to the chosen direction.
Return to one page when the window is too narrow. Preserve the selected page
and vertical position across zoom and window changes.

Closing the reader returns to the chapter list with its filters intact or
to Open CBZ in My library. A bookmark belongs to one edition or local file.
Only an explicit Log +1 changes the library counter. Standalone comics have
no tracking controls.

### Artwork fallbacks

For missing or unreadable artwork, use the same initial and muted book colour
on the shelf, Home and the title page. Keep the title in its caption. Retain the
open action on the shelf and omit enlargement when there is no image.

The current Tauri client offers System, Dark, Light and High contrast. Dark retains
the `Nebula dark` wire value and the existing default. System stores the preference
and resolves it separately for the document, with one removable OS-change observer.
Light uses paper surfaces and dark ink; text on a primary action has a separate
on-accent token. Check native controls, imagery, dialogs and focus in each palette.

Cache only one of the four confirmed preferences, never System's resolved Light
or Dark palette. Apply that preference synchronously before mounting so a delayed
settings read does not repaint a saved Light choice as Dark. Bootstrap creates no
observer; the App effect owns one System observer, including while settings load,
and removes it on preference changes or disposal. Backend settings take precedence
over the cache. Invalid or unavailable browser storage must leave the app usable;
a rejected save must leave the confirmed preference intact.

## Settings feedback

Desktop About TanaHub distinguishes Last attempt, Last successful check and Check
status. Persist completed check outcomes rather than an in-flight Checking state;
failed or unsupported attempts preserve the prior successful-check time. Download
or installation failures do not rewrite a successful check as a failed one. This
history is optional when browser storage is unavailable. It is feedback, not a
restored update payload or permission to skip a fresh check before downloading.

The Notifications switch waits for the read-only platform capability check.
Loading, unsupported and failed checks disable it without changing the saved
preference; a failed check offers Retry reminder check. Current macOS and Linux
adapters are supported; Windows reports unsupported in this build. Platform
support does not establish OS permission or guarantee visible delivery. Explain
that reminders are checked when Home's All/Anime view or today's Schedule loads
or refreshes, while the app runs; do not imply a timer or a service running after
the app closes.

## Verification

Validate first-use, populated, filtered-empty, loading and failed states. Inspect
at 320/360, 768, 1024 and 1440px; verify both pointer and keyboard use. Browser
fixtures must use isolated data. Keep screenshots outside source.

## Patterns to retire

- Six equally prominent statistics cards above the titles a person came to use.
- Purple-tinted surfaces and bright progress/status colours everywhere.
- A rounded enclosing card, outline and floating hover motion for every object.
- Several rows of equally weighted pill-shaped filters before any artwork.
- Promotional subtitles that repeat what the page heading already says.

Use a controlled palette, quiet separators, flat shelves and direct copy instead.
Review the rendered result after each small increment; changing colour alone is
not a redesign. Keep a checked progress log in AUTONOMOUS_PROGRESS.md.
