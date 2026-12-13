<script lang="ts">
  import { onMount, tick } from 'svelte';
  import { BookOpen, Check, Plus, RefreshCw, Unplug } from '@lucide/svelte';
  import { reading, describe, failure, type Server } from '../reading';
  import ServerForm from './ServerForm.svelte';
  import { restoreActionFocus } from '../focus';

  let servers = $state<Server[]>([]);
  let pending = $state('load');
  let error = $state('');
  let message = $state('');
  let editing = $state<Server | 'new' | null>(null);
  let confirming = $state<Server | null>(null);
  let heading: HTMLHeadingElement;
  let section: HTMLElement;
  let add = $state<HTMLButtonElement>();
  let cancel = $state<HTMLButtonElement>();
  let returnTo = '';

  onMount(() => { void run('load', async () => { servers = (await reading.state()).servers; }); });

  async function run(id: string, operation: () => Promise<void>) {
    const focus = document.activeElement;
    pending = id; error = ''; message = '';
    try { await operation(); }
    catch (reason) { error = failure(reason); }
    finally {
      pending = '';
      await tick();
      restoreActionFocus(focus, heading);
    }
  }

  async function edit(event: MouseEvent, server: Server | 'new') {
    returnTo = (event.currentTarget as HTMLElement).getAttribute('aria-label') ?? '';
    editing = server; message = ''; error = '';
    await tick();
    section.querySelector<HTMLElement>('form input:not([readonly])')?.focus();
  }

  async function finish() {
    editing = null; confirming = null;
    await tick();
    const target = Array.from(section.querySelectorAll('button')).find(item => item.getAttribute('aria-label') === returnTo);
    (target ?? add)?.focus();
  }

  function saved(server: Server) {
    servers = [...servers.filter(item => item.id !== server.id), server];
    message = server.name + ' connected.';
    void finish();
  }

  async function confirm(event: MouseEvent, server: Server) {
    returnTo = (event.currentTarget as HTMLElement).getAttribute('aria-label') ?? '';
    message = ''; error = ''; confirming = server;
    await tick();
    cancel?.focus();
  }

  function refresh(server: Server) {
    void run(server.id, async () => {
      const updated = await reading.refresh(server.id);
      servers = servers.map(item => item.id === server.id ? updated : item);
      message = updated.name + ' refreshed.';
    });
  }

  function remove(server: Server) {
    void run('remove', async () => {
      await reading.disconnect(server.id);
      servers = servers.filter(item => item.id !== server.id);
      confirming = null;
      message = server.name + ' disconnected. Your library is unchanged.';
    });
  }
</script>

<section bind:this={section} aria-labelledby="reading-sources">
  <header>
    <div><h2 id="reading-sources" bind:this={heading} tabindex="-1"><BookOpen size={18} />Reading sources</h2>
      <p>Read here with Suwayomi or Komga, or open chapters on MangaDex. This is separate from your catalog.</p>
    </div>
    {#if !editing && !confirming}
      <button bind:this={add} class="ghost-button" onclick={event => edit(event, 'new')} disabled={!!pending}><Plus size={16} />Add source</button>
    {/if}
  </header>
  {#if editing}
    <ServerForm existing={editing === 'new' ? undefined : editing} onSaved={saved} onCancel={finish} />
  {:else}
    {#each servers as server (server.id)}
      <div class="server">
        <div class="identity">
          <strong>{server.name}</strong>
          {#if server.kind === 'MangaDex'}<p>Chapter links · Opens in your browser</p>
          {:else}
            <p>{server.kind} · {server.address}</p>
            {#if server.sources.length}
              <details><summary>{server.sources.length} {server.sources.length === 1 ? 'source' : 'sources'}</summary>
                <ul>{#each server.sources as source (source.id)}<li>{describe(source)}</li>{/each}</ul>
              </details>
            {:else}
              <p>{server.kind === 'Komga' ? 'No accessible libraries. Check access in Komga, then refresh.' : 'No sources yet. Add a source in Suwayomi, then refresh.'}</p>
            {/if}
          {/if}
        </div>
        {#if confirming?.id === server.id}
          <div class="confirm" role="group" aria-label="Confirm disconnect">
            <strong>Disconnect {server.name}?</strong>
            <p>This removes the connection, linked editions and page bookmarks from this device. Your library and the source stay intact.</p>
            <div class="actions">
              <button class="ghost-button" bind:this={cancel} onclick={finish} disabled={!!pending}>Cancel</button>
              <button class="danger-button" onclick={() => remove(server)} disabled={!!pending}>Disconnect source</button>
            </div>
          </div>
        {:else if !confirming}
          <div class="actions">
            {#if server.kind !== 'MangaDex'}
              <button class="plain" aria-label={'Refresh sources for ' + server.name} onclick={() => refresh(server)} disabled={!!pending}>
                <RefreshCw size={15} />{pending === server.id ? 'Checking…' : 'Refresh'}
              </button>
              <button class="plain" aria-label={'Reconnect ' + server.name} onclick={event => edit(event, server)} disabled={!!pending}>Reconnect</button>
            {/if}
            <button class="plain" aria-label={'Disconnect ' + server.name} onclick={event => confirm(event, server)} disabled={!!pending}><Unplug size={15} />Disconnect</button>
          </div>
        {/if}
      </div>
    {/each}
  {/if}
  {#if error}<p class="problem" role="alert">{error}</p>
  {:else if message}<p class="success" role="status"><Check size={16} />{message}</p>{/if}
</section>

<style>
  section { grid-column: 1 / -1; padding: 22px; background: var(--shell); border: 1px solid var(--border); border-radius: 12px; min-width: 0; }
  header, .server, .actions, h2, .success, button { display: flex; align-items: center; gap: 8px; }
  header, .server { justify-content: space-between; gap: 10px 24px; flex-wrap: wrap; }
  header > div, .identity { flex: 1 1 236px; min-width: 0; overflow-wrap: anywhere; }
  .server { border-top: 1px solid var(--border); margin-top: 16px; padding-top: 16px; font-size: 13px; }
  h2 { font-size: 16px; font-weight: 600; margin: 0; }
  p, details { font-size: 12px; line-height: 1.55; color: var(--secondary); margin: 6px 0 0; overflow-wrap: anywhere; }
  summary { cursor: pointer; color: var(--bookmark-bright); padding: 5px 0; }
  ul { max-height: 170px; overflow-y: auto; margin: 0; padding-left: 18px; }
  .actions { flex-wrap: wrap; gap: 2px 10px; }
  button { min-height: 44px; }
  .plain { background: none; border: 0; color: var(--secondary); padding: 0 4px; font-size: 12px; }
  .plain:hover:enabled { color: var(--bookmark-bright); }
  .confirm { width: 100%; padding: 16px; border-radius: 8px; background: var(--raised); overflow-wrap: anywhere; }
  .confirm .actions { margin-top: 12px; }
  .success, .problem { margin-top: 14px; color: var(--green); }
  .problem { color: var(--red); }
  @media (max-width: 760px) { section { padding: 18px; } }
</style>
