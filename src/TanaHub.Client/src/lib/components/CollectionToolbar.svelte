<script lang="ts">
  import { ChevronDown, LayoutGrid, List, RotateCcw, Search, Settings2, SlidersHorizontal, X } from '@lucide/svelte';
  import { defaultCoverSize, statuses, statusLabel } from '../types';
  import type { Layout, MediaType, Status } from '../types';
  import DiscoverFilters from './DiscoverFilters.svelte';
  import LocalComic from '../reading/LocalComic.svelte';
  import { isDesktop } from '../native';

  let {
    page, type = $bindable(), status = $bindable(), search = $bindable(), sort = $bindable(),
    layout = $bindable(), coverSize = $bindable(), total, loading, genre = $bindable(),
    librarySort = $bindable(), tag = $bindable(), customList = $bindable(), tags, customLists,
    preset = $bindable(), emptyLibrary, catalogSource, mangaDexPreferred, mangaDexSort = $bindable(), onCatalogSettings,
  }: {
    page: 'library' | 'discover'; type: MediaType | ''; status: Status | ''; search: string;
    sort: string; layout: Layout; coverSize: number; total: number | null; loading: boolean;
    genre: string; librarySort: string; tag: string; customList: string; tags: string[]; customLists: string[];
    preset: string; emptyLibrary: boolean; catalogSource: string; mangaDexPreferred: boolean;
    mangaDexSort: string; onCatalogSettings: () => void;
  } = $props();

  let optionsOpen = $state(false);
  let optionsToggle = $state<HTMLButtonElement>();
  let searchInput: HTMLInputElement;
  let sizeInput = $state<HTMLInputElement>();
  const coverWidth = $derived(layout === 'list' ? Math.round(coverSize * .4) : coverSize);
  let jumpToResults = $state(false);
  const isMac = navigator.userAgent.includes('Macintosh');
  const searchLabel = $derived(page === 'library' ? 'Search your library' : 'Search the catalog');
  const activeFilters = $derived(page === 'library' ? Number(!!tag) + Number(!!customList) : 0);
  const hasLibraryFilters = $derived(page === 'library' && !!(tags.length || customLists.length || activeFilters));
  const optionsLabel = $derived(hasLibraryFilters ? `Filters and display${activeFilters ? `, ${activeFilters} active filters` : ''}` : 'Display options');
  const statusOptions = $derived([
    { value: '' as const, label: 'All titles' },
    ...statuses.map(value => ({
      value,
      label: !type && value === 'Watching' ? 'Watching / Reading'
        : !type && value === 'Repeating' ? 'Rewatching / Rereading' : statusLabel(value, type || 'Anime'),
    })),
  ]);

  function chooseType(value: MediaType | '') {
    type = value;
    if (page !== 'discover' || mangaDexPreferred) return;
    if ((preset === 'Manhwa' && value !== 'Manga') || (preset === 'This year' && value !== 'Anime')) preset = '';
  }
  function clearSearch() {
    jumpToResults = false;
    search = '';
    searchInput.focus();
  }
  function clearOrganization(filter: 'tag' | 'list' | 'both') {
    if (filter !== 'list') tag = '';
    if (filter !== 'tag') customList = '';
    optionsToggle?.focus();
  }
  function searchShortcut(event: KeyboardEvent) {
    if (event.defaultPrevented || event.isComposing || event.shiftKey || event.altKey || !(event.metaKey || event.ctrlKey)
      || (event.code !== 'KeyK' && event.key.toLowerCase() !== 'k')) return;
    if (searchInput.closest('[hidden], [inert]') || document.querySelector('dialog[open]')) return;
    if (event.target !== searchInput && event.target instanceof HTMLElement
      && (event.target.isContentEditable || event.target.matches('input, textarea, select'))) return;
    event.preventDefault();
    searchInput.focus();
    searchInput.select();
  }
  function searchKey(event: KeyboardEvent) {
    if (event.isComposing || event.repeat || event.ctrlKey || event.metaKey || event.altKey || event.shiftKey) return;
    if (event.key === 'Escape' && search) {
      event.preventDefault();
      clearSearch();
    } else if (event.key === 'Enter') {
      event.preventDefault();
      jumpToResults = true;
    }
  }
  // Enter can precede a debounced response. Typing again or leaving search cancels the jump.
  $effect(() => {
    if (!jumpToResults || loading) return;
    jumpToResults = false;
    if (document.activeElement === searchInput) {
      document.querySelector<HTMLButtonElement>('#collection-results button:not(:disabled)')?.focus();
    }
  });
</script>

<svelte:window onkeydown={searchShortcut} />

<div class="collection-controls">
  <header class="page-header">
    <div class="page-identity">
      <h1>{page === 'library' ? 'My library' : 'Discover'}</h1>
      <span class="collection-count" aria-live="polite" aria-atomic="true">
        {#if total !== null && !emptyLibrary}{total} {total === 1 ? 'title' : 'titles'}{/if}
      </span>
      {#if page === 'library' && isDesktop()}<LocalComic />{/if}
      {#if page === 'discover' && catalogSource}
        <button class="catalog-source" aria-label={`Catalog settings, using ${catalogSource}`} title="Change catalog source in Settings" onclick={onCatalogSettings}>
          <Settings2 size={15} />{catalogSource}
        </button>
      {/if}
    </div>
    <div class="search-box">
      <Search size={18} strokeWidth={1.8} />
      <input aria-label={searchLabel} placeholder={searchLabel} bind:this={searchInput} bind:value={search}
        type="search" autocomplete="off" maxlength="500" enterkeyhint="search" aria-controls="collection-results"
        aria-keyshortcuts="Control+k Meta+k" aria-describedby="search-keys"
        onkeydown={searchKey} oninput={() => jumpToResults = false} onblur={() => jumpToResults = false} />
      <span id="search-keys" hidden>Enter moves to results. Escape clears the search.</span>
      {#if search}
        <button aria-label="Clear search" onclick={clearSearch}><X size={17} /></button>
      {:else}
        <kbd aria-hidden="true">{isMac ? '⌘ K' : 'Ctrl K'}</kbd>
      {/if}
    </div>
  </header>

  {#if !emptyLibrary}
    <div class="type-row">
      <div class="segmented" role="group" aria-label="Media type">
        {#each ['', 'Anime', 'Manga'] as mediaType (mediaType)}
          <button aria-pressed={type === mediaType} onclick={() => chooseType(mediaType as MediaType | '')}>{mediaType || 'All'}</button>
        {/each}
      </div>
      <button class="options-toggle" class:active={activeFilters > 0} aria-expanded={optionsOpen} aria-controls={optionsOpen ? 'collection-options' : undefined}
        aria-label={optionsLabel} title={optionsLabel} onclick={() => optionsOpen = !optionsOpen} bind:this={optionsToggle}>
        <SlidersHorizontal size={17} /><span class="options-name">{hasLibraryFilters ? 'Filters' : 'Display'}</span>
        {#if activeFilters}<span class="filter-count">{activeFilters}</span>{/if}
        <ChevronDown size={14} class="chevron" />
      </button>
      <div class="layout-toggle" role="group" aria-label="View layout">
        <button aria-label="Grid view" title="Grid view" aria-pressed={layout === 'grid'} onclick={() => layout = 'grid'}><LayoutGrid size={18} /></button>
        <button aria-label="List view" title="List view" aria-pressed={layout === 'list'} onclick={() => layout = 'list'}><List size={20} /></button>
      </div>
    </div>

    {#if optionsOpen}
      <div class="collection-options" id="collection-options">
        {#if page === 'library' && (tags.length || tag)}
          <label>Tag<select aria-label="Filter by tag" bind:value={tag}>
            <option value="">All tags</option>
            {#if tag && !tags.includes(tag)}<option>{tag}</option>{/if}
            {#each tags as value}<option>{value}</option>{/each}
          </select></label>
        {/if}
        {#if page === 'library' && (customLists.length || customList)}
          <label>List<select aria-label="Filter by custom list" bind:value={customList}>
            <option value="">All lists</option>
            {#if customList && !customLists.includes(customList)}<option>{customList}</option>{/if}
            {#each customLists as value}<option>{value}</option>{/each}
          </select></label>
        {/if}
        {#if activeFilters}<button class="clear-filters" onclick={() => clearOrganization('both')}><X size={15} />Clear filters</button>{/if}
        <div class="size-control">
          <label for="cover-size">Cover size</label>
          <input id="cover-size" type="range" bind:this={sizeInput} min="140" max="220" step="10"
            aria-valuetext={`${coverWidth} pixels${layout === 'grid' ? ' maximum' : ''}`}
            style:--range-fill={`${(coverSize - 140) / 80 * 100}%`} bind:value={coverSize} />
          <span class="size-value" aria-hidden="true">{coverWidth} px</span>
          <button type="button" aria-label="Reset cover size" title="Reset cover size" disabled={coverSize === defaultCoverSize}
            onclick={() => { coverSize = defaultCoverSize; sizeInput?.focus(); }}><RotateCcw size={15} /></button>
        </div>
      </div>
    {/if}

    <div class="collection-toolbar">
      {#if page === 'library'}
        <div class="status-tabs" role="group" aria-label="Library status">
          {#each statusOptions as item (item.value)}
            <button data-status={item.value || undefined} aria-pressed={status === item.value} onclick={() => status = item.value}>{item.label}</button>
          {/each}
        </div>
        <select class="status-select" aria-label="Filter library status" bind:value={status}>
          {#each statusOptions as item (item.value)}
            <option value={item.value}>{!type && item.value === 'Watching' ? 'In progress' : !type && item.value === 'Repeating' ? 'Repeating' : item.label}</option>
          {/each}
        </select>
        <label class="sort-select"><span>Sort</span>
          <select aria-label="Sort library" bind:value={librarySort}><option>Updated</option><option>Title</option><option>Score</option><option>Progress</option></select>
        </label>
      {:else}
        <DiscoverFilters bind:type bind:genre bind:preset bind:sort bind:mangaDexSort {mangaDexPreferred} mangaDex={catalogSource === 'MangaDex'} />
      {/if}
    </div>

    {#if activeFilters && !optionsOpen}
      <div class="active-filters" role="group" aria-label="Active library filters">
        {#if tag}
          <button aria-label={`Remove tag filter ${tag}`} onclick={() => clearOrganization('tag')}><span>Tag</span><bdi>{tag}</bdi><X size={15} /></button>
        {/if}
        {#if customList}
          <button aria-label={`Remove list filter ${customList}`} onclick={() => clearOrganization('list')}><span>List</span><bdi>{customList}</bdi><X size={15} /></button>
        {/if}
      </div>
    {/if}
  {/if}
</div>

<style>
  .collection-controls { container: collection / inline-size; padding-bottom: 20px; }
  .page-header, .page-identity, .search-box, .type-row, .layout-toggle, .segmented, .collection-toolbar, .status-tabs, .sort-select, .collection-options, .collection-options label, .active-filters { display: flex; align-items: center; }
  .page-header { justify-content: space-between; gap: 16px; margin-bottom: 16px; }
  .page-identity { gap: 12px; flex-wrap: wrap; }
  h1 { font-size: 30px; font-weight: 650; line-height: 1.2; letter-spacing: -.035em; margin: 0; }
  .collection-count { color: var(--secondary); font-size: 13px; font-variant-numeric: tabular-nums; }
  button { display: inline-flex; align-items: center; justify-content: center; gap: 6px; background: transparent; color: var(--secondary); border: 0; min-height: 44px; min-width: 44px; }
  button:hover, button:active { color: var(--text); background: var(--raised); }
  .catalog-source { padding: 8px; color: var(--bookmark-bright); }
  .search-box { gap: 10px; background: var(--shell); border: 1px solid var(--border-lit); border-radius: 6px; padding-left: 13px; height: 44px; width: clamp(280px,32%,420px); color: var(--secondary); }
  .search-box:focus-within { border-color: var(--bookmark); box-shadow: 0 0 0 2px var(--bookmark-wash); }
  .search-box > :global(svg) { flex-shrink: 0; }
  .search-box input { flex: 1; background: none; border: 0; min-width: 0; height: 100%; padding: 0; font-size: 14px; }
  .search-box input:focus-visible { outline: none; }
  .search-box:has(input:focus-visible) { outline: 2px solid var(--bookmark-bright); outline-offset: 3px; }
  kbd { font: inherit; font-size: 12px; padding: 3px 6px; border: 1px solid var(--border-lit); border-radius: 4px; margin-right: 10px; white-space: nowrap; }
  .type-row { gap: 14px; border-bottom: 1px solid var(--border); }
  .segmented { gap: 4px; margin-right: auto; }
  .segmented button, .status-tabs button { border-radius: 0; border-bottom: 2px solid transparent; padding: 10px 14px; white-space: nowrap; }
  .segmented button { font-size: 14px; min-height: 56px; }
  .segmented button[aria-pressed='true'], .status-tabs button[aria-pressed='true'] { border-bottom-color: var(--status-color, var(--bookmark)); color: var(--text); }
  .options-toggle { position: relative; padding: 8px 10px; }
  .options-toggle[aria-expanded='true'], .options-toggle.active { color: var(--bookmark-bright); background: var(--bookmark-wash); }
  .options-toggle :global(.chevron) { transition: transform 160ms var(--ease); }
  .options-toggle[aria-expanded='true'] :global(.chevron) { transform: rotate(180deg); }
  .filter-count { min-width: 18px; padding: 2px 4px; border-radius: 4px; background: var(--bookmark); color: var(--on-accent); font-size: 11px; }
  .layout-toggle { position: relative; isolation: isolate; }
  .layout-toggle::before, .layout-toggle::after {
    content: ''; position: absolute; z-index: -1; pointer-events: none; inset: 3px 0;
    background: var(--shell); border: 1px solid var(--border); border-radius: 9px;
  }
  .layout-toggle::after {
    inset: 6px auto 6px 3px; width: calc(50% - 5px); border: none; border-radius: 6px;
    background: var(--bookmark-wash); box-shadow: inset 0 0 0 1px var(--bookmark-selection);
    transition: transform 180ms var(--ease);
  }
  .layout-toggle:has(button:last-child[aria-pressed='true'])::after { transform: translateX(calc(100% + 4px)); }
  .layout-toggle button { width: 44px; background: transparent; }
  .layout-toggle button[aria-pressed='true'] { color: var(--bookmark-bright); }
  select:not([multiple]) { min-width: 0; min-height: 44px; padding: 8px 34px 8px 11px; }
  .collection-toolbar { justify-content: space-between; flex-wrap: wrap; gap: 12px; margin-top: 12px; }
  .status-tabs { gap: 2px; }
  .status-tabs button { padding-inline: 10px; }
  .status-select { display: none; }
  .sort-select { gap: 10px; color: var(--secondary); font-size: 13px; }
  .collection-options { flex-wrap: wrap; gap: 8px 16px; padding: 12px 0; border-bottom: 1px solid var(--border); }
  .collection-options label { gap: 10px; font-size: 13px; color: var(--secondary); min-width: 0; }
  .collection-options select { max-width: 210px; }
  .size-control { display: flex; align-items: center; gap: 10px; margin-left: auto; min-width: 0; }
  .size-control input { width: 120px; min-width: 0; padding: 0; height: 44px; }
  .size-control label, .size-value { white-space: nowrap; flex-shrink: 0; }
  .size-value { width: 44px; text-align: right; color: var(--text); font-size: 13px; font-variant-numeric: tabular-nums; }
  .size-control button { margin-left: -5px; }
  .active-filters { gap: 8px; flex-wrap: wrap; margin-top: 12px; }
  .active-filters button { justify-content: flex-start; gap: 8px; min-width: 0; max-width: 100%; padding: 6px 10px; background: var(--bookmark-wash); color: var(--text); text-align: left; }
  .active-filters button:hover { background: var(--raised); }
  .active-filters span { color: var(--secondary); font-weight: 400; }
  .active-filters bdi { overflow-wrap: anywhere; }
  @container collection (max-width: 930px) {
    .status-tabs { display: none; }
    .status-select { display: block; flex: 1; max-width: 250px; }
  }
  @container collection (max-width: 620px) {
    .page-header { flex-direction: column; align-items: stretch; gap: 12px; margin-bottom: 8px; }
    h1 { font-size: 26px; }
    .catalog-source { margin-left: auto; }
    .search-box { width: 100%; }
    .collection-toolbar { gap: 8px; }
    .type-row { gap: 8px; }
    .segmented { gap: 0; }
    .segmented button { padding-inline: 9px; font-size: 13px; }
    .sort-select span { display: none; }
    .collection-options > label, .size-control { flex: 1 1 100%; justify-content: space-between; }
    .collection-options select { flex: 1; min-width: 0; max-width: calc(100% - 44px); }
    .size-control input { flex: 1; max-width: 180px; }
  }
  @container collection (max-width: 396px) {
    .page-identity { gap: 8px; }
    .catalog-source { padding-inline: 2px; }
    .options-toggle { padding: 0; }
    .options-name, .options-toggle :global(.chevron) { display: none; }
    .filter-count { position: absolute; right: 0; top: 0; }
    .type-row { gap: 4px; }
    .segmented { flex: 1; max-width: 196px; }
    .segmented button { padding-inline: 2px; flex: 1 0 auto; }
  }
  @media (pointer: coarse) { kbd { display: none; } }
</style>
