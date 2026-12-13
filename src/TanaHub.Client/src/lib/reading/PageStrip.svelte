<script lang="ts">
  import { onDestroy, tick, untrack } from 'svelte';
  import { ImageOff } from '@lucide/svelte';
  import { reading, failure, type ReaderView, type Session } from '../reading';
  import type { PageGroup } from './layout';

  let { session, page = $bindable(1), view, group, initialOffset, onVisible, onToggle, onBoundary }: {
    session: Session; page: number; view: ReaderView; group: PageGroup; initialOffset: number;
    onVisible: (position: number, offset: number) => void; onToggle: () => void; onBoundary: () => void;
  } = $props();

  type Frame = { url: string } | { error: string };
  let viewport: HTMLDivElement;
  const nodes = $state<HTMLElement[]>([]);
  let frames = $state<Record<number, Frame>>({});
  let ratios = $state<Record<number, number>>({});
  let running = false;
  let disposed = false;
  let ready = false;
  let scrollFrame = 0;
  let alignedTop: number | undefined;
  let anchor = untrack(() => initialOffset / 10000);
  let width = $state(0);
  let height = $state(0);
  const paged = $derived(view.layout !== 'scroll');
  const rtl = $derived(paged && view.rightToLeft);
  const sheets = $derived.by(() => {
    if (!paged) return Array.from({ length: session.pageCount }, (_, i) => i + 1);
    return group.first === group.last ? [group.first] : [group.first, group.last];
  });
  const stripWidth = $derived(Math.round(Math.min(width, 860) * view.zoom / 100));
  const bookHeight = $derived.by(() => {
    if (!paged) return 0;
    const ratio = sheets.reduce((sum, n) => sum + (ratios[n] ?? 0.75), 0);
    return Math.floor(Math.min(width / ratio, height) * view.zoom / 100);
  });
  const pannable = $derived(view.zoom > 100 && (paged || stripWidth > width));

  function release(n: number) {
    const frame = frames[n];
    if (frame && 'url' in frame) URL.revokeObjectURL(frame.url);
    delete frames[n];
  }

  function range() {
    // Serve both halves of a spread before prefetching adjacent pages.
    const { first, last } = group;
    const wanted = [page];
    if (first !== last) wanted.push(page === first ? last : first);
    for (const n of [last + 1, first - 1, last + 2]) {
      if (n >= 1 && n <= session.pageCount) wanted.push(n);
    }
    if (paged) return wanted;
    // At low zoom the viewport may show several sheets, including above the last page.
    const top = viewport.scrollTop;
    const bottom = top + viewport.clientHeight;
    for (let n = page - 2; n > 0 && wanted.length < 6 && nodes[n + 1].offsetTop > top; n--) wanted.push(n);
    for (let n = page + 3; n <= session.pageCount && wanted.length < 6 && nodes[n].offsetTop < bottom; n++) wanted.push(n);
    return wanted;
  }

  function decoded(n: number) {
    return frames[n] && 'url' in frames[n];
  }

  export function displayed() {
    return !!(decoded(group.first) && decoded(group.last));
  }

  function visible() {
    if (displayed()) onVisible(page, Math.round(Math.min(1, Math.max(0, anchor)) * 10000));
  }

  async function fill() {
    if (!ready || disposed) return;
    visible();
    if (running) return;
    running = true;
    try {
      while (!disposed) {
        const currentRange = range();
        for (const existing of Object.keys(frames).map(Number)) if (!currentRange.includes(existing)) release(existing);
        const n = currentRange.find(value => !frames[value]);
        if (!n) break;
        let url: string | undefined;
        try {
          const bytes = await reading.page(session.ticket, n);
          if (disposed || !range().includes(n)) continue;
          const signature = new Uint8Array(bytes)[0];
          url = URL.createObjectURL(new Blob([bytes], {
            type: signature === 137 ? 'image/png' : signature === 255 ? 'image/jpeg' : 'image/webp',
          }));
          const image = new Image();
          image.src = url;
          await image.decode();
          if (disposed || !range().includes(n)) continue;
          ratios[n] = image.naturalWidth / image.naturalHeight;
          frames[n] = { url };
          url = undefined;
        } catch (reason) {
          if (!disposed && range().includes(n))
            frames[n] = { error: reason instanceof DOMException ? 'The image could not be decoded.' : failure(reason) };
        } finally { if (url) URL.revokeObjectURL(url); }
        await tick();
        if (disposed) break;
        if (!paged && n <= page) align();
        visible();
      }
    } finally { running = false; }
  }

  // Keep the same point when the placeholder gets its real aspect ratio,
  // the user changes zoom or an earlier sheet changes height.
  function align() {
    const node = nodes[page];
    viewport.scrollTop = paged ? anchor * bookHeight : node.offsetTop + anchor * node.offsetHeight;
    alignedTop = viewport.scrollTop;
  }

  function scrolled() {
    if (scrollFrame || !ready) return;
    scrollFrame = requestAnimationFrame(() => {
      scrollFrame = 0;
      if (disposed) return;
      const end = Math.max(0, viewport.scrollHeight - viewport.clientHeight);
      const top = Math.min(end, Math.max(0, viewport.scrollTop));
      // Keep an explicit jump to a short page even when several pages fit.
      if (alignedTop !== undefined && Math.abs(top - Math.min(alignedTop, end)) < 1) return;
      alignedTop = undefined;
      if (paged) {
        if (end > 0) {
          anchor = top / Math.max(1, bookHeight);
          visible();
        }
        return;
      }
      const probe = top + Math.min(viewport.clientHeight / 3, 180);
      let low = 1;
      let high = session.pageCount;
      while (low < high) {
        const mid = Math.ceil((low + high) / 2);
        if (nodes[mid].offsetTop <= probe) low = mid;
        else high = mid - 1;
      }
      if (top > 0 && top >= end - 1) low = session.pageCount;
      page = low;
      anchor = (top - nodes[page].offsetTop) / Math.max(1, nodes[page].offsetHeight);
      void fill();
    });
  }

  export function jump(position: number) {
    if (!ready || disposed) return;
    page = Math.max(1, Math.min(session.pageCount, Math.trunc(position) || 1));
    anchor = 0;
    align();
    void fill();
  }

  export function turn(direction: -1 | 1) {
    if (direction === 1 ? group.last === session.pageCount : group.first === 1) { onBoundary(); return; }
    jump(direction === 1 ? group.next : group.previous);
  }

  export function focus() { viewport.focus({ preventScroll: true }); }
  export function scroll(pixels: number) { viewport.scrollTop += pixels; }
  export function pan(pixels: number) { viewport.scrollLeft += pixels; }
  export function scrollScreen(direction: -1 | 1) {
    const end = viewport.scrollHeight - viewport.clientHeight;
    if (paged && (direction === 1 ? viewport.scrollTop >= end - 1 : viewport.scrollTop <= 1)) turn(direction);
    else scroll(direction * Math.round(viewport.clientHeight * 0.9));
  }

  let start: { id: number; x: number; y: number; pan?: { left: number; top: number } } | undefined;
  let dragging = $state(false);

  function cancelGesture() {
    start = undefined;
    dragging = false;
  }

  function pointerDown(event: PointerEvent) {
    cancelGesture();
    if (!event.isPrimary || event.button !== 0 || (event.target as Element).closest('.issue')) return;
    if (event.clientX >= viewport.clientWidth || event.clientY - viewport.getBoundingClientRect().top >= viewport.clientHeight) return;
    start = { id: event.pointerId, x: event.clientX, y: event.clientY };
    if (event.pointerType === 'mouse' && pannable) {
      start.pan = { left: viewport.scrollLeft, top: viewport.scrollTop };
      viewport.setPointerCapture(event.pointerId);
    }
  }

  function pointerMove(event: PointerEvent) {
    if (start?.id !== event.pointerId || !start.pan) return;
    const dx = event.clientX - start.x;
    const dy = event.clientY - start.y;
    if (!dragging && Math.max(Math.abs(dx), Math.abs(dy)) <= 6) return;
    dragging = true;
    viewport.scrollLeft = start.pan.left - dx;
    viewport.scrollTop = start.pan.top - dy;
  }

  function pointerUp(event: PointerEvent) {
    const origin = start;
    if (dragging) { cancelGesture(); return; }
    cancelGesture();
    if (!origin || origin.id !== event.pointerId || (event.target as Element).closest('.issue')) return;
    const dx = event.clientX - origin.x;
    const dy = event.clientY - origin.y;
    if (Math.abs(dx) <= 6 && Math.abs(dy) <= 6) {
      const x = event.clientX / viewport.clientWidth;
      if (!paged || (x > 0.3 && x < 0.7)) { onToggle(); return; }
      turn((x > 0.5) !== rtl ? 1 : -1);
    } else if (paged && viewport.scrollWidth <= viewport.clientWidth + 1
        && Math.abs(dx) >= 48 && Math.abs(dx) > 2 * Math.abs(dy)) {
      turn((dx < 0) !== rtl ? 1 : -1);
    }
  }

  // Only react to geometry and explicit layout settings. Tracking scroll-driven
  // page changes here would force the viewport back to the top of each sheet.
  $effect(() => {
    if (!width || !height) return;
    void view;
    if (paged) { void sheets; void bookHeight; }
    untrack(() => {
      ready = true;
      align();
      viewport.scrollLeft = Math.max(0, (viewport.scrollWidth - viewport.clientWidth) / 2);
      void fill();
    });
  });

  onDestroy(() => {
    disposed = true;
    cancelAnimationFrame(scrollFrame);
    for (const n of Object.keys(frames).map(Number)) release(n);
  });
</script>

<!-- svelte-ignore a11y_no_noninteractive_tabindex (the scrolling region needs keyboard access for Page Up and Page Down) -->
<div class="viewport" class:paged class:pannable class:dragging class:swipe={paged && view.zoom <= 100}
  role="region" aria-label="Chapter pages" tabindex="0" bind:this={viewport} bind:clientWidth={width} bind:clientHeight={height}
  onscroll={scrolled} onpointerdown={pointerDown} onpointermove={pointerMove} onpointerup={pointerUp}
  onpointercancel={cancelGesture} onlostpointercapture={cancelGesture}>
  <div class="strip" class:rtl class:joined={view.gapless} style:width={!paged && stripWidth ? stripWidth + 'px' : undefined}>
    {#each sheets as n (n)}
      {@const frame = frames[n]}
      <div class="sheet" class:failed={frame && 'error' in frame} bind:this={nodes[n]}
        style:height={paged ? bookHeight + 'px' : undefined} style:aspect-ratio={ratios[n] ?? 0.75}>
        {#if frame && 'url' in frame}
          <img src={frame.url} alt={'Page ' + n} decoding="async" draggable="false" />
        {:else if frame && 'error' in frame}
          <div class="issue">
            <ImageOff size={28} /><p role={n === page || paged ? 'alert' : undefined}>Page {n} · {frame.error}</p>
            <button class="ghost-button" onclick={() => { release(n); void fill(); focus(); }}>Retry page {n}</button>
          </div>
        {:else if n === page || paged}<p role="status">Loading page {n}…</p>{/if}
      </div>
    {/each}
  </div>
</div>

<style>
  .viewport { position: relative; overflow: auto; overflow-anchor: none; overscroll-behavior: contain; min-height: 0; min-width: 0; background: var(--ink); }
  .viewport:focus-visible { outline: 2px solid var(--bookmark); outline-offset: -2px; }
  .strip { display: grid; grid-template-columns: minmax(0,1fr); gap: 8px; margin: 0 auto; align-items: start; }
  .joined { gap: 0; }
  .sheet { width: 100%; background: var(--raised); position: relative; }
  .swipe { touch-action: pan-y pinch-zoom; }
  .pannable { cursor: grab; }
  .dragging { cursor: grabbing; }
  .paged .strip { display: flex; width: max-content; min-height: 100%; gap: 0; align-items: center; }
  .paged .rtl { flex-direction: row-reverse; }
  .paged .sheet { flex: none; width: auto; min-width: 0; min-height: 0; }
  img { display: block; width: 100%; height: auto; user-select: none; -webkit-user-select: none; }
  .paged img { height: 100%; }
  .failed, .paged .failed { min-height: 180px; }
  .paged .failed { min-width: min(250px, 48vw); }
  .issue, .sheet > p { position: sticky; top: 0; left: 0; width: min(100%, 100vw); margin-inline: auto; min-height: min(36dvh, 100%); display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 10px; padding: 14px; color: var(--secondary); }
  p { text-align: center; max-width: 380px; font-size: 13px; line-height: 1.6; margin: 0; overflow-wrap: anywhere; }
  .issue button { min-height: 44px; }
</style>
