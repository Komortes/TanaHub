<script lang="ts">
  import { tick } from 'svelte';
  import { ArrowDownWideNarrow, ArrowUpNarrowWide, ArrowUpRight, Bookmark, ChevronRight } from '@lucide/svelte';
  import { openExternal } from '../native';
  import type { Bookmark as Mark, Chapter } from '../reading';

  let { items, mark, external, onRead }: { items: Chapter[]; external: boolean; mark?: Mark | null; onRead: (item: Chapter) => void } = $props();
  let query = $state('');
  let launchError = $state('');
  async function open(chapter: Chapter) {
    if (!external) { onRead(chapter); return; }
    launchError = '';
    try {
      if (!/^[a-f0-9-]{36}$/i.test(chapter.id)) throw new Error();
      await openExternal('https://mangadex.org/chapter/' + chapter.id);
    } catch { launchError = chapter.id; }
  }
  let reversed = $state(false);
  let count = $state(60);
  let list = $state<HTMLDivElement>();
  const resume = $derived(items.find(item => item.id === mark?.chapterId));
  const filtered = $derived.by(() => {
    const term = query.trim().toLocaleLowerCase();
    const matches = term ? items.filter(item => [item.label, item.group, item.number]
      .some(value => value?.toLocaleLowerCase().includes(term))) : items;
    return reversed ? [...matches].reverse() : matches;
  });

  async function more() {
    const before = count;
    count += 60;
    await tick();
    list?.querySelectorAll<HTMLButtonElement>('.chapter')[before]?.focus();
  }
</script>

{#if items.length}
  {#if external}<p class="credit">Chapters and group credits from MangaDex. Read in your browser. Opening a chapter leaves your progress unchanged.</p>{/if}
  {#if resume && mark}
    <button class="continue" onclick={() => onRead(resume)}>
      <Bookmark size={18} />
      <span><strong>Resume · {resume.label}</strong><small>Page {mark.page} of {mark.pageCount}</small></span>
      <ChevronRight size={18} />
    </button>
  {/if}
  <div class="filter">
    <strong>{filtered.length} {filtered.length === 1 ? 'chapter' : 'chapters'}</strong>
    <input type="search" aria-label="Filter chapters" bind:value={query} oninput={() => count = 60} placeholder="Chapter or group" />
    <button class="ghost-button" aria-label="Reverse chapter order" aria-pressed={reversed}
      title="Reverse chapter order" onclick={() => { count = 60; reversed = !reversed; }}>
      {#if reversed}<ArrowDownWideNarrow size={16} />{:else}<ArrowUpNarrowWide size={16} />{/if}
    </button>
  </div>
  <div bind:this={list}>
    {#each filtered.slice(0, count) as item (item.id)}
      <button class="chapter" onclick={() => open(item)} title={external ? 'Open on MangaDex' : undefined} class:saved={item.id === mark?.chapterId}>
        <span>
          <strong>{item.label}</strong>
          {#if item.group || item.date}<small>{[item.group, item.date].filter(Boolean).join(' · ')}</small>{/if}
        </span>
        {#if mark && item.id === mark.chapterId}
          <span class="position"><Bookmark size={13} />p. {mark.page}</span>
        {:else if item.pageCount}
          <span class="unit-tag pages">{item.pageCount} {item.pageCount === 1 ? 'page' : 'pages'}</span>
        {/if}
        {#if external}<ArrowUpRight size={16} />{:else}<ChevronRight size={16} />{/if}
      </button>
      {#if launchError === item.id}<p role="alert">Could not open MangaDex. Check your default browser.</p>{/if}
    {:else}
      <p role="status">No matching chapters.</p>
      <button class="ghost-button" onclick={() => query = ''}>Clear filter</button>
    {/each}
  </div>
  {#if filtered.length > count}<button class="ghost-button" onclick={more}>Show more chapters</button>{/if}
  {#if !external}<p>Reading saves your page on this device. Chapter progress changes only when you log it.</p>{/if}
{:else}
  <p role="status">{external ? 'No available chapters in this translation. Link another language or edition.' : 'This edition has no chapters. Try another source or refresh after the server has indexed the files.'}</p>
{/if}

<style>
  .filter, .chapter, .continue, .position { display: flex; align-items: center; gap: 8px; }
  .filter { border-top: 1px solid var(--border); padding: 14px 0; flex-wrap: wrap; }
  .filter strong { font-size: 14px; margin-right: auto; }
  .filter input { width: min(100%, 212px); min-width: 0; background-color: var(--ink); }
  .filter button { width: 44px; }
  .continue, .chapter { background: transparent; padding: 12px 6px; border: 0; width: 100%; gap: 12px; color: var(--text); text-align: left; }
  .chapter { border-radius: 0; border-top: 1px solid var(--border); }
  .continue { color: var(--bookmark-bright); background: var(--bookmark-wash); padding: 13px 15px; margin: 4px 0 16px; }
  strong { font-weight: 580; line-height: 1.5; }
  .chapter > span:first-child, .continue span { flex: 1; min-width: 0; overflow-wrap: anywhere; }
  small, p { display: block; font-size: 12px; font-weight: 400; color: var(--secondary); margin-top: 3px; line-height: 1.5; }
  p { margin: 14px 0 0; }
  .credit { margin: 4px 0 14px; }
  .pages, .position { white-space: nowrap; font-size: 12px; margin: 0; }
  .saved, .position { color: var(--bookmark-bright); }
  .chapter :global(svg:last-child) { color: var(--muted); }
  .chapter:hover, .continue:hover { background: var(--raised); }
  .chapter:focus-visible { outline-offset: -2px; }
  @media (max-width: 485px) {
    .filter strong { width: 100%; }
    .chapter { gap: 6px; }
    .filter input { flex: 1; }
  }
</style>
