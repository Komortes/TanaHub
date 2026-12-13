<script lang="ts">
  import { onMount, tick } from 'svelte';
  import { BookOpen, Bookmark, Plus, RefreshCw, Unlink } from '@lucide/svelte';
  import type { Entry, Media } from '../types';
  import { reading, describe, failure, type ReadingState, type Server, type Chapter, type Chapters, type Bookmark as Mark } from '../reading';
  import ContentDialog from './ContentDialog.svelte';
  import EditionFinder from './EditionFinder.svelte';
  import ServerForm from './ServerForm.svelte';
  import ChapterList from './ChapterList.svelte';
  import Reader from './Reader.svelte';
  import { defaultView } from './layout';

  let { media, entry, canLog, onProgress }: {
    media: Media; entry?: Entry; canLog: boolean; onProgress: () => Promise<void>;
  } = $props();

  let data = $state<ReadingState>();
  let error = $state('');
  let opened = $state(false);
  let mode = $state<'list' | 'find' | 'connect'>('list');
  let connecting = $state(false);
  let pending = $state(false);
  let confirming = $state(false);
  let selectedServer = $state('');
  let editionId = $state('');
  let chapters = $state<Chapters>();
  let chapter = $state<Chapter>();
  let view = $state(defaultView());
  const missing = $derived(!!chapters?.edition.bookmark && !chapters.items.some(item => item.id === chapters?.edition.bookmark?.chapterId));
  let button: HTMLButtonElement;
  let resume = $state<HTMLButtonElement>();
  let selector = $state<HTMLSelectElement>();
  let cancel = $state<HTMLButtonElement>();
  let unlink = $state<HTMLButtonElement>();
  let opener: HTMLElement;
  let requestId = 0;
  let resumeRequested = false;
  const edition = $derived(data?.editions.find(item => item.id === editionId) ?? data?.editions[0]);
  const mark = $derived(edition?.bookmark);
  const external = $derived(data?.servers.find(s => s.id === edition?.serverId)?.kind === 'MangaDex');

  onMount(() => {
    void loadState();
    return () => { requestId++; };
  });

  async function loadState() {
    const id = ++requestId;
    error = '';
    try {
      const updated = await reading.state(media.id);
      if (id !== requestId) return;
      data = updated;
      if (opened) browse();
    } catch (reason) { if (id === requestId) error = failure(reason); }
  }

  function show(continueReading: boolean) {
    opener = continueReading && resume ? resume : button;
    opened = true; resumeRequested = continueReading;
    if (data) browse();
    else if (error) void loadState();
  }

  function browse() {
    if (!data) return;
    if (!data.servers.length) mode = 'connect';
    else if (!edition) mode = 'find';
    else {
      mode = 'list';
      void load(edition.id);
    }
  }

  async function close() {
    if (connecting) return;
    if (data) requestId++;
    opened = false; error = ''; confirming = false; pending = false;
    chapters = undefined; chapter = undefined; resumeRequested = false;
    await tick();
    (opener?.isConnected ? opener : button)?.focus({ preventScroll: true });
  }

  function connected(server: Server) {
    if (!data) return;
    data.servers = [...data.servers.filter(item => item.id !== server.id), server];
    selectedServer = server.id;
    mode = 'find';
  }

  async function load(id: string) {
    const version = ++requestId;
    const shouldResume = resumeRequested;
    resumeRequested = false;
    editionId = id; error = ''; pending = true;
    confirming = false; chapters = undefined;
    try {
      const list = await reading.chapters(id);
      if (version !== requestId) return;
      chapters = list;
      if (data) data.editions = data.editions.map(item => item.id === id ? list.edition : item);
      if (shouldResume) {
        const saved = list.items.find(item => item.id === list.edition.bookmark?.chapterId);
        if (saved) read(saved);
      }
    } catch (reason) { if (version === requestId) error = failure(reason); }
    finally { if (version === requestId) pending = false; }
  }

  function read(item: Chapter) {
    view = edition?.bookmark?.view ?? defaultView();
    chapter = item;
  }

  async function linked(list: Chapters) {
    if (!data) return;
    data.editions = [list.edition, ...data.editions.filter(item => item.id !== list.edition.id)];
    editionId = list.edition.id;
    mode = 'list'; chapters = list; error = '';
    await tick();
    selector?.focus();
  }

  async function remove() {
    if (!edition || !data || connecting) return;
    connecting = true; error = '';
    const id = edition.id;
    try {
      await reading.unlink(id);
      data.editions = data.editions.filter(item => item.id !== id);
      confirming = false; chapters = undefined;
      browse();
    } catch (reason) { error = failure(reason); }
    finally { connecting = false; }
  }

  function saveMark(id: string, value: Mark) {
    const target = data?.editions.find(item => item.id === id);
    if (!data || !target || (target.bookmark && target.bookmark.savedAt > value.savedAt)) return;
    const updated = { ...target, bookmark: value };
    data.editions = [updated, ...data.editions.filter(item => item.id !== updated.id)];
    if (chapters?.edition.id === id) chapters.edition = updated;
  }

  function find() {
    requestId++; mode = 'find'; pending = false; error = '';
    selectedServer = edition?.serverId ?? '';
  }

  function fromFinder() {
    if (edition && chapters?.edition.id === edition.id) { mode = 'list'; return; }
    browse();
  }
</script>

{#if mark}
  <button class="primary-button resume" bind:this={resume} aria-haspopup="dialog" onclick={() => show(true)}>
    <Bookmark size={15} /><span>Resume · {mark.label} · p. {mark.page}</span>
  </button>
{/if}
<button class="ghost-button chapters" bind:this={button} aria-haspopup="dialog" onclick={() => show(false)}>
  <BookOpen size={16} />Chapters
</button>

{#if opened}
  <ContentDialog title="Chapters" subtitle={media.title} blocked={connecting} onClose={close}>
    {#if error}
      <p class="problem" role="alert">{error}</p>
      {#if !data || (edition && !confirming)}
        <button class="ghost-button" onclick={() => edition ? load(edition.id) : loadState()}>Try again</button>
      {/if}
    {/if}
    {#if !data}
      {#if !error}<p role="status">Loading reading sources…</p>{/if}
    {:else if mode === 'connect'}
      <h3>Choose a reading source</h3>
      <p>Read on MangaDex or connect your own server for the built-in reader.</p>
      <ServerForm publicFirst={!data.servers.length} onSaved={connected} onBusy={value => connecting = value}
        onCancel={() => { if (data?.servers.length) mode = 'find'; else void close(); }} />
    {:else if mode === 'find'}
      <EditionFinder {media} servers={data.servers} selected={selectedServer} onAdd={() => mode = 'connect'} onLink={linked}
        onBusy={value => connecting = value} onBack={data.editions.length ? fromFinder : undefined} />
    {:else if edition}
      <div class="editions">
        <label>Linked edition
          <select value={edition.id} bind:this={selector} disabled={connecting || confirming} onchange={event => load(event.currentTarget.value)}>
            {#each data.editions as item (item.id)}
              <option value={item.id}>{item.title} · {describe(item.source)}{item.source.name === 'MangaDex' ? '' : ' · ' + data.servers.find(s => s.id === item.serverId)?.name}</option>
            {/each}
          </select>
        </label>
        <button class="ghost-button" aria-label="Refresh chapters" title="Refresh chapters" disabled={pending || confirming} onclick={() => load(edition.id)}>
          <RefreshCw size={16} />
        </button>
      </div>
      {#if confirming}
        <div class="confirm" role="group" aria-label="Unlink edition">
          <strong>Remove the link to {edition.title}?</strong>
          <p>{mark ? 'Its saved page will be removed. ' : ''}Your library and the source stay intact.</p>
          <div class="actions">
            <button class="ghost-button" bind:this={cancel} disabled={connecting} onclick={async () => { confirming = false; await tick(); unlink?.focus(); }}>Cancel</button>
            <button class="danger-button" disabled={connecting} onclick={remove}>Remove link</button>
          </div>
        </div>
      {:else}
        <div class="actions">
          <button class="plain" onclick={find}><Plus size={15} />Link another edition</button>
          <button class="plain" bind:this={unlink} onclick={async () => { confirming = true; await tick(); cancel?.focus(); }}>
            <Unlink size={14} />Unlink
          </button>
        </div>
        {#if pending}<p role="status">Loading chapters…</p>
        {:else if chapters}
          {#if missing}<p role="status">The bookmarked chapter is missing. Your saved page is kept until you read another chapter.</p>{/if}
          <ChapterList items={chapters.items} {mark} {external} onRead={read} />
        {/if}
      {/if}
    {/if}
  </ContentDialog>
  {#if chapter && edition && chapters}
    {#key chapter.id}
      <Reader source={{ kind: 'chapter', edition, chapter, items: chapters.items, onBookmark: saveMark, onChapter: item => chapter = item }}
        {media} {entry} {canLog} {onProgress} bind:view onClose={() => chapter = undefined} />
    {/key}
  {/if}
{/if}

<style>
  .chapters, .resume { min-height: 44px; max-width: 100%; }
  .resume span { overflow: hidden; white-space: nowrap; text-overflow: ellipsis; }
  h3 { margin: 0 0 6px; font-size: 15px; }
  p { color: var(--secondary); line-height: 1.55; margin: 6px 0 12px; font-size: 13px; overflow-wrap: anywhere; }
  .problem { color: var(--red); }
  .editions { display: flex; align-items: flex-end; gap: 8px; }
  .editions button { width: 44px; flex-shrink: 0; }
  label { display: grid; gap: 6px; color: var(--secondary); font-size: 12px; min-width: 0; flex: 1; }
  select { min-width: 0; width: 100%; background-color: var(--ink); text-overflow: ellipsis; }
  .actions { display: flex; flex-wrap: wrap; gap: 0 12px; justify-content: space-between; }
  .plain { color: var(--secondary); background: transparent; border: 0; display: flex; align-items: center; gap: 6px; font-size: 12px; padding: 0; }
  .plain:first-child { color: var(--bookmark-bright); }
  .plain:hover:enabled { text-decoration: underline; text-underline-offset: 3px; }
  .confirm { padding: 14px; border-radius: 8px; background: var(--raised); margin-top: 16px; overflow-wrap: anywhere; }
  .confirm .actions { justify-content: flex-start; gap: 8px; }
</style>
