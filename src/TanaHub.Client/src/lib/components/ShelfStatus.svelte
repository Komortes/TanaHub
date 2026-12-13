<script lang="ts">
  import { LoaderCircle, Plus } from '@lucide/svelte';
  import { statusLabel, type Media, type Status } from '../types';
  import StatusIcon from './StatusIcon.svelte';
  import StatusMenu from './StatusMenu.svelte';

  let { media, status, cover, busy, saving, onChoose }: {
    media: Media; status?: Status; cover: boolean; busy: boolean; saving: boolean;
    onChoose: (value: Status, advanceToProgress?: boolean) => void;
  } = $props();

  let trigger = $state<HTMLButtonElement>();
  let open = $state(false);
  const menuId = $props.id();
  const label = $derived(status ? statusLabel(status, media.type) : '');
  function close(restoreFocus: boolean) {
    open = false;
    if (restoreFocus) trigger?.focus({ preventScroll: true });
  }
  function choose(value: Status) {
    close(true);
    if (value !== status) onChoose(value);
  }
  function activate(event: MouseEvent) {
    // A keyboard quick add can be followed by Enter to log the first unit.
    // Pointer and menu choices keep the cover in place, even below the fold.
    if (status || open) open = !open;
    else onChoose('Planning', event.detail === 0);
  }
  function showMenu(event: Event) {
    if (busy) return;
    event.preventDefault();
    trigger?.focus({ preventScroll: true });
    open = true;
  }
  function keyboard(event: KeyboardEvent) {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp' || event.key === 'ContextMenu'
      || (event.shiftKey && event.key === 'F10')) showMenu(event);
  }
</script>

<div class="status-anchor" class:over-cover={cover} class:open data-status={status}>
  {#key !!status}
    <button bind:this={trigger} class="status-trigger" disabled={busy}
      aria-label={status ? `${label}, change status for ${media.title}` : `Add ${media.title} to library`}
      aria-haspopup={status || open ? 'menu' : undefined} aria-expanded={status || open ? open : undefined}
      aria-keyshortcuts="ArrowDown ArrowUp Shift+F10"
      aria-controls={open ? menuId : undefined} aria-describedby={!status ? menuId + '-hint' : undefined}
      onkeydown={keyboard} oncontextmenu={showMenu} onclick={activate}>
      <span class:status-disc={cover} class="glyph">
        {#if saving}<LoaderCircle class="saving" size={16} />
        {:else if status}<StatusIcon {status} type={media.type} size={cover ? 16 : 14} />
        {:else}<Plus size={19} strokeWidth={2.2} />{/if}
      </span>
      {#if !cover}<span class="status-badge">{label}</span>{/if}
    </button>
  {/key}
  {#if cover}
    <span class="hint" id={menuId + '-hint'} aria-hidden="true">
      {#if status}<span class="status-badge">{label}</span>
      {:else}Add to Planning<span class="shortcut by-mouse">Right-click for lists</span><span class="shortcut by-key">↓ to choose a list</span>{/if}
    </span>
  {/if}
  {#if open && trigger}
    <StatusMenu {media} current={status} anchor={trigger} id={menuId} onClose={close} onChoose={choose} />
  {/if}
</div>

<style>
  .status-anchor { position: relative; min-width: 0; }
  .status-trigger {
    display: flex; align-items: center; justify-content: flex-start; gap: 5px;
    min-height: 44px; min-width: 44px; padding: 0; border: 0; color: var(--secondary);
    background: transparent; white-space: nowrap; font-size: inherit; text-align: left;
  }
  .glyph { display: grid; place-items: center; color: var(--status-color); }
  .status-trigger:hover:enabled, .open .status-trigger { color: var(--text); }
  .status-anchor:not(.over-cover) .status-trigger:hover:enabled .status-badge {
    text-decoration: underline; text-underline-offset: 4px; text-decoration-color: var(--status-color);
  }
  .over-cover { position: absolute; right: 2px; top: 2px; }
  .over-cover .status-trigger { justify-content: center; width: 44px; height: 44px; border-radius: 50%; }
  .over-cover .status-trigger:disabled { opacity: 1; }
  .status-disc {
    width: 31px; height: 31px; border-radius: 50%; background: var(--cover-control); color: white;
    border: 1px solid rgb(255 255 255 / 40%); box-shadow: 0 1px 5px rgb(0 0 0 / 28%);
    transition: transform 150ms var(--ease), background 160ms var(--ease), color 160ms var(--ease);
  }
  [data-status] .status-disc { background: var(--status-fill); color: var(--cover-ink); border-color: rgb(0 0 0 / 22%); }
  .over-cover .status-trigger:focus-visible { outline: none; }
  .status-trigger:focus-visible .status-disc { box-shadow: 0 0 0 2px var(--cover-ink), 0 0 0 4px white, 0 0 0 5px var(--cover-ink); }
  .hint {
    position: absolute; top: 50%; right: 42px; transform: translateY(-50%);
    white-space: nowrap; padding: 6px 8px; border-radius: 6px; background: var(--cover-ink);
    color: white; font-size: 12px; line-height: 1.3; font-weight: 500; pointer-events: none;
    opacity: 0; transition: opacity 120ms var(--ease);
  }
  .over-cover:not(.open) .status-trigger:focus-visible + .hint { opacity: 1; }
  .shortcut { display: block; margin-top: 3px; font-weight: 400; color: #d3d5d3; }
  .by-key, .status-trigger:focus-visible + .hint .by-mouse { display: none; }
  .status-trigger:focus-visible + .hint .by-key { display: block; }
  .over-cover:not([data-status]) .hint {
    top: 42px; right: 4px; transform: none; text-align: left; white-space: normal; width: 130px; line-height: 1.4;
  }
  @media (hover: hover) and (pointer: fine) {
    .status-trigger:hover:enabled .status-disc { transform: scale(1.08); }
    .over-cover:not([data-status]) .status-trigger:hover:enabled .status-disc { background: var(--planning); color: var(--cover-ink); }
    .over-cover:not(.open) .status-trigger:hover:enabled + .hint { opacity: 1; transition-delay: 250ms; }
  }
  .status-trigger:active:enabled .status-disc { transform: scale(.94); }
  :global(.list-card) .over-cover { top: -6px; right: -6px; }
  :global(.list-card) .status-disc { width: 25px; height: 25px; }
  :global(.list-card) .over-cover .hint, :global(.list-card) .over-cover:not([data-status]) .hint { right: auto; left: 40px; top: 0; transform: none; }
  .glyph :global(.saving) { animation: spin 850ms linear infinite; }
  @keyframes spin { to { transform: rotate(1turn); } }
  @media (forced-colors: active) {
    .over-cover .status-trigger:focus-visible { outline: 2px solid Highlight; outline-offset: -2px; }
    .status-disc { border: 2px solid ButtonText; }
  }
</style>
