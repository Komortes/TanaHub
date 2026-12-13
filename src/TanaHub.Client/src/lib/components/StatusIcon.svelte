<script lang="ts">
  import { Ban, BookOpen, Bookmark, Check, Pause, Play, Repeat2 } from '@lucide/svelte';
  import type { MediaType, Status } from '../types';

  let { status, type, size = 16 }: { status: Status; type: MediaType; size?: number } = $props();
</script>

{#if status === 'Watching'}
  {#if type === 'Manga'}<BookOpen {size} strokeWidth={2.2} />
  {:else}<Play size={size - 2} fill="currentColor" />{/if}
{:else if status === 'Planning'}<Bookmark {size} fill="currentColor" />
{:else if status === 'Completed'}<Check {size} strokeWidth={2.8} />
{:else if status === 'Paused'}<Pause size={size - 1} fill="currentColor" />
{:else if status === 'Dropped'}<Ban {size} strokeWidth={2.3} />
{:else}<Repeat2 {size} strokeWidth={2.3} />{/if}
