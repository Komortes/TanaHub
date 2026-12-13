<script lang="ts">
  import { tick, untrack } from 'svelte';
  import { ArrowLeft, ArrowRight, BookOpen, Plus, Search } from '@lucide/svelte';
  import { reading, describe, failure, type Chapters, type Match, type Server } from '../reading';
  import type { Media } from '../types';
  import { restoreActionFocus } from '../focus';

  let { media, servers, selected, onLink, onAdd, onBack, onBusy }: {
    media: Media; servers: Server[]; selected: string;
    onLink: (chapters: Chapters) => void; onAdd: () => void; onBack?: () => void; onBusy: (busy: boolean) => void;
  } = $props();

  let serverId = $state(untrack(() => selected || servers[0].id));
  const server = $derived(servers.find(item => item.id === serverId) ?? servers[0]);
  const web = $derived(server.kind === 'MangaDex');
  const languageNames = new Intl.DisplayNames(['en'], { type: 'language' });
  let chosen = $state<Match>();
  let translation = $state('');
  function languageLabel(code: string) {
    try { return (languageNames.of(code) ?? code) + ' · ' + code.toUpperCase(); }
    catch { return code.toUpperCase(); }
  }
  function defaultQuery() {
    return web && /^mangadex:[a-f0-9-]{36}$/i.test(media.id)
      ? 'https://mangadex.org/title/' + media.id.slice(9) : media.title.slice(0, 300);
  }
  const languages = $derived([...new Set(server.sources.map(item => item.language).filter((lang): lang is string => !!lang))].sort());
  let language = $state('');
  const sources = $derived(server.sources.filter(item => !language || item.language === language));
  let sourceId = $state('');
  const source = $derived(sources.find(item => item.id === sourceId) ?? sources[0]);
  let query = $state(untrack(defaultQuery));
  const alternatives = $derived([...new Set([media.title, media.romaji, media.nativeTitle].filter((t): t is string => !!t))]);
  let matches = $state<Match[] | null>(null);
  let page = $state(0);
  let hasMore = $state(false);
  let pending = $state('');
  let error = $state('');
  let results = $state<HTMLDivElement>();
  let heading: HTMLHeadingElement;
  let input = $state<HTMLInputElement>();

  function reset() {
    matches = null; page = 0; hasMore = false; error = ''; chosen = undefined; translation = '';
  }
  async function search(more = false) {
    if (!source || pending || !query.trim()) return;
    const focus = document.activeElement;
    const next = more ? page + 1 : 1;
    const before = more && matches ? matches.length : 0;
    pending = 'search'; error = ''; chosen = undefined; translation = '';
    try {
      const result = await reading.search(server.id, source.id, query.trim(), next);
      const items = more && matches ? [...matches, ...result.items] : result.items;
      matches = [...new Map(items.map(item => [item.id, item])).values()];
      hasMore = result.hasNextPage && matches.length > before;
      page = next;
    } catch (reason) { error = failure(reason); }
    finally {
      pending = '';
      await tick();
      if (document.activeElement === focus || document.activeElement === document.body) {
        const first = results?.querySelectorAll('button.match')[before] as HTMLButtonElement | undefined;
        (first ?? results ?? heading)?.focus();
      }
    }
  }

  async function select(match: Match, confirm = false) {
    if (!source || pending) return;
    if (web && !confirm) {
      if (chosen?.id === match.id) { chosen = undefined; return; }
      chosen = match;
      const available = match.translations ?? [];
      translation = [navigator.language.toLowerCase(), navigator.language.split('-')[0], 'en']
        .find(code => available.includes(code)) ?? available[0] ?? '';
      await tick();
      results?.querySelector<HTMLElement>('.translation select, .translation p')?.focus();
      return;
    }
    const focus = document.activeElement;
    error = ''; pending = 'link:' + match.id; onBusy(true);
    try { onLink(await reading.link(media.id, server.id, web ? translation : source.id, match)); }
    catch (reason) { error = failure(reason); }
    finally {
      pending = ''; onBusy(false);
      await tick();
      restoreActionFocus(focus, results);
    }
  }
</script>

<div class="finder">
  <header>
    {#if onBack}<button class="plain" onclick={onBack} disabled={!!pending}><ArrowLeft size={15} />Linked editions</button>{/if}
    <h3 bind:this={heading} tabindex="-1">Find an edition</h3>
    <button class="plain" onclick={onAdd} disabled={!!pending}><Plus size={15} />Add source</button>
  </header>
  <form onsubmit={event => { event.preventDefault(); void search(); }}>
    <fieldset disabled={!!pending}>
      <div class="fields">
        <label>Provider
          <select value={server.id} onchange={event => { serverId = event.currentTarget.value; sourceId = ''; language = ''; query = defaultQuery(); reset(); }}>
            {#each servers as item (item.id)}<option value={item.id}>{item.name}</option>{/each}
          </select>
        </label>
        {#if languages.length > 1}
          <label>Language
            <select bind:value={language} onchange={() => { sourceId = ''; reset(); }}>
              <option value="">All languages</option>
              {#each languages as lang}<option value={lang}>{lang.toUpperCase()}</option>{/each}
            </select>
          </label>
        {/if}
        {#if source && !web}
          <label>{server.kind === 'Komga' ? 'Library' : 'Source'}
            <select value={source.id} onchange={event => { sourceId = event.currentTarget.value; reset(); }}>
              {#each sources as item (item.id)}<option value={item.id}>{describe(item)}</option>{/each}
            </select>
          </label>
        {/if}
      </div>
      {#if source}
        <div class="query">
          <label>{web ? 'Title or MangaDex link' : 'Title'}<input type="search" bind:this={input} bind:value={query} maxlength="300" required oninput={reset} /></label>
          <button type="submit" class="primary-button" disabled={!query.trim()}><Search size={16} />{pending === 'search' ? 'Searching…' : 'Search'}</button>
        </div>
        {#if alternatives.length > 1}
          <div class="alternatives">
            {#each alternatives.filter(item => item !== query) as title}
              <button type="button" class="plain" onclick={() => { query = title.slice(0, 300); reset(); input?.focus(); }}>{title}</button>
            {/each}
          </div>
        {/if}
        <p>{#if web}Search on MangaDex, then choose a translation. Chapters open in your browser.{:else}Search sends this title to {server.name} and {source.name}. Choose a match to link it to this manga.{/if}</p>
      {:else}
        <p role="status">{server.kind === 'Komga' ? 'No accessible libraries. Check your account in Komga.' : 'No sources yet. Add one in Suwayomi.'} Then refresh this server in Settings.</p>
      {/if}
    </fieldset>
  </form>
  {#if error}<p class="problem" role="alert">{error}</p>{/if}
  {#if matches}
    <div bind:this={results} tabindex="-1" class="results">
      {#each matches as match (match.id)}
        <button class="match" onclick={() => select(match)} disabled={!!pending} aria-expanded={web ? chosen?.id === match.id : undefined}>
          <BookOpen size={18} />
          <span>
            <strong>{match.title}</strong>
            <small title={'Edition ID ' + match.id}>{[match.author, match.language?.toUpperCase(),
              '#' + (match.id.length > 12 ? match.id.slice(0, 8) + '…' : match.id)].filter(Boolean).join(' · ')}</small>
          </span>
          <span class="link">{web ? 'Translations' : pending === 'link:' + match.id ? 'Linking…' : 'Link edition'}<ArrowRight size={14} /></span>
        </button>
        {#if chosen?.id === match.id}
          <div class="translation">
            {#if match.translations?.length}
              <label>Translation
                <select bind:value={translation} disabled={!!pending}>
                  {#each match.translations as language (language)}
                    <option value={language}>{languageLabel(language)}</option>
                  {/each}
                </select>
              </label>
              <button class="primary-button" disabled={!translation || !!pending} onclick={() => select(match, true)}>{pending ? 'Linking…' : 'Link edition'}</button>
            {:else}<p tabindex="-1">No translations listed on MangaDex. Choose another edition.</p>{/if}
          </div>
        {/if}
      {:else}
        <p role="status">No matches. Try another spelling or source.</p>
      {/each}
      {#if hasMore}<button class="ghost-button" onclick={() => search(true)} disabled={!!pending}>More editions</button>{/if}
    </div>
  {/if}
</div>

<style>
  header, .query, .link, .plain, .alternatives { display: flex; align-items: center; flex-wrap: wrap; gap: 6px; }
  header { gap: 4px 14px; margin-bottom: 12px; }
  h3 { margin: 0 auto 0 0; font-size: 15px; font-weight: 600; }
  .plain { padding: 0; background: none; color: var(--bookmark-bright); font-size: 12px; border: 0; text-align: left; overflow-wrap: anywhere; }
  .plain:hover { text-decoration: underline; text-underline-offset: 4px; }
  fieldset { display: block; border: 0; padding: 0; margin: 0; min-width: 0; }
  .fields { display: grid; grid-template-columns: repeat(auto-fit,minmax(min(158px,100%),1fr)); gap: 12px; }
  .query { margin-top: 12px; align-items: flex-end; gap: 10px; }
  .query label { flex: 1 1 150px; }
  .translation { display: flex; flex-wrap: wrap; gap: 8px; align-items: flex-end; background: var(--raised); padding: 14px; border-radius: 8px; margin-bottom: 12px; }
  .translation label { flex: 1 1 160px; }
  .alternatives { gap: 0 14px; }
  label { display: grid; min-width: 0; gap: 6px; font-size: 12px; color: var(--secondary); }
  input, select { background-color: var(--ink); width: 100%; min-width: 0; }
  p, small { margin: 10px 0 0; color: var(--secondary); line-height: 1.55; font-size: 12px; overflow-wrap: anywhere; }
  small { display: block; margin-top: 4px; }
  .problem { color: var(--red); }
  .results { margin-top: 14px; }
  .match { display: grid; grid-template-columns: auto 1fr auto; width: 100%; text-align: left; gap: 12px; align-items: center; line-height: 1.45; color: var(--text); background: transparent; padding: 14px 6px; border: 0; border-top: 1px solid var(--border); border-radius: 0; }
  .match strong { font-size: 14px; font-weight: 600; overflow-wrap: anywhere; }
  .match:hover:enabled { background: var(--raised); }
  .match:focus-visible { outline-offset: -2px; }
  .match :global(svg), .link { color: var(--bookmark-bright); }
  .link { font-size: 12px; }
  @media (max-width: 470px) {
    .match { grid-template-columns: auto 1fr; gap: 6px 12px; }
    .link { grid-column: 2; }
  }
</style>
