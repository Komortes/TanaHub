<script lang="ts">
  import { onMount, tick, untrack } from 'svelte';
  import { ArrowLeft, BookmarkCheck, ChevronLeft, ChevronRight, Maximize, Minimize, Minus, Plus, RotateCcw, SkipBack, SkipForward, SlidersHorizontal } from '@lucide/svelte';
  import type { Entry, Media } from '../types';
  import { progressAction } from '../types';
  import { modal } from '../modal';
  import { reading, failure, type Bookmark, type Chapter, type Edition, type LocalBook, type ReaderView, type Session } from '../reading';
  import { pageGroup, spreadWidth } from './layout';
  import PageStrip from './PageStrip.svelte';
  import ReaderSettings from './ReaderSettings.svelte';

  type Source = {
    kind: 'chapter'; edition: Edition; chapter: Chapter; items: Chapter[];
    onBookmark: (editionId: string, bookmark: Bookmark) => void; onChapter: (item: Chapter) => void;
  } | { kind: 'file'; book: LocalBook };

  let { source, media, entry, canLog, view = $bindable(), onProgress, onClose }: {
    source: Source; media?: Media; entry?: Entry; canLog?: boolean; view: ReaderView;
    onProgress?: () => Promise<void>; onClose: () => void;
  } = $props();

  type Place = { page: number; offset: number; view: ReaderView };
  // A chapter change mounts a new reader. Keep the original target even if a
  // delayed bookmark finishes after its dialog has closed.
  const target = untrack(() => source);
  const bookTitle = target.kind === 'file' ? target.book.title : target.edition.title;
  const chapter = target.kind === 'chapter' ? target.chapter : null;
  const backLabel = chapter ? 'Back to chapters' : 'Back to library';
  const initial = target.kind === 'file' ? target.book.bookmark :
    target.edition.bookmark?.chapterId === chapter?.id ? target.edition.bookmark : null;
  let page = $state(1);
  let width = $state(window.innerWidth);
  let session = $state<Session>();
  let error = $state('');
  let unavailable = $state(false);
  let initialOffset = $state(0);
  let saveError = $state('');
  let saved = $state.raw<Place>();
  let loaded = $state.raw<Place>();
  let logging = $state(false);
  let logged = $state(false);
  let logError = $state('');
  let strip = $state<PageStrip>();
  let backButton: HTMLButtonElement;
  let settings = $state(false);
  let settingsButton = $state<HTMLButtonElement>();
  let hidden = $state(false);
  let idle = $state(false);
  let hideHint: number | undefined;
  let preview = $state<number>();
  let closed = false;
  let version = 0;
  let deferred: number | undefined;
  const items = target.kind === 'chapter' ? target.items : [];
  const index = items.findIndex(item => item.id === chapter?.id);
  const next = items[index + 1];
  const previous = items[index - 1];
  const wide = $derived(width >= spreadWidth);
  const rtl = $derived(view.layout !== 'scroll' && view.rightToLeft);
  const count = $derived(session?.pageCount ?? 1);
  const group = $derived(pageGroup(page, count, view, wide));
  const current = $derived(loaded?.page === page && loaded.view === view && strip?.displayed());
  const last = $derived(group.last === count && current);
  const action = $derived(media && progressAction(media, entry?.progress ?? 0));

  async function load() {
    error = '';
    try {
      const result = target.kind === 'file' ? target.book.session : await reading.open(target.edition.id, target.chapter.id);
      if (closed) { void reading.close(result.ticket).catch(() => {}); return; }
      unavailable = !!initial && initial.page > result.pageCount;
      page = !unavailable && initial ? initial.page : 1;
      initialOffset = !unavailable && initial ? initial.offset ?? 0 : 0;
      session = result;
      await tick();
      // Start keyboard reading on the paper. Keep focus if the user already moved it.
      if (!closed && document.activeElement === backButton) strip?.focus();
    } catch (reason) { error = failure(reason); }
  }

  onMount(() => {
    void load();
    return () => {
      closed = true;
      clearTimeout(hideHint);
      if (deferred !== undefined) {
        clearTimeout(deferred);
        void save();
      }
      if (session) void reading.close(session.ticket).catch(() => {});
    };
  });

  function visible(position: number, offset: number) {
    const moved = loaded?.page !== position || loaded.view !== view;
    if (!moved && loaded?.offset === offset) return;
    loaded = { page: position, offset, view };
    clearTimeout(deferred);
    if (moved) void save();
    else deferred = window.setTimeout(save, 350);
  }

  async function save() {
    deferred = undefined;
    if (!session || !loaded) return;
    const place = loaded;
    const seq = ++version;
    saveError = '';
    try {
      const bookmark = await reading.bookmark(session.ticket, place.page, place.offset, place.view);
      if (seq === version) {
        // A save already in flight may finish after Back to chapters.
        if (!closed) saved = place;
        if (target.kind === 'chapter') target.onBookmark(target.edition.id, bookmark);
      }
    } catch (reason) {
      if (!closed && seq === version) { saveError = failure(reason); hidden = false; }
    }
  }

  async function logChapter() {
    if (!canLog || logging || logged || !entry || !action?.enabled || !onProgress) return;
    logging = true;
    try { await onProgress(); logged = true; logError = ''; }
    catch (reason) { logError = failure(reason); }
    finally { logging = false; }
  }

  function changeChapter(item?: Chapter) {
    if (item && !logging && target.kind === 'chapter') target.onChapter(item);
  }

  function showHint() {
    if (!hidden) return;
    clearTimeout(hideHint);
    idle = false;
    hideHint = window.setTimeout(() => idle = true, 1700);
  }

  async function toggleControls() {
    hidden = !hidden;
    showHint();
    await tick();
    strip?.focus();
  }

  function zoom(value: number) {
    const level = Math.min(200, Math.max(50, value));
    if (view.zoom !== level) view = { ...view, zoom: level };
  }

  function key(event: KeyboardEvent) {
    if (settings || event.defaultPrevented || event.target instanceof HTMLInputElement
      || event.metaKey || event.ctrlKey || event.altKey || !strip || !session) return;
    // Keep the bracket and focus shortcuts usable with a non-Latin keyboard layout.
    const shortcut = event.code === 'KeyF' ? 'f' : event.code === 'BracketLeft' ? '[' :
      event.code === 'BracketRight' ? ']' : event.key;
    switch (shortcut) {
      case 'ArrowLeft': if (event.shiftKey) strip.pan(-80); else strip.turn(rtl ? 1 : -1); break;
      case 'ArrowRight': if (event.shiftKey) strip.pan(80); else strip.turn(rtl ? -1 : 1); break;
      case 'ArrowUp': strip.scroll(-48); break;
      case 'ArrowDown': strip.scroll(48); break;
      case 'PageUp': strip.scrollScreen(-1); break;
      case 'PageDown': strip.scrollScreen(1); break;
      case ' ':
        if (event.target instanceof HTMLButtonElement || event.repeat) return;
        strip.scrollScreen(event.shiftKey ? -1 : 1);
        break;
      case 'Home': strip.jump(1); break;
      case 'End': strip.jump(count); break;
      case '[': if (!event.repeat) changeChapter(previous); break;
      case ']': if (!event.repeat) changeChapter(next); break;
      case '-': zoom(view.zoom - 25); break;
      case '=': case '+': zoom(view.zoom + 25); break;
      case '0': zoom(100); break;
      case 'f': case 'F': if (!event.repeat) void toggleControls(); break;
      default: return;
    }
    event.preventDefault();
  }

  function submit(event: SubmitEvent) {
    event.preventDefault();
    const field = (event.currentTarget as HTMLFormElement).querySelector('input')!;
    strip?.jump(field.valueAsNumber);
    strip?.focus();
  }

  function finishSeek() {
    // WebKit commits the range's change after pointerup.
    requestAnimationFrame(() => {
      preview = undefined;
      if (!closed && !settings) strip?.focus();
    });
  }

  function cancel(event: Event) {
    event.preventDefault();
    if (hidden) void toggleControls();
    else if (!logging) onClose();
  }

  async function closeSettings() {
    settings = false;
    await tick();
    settingsButton?.focus({ preventScroll: true });
  }
</script>

<!-- WebKit can move focus to the body when the last navigation button disables itself. -->
<svelte:window onkeydown={key} bind:innerWidth={width} />

<dialog use:modal class="reader" class:quiet={hidden} aria-label={'Read ' + (chapter?.label ?? bookTitle)}
  onpointermove={showHint} oncancel={cancel}>
  <header>
    <button class="back" bind:this={backButton} onclick={onClose} disabled={logging} aria-label={backLabel} title={backLabel + ' (Esc)'}><ArrowLeft size={18} /><span>{chapter ? 'Chapters' : 'Library'}</span></button>
    <div class="title">
      <strong title={bookTitle}>{bookTitle}</strong>
      {#if chapter}<small title={chapter.label}>{chapter.label}{chapter.group ? ' · ' + chapter.group : ''}</small>
      {:else}<small>Local CBZ</small>{/if}
    </div>
    {#if session && !unavailable}
      {#if group.last !== group.first}<span class="unit-tag">Pages {group.first}–{group.last}</span>{/if}
      <div class="controls">
        <button disabled={view.zoom <= 50} aria-label="Zoom out" title="Zoom out (−)" onclick={() => zoom(view.zoom - 25)}><Minus size={16} /></button>
        <button class="zoom" aria-label={view.zoom + '%, reset zoom'} title="Reset zoom (0)" onclick={() => zoom(100)}>{view.zoom}%</button>
        <button disabled={view.zoom >= 200} aria-label="Zoom in" title="Zoom in (+)" onclick={() => zoom(view.zoom + 25)}><Plus size={16} /></button>
      </div>
      <button bind:this={settingsButton} aria-label="Reader settings" title="Reader settings" aria-haspopup="dialog"
        onclick={() => settings = true}><SlidersHorizontal size={17} /></button>
      <button aria-label="Hide controls" title="Hide controls (F)" aria-keyshortcuts="F" onclick={toggleControls}><Maximize size={17} /></button>
    {/if}
  </header>
  {#if error}
    <div class="message"><p role="alert">{error}</p><button class="ghost-button" onclick={load}><RotateCcw size={15} />Try again</button></div>
  {:else if !session}
    <div class="message"><p role="status">Opening chapter…</p></div>
  {:else if unavailable}
    <div class="message"><p role="status">The bookmarked page is no longer available. This chapter now has {count} pages.</p>
      <button class="ghost-button" onclick={() => unavailable = false}>Start at page 1</button></div>
  {:else}
    <PageStrip bind:this={strip} {session} bind:page {view} {group} {initialOffset} onVisible={visible}
      onToggle={toggleControls} onBoundary={() => { if (hidden) void toggleControls(); }} />
    {#if hidden}
      <button class="reveal" class:idle aria-label="Show controls" title="Show controls (F or Esc)" aria-keyshortcuts="F Escape" onclick={toggleControls}><Minimize size={18} /></button>
    {/if}
    <footer>
      {#if saveError}
        <div class="warning" role="alert">{saveError}<button onclick={save} disabled={!current}>Retry bookmark</button></div>
      {/if}
      <div class="navigation" class:rtl>
        {#if items.length > 1}
          <button disabled={!previous || logging} aria-label="Previous chapter" aria-keyshortcuts="[" title={previous ? 'Previous chapter · ' + previous.label : 'First chapter'}
            onclick={() => changeChapter(previous)}><SkipBack size={16} /></button>
        {/if}
        <button aria-label="Previous page" aria-keyshortcuts={rtl ? 'ArrowRight' : 'ArrowLeft'} title={rtl ? 'Previous page (→)' : 'Previous page (←)'}
          disabled={group.first === 1} onclick={() => strip?.turn(-1)}><ChevronLeft size={19} /></button>
        <form onsubmit={submit}>
          <input type="number" aria-label="Page number" min="1" max={count} required value={page}
            onfocus={event => event.currentTarget.select()} onblur={event => event.currentTarget.value = String(page)} />
          <span> / {count}</span>
        </form>
        <button aria-label="Next page" aria-keyshortcuts={rtl ? 'ArrowLeft' : 'ArrowRight'} title={rtl ? 'Next page (←)' : 'Next page (→)'}
          disabled={group.last === count} onclick={() => strip?.turn(1)}><ChevronRight size={19} /></button>
        {#if items.length > 1}
          <button disabled={!next || logging} aria-label="Next chapter" aria-keyshortcuts="]" title={next ? 'Next chapter · ' + next.label : 'Last chapter'}
            class:advance={last && !!next} onclick={() => changeChapter(next)}>
            <SkipForward size={16} />{#if last && next}<span>Next chapter</span>{/if}
          </button>
        {/if}
      </div>
      {#if count > 1}
        {@const progress = ((preview ?? page) - 1) / (count - 1) * 100}
        <div class="seek">
          <input type="range" min="1" max={count} step="1" value={preview ?? page} aria-label="Jump to page"
            aria-valuetext={'Page ' + (preview ?? page) + ' of ' + count} dir={rtl ? 'rtl' : 'ltr'}
            style:--range-fill={progress + '%'} oninput={event => preview = event.currentTarget.valueAsNumber}
            onpointercancel={() => preview = undefined}
            onpointerup={finishSeek}
            onchange={event => { strip?.jump(event.currentTarget.valueAsNumber); preview = undefined; }} />
          {#if preview !== undefined}<span style:--position={(rtl ? 100 - progress : progress) + '%'}>Page {preview}</span>{/if}
        </div>
      {/if}
      {#if !saveError}
        <span class="saved" class:pending={saved !== loaded || !current}>
          <BookmarkCheck size={16} /><span>Page saved</span>
        </span>
      {/if}
      {#if last && logged}<span role="status" class="logged">Progress updated</span>
      {:else if last && entry && action?.enabled}
        <button class="ghost-button log" disabled={!canLog || logging} onclick={logChapter}
          title="Add one to your library progress">Log +1 ({entry.progress} → {entry.progress + 1})</button>
      {/if}
      {#if logError}<div role="alert" class="warning">{logError}</div>{/if}
    </footer>
  {/if}
</dialog>

{#if settings}
  <ReaderSettings bind:view {wide} chapters={items.length > 1} local={!chapter} onClose={closeSettings} />
{/if}

<style>
  .reader { position: fixed; inset: 0; width: 100vw; height: 100dvh; max-width: none; max-height: none; padding: 0; border: 0; background: var(--ink); color: var(--text); overflow: hidden; }
  .reader[open] { display: grid; grid-template-rows: auto minmax(0, 1fr) auto; grid-template-columns: minmax(0, 1fr); }
  .reader::backdrop { background: var(--ink); }
  header, footer, button, .controls, .saved, .navigation, form, .warning { display: flex; align-items: center; gap: 8px; }
  header, footer { padding: 8px 18px; background: var(--shell); font-size: 12px; }
  header { border-bottom: 1px solid var(--border); gap: 2px; }
  footer { justify-content: center; flex-wrap: wrap; border-top: 1px solid var(--border); gap: 6px 16px; }
  .title { flex: 1; min-width: 0; border-left: 1px solid var(--border-lit); padding-left: 18px; margin-left: 12px; }
  .title strong, .title small { display: block; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; font-size: 13px; }
  .title small { color: var(--secondary); font-size: 12px; margin-top: 4px; }
  .unit-tag { margin-inline: 8px 20px; }
  button { justify-content: center; min-height: 44px; min-width: 44px; }
  header button:focus-visible, .navigation button:focus-visible { outline-offset: -2px; }
  button:not(.ghost-button, .reveal) { padding: 0 8px; color: var(--text); background: transparent; border: 0; }
  button:not(.ghost-button, .reveal):hover:enabled { color: var(--bookmark-bright); background: var(--raised); }
  .zoom { font-variant-numeric: tabular-nums; min-width: 50px; padding: 0 !important; }
  .controls, .navigation { gap: 0; }
  .controls { margin-right: 6px; padding-right: 6px; border-right: 1px solid var(--border); }
  .navigation.rtl { flex-direction: row-reverse; }
  .rtl button :global(svg) { transform: scaleX(-1); }
  .navigation button.advance { color: var(--bookmark-bright); background: var(--bookmark-wash); white-space: nowrap; }
  @media (max-width: 860px) { .advance span { display: none; } }
  form { font-variant-numeric: tabular-nums; }
  form input { text-align: center; min-height: 44px; width: 54px; padding: 6px; appearance: textfield; font-variant-numeric: tabular-nums; }
  form input::-webkit-inner-spin-button { appearance: none; }
  form span { min-width: 42px; color: var(--secondary); }
  .seek { flex: 1 1 64px; min-width: 48px; position: relative; }
  .seek input { min-height: 44px; width: 100%; padding: 0; margin: 0; display: block; }
  .seek input[dir='rtl']::-webkit-slider-runnable-track { background: linear-gradient(to left, var(--range-color) var(--range-fill), var(--border-lit) var(--range-fill)); }
  .seek span { position: absolute; top: -24px; left: clamp(32px, var(--position), 100% - 32px); transform: translateX(-50%); pointer-events: none; white-space: nowrap;
    color: var(--text); background: var(--elevated); border: 1px solid var(--border-lit); padding: 6px 10px; border-radius: 6px; }
  .saved { color: var(--secondary); min-height: 44px; }
  .saved.pending { visibility: hidden; }
  .saved :global(svg), .logged { color: var(--green); }
  .message { display: flex; justify-content: center; align-items: center; flex-direction: column; padding: 18px; font-size: 14px; color: var(--secondary); overflow-y: auto; }
  .message p { max-width: 420px; text-align: center; line-height: 1.65; }
  .warning { color: var(--red); flex-wrap: wrap; justify-content: center; flex-basis: 100%; max-height: 23dvh; overflow-y: auto; overflow-wrap: anywhere; }
  .reader.quiet { grid-template-rows: minmax(0, 1fr); }
  .quiet header, .quiet footer { display: none; }
  .reveal { position: absolute; top: 10px; right: 12px; border-radius: 50%; color: var(--text); background: var(--shell); border: 1px solid var(--border-lit); }
  .reveal.idle:not(:focus-visible) { opacity: 0; pointer-events: none; transition: opacity 160ms var(--ease); }
  @media (max-width: 680px) {
    header, footer { padding: 4px 8px; }
    footer { gap: 2px 6px; }
    .back span { display: none; }
    .title { margin: 0; border: 0; padding: 0; }
    .controls { margin: 0; padding: 0; border: 0; }
    .zoom { min-width: 44px; }
    .saved span { position: absolute; clip-path: inset(50%); height: 1px; width: 1px; overflow: hidden; }
    .log { padding: 6px 9px; }
  }
  @media (max-width: 525px) {
    .navigation { flex-basis: 100%; justify-content: center; }
    .navigation button:first-child { margin-right: auto; }
    .navigation button:last-child { margin-left: auto; }
    .rtl button:first-child { margin-left: auto; margin-right: 0; }
    .rtl button:last-child { margin-right: auto; margin-left: 0; }
    .seek { margin-inline: 10px; }
    .saved { margin-right: 8px; }
  }
  @media (max-width: 395px) {
    header { padding-inline: 2px; gap: 0; }
    .title strong { display: none; }
    .title small { margin: 0; white-space: normal; display: -webkit-box; line-clamp: 2; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow-wrap: anywhere; }
  }
</style>
