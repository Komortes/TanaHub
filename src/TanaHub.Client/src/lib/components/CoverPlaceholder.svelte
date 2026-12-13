<script lang="ts">
  import { BookOpen } from '@lucide/svelte';

  let { title }: { title: string } = $props();
  // Give a title the same book cover on every screen, even when offline.
  const cloth = ['#ba8851', '#638e83', '#aa756e', '#687ea3', '#97839a', '#8e985e'];
  const tone = $derived.by(() => {
    let hash = 0;
    for (const character of title) hash = (hash * 31 + character.codePointAt(0)!) >>> 0;
    return cloth[hash % cloth.length];
  });
  const initial = $derived(title.match(/[\p{L}\p{N}]\p{M}*/u)?.[0].toUpperCase());
</script>

<span class="cover-placeholder" role="img" aria-label={`Cover unavailable for ${title}`} title="Cover unavailable" style:--cloth={tone}>
  {#if initial}<bdi>{initial}</bdi>{:else}<BookOpen size={24} strokeWidth={1.25} />{/if}
</span>

<style>
  .cover-placeholder {
    display: grid; place-items: center; position: relative; width: 100%; height: 100%;
    container-type: inline-size; padding-left: 6%; overflow: hidden;
    background: color-mix(in srgb, var(--cloth) 34%, var(--raised));
    color: var(--text);
  }
  .cover-placeholder::before {
    content: ''; position: absolute; inset: 0 auto 0 0; width: 6%;
    background: rgb(0 0 0 / 14%); border-right: 1px solid rgb(255 255 255 / 13%);
  }
  .cover-placeholder::after {
    content: ''; position: absolute; top: 0; right: 14%; width: 10%; height: 16%;
    background: var(--bookmark); clip-path: polygon(0 0, 100% 0, 100% 100%, 50% 80%, 0 100%);
  }
  bdi { font: 400 48cqi/1.2 Georgia, 'Times New Roman', serif; }
</style>
