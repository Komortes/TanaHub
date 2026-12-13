<script lang="ts">
  import { onDestroy, tick } from 'svelte';
  import { BookOpen, FolderOpen } from '@lucide/svelte';
  import { failure, reading, type LocalBook } from '../reading';
  import { defaultView } from './layout';
  import ContentDialog from './ContentDialog.svelte';
  import Reader from './Reader.svelte';

  let book = $state<LocalBook>();
  let view = $state(defaultView());
  let busy = $state(false);
  let error = $state('');
  let button: HTMLButtonElement;
  let disposed = false;
  onDestroy(() => { disposed = true; });

  async function choose() {
    if (busy) return;
    busy = true;
    error = '';
    try {
      const selected = await reading.chooseComic();
      if (!selected) return;
      if (disposed || button.closest('[hidden], [inert]')) {
        void reading.close(selected.session.ticket).catch(() => {});
        return;
      }
      view = selected.bookmark?.view ?? defaultView();
      book = selected;
    } catch (reason) { error = failure(reason); }
    finally {
      busy = false;
      if (!book && !error) await close();
    }
  }

  async function close() {
    book = undefined;
    error = '';
    await tick();
    if (!disposed) button.focus({ preventScroll: true });
  }
</script>

<button class="open-comic" bind:this={button} disabled={busy} aria-haspopup="dialog"
  title="Read a CBZ file on this computer" onclick={choose}>
  <FolderOpen size={16} />{busy ? 'Opening…' : 'Open CBZ'}
</button>

{#if book}
  <Reader source={{ kind: 'file', book }} bind:view onClose={close} />
{:else if error}
  <ContentDialog title="Open comic" subtitle="Local CBZ file" onClose={close}>
    <p role="alert">{error}</p>
    <button class="ghost-button" onclick={choose}><BookOpen size={16} />Choose another file</button>
  </ContentDialog>
{/if}

<style>
  .open-comic { display: inline-flex; gap: 6px; align-items: center; justify-content: center; padding: 8px; min-height: 44px;
    border: 0; background: transparent; color: var(--bookmark-bright); font-size: 13px; white-space: nowrap; }
  .open-comic:hover:enabled { color: var(--text); background: var(--raised); }
  p { color: var(--secondary); line-height: 1.6; margin: 0 0 18px; }
  @container collection (max-width: 440px) { .open-comic { margin-left: auto; } }
</style>
