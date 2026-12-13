<script lang="ts">
  import type { Snippet } from 'svelte';
  import { X } from '@lucide/svelte';
  import { modal } from '../modal';

  let { title, subtitle, children, onClose, blocked = false }: {
    title: string; subtitle: string; children: Snippet; onClose: () => void; blocked?: boolean;
  } = $props();
  const id = $props.id();

  function cancel(event: Event) {
    event.preventDefault();
    if (!blocked) onClose();
  }
</script>

<dialog use:modal aria-labelledby={id} oncancel={cancel}
  onclick={event => { if (event.currentTarget === event.target && !blocked) onClose(); }}>
  <div class="surface">
    <header>
      <div><h2 id={id}>{title}</h2><p>{subtitle}</p></div>
      <button onclick={onClose} disabled={blocked} aria-label={'Close ' + title.toLowerCase()}><X size={20} /></button>
    </header>
    <div class="content">{@render children()}</div>
  </div>
</dialog>

<style>
  dialog {
    position: fixed; width: min(660px, calc(100vw - 32px)); max-width: none; max-height: none;
    border: 1px solid var(--border-lit); border-radius: 16px; padding: 0; overflow: hidden;
    margin: auto; inset: 0; background: var(--shell); color: var(--text); box-shadow: 0 16px 76px rgb(var(--scrim-rgb) / 28%);
  }
  dialog::backdrop { background: rgb(var(--scrim-rgb) / 68%); }
  .surface { display: flex; flex-direction: column; max-height: calc(100dvh - 44px); font-size: 13px; }
  header { display: flex; align-items: flex-start; justify-content: space-between; gap: 12px; padding: 21px 16px 18px 24px; border-bottom: 1px solid var(--border); }
  header > div { min-width: 0; }
  header button { border: 0; background: none; color: var(--secondary); display: grid; place-items: center; width: 44px; height: 44px; flex-shrink: 0; }
  header button:hover:enabled { color: var(--text); background: var(--raised); }
  h2 { font-size: 20px; letter-spacing: -.025em; font-weight: 630; margin: 0; }
  p { color: var(--secondary); line-height: 1.5; margin: 4px 0 0; overflow: hidden; display: -webkit-box; line-clamp: 2; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow-wrap: anywhere; }
  .content { min-height: 0; padding: 18px 24px 24px; overflow-y: auto; overscroll-behavior: contain; scroll-padding-block: 14px; }
  .content :global(button), .content :global(input:not([type=checkbox])), .content :global(select) { min-height: 44px; }
  @media (max-width: 530px) {
    dialog { width: calc(100vw - 16px); }
    .surface { max-height: calc(100dvh - 20px); }
    header, .content { padding: 16px; }
  }
  @media (max-height: 490px) { header { padding-block: 8px; } header p { display: none; } }
</style>
