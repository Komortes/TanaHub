<script lang="ts">
  import { tick, untrack } from 'svelte';
  import { ArrowUpRight, CircleHelp, Plug, ShieldCheck } from '@lucide/svelte';
  import { openExternal } from '../native';
  import { failure, reading, type Auth, type Server, type ServerKind } from '../reading';

  let { existing, publicFirst = false, onSaved, onCancel, onBusy }: {
    existing?: Server; publicFirst?: boolean; onSaved: (server: Server) => void; onCancel: () => void; onBusy?: (value: boolean) => void;
  } = $props();
  const initial = untrack(() => existing);
  const hintId = $props.id();
  let kind = $state<ServerKind>(initial?.kind ?? untrack(() => publicFirst ? 'MangaDex' : 'Suwayomi'));
  let name = $state(initial?.name ?? '');
  let address = $state(initial?.address ?? '');
  let auth = $state<Auth>(initial?.authentication ?? 'None');
  let username = $state('');
  let password = $state('');
  let key = $state('');
  let allowed = $state(false);
  let busy = $state(false);
  let error = $state('');
  let alert = $state<HTMLParagraphElement>();
  const publicSource = $derived(kind === 'MangaDex');
  const komga = $derived(kind === 'Komga');
  const insecure = $derived(/^http:\/\/(?!localhost(?=[:/]|$)|127\.|\[::1\])/i.test(address.trim()));
  const repo = $derived(/\.json(?:$|[?#])/i.test(address.trim()));
  const setupUrl = $derived(komga ? 'https://komga.org/docs/category/official-methods/'
    : 'https://github.com/Suwayomi/Suwayomi-Server#downloading-and-running-the-app');

  async function setup() {
    try { await openExternal(setupUrl); }
    catch { error = 'Could not open the setup guide. Check your default browser.'; }
  }

  function clearCredentials() {
    username = ''; password = ''; key = ''; error = '';
  }
  function changeKind(value: ServerKind) {
    if (busy || initial || kind === value) return;
    kind = value;
    address = ''; auth = value === 'Komga' ? 'ApiKey' : 'None'; allowed = false;
    clearCredentials();
  }
  async function connect(event: SubmitEvent) {
    event.preventDefault();
    if (busy || repo) return;
    busy = true; error = ''; onBusy?.(true);
    try {
      const server = await reading.connect({
        kind, name: name.trim(), address: publicSource ? 'https://api.mangadex.org' : address.trim(), allowInsecureLan: insecure && allowed,
        ...(auth === 'Basic' ? { username: username.trim(), password } : auth === 'ApiKey' ? { apiKey: key.trim() } : {}),
      });
      clearCredentials();
      onSaved(server);
    } catch (reason) {
      error = failure(reason);
      await tick();
      alert?.focus();
    } finally { busy = false; onBusy?.(false); }
  }
</script>

<form onsubmit={connect} aria-label={initial ? 'Reconnect reading server' : 'Add reading source'}>
  <fieldset disabled={busy}>
    {#if !initial}
      <div class="kinds" role="group" aria-label="Reading source">
        {#each ['MangaDex', 'Suwayomi', 'Komga'] as value}
          <button type="button" aria-pressed={kind === value} onclick={() => changeKind(value as ServerKind)}>
            <strong>{value}</strong><small>{value === 'MangaDex' ? 'Read on the website' : value === 'Komga' ? 'Your comics library' : 'Multiple manga sources'}</small>
          </button>
        {/each}
      </div>
    {/if}
    {#if publicSource}
      <p class="note"><ShieldCheck size={16} /><span>No server or login needed. Search by title or paste a MangaDex link, then choose a translation. Chapters open on MangaDex in your browser.</span></p>
    {:else}
      <div class="fields">
        <label>Server URL
          <input bind:value={address} type="url" required maxlength="1024" readonly={!!initial}
            aria-describedby={hintId} spellcheck="false" autocomplete="off" placeholder={komga ? 'http://localhost:25600' : 'http://localhost:4567'}
            oninput={() => { allowed = false; clearCredentials(); }} />
        </label>
        <label>Display name (optional)<input bind:value={name} maxlength="80" placeholder={komga ? 'My comics' : 'My manga'} /></label>
      </div>
      <p id={hintId} class:problem={repo}>
        {#if repo}This looks like a repository link. Add compatible repositories in Suwayomi’s extension settings. Enter the running server URL here.
        {:else if komga}Connect a running Komga server. Your account needs access to its libraries and permission to stream pages.
        {:else}Enter your running Suwayomi server’s address. Manage extensions and source languages in Suwayomi.{/if}
      </p>
      <div class="fields">
        <label>Authentication
          <select bind:value={auth} onchange={clearCredentials}>
            <option value="None">None</option><option value="Basic">Username and password (Basic)</option>
            {#if komga}<option value="ApiKey">API key</option>{/if}
          </select>
        </label>
        {#if auth === 'Basic'}
          <label>{komga ? 'Email' : 'Username'}<input bind:value={username} required maxlength="256" autocomplete="off" /></label>
          <label>Password<input type="password" bind:value={password} required maxlength="1024" autocomplete="new-password" /></label>
        {:else if auth === 'ApiKey'}
          <label>Komga API key<input type="password" required bind:value={key} maxlength="1024" autocomplete="new-password" /></label>
        {/if}
      </div>
      {#if insecure}
        <label class="warning"><input type="checkbox" required bind:checked={allowed} />
          <span>I trust this private network. HTTP exposes credentials and reading activity on the network. Use HTTPS for remote servers.</span>
        </label>
      {/if}
      <p class="note"><ShieldCheck size={16} /><span>Credentials are encrypted on this device. The server and selected source can see searches and reading requests.</span></p>
    {/if}
    {#if error}<p class="problem" role="alert" bind:this={alert} tabindex="-1">{error}</p>{/if}
    <div class="actions">
      <button class="primary-button" disabled={repo} type="submit"><Plug size={16} />{publicSource ? 'Use MangaDex' : busy ? 'Checking server…' : initial ? 'Reconnect' : 'Connect server'}</button>
      <button type="button" class="ghost-button" onclick={onCancel}>Cancel</button>
    </div>
    {#if !initial && !publicSource}
      <details>
        <summary><CircleHelp size={15} />Which link should I use?</summary>
        <p>Use the address that opens the server in your browser, including its port and any path prefix. Use localhost on this computer or a private IP on your network. Only connect servers you trust.</p>
        <p>{#if !komga}Use Basic or no authentication. Form login is unsupported. {/if}Reconnecting the same address replaces credentials and keeps bookmarks.</p>
        <button type="button" class="guide" title={setupUrl} onclick={setup}>{kind} setup guide<ArrowUpRight size={15} /></button>
      </details>
    {/if}
  </fieldset>
</form>

<style>
  form { margin-top: 16px; }
  fieldset { display: grid; gap: 14px; padding: 0; margin: 0; min-width: 0; border: 0; }
  .kinds, .fields { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 208px), 1fr)); gap: 12px; }
  .kinds { grid-template-columns: repeat(3,minmax(0,1fr)); gap: 8px; }
  @media (max-width: 555px) {
    .kinds { grid-template-columns: 1fr; }
    .kinds button { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 10px; }
    .kinds button small { margin: 0; }
  }
  .kinds button { padding: 12px; text-align: left; background: transparent; color: var(--text); border: 1px solid var(--border-lit); }
  .kinds button:hover, .kinds button[aria-pressed=true] { border-color: var(--bookmark); background: var(--bookmark-wash); }
  .kinds button[aria-pressed=true] strong { color: var(--bookmark-bright); }
  small { margin-top: 4px; display: block; font-size: 12px; color: var(--secondary); line-height: 1.4; }
  label, p, summary { min-width: 0; font-size: 12px; color: var(--secondary); line-height: 1.55; }
  label { display: flex; flex-direction: column; gap: 5px; }
  p { margin: 0; overflow-wrap: anywhere; }
  input:not([type=checkbox]), select { width: 100%; min-width: 0; min-height: 44px; background-color: var(--ink); }
  .warning, .note { display: flex; flex-direction: row; align-items: flex-start; gap: 8px; }
  .warning { color: var(--amber); cursor: pointer; }
  .warning input { accent-color: var(--bookmark); }
  .note :global(svg) { flex-shrink: 0; margin-top: 2px; color: var(--green); }
  .problem { color: var(--red); }
  .actions { display: flex; flex-wrap: wrap; gap: 8px; }
  .actions button { min-height: 44px; }
  summary, .guide { display: flex; align-items: center; gap: 6px; cursor: pointer; color: var(--bookmark-bright); min-height: 44px; }
  .guide { padding: 0; border: 0; background: none; font-size: 12px; }
  .guide:hover { text-decoration: underline; text-underline-offset: 3px; }
  details p { margin-top: 6px; }
</style>
