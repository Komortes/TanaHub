<script lang="ts">
  import type { MediaType } from '../types';

  let { type = $bindable(), genre = $bindable(), preset = $bindable(), sort = $bindable(), mangaDexSort = $bindable(), mangaDexPreferred, mangaDex }: {
    type: MediaType | ''; genre: string; preset: string; sort: string; mangaDexSort: string;
    mangaDexPreferred: boolean; mangaDex: boolean;
  } = $props();

  // The catalog uses AniList's genre_in filter, which does not accept tags such as Isekai.
  const genres = ['Action', 'Adventure', 'Comedy', 'Drama', 'Fantasy', 'Horror', 'Mahou Shoujo', 'Mecha', 'Music',
    'Mystery', 'Psychological', 'Romance', 'Sci-Fi', 'Slice of Life', 'Sports', 'Supernatural', 'Thriller'];
  const scopes = $derived([
    ...(type === 'Anime' ? ['This year'] : []),
    'Upcoming',
    ...(mangaDexPreferred ? [] : ['Manhwa']),
  ]);
  const sortNames = { Popularity: 'Popular', Trending: 'Trending', Score: 'Top rated', Newest: 'Newest' };
  const selected = $derived(preset || sortNames[sort as keyof typeof sortNames]);

  function choose(name: string) {
    if (!name) { preset = ''; return; }
    const order = Object.entries(sortNames).find(([, label]) => label === name);
    preset = order ? '' : name;
    sort = order?.[0] ?? (name === 'Upcoming' ? 'Newest' : 'Popularity');
    if (name === 'Manhwa') type = 'Manga';
  }
</script>

{#if mangaDex}
  <span class="source-note">Manga only</span>
  <label><span>Sort</span>
    <select aria-label="Sort catalog" bind:value={mangaDexSort}>
      <option value="Popularity">Most followed</option>
      <option value="Score">Top rated</option>
      <option value="Newest">Recently added</option>
    </select>
  </label>
{:else}
  <div class="browse-presets" role="group" aria-label="Discover collections">
    {#each ['Popular', 'Trending', 'Top rated', ...scopes] as name (name)}
      <button aria-pressed={selected === name} onclick={() => choose(name)}>{name}</button>
    {/each}
  </div>
  <select class="collection-select" aria-label="Discover collection" value={preset} onchange={(event) => choose(event.currentTarget.value)}>
    <option value="">All titles</option>
    {#each scopes as name (name)}<option>{name}</option>{/each}
  </select>
  <select class="genre-filter" aria-label="Filter catalog genre" bind:value={genre}>
    <option value="">All genres</option>
    {#each genres as value}<option>{value}</option>{/each}
  </select>
  <label><span>Sort</span>
    <select aria-label="Sort catalog" bind:value={sort}>
      <option value="Popularity">Popularity</option><option value="Trending">Trending</option>
      <option value="Score">Top rated</option><option value="Newest">Newest</option>
    </select>
  </label>
{/if}

<style>
  .browse-presets, label { display: flex; align-items: center; }
  .browse-presets { gap: 2px; margin-right: auto; }
  button { min-width: 44px; min-height: 44px; padding: 10px; color: var(--secondary); background: transparent; border: 0; border-radius: 0; border-bottom: 2px solid transparent; white-space: nowrap; }
  button[aria-pressed='true'] { border-bottom-color: var(--bookmark); color: var(--text); }
  button:hover, button:active { background: var(--raised); color: var(--text); }
  label, .source-note { gap: 10px; color: var(--secondary); font-size: 13px; }
  .source-note { line-height: 1.45; }
  select:not([multiple]) { min-width: 0; min-height: 44px; padding: 8px 34px 8px 11px; }
  .collection-select { display: none; }
  @container collection (max-width: 830px) {
    .browse-presets { display: none; }
    .collection-select { display: block; margin-right: auto; }
  }
  @container collection (max-width: 520px) {
    label span { display: none; }
    .collection-select, .genre-filter { flex: 1 1 0; min-width: 0; }
    label { flex: 0 0 118px; min-width: 0; }
    label select { width: 100%; }
    .source-note + label { flex: 0 0 146px; }
  }
  @container collection (max-width: 410px) {
    .collection-select { flex-basis: 100%; }
  }
</style>
