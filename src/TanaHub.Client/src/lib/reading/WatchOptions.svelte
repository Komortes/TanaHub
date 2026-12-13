<script lang="ts">
  import { ArrowUpRight, CirclePlay, Play } from '@lucide/svelte';
  import { tick } from 'svelte';
  import { openExternal } from '../native';
  import { reading, failure, type WatchLink, type WatchOptions } from '../reading';
  import ContentDialog from './ContentDialog.svelte';

  let { mediaId, title }: { mediaId: string; title: string } = $props();
  let open = $state(false);
  let busy = $state(false);
  let error = $state('');
  let launchError = $state('');
  let options = $state<WatchOptions>();
  let filter = $state('');
  let count = $state(60);
  let trigger: HTMLButtonElement;
  const episodes = $derived((options?.episodes ?? []).filter(item =>
    (item.title + ' ' + item.site).toLocaleLowerCase().includes(filter.trim().toLocaleLowerCase())));

  async function load() {
    open = true;
    if (busy || options) return;
    busy = true; error = '';
    try { options = await reading.watch(mediaId); }
    catch (reason) { error = failure(reason); }
    finally { busy = false; }
  }

  async function launch(link: WatchLink) {
    launchError = '';
    try { await openExternal(link.url); }
    catch { launchError = 'Could not open this link. Check your default browser.'; }
  }

  async function close() {
    open = false; launchError = ''; filter = ''; count = 60;
    await tick();
    trigger?.focus({ preventScroll: true });
  }
</script>

<button class="ghost-button watch" bind:this={trigger} onclick={load} aria-haspopup="dialog">
  <CirclePlay size={16} />Where to watch
</button>
{#if open}
  <ContentDialog title="Where to watch" subtitle={title} onClose={close}>
    {#if busy}
      <p role="status">Looking up streaming links on AniList…</p>
    {:else if error}
      <p role="alert">{error}</p><button class="ghost-button" onclick={load}>Try again</button>
    {:else if options}
      {#if !options.episodes.length && !options.services.length}
        <p role="status">AniList has no streaming links for this title yet.</p>
      {:else}
        <p class="note">Links from AniList open in your browser. Availability depends on your region and subscription. Opening a link leaves your progress unchanged.</p>
        {#if launchError}<p role="alert">{launchError}</p>{/if}
        {#if options.services.length}
          <div class="services">
            {#each options.services as link (link.url)}
              <button class="ghost-button" title={new URL(link.url).hostname} onclick={() => launch(link)}>{link.site}<ArrowUpRight size={14} /></button>
            {/each}
          </div>
        {/if}
        {#if options.episodes.length}
          <div class="heading">
            <h3>Episodes <span>{episodes.length}</span></h3>
            <input type="search" aria-label="Filter episodes" placeholder="Find an episode" bind:value={filter} oninput={() => count = 60} />
          </div>
          {#each episodes.slice(0, count) as link (link.url)}
            <button class="episode" onclick={() => launch(link)} title={new URL(link.url).hostname}>
              <Play size={15} /><span>{link.title}</span><small>{link.site}</small><ArrowUpRight size={16} />
            </button>
          {:else}
            <p role="status">No matching episodes.</p><button class="ghost-button" onclick={() => filter = ''}>Clear filter</button>
          {/each}
          {#if episodes.length > count}<button class="ghost-button" onclick={() => count += 60}>Show more episodes</button>{/if}
        {/if}
      {/if}
    {/if}
  </ContentDialog>
{/if}

<style>
  .watch { min-height: 44px; }
  p { color: var(--secondary); line-height: 1.6; margin: 0 0 12px; }
  .note { font-size: 12px; }
  [role=alert] { color: var(--red); }
  .services, .heading { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; }
  .services button { overflow-wrap: anywhere; min-width: 0; }
  .heading { margin: 18px 0 10px; justify-content: space-between; gap: 10px; }
  h3 { font-size: 15px; font-weight: 600; margin: 0; }
  h3 span { color: var(--secondary); font-weight: 400; font-size: 13px; margin-left: 4px; }
  input { width: min(100%, 220px); background-color: var(--ink); }
  .episode { width: 100%; padding: 12px 6px; border-radius: 0; display: grid; grid-template-columns: auto 1fr auto auto; text-align: left; align-items: center; gap: 10px; line-height: 1.5; background: transparent; color: var(--text); border: 0; border-top: 1px solid var(--border); }
  .episode span, small { overflow-wrap: anywhere; }
  .episode small { color: var(--secondary); font-size: 12px; max-width: 115px; }
  .episode :global(svg), .services :global(svg) { color: var(--bookmark); }
  .episode:hover { background: var(--raised); }
  .episode:focus-visible { outline-offset: -2px; }
  @media (max-width: 510px) {
    .episode { grid-template-columns: auto 1fr auto; gap: 2px 10px; }
    .episode small { grid-column: 2; }
    .episode :global(svg:last-child) { grid-row: 1 / 3; grid-column: 3; }
    input { width: 100%; }
  }
</style>
