<script lang="ts">
  import { artwork } from '../artwork';
  import ShelfStatus from './ShelfStatus.svelte';
  import CoverPlaceholder from './CoverPlaceholder.svelte';
  import { restoreActionFocus } from '../focus';
  import { tick } from 'svelte';
  import { BookOpen, TvMinimal, Star, Check, LoaderCircle } from '@lucide/svelte';
  import { formatLabel, unitCount, unitLabel, mediaKey, progressAction, ratingDescription } from '../types';
  import type { Entry, Layout, Media, Status } from '../types';
  let { media, entry, layout, discover, busy = false, onOpen, onProgress, onRate, onAdd, onStatus }: {
    media: Media; entry?: Entry; layout: Layout; discover: boolean; busy?: boolean;
    onOpen: () => void; onProgress: () => Promise<void>; onRate: (anchor: DOMRect) => void;
    onAdd: (value: Status) => Promise<void>; onStatus: (value: Status) => Promise<void>;
  } = $props();
  let failed = $state(false);
  const matchId = $props.id();
  let card: HTMLElement;
  type Action = 'add' | 'status' | 'progress';
  let submitting = $state<Action | null>(null);
  function chooseStatus(value: Status, advanceToProgress = false) {
    if (entry) void act('status', () => onStatus(value));
    else void act('add', () => onAdd(value), !advanceToProgress);
  }
  async function act(kind: Action, action: () => Promise<void>, keepCoverFocus = false) {
    if (busy || submitting) return;
    submitting = kind;
    const focused = card.contains(document.activeElement) ? document.activeElement : null;
    const neighbor = card.nextElementSibling ?? card.previousElementSibling;
    const collection = card.closest('.collection');
    try { await action(); }
    finally {
      submitting = null;
      await tick();
      // A status change or the first unit can move this card out of the current list.
      const fallback = card?.isConnected
        ? card.querySelector<HTMLElement>(keepCoverFocus ? '.status-trigger' : '.progress-button:not(:disabled)') ?? card.querySelector<HTMLElement>('.title-button')
        : neighbor?.isConnected ? neighbor.querySelector<HTMLElement>('.poster')
          : collection?.querySelector<HTMLElement>('.empty-state button') ?? collection?.closest('main')?.querySelector<HTMLInputElement>('input[type="search"]');
      restoreActionFocus(focused, fallback, { preventScroll: keepCoverFocus });
    }
  }
  $effect(() => { media.posterUrl; media.previewUrl; media.thumbnailUrl; failed = false; });
  const hasTotal = $derived(media.totalUnits !== null && media.totalUnits > 0);
  const action = $derived(progressAction(media, entry?.progress ?? 0));
  const unit = $derived(media.type === 'Manga' ? 'chapter' : 'episode');
  const progressTip = $derived(entry?.status === 'Planning' && entry.progress === 0
    ? `Start ${media.type === 'Manga' ? 'reading' : 'watching'} and record the first ${unit}` : action.label);
  const progressRatio = $derived(hasTotal ? Math.max(0, Math.min(1, (entry?.progress ?? 0) / media.totalUnits!)) : 0);
  const identity = $derived([
    media.format !== 'Unknown' ? formatLabel(media.format) : media.type,
    media.year,
  ].filter(Boolean).join(' · '));
  const units = $derived(hasTotal ? unitCount(media.type, media.totalUnits!)
    : media.releaseStatus === 'Unknown' ? '' : media.releaseStatus === 'NotYetReleased' ? 'Upcoming' : formatLabel(media.releaseStatus));
  const metadata = $derived(hasTotal ? `${identity} · ${units}` : identity);
  const progress = $derived(entry ? `${unitLabel(media.type)} ${entry.progress} / ${hasTotal ? media.totalUnits : '—'}` : '');
</script>

{#snippet statusControl()}
  <ShelfStatus {media} status={entry?.status} cover={discover} busy={busy || !!submitting}
    saving={submitting === 'add' || submitting === 'status'} onChoose={chooseStatus} />
{/snippet}

{#snippet catalogIdentity()}
  <span class="identity" class:extended={identity.length > 9} title={metadata}>
    <span class="format">{identity}</span>
    <span class="short-format" aria-hidden="true">
      {#if media.type === 'Manga'}<BookOpen size={13} />{:else}<TvMinimal size={13} />{/if}
      {media.year ?? '—'}
    </span>
  </span>
{/snippet}

{#snippet countTag()}
  {#if hasTotal}
    <span class="units unit-tag" title={units}>
      <span class="full">{units}</span><span class="compact" aria-hidden="true">{media.totalUnits} {unitLabel(media.type).toLowerCase()}</span>
    </span>
  {:else if units}
    <span class="release" class:ongoing={media.releaseStatus === 'Releasing'}>{units}</span>
  {/if}
{/snippet}

{#snippet rate(score: number | null)}
  <button class="rating-button" class:unrated={score === null} aria-label={`Rate ${media.title}`}
    title={ratingDescription(score)} onclick={(event) => onRate(event.currentTarget.getBoundingClientRect())} disabled={busy}>
    <Star size={16} fill={score === null ? 'none' : 'currentColor'} />
    <span>{score ?? '—'}<span class="rating-total">/10</span></span>
  </button>
{/snippet}

<article bind:this={card} class="media-card" class:list-card={layout === 'list'} class:discover
  aria-label={media.title} aria-busy={!!submitting} data-media-id={mediaKey(media.id)}>
  <div class="poster-wrap">
    <button class="poster" onclick={onOpen} aria-label={`Open ${media.title}`} aria-describedby={entry?.matchedTitle ? matchId : undefined}>
      {#if media.posterUrl && !failed}
        <img use:artwork={{ url: media.posterUrl, thumbnail: media.thumbnailUrl, preview: media.previewUrl }} alt={`Cover of ${media.title}`} loading="lazy" decoding="async" onerror={() => failed = true} />
      {:else}
        <CoverPlaceholder title={media.title} />
      {/if}
    </button>
    {#if discover}{@render statusControl()}{/if}
  </div>
  <div class="card-info">
    <div class="card-identity">
      <button class="title-button" onclick={onOpen} title={media.title} aria-describedby={entry?.matchedTitle ? matchId : undefined}><span>{media.title}</span></button>
      {#if entry?.matchedTitle}
        <bdi class="matched-title" id={matchId} title={entry.matchedTitle}>{entry.matchedTitle}</bdi>
      {/if}
      {#if !discover || layout === 'list'}
        <div class="metadata" title={metadata}>
          <span>{identity}</span>
          {#if !entry}{@render countTag()}{/if}
        </div>
      {/if}
    </div>
    {#if entry}
      {#if !discover}
        <div class="tracking-row">
          {@render statusControl()}
          {@render rate(entry.score)}
        </div>
      {/if}
      <div class="card-bottom">
        <div class="progress-info" class:complete={!action.enabled}>
          {#if discover && layout === 'grid'}{@render catalogIdentity()}{/if}
          <span class="progress-text unit-tag" class:long={progress.length > 10} class:split={progress.length >= 12} class:wide={progress.length > 14} title={progress}><span class="unit">{unitLabel(media.type)}{' '}</span>{entry.progress}<span class="total">{discover ? '/' : ' / '}{hasTotal ? media.totalUnits : '—'}</span></span>
          <div class="progress-track" class:unknown-total={!hasTotal} aria-hidden="true"><span style:transform={`scaleX(${progressRatio})`}></span></div>
        </div>
        <button class="progress-button" aria-label={`Add ${unit} to ${media.title}`} title={progressTip}
          onclick={() => void act('progress', onProgress)} disabled={busy || !action.enabled}>
          <span>
            {#if submitting === 'progress'}<LoaderCircle class="saving" size={16} />
            {:else if action.enabled}
              <svg width="18" height="14" viewBox="0 0 18 14" aria-hidden="true" fill="none" stroke="currentColor"
                stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round"><path d="M1.5 7h8M5.5 3v8M12.5 4l3-2v10" /></svg>
            {:else}<Check size={17} />{/if}
          </span>
        </button>
        {#if discover}{@render rate(entry.score)}{/if}
      </div>
    {:else}
      <div class="card-bottom catalog-bottom">
        {#if layout === 'grid'}
          <div class="publication" title={metadata}>
            {@render catalogIdentity()}
            {@render countTag()}
          </div>
        {/if}
        <span class="community" title={media.averageScore === null ? 'No community rating yet' : `Community rating: ${media.averageScore} out of 100`}>
          <span class="community-label">Community</span>
          {#if media.averageScore !== null}
            <span class="community-score"><Star size={14} fill="currentColor" /><span>{media.averageScore}<span class="rating-total">/100</span></span></span>
          {:else}<span>Unrated</span>{/if}
        </span>
      </div>
    {/if}
  </div>
</article>

<style>
  .media-card { min-width: 0; container: shelf-card / inline-size; position: relative; }
  .media-card:has(:global(.status-menu)) { z-index: 4; }
  .media-card:focus-within .title-button { color: var(--bookmark-bright); }
  .poster-wrap { position: relative; }
  .poster { display: block; position: relative; width: 100%; aspect-ratio: 2 / 3; padding: 0; border: 0; border-radius: 6px; overflow: hidden; background: var(--raised); }
  .poster img { display: block; width: 100%; height: 100%; object-fit: cover; }
  .poster::after {
    content: ''; position: absolute; inset: 0; border-radius: inherit; pointer-events: none;
    box-shadow: inset 0 0 0 1px rgb(128 128 128 / 15%); transition: box-shadow 150ms var(--ease);
  }
  .poster:focus-visible::after { box-shadow: inset 0 0 0 2px var(--cover-ink); }
  @media (hover: hover) and (pointer: fine) {
    .media-card:has(.poster:hover) .title-button, .title-button:hover { color: var(--bookmark-bright); }
    .poster:hover::after, .media-card:has(.title-button:hover) .poster::after { box-shadow: inset 0 0 0 2px var(--bookmark); }
  }
  .card-info { padding-top: 10px; font-size: 13px; font-variant-numeric: tabular-nums; }
  .card-identity { min-width: 0; }
  :global(.media-grid:has(.matched-title)) .card-identity { display: grid; grid-template-columns: minmax(0, 1fr); grid-template-rows: auto 20px auto; }
  :global(.media-grid:has(.matched-title)) .metadata { grid-row: 3; }
  .matched-title { display: block; font-size: 13px; line-height: 20px; color: var(--bookmark-bright); white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .title-button { display: block; padding: 0; background: none; border: 0; border-radius: 2px; color: var(--text); width: 100%; min-height: 44px; font-size: 15px; font-weight: 600; line-height: 1.4; text-align: left; }
  .title-button > span { display: -webkit-box; line-clamp: 2; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden; overflow-wrap: anywhere; height: 2.8em; }
  .metadata { display: flex; align-items: center; flex-wrap: wrap; gap: 3px 8px; margin: 3px 0 4px; font-size: 12px; line-height: 1.5; color: var(--secondary); }
  .metadata > span:first-child { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
  .compact, .short-format { display: none; }
  .tracking-row, .card-bottom { display: flex; justify-content: space-between; align-items: center; min-height: 44px; gap: 8px; }
  .community-score, .rating-button, .community { display: inline-flex; gap: 5px; align-items: center; white-space: nowrap; }
  .rating-button { min-width: 44px; min-height: 44px; padding: 0 3px; justify-content: flex-end; font-size: 14px; font-weight: 600; font-variant-numeric: tabular-nums; background: transparent; border: 0; color: var(--amber); }
  .rating-button.unrated, .rating-total, .total, .community { color: var(--secondary); }
  .rating-total { font-size: 12px; font-weight: 400; }
  .community-score { color: var(--text); font-weight: 550; }
  .community-score :global(svg) { color: var(--amber); }
  .progress-info { flex: 1; min-width: 0; display: grid; gap: 7px; }
  .complete .progress-text { color: var(--green); background: color-mix(in srgb, var(--green) 12%, transparent); }
  .total { font-weight: 400; }
  .progress-track { height: 3px; background: var(--border); border-radius: 2px; overflow: hidden; }
  .progress-track span { display: block; height: 100%; background: var(--bookmark); transform-origin: left; transition: transform 180ms var(--ease); }
  .complete .progress-track span { background: var(--green); }
  .unknown-total { background: transparent; border-bottom: 1px dashed var(--border-lit); }
  .progress-button {
    display: grid; place-items: center; background: transparent; padding: 0; min-width: 44px;
    min-height: 44px; border: 0; color: var(--text); font-weight: 600;
  }
  .progress-button span {
    display: inline-flex; align-items: center; justify-content: center; border-radius: 999px;
    min-width: 35px; height: 29px; background: var(--raised); border: 1px solid var(--border);
    transition: transform 140ms var(--ease), background 150ms var(--ease), border-color 150ms var(--ease);
  }
  .complete + .progress-button:disabled { color: var(--green); opacity: 1; }
  .complete + .progress-button:disabled span { border-color: transparent; background: transparent; }
  .progress-button:hover:enabled span, .progress-button:focus-visible span, .rating-button:hover:enabled {
    color: var(--bookmark-bright); border-color: var(--bookmark); background: var(--bookmark-wash);
  }
  .progress-button:active:enabled span { transform: scale(.93); }
  .card-bottom :global(.saving) { color: var(--secondary); animation: spin 850ms linear infinite; }
  @keyframes spin { to { transform: rotate(1turn); } }

  /* One stable caption below every catalog cover, even just after a save. */
  .discover .card-bottom { gap: 4px; font-size: 12px; }
  .discover .progress-info { gap: 2px; }
  .discover .progress-track { height: 2px; }
  .publication { display: grid; min-width: 0; flex: 1; gap: 3px; }
  .publication, .discover .progress-info { container: caption / inline-size; }
  .identity, .release { white-space: nowrap; text-overflow: ellipsis; overflow: hidden; color: var(--secondary); line-height: 1.33; }
  .release { line-height: 20px; color: var(--muted); }
  .ongoing::before { content: ''; display: inline-block; margin-right: 5px; width: 6px; height: 6px; border-radius: 50%; background: var(--green); vertical-align: 2px; }
  .discover:not(.list-card) .community-label { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }
  @container caption (max-width: 119px) {
    .long .unit { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }
  }
  @container caption (max-width: 105px) {
    .units .full { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }
    .units .compact { display: inline; }
  }
  @container caption (max-width: 106px) {
    .extended .format { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }
    .extended .short-format { display: flex; align-items: center; gap: 5px; }
  }
  @container caption (max-width: 73px) {
    .unit, .format { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }
    .unit-tag { padding-inline: 4px; }
    .short-format { display: flex; align-items: center; gap: 5px; }
  }
  /* At minimum cover size a four-digit chapter and total can need both lines. */
  @container caption (max-width: 94px) {
    .identity:has(+ .wide) { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }
    .wide .total { display: block; }
  }
  @container caption (max-width: 80px) {
    .identity:has(+ .split) { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }
    .progress-text { letter-spacing: -.025em; padding-inline: 3px; }
    .split .unit { position: static; clip-path: none; }
    .split .total { display: block; }
  }
  @container caption (max-width: 65px) {
    .split .unit { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); }
  }
  .discover:not(.list-card) .rating-button { padding: 0; font-size: 13px; }
  .discover:not(.list-card) .rating-button .rating-total { display: none; }
  @container shelf-card (max-width: 165px) {
    .card-info { font-size: 12px; }
    .title-button { font-size: 14px; }
    .tracking-row { gap: 4px; }
    .rating-button .rating-total { display: none; }
    .discover .card-bottom { gap: 0; }
    .discover .progress-button { margin-left: 1px; }
    .discover:not(.list-card) .rating-button { gap: 3px; }
  }
  .list-card { display: grid; grid-template-columns: var(--list-cover-width) minmax(0,1fr); align-items: center; gap: 16px; padding: 12px 0; border-bottom: 1px solid var(--border); }
  .list-card .card-info { display: grid; grid-template-columns: minmax(0,1fr) minmax(160px,.45fr) minmax(174px,.55fr); gap: 12px 32px; align-items: center; padding: 0; }
  .list-card .title-button > span { height: auto; }
  .list-card .metadata { margin: 0; }
  .discover.list-card .card-info { grid-template-columns: minmax(0, 1fr) minmax(210px, .55fr); }
  .discover.list-card .catalog-bottom, .discover.list-card .community { width: 100%; justify-content: space-between; }
  .discover.list-card .card-bottom { gap: 12px; font-size: 13px; }
  @container shelf-card (max-width: 700px) {
    .list-card .card-info { grid-template-columns: minmax(0,1fr) minmax(164px,.9fr); gap: 4px 20px; }
    .list-card:not(.discover) .card-identity { grid-column: 1 / -1; }
  }
  @container shelf-card (max-width: 500px) {
    .list-card .card-info { display: block; }
    .list-card .title-button { font-size: 14px; }
    .list-card .metadata { margin: 2px 0; }
  }
</style>
