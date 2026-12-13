<script lang="ts">
  import { Check } from '@lucide/svelte';
  import { onMount } from 'svelte';
  import { statuses, statusLabel, type Media, type Status } from '../types';
  import StatusIcon from './StatusIcon.svelte';

  let { media, current, anchor, id, onClose, onChoose }: {
    media: Media; current?: Status; anchor: HTMLButtonElement; id: string;
    onClose: (restoreFocus: boolean) => void; onChoose: (status: Status) => void;
  } = $props();

  let menu: HTMLDivElement;
  const items = () => [...menu.querySelectorAll('button')];

  function place() {
    // The trigger fills its positioned wrapper. Keep the menu attached to it
    // while scrolling and flip above it near the bottom of the window.
    const rect = anchor.getBoundingClientRect();
    const margin = 8;
    const topLimit = (parseFloat(getComputedStyle(document.documentElement).scrollPaddingTop) || 0) + margin;
    const availableBelow = innerHeight - rect.bottom - margin;
    const availableAbove = rect.top - topLimit;
    const flip = availableBelow < menu.scrollHeight + margin && availableAbove > availableBelow;
    menu.style.maxHeight = Math.max(44, (flip ? availableAbove : availableBelow) - 4) + 'px';
    menu.style.top = (flip ? -menu.offsetHeight - 4 : rect.height + 4) + 'px';
    const rightEdge = document.documentElement.clientWidth - menu.offsetWidth - margin;
    const preferred = rect.left + rect.width / 2 - menu.offsetWidth / 2;
    menu.style.left = Math.max(margin, Math.min(preferred, rightEdge)) - rect.left + 'px';
  }

  function outside(event: Event) {
    if (event.target instanceof Node && !menu.contains(event.target) && !anchor.contains(event.target)) onClose(false);
  }

  function move(event: KeyboardEvent) {
    if (event.key === 'Tab') {
      // Continue the normal tab sequence from the trigger, in either direction.
      onClose(true);
      return;
    }
    const choices = items();
    const index = choices.indexOf(document.activeElement as HTMLButtonElement);
    let next: number;
    switch (event.key) {
      case 'Escape': event.preventDefault(); onClose(true); return;
      case 'ArrowDown': next = (index + 1) % choices.length; break;
      case 'ArrowUp': next = (index + choices.length - 1) % choices.length; break;
      case 'Home': next = 0; break;
      case 'End': next = choices.length - 1; break;
      default: return;
    }
    event.preventDefault();
    choices[next].focus();
  }

  onMount(() => {
    place();
    const selected = items()[statuses.indexOf(current ?? 'Planning')];
    selected.focus({ preventScroll: true });
    selected.scrollIntoView({ block: 'nearest' });
    document.addEventListener('pointerdown', outside, true);
    document.addEventListener('focusin', outside);
    window.addEventListener('resize', place);
    return () => {
      document.removeEventListener('pointerdown', outside, true);
      document.removeEventListener('focusin', outside);
      window.removeEventListener('resize', place);
    };
  });
</script>

<div class="status-menu" bind:this={menu} {id} role="menu" aria-label={current ? `Library status for ${media.title}` : `Add ${media.title} to library`} tabindex="-1" onkeydown={move}>
  {#if !current}<div class="menu-title">Add to library</div>{/if}
  {#each statuses as value}
    <button role="menuitemradio" aria-checked={current === value} data-status={value} tabindex="-1" onclick={() => onChoose(value)}>
      <span class="icon"><StatusIcon status={value} type={media.type} /></span>
      {statusLabel(value, media.type)}
      {#if value === current}<Check size={15} strokeWidth={2.5} />{/if}
    </button>
  {/each}
</div>

<style>
  .status-menu {
    position: absolute; z-index: 3; width: 184px; padding: 5px;
    background: var(--shell); border: 1px solid var(--border-lit); border-radius: 12px;
    box-shadow: 0 8px 24px rgb(var(--scrim-rgb) / 22%); overflow-y: auto; overscroll-behavior: contain;
    animation: appear 130ms var(--ease);
  }
  @keyframes appear { from { opacity: 0; } }
  .menu-title { padding: 8px 11px; color: var(--secondary); font-size: 12px; }
  button {
    display: grid; align-items: center; grid-template-columns: 20px 1fr 16px; gap: 9px;
    width: 100%; min-height: 44px; padding: 0 10px; white-space: nowrap; text-align: left;
    background: transparent; border: 0; color: var(--text);
  }
  button[aria-checked='true'] { background: var(--bookmark-wash); font-weight: 650; }
  button:focus-visible { outline-offset: -2px; }
  button:hover, button:active { background: var(--raised); }
  .icon { display: grid; place-items: center; color: var(--status-color); }
</style>
