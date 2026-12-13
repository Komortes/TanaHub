<script lang="ts">
  import { ArrowLeft, ArrowRight, Columns2, GalleryVertical, Keyboard, RectangleVertical, RotateCcw, X } from '@lucide/svelte';
  import { modal } from '../modal';
  import type { ReaderView } from '../reading';
  import { defaultView } from './layout';

  let { view = $bindable(), wide, chapters, local, onClose }: {
    view: ReaderView; wide: boolean; chapters: boolean; local: boolean; onClose: () => void;
  } = $props();

  const layouts = [
    { id: 'scroll', title: 'Scroll', icon: GalleryVertical },
    { id: 'single', title: 'Single page', icon: RectangleVertical },
    { id: 'spread', title: 'Two pages', icon: Columns2 },
  ] as const;
  const titleId = $props.id();
</script>

<dialog use:modal aria-labelledby={titleId} oncancel={event => { event.preventDefault(); onClose(); }}
  onclick={event => { if (event.currentTarget === event.target) onClose(); }}>
  <div class="panel">
    <header>
      <h2 id={titleId}>Reader settings</h2>
      <button class="icon-button" aria-label="Close reader settings" onclick={onClose}><X size={19} /></button>
    </header>
    <div class="body">
      <fieldset>
        <legend>Layout</legend>
        <div class="layouts">
          {#each layouts as option}
            <button aria-pressed={view.layout === option.id} onclick={() => view = { ...view, layout: option.id }}>
              <option.icon size={22} />{option.title}
            </button>
          {/each}
        </div>
      </fieldset>
      {#if view.layout === 'scroll'}
        <label><input type="checkbox" checked={view.gapless} onchange={() => view = { ...view, gapless: !view.gapless }} />
          Join pages without gaps</label>
        <p>For long strips and webtoons. Scroll or use Page Up and Page Down.</p>
      {:else}
        {#if view.layout === 'spread'}
          <label><input type="checkbox" checked={view.coverAlone} onchange={() => view = { ...view, coverAlone: !view.coverAlone }} />
            Show the first page alone</label>
          {#if !wide}<p role="status">One page fits here. Widen the window to see pairs.</p>{/if}
        {/if}
        <fieldset>
          <legend>Reading direction</legend>
          <div class="direction">
            <button aria-pressed={!view.rightToLeft} onclick={() => view = { ...view, rightToLeft: false }}><ArrowRight size={16} />Left to right</button>
            <button aria-pressed={view.rightToLeft} onclick={() => view = { ...view, rightToLeft: true }}><ArrowLeft size={16} />Right to left</button>
          </div>
        </fieldset>
        <p>Tap the {view.rightToLeft ? 'left' : 'right'} edge or press {view.rightToLeft ? '←' : '→'} to turn forward. You can also swipe when the page fits.</p>
      {/if}
      <p>Tap the center or press <kbd>F</kbd> to hide or show controls.</p>
      <details>
        <summary><Keyboard size={17} />Keyboard shortcuts</summary>
        <dl>
          <div><dt>Turn pages</dt><dd>← →</dd></div>
          <div><dt>Next screen</dt><dd>Space</dd></div>
          <div><dt>Previous screen</dt><dd>Shift + Space</dd></div>
          {#if chapters}<div><dt>Change chapter</dt><dd>[ &nbsp; ]</dd></div>{/if}
          <div><dt>First / last page</dt><dd>Home / End</dd></div>
          <div><dt>Zoom out / in / reset</dt><dd>− &nbsp; + &nbsp; 0</dd></div>
          <div><dt>Pan when zoomed</dt><dd>Shift + ← / →</dd></div>
          <div><dt>Show controls or go back</dt><dd>Esc</dd></div>
        </dl>
      </details>
      <footer>
        <small>{local ? 'Saved on this device for this comic' : 'Saved with your place in this edition'}</small>
        <button onclick={() => view = defaultView()}><RotateCcw size={14} />Reset</button>
      </footer>
    </div>
  </div>
</dialog>

<style>
  dialog {
    position: fixed; inset: 64px 14px auto auto; margin: 0; width: min(374px, calc(100vw - 28px)); max-width: none;
    padding: 0; border-radius: 14px; border: 1px solid var(--border-lit); max-height: none;
    background: var(--shell); color: var(--text); box-shadow: 0 16px 76px rgb(var(--scrim-rgb) / 28%);
  }
  dialog::backdrop { background: rgb(var(--scrim-rgb) / 38%); }
  .panel { display: flex; flex-direction: column; max-height: calc(100dvh - 82px); font-size: 13px; }
  header, button, label, .direction, summary, dl div, footer { display: flex; align-items: center; gap: 8px; }
  header { padding: 6px 8px 6px 18px; border-bottom: 1px solid var(--border); justify-content: space-between; }
  h2 { font-size: 16px; font-weight: 610; margin: 0; }
  button, label, summary { min-height: 44px; cursor: pointer; }
  button { min-width: 44px; justify-content: center; font-size: 12px; }
  .body { overflow-y: auto; overscroll-behavior: contain; scroll-padding-block: 12px; padding: 16px 18px 4px; }
  fieldset { margin: 0 0 6px; padding: 0; border: 0; min-width: 0; }
  fieldset + fieldset, label + fieldset, p + fieldset { margin-top: 12px; }
  legend { color: var(--secondary); font-size: 12px; margin-bottom: 8px; padding: 0; }
  .layouts { display: grid; grid-template-columns: repeat(3, 1fr); gap: 8px; }
  .layouts button { flex-direction: column; padding: 12px 2px; }
  .direction button { flex: 1; padding: 4px; gap: 5px; }
  button[aria-pressed] { color: var(--secondary); border: 1px solid var(--border-lit); background: var(--ink); }
  button[aria-pressed]:hover { color: var(--text); background: var(--raised); }
  button[aria-pressed=true] { color: var(--bookmark-bright); border-color: var(--bookmark); background: var(--bookmark-wash); }
  input { margin: 0; width: 17px; height: 17px; accent-color: var(--bookmark); }
  p, small, dl { color: var(--secondary); font-size: 12px; line-height: 1.55; }
  p { margin: 10px 0; }
  label + p { margin-top: 0; }
  kbd, dd { color: var(--text); font: inherit; font-weight: 600; }
  details, footer { border-top: 1px solid var(--border); }
  details { margin-top: 15px; }
  summary { list-style: none; }
  summary::-webkit-details-marker { display: none; }
  summary::after { content: '+'; margin-left: auto; font-size: 17px; }
  details[open] summary::after { content: '−'; }
  dl { margin: 0 0 12px; }
  dl div { justify-content: space-between; padding: 4px 0; }
  dd { margin: 0; flex-shrink: 0; }
  footer { justify-content: space-between; gap: 12px; padding-block: 4px; }
  footer button { border: none; background: transparent; padding: 0 4px; color: var(--bookmark-bright); }
  footer button:hover { text-decoration: underline; }
  @media (max-width: 560px), (max-height: 520px) {
    dialog { inset: auto 8px 8px; width: min(374px, calc(100vw - 16px)); margin-inline: auto; }
    .panel { max-height: calc(100dvh - 20px); }
    .body { padding-inline: 14px; }
  }
</style>
