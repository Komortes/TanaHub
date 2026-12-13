import { test, expect } from './fixtures';

const title = "Frieren: Beyond Journey's End";

test('a native title can reach the saved entry without an online search', async ({ page, library }) => {
  await page.goto('/#library');
  const search = page.getByRole('searchbox');
  await search.fill('葬送のフリーレン');
  await search.press('Enter');
  await expect(page.getByRole('button', { name: `Open ${title}`, exact: true })).toBeFocused();
  await expect(page.getByRole('article')).toHaveCount(1);
  expect(library.requests.some(request => request.method === 'catalog.search')).toBe(false);
});

test('a translated match explains the result across layouts and edits without changing the saved title', async ({ page, library }) => {
  const translation = 'Фрирен, провожающая в последний путь';
  const entry = library.entries.get('anilist:154587')!;
  const other = library.entries.get('anilist:101922')!;
  library.override = async request => {
    if (request.method !== 'library.list' || request.params.search !== 'Фрирен') return undefined;
    const items = [{ ...entry, matchedTitle: translation }, { ...other, media: { ...other.media, title: 'Фрирен' } }];
    return { items, totalCount: items.length, hasNextPage: false, page: 1, pageSize: 48 };
  };
  await page.setViewportSize({ width: 320, height: 800 });
  await page.goto('/#library');
  await page.getByRole('searchbox').fill('Фрирен');
  const card = page.getByRole('article', { name: title, exact: true });
  const caption = card.getByText(translation, { exact: true });
  await expect(caption).toBeVisible();
  await expect(caption).toHaveAttribute('title', translation);
  await expect(card.getByRole('button', { name: `Open ${title}`, exact: true })).toHaveAccessibleDescription(translation);
  const plus = card.getByRole('button', { name: `Add episode to ${title}`, exact: true });
  const second = page.getByRole('button', { name: 'Add episode to Фрирен', exact: true });
  expect((await plus.boundingBox())!.y).toBeCloseTo((await second.boundingBox())!.y);
  await plus.press('Enter');
  await expect(card).toContainText('EP 4');
  await expect(caption).toBeVisible();
  await page.getByRole('button', { name: 'List view', exact: true }).click();
  await expect(caption).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(320);
  await page.getByRole('button', { name: 'Clear search', exact: true }).click();
  await expect(card).toContainText('EP 4');
  await expect(caption).toHaveCount(0);
});

test('a filtered library miss can widen the local search without sharing the query', async ({ page, library }) => {
  await page.goto('/#library');
  await page.getByRole('button', { name: 'Anime', exact: true }).click();
  await page.getByRole('button', { name: 'Planning', exact: true }).click();
  const search = page.getByRole('searchbox');
  await search.fill('Berserk');
  await search.press('Enter');
  const widen = page.getByRole('button', { name: 'Search all saved titles' });
  await expect(widen).toBeFocused();
  await widen.press('Enter');
  await expect(page.getByRole('button', { name: 'Open Berserk', exact: true })).toBeVisible();
  await expect(search).toHaveValue('Berserk');
  await expect(search).toBeFocused();
  await expect(page.getByRole('button', { name: 'All', exact: true })).toHaveAttribute('aria-pressed', 'true');
  await expect(page.getByRole('button', { name: 'All titles', exact: true })).toHaveAttribute('aria-pressed', 'true');
  expect(library.requests.some(r => r.method === 'catalog.search')).toBe(false);
});

test('a catalog miss can retain the title and remove type, genre and collection constraints', async ({ page, library }) => {
  await page.goto('/#discover');
  await page.getByRole('button', { name: 'Upcoming', exact: true }).click();
  await page.getByLabel('Filter catalog genre').selectOption('Horror');
  const search = page.getByRole('searchbox');
  await search.fill('Dandadan');
  await page.getByRole('button', { name: 'Search all titles', exact: true }).click();
  await expect(search).toBeFocused();
  await expect(search).toHaveValue('Dandadan');
  await expect(page.getByRole('button', { name: 'Add Dandadan to library' })).toBeVisible();
  const query = library.requests.filter(r => r.method === 'catalog.search').at(-1)!.params;
  expect(query.type).toBeUndefined();
  expect(query.genres).toEqual([]);
  expect(query.releaseStatus).toBeUndefined();
});

test('Discover names the alternate source before sending a query across catalogs', async ({ page, library }) => {
  library.settings.preferredSyncSource = 'MangaDex';
  await page.goto('/#discover');
  await page.getByRole('searchbox').fill('Dandadan');
  const alternate = page.getByRole('button', { name: 'Search manga on MangaDex' });
  await expect(alternate).toBeVisible();
  expect(library.requests.filter(r => r.method === 'catalog.search' && r.params.search).map(r => r.params.type)).toEqual(['Anime']);
  await alternate.click();
  await expect(page.getByRole('button', { name: 'Catalog settings, using MangaDex' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Add Dandadan to library' })).toBeVisible();
  await page.getByRole('searchbox').fill('Odd Taxi');
  await page.getByRole('button', { name: 'Search anime on AniList' }).click();
  await expect(page.getByRole('button', { name: 'Add Odd Taxi to library' })).toBeVisible();
  expect(library.requests.some(r => r.method === 'settings.save')).toBe(false);
});

test('a local miss can search Discover explicitly with the current media type and no stale catalog filters', async ({ page, library }) => {
  await page.goto('/#discover');
  await page.getByRole('button', { name: 'Upcoming', exact: true }).click();
  await page.getByLabel('Filter catalog genre').selectOption('Horror');
  await page.getByRole('button', { name: 'My library', exact: true }).click();
  await page.getByRole('button', { name: 'Manga', exact: true }).click();
  const search = page.getByRole('searchbox', { name: 'Search your library' });
  await search.fill('  Dandadan  ');
  await expect(page.getByRole('heading', { name: 'No matching titles' })).toBeVisible();
  expect(library.requests.some(r => r.method === 'catalog.search' && r.params.search)).toBe(false);
  await expect(page.locator('.empty-state')).toContainText('AniList');
  await page.getByRole('button', { name: 'Search in Discover' }).press('Enter');
  await expect(page).toHaveURL(/#discover$/);
  await expect(page.getByRole('searchbox')).toHaveValue('Dandadan');
  await expect(page.getByRole('button', { name: 'Add Dandadan to library' })).toBeVisible();
  const queries = library.requests.filter(r => r.method === 'catalog.search' && r.params.search);
  expect(queries).toHaveLength(1);
  expect(queries[0].params).toMatchObject({ type: 'Manga', search: 'Dandadan', genres: [], page: 1 });
  expect(queries[0].params.releaseStatus).toBeUndefined();
  await page.getByRole('button', { name: 'Add Dandadan to library' }).click();
  await expect(page.getByRole('button', { name: 'Add chapter to Dandadan' })).toBeEnabled();
  await page.goBack();
  await expect(search).toHaveValue('  Dandadan  ');
  await expect(page.getByRole('button', { name: 'Open Dandadan' })).toBeVisible();
});

test('collapsed organization filters can be removed separately without changing search, type or the other filter', async ({ page, library }) => {
  const tag = 'Любимые'.repeat(12);
  Object.assign(library.entries.get('anilist:154587')!, { tags: [tag], customLists: ['Weekend'] });
  await page.setViewportSize({ width: 320, height: 800 });
  await page.goto('/');
  await page.getByRole('button', { name: 'Anime', exact: true }).click();
  await page.getByRole('searchbox').fill('Frieren');
  const filters = page.getByRole('button', { name: /^Filters and display/ });
  await filters.click();
  await page.getByLabel('Filter by tag').selectOption(tag);
  await page.getByLabel('Filter by custom list').selectOption('Weekend');
  await filters.click();
  const removeTag = page.getByRole('button', { name: 'Remove tag filter ' + tag });
  const removeList = page.getByRole('button', { name: 'Remove list filter Weekend' });
  await expect(removeTag).toBeVisible();
  await expect(removeList).toBeVisible();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(320);
  await removeTag.press('Enter');
  await expect(removeTag).toHaveCount(0);
  await expect(removeList).toBeVisible();
  await expect(page.getByRole('article')).toHaveCount(1);
  const query = library.requests.filter(r => r.method === 'library.list').at(-1)!.params;
  expect(query).toMatchObject({ search: 'Frieren', type: 'Anime', customList: 'Weekend' });
  expect(query.tag).toBeUndefined();
  await removeList.click();
  await expect(filters).toBeFocused();
  await expect(page.getByRole('searchbox')).toHaveValue('Frieren');
});

for (const route of ['library', 'discover']) {
  test(route + ' keyboard search reaches results after the debounce, clears with Escape and respects dialogs', async ({ page, library }) => {
    await page.goto('/#' + route);
    const first = page.getByRole('button', { name: 'Open ' + title, exact: true });
    const search = page.getByRole('searchbox');
    await first.focus();
    await page.keyboard.press('Control+k');
    await expect(search).toBeFocused();
    await search.fill('Frieren');
    await search.press('Enter');
    await expect(first).toBeFocused();
    await page.getByRole('button', { name: 'Rate ' + title, exact: true }).click();
    const slider = page.getByRole('slider', { name: 'Your rating out of 10' });
    await expect(slider).toBeFocused();
    await page.keyboard.press('Meta+k');
    await expect(slider).toBeFocused();
    await slider.press('Escape');
    await page.keyboard.press('Meta+k');
    await expect(search).toBeFocused();
    await search.press('Escape');
    await expect(search).toHaveValue('');
    await expect(search).toBeFocused();
    await first.click();
    await page.keyboard.press('Control+k');
    await expect(page.getByRole('heading', { name: title, exact: true })).toBeFocused();
  });
}

test('delayed results respect later keyboard focus and the latest query', async ({ page, library, tabKey }) => {
  let finish!: () => void;
  const pending = new Promise<void>(resolve => { finish = resolve; });
  library.override = async request => { if (request.params.search === 'Berserk') await pending; return undefined; };
  await page.goto('/');
  const search = page.getByRole('searchbox');
  await search.fill('Berserk');
  await search.press('Enter');
  await expect.poll(() => library.requests.some(r => r.params.search === 'Berserk')).toBe(true);
  const clear = page.getByRole('button', { name: 'Clear search' });
  await search.press(tabKey);
  await expect(clear).toBeFocused();
  finish();
  await expect(page.getByRole('button', { name: 'Open Berserk' })).toBeVisible();
  await expect(clear).toBeFocused();
  await search.fill('Demon');
  await search.press('Enter');
  await search.fill('Frieren');
  await expect(page.getByRole('button', { name: 'Open ' + title })).toBeVisible();
  await expect(search).toBeFocused();
});

test('narrow status selection includes the last status and survives a wider window', async ({ page, library }) => {
  library.entries.get('anilist:30002')!.status = 'Repeating';
  await page.setViewportSize({ width: 320, height: 800 });
  await page.goto('/');
  const status = page.getByRole('combobox', { name: 'Filter library status' });
  expect((await status.boundingBox())!.height).toBeGreaterThanOrEqual(44);
  await status.selectOption('Repeating');
  await expect(page.getByRole('article')).toHaveCount(1);
  await expect(page.getByRole('button', { name: 'Open Berserk' })).toBeVisible();
  await page.setViewportSize({ width: 1440, height: 900 });
  await expect(page.getByRole('button', { name: 'Rewatching / Rereading' })).toHaveAttribute('aria-pressed', 'true');
});

test('a pending search keeps the current list layout and cover size', async ({ page, library }) => {
  let release!: () => void;
  const pending = new Promise<void>(resolve => { release = resolve; });
  library.override = async request => { if (request.params.search === 'Berserk') await pending; return undefined; };
  await page.goto('/#library');
  await page.getByRole('button', { name: 'List view' }).click();
  const cover = page.getByRole('button', { name: 'Open Berserk', exact: true });
  const width = (await cover.boundingBox())!.width;
  await page.getByRole('searchbox').fill('Berserk');
  const pendingTitles = page.getByRole('status', { name: 'Loading titles' });
  await expect(pendingTitles).toBeVisible();
  try {
    expect((await pendingTitles.locator('.skeleton-card > div').first().boundingBox())!.width).toBeCloseTo(width);
    await expect(page.getByRole('button', { name: 'List view' })).toHaveAttribute('aria-pressed', 'true');
  } finally { release(); }
  await expect(cover).toBeVisible();
  await expect(pendingTitles).toHaveCount(0);
});

test('Discover follows the routed catalog and only offers filters and sorts that the source applies', async ({ page, library }) => {
  library.settings.preferredSyncSource = 'MangaDex';
  await page.goto('/#discover');
  await expect(page.getByRole('button', { name: 'Catalog settings, using AniList' })).toBeVisible();
  await page.getByRole('searchbox').fill('Demon');
  await page.getByRole('button', { name: 'Trending', exact: true }).click();
  await expect(page.getByRole('searchbox')).toHaveValue('Demon');
  await page.getByLabel('Filter catalog genre').selectOption('Horror');
  await page.getByRole('button', { name: 'Manga', exact: true }).click();
  const source = page.getByRole('button', { name: 'Catalog settings, using MangaDex' });
  await expect(source).toBeVisible();
  await expect(page.getByLabel('Filter catalog genre')).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Upcoming', exact: true })).toHaveCount(0);
  const sort = page.getByLabel('Sort catalog');
  await expect(sort.locator('option[value="Trending"]')).toHaveCount(0);
  await expect(page.getByRole('heading', { name: 'No matching titles' })).toBeVisible();
  expect(library.requests.filter(r => r.method === 'catalog.search').at(-1)?.params)
    .toMatchObject({ search: 'Demon', type: 'Manga', genres: [], sort: 'Popularity' });
  await page.getByRole('button', { name: 'Anime', exact: true }).click();
  await expect(page.getByLabel('Filter catalog genre')).toHaveValue('Horror');
  await expect(sort).toHaveValue('Trending');
  await page.getByRole('button', { name: 'All', exact: true }).click();
  await source.click();
  await expect(page.getByRole('combobox', { name: 'Catalog source', exact: true })).toBeFocused();
  expect(library.requests.some(r => r.method === 'settings.save')).toBe(false);
});

test('Discover only sends an anime season for anime and keeps a valid genre on type changes', async ({ page, library }) => {
  await page.goto('/#discover');
  const genre = page.getByLabel('Filter catalog genre');
  await expect(genre.locator('option', { hasText: /^Isekai$/ })).toHaveCount(0);
  await genre.selectOption('Mystery');
  await page.getByRole('button', { name: 'This year', exact: true }).click();
  await expect.poll(() => library.requests.filter(r => r.method === 'catalog.search').at(-1)?.params.seasonYear).toBe(new Date().getFullYear());
  await page.getByRole('button', { name: 'Manga', exact: true }).click();
  await expect(page.getByRole('button', { name: 'This year', exact: true })).toHaveCount(0);
  await expect(genre).toHaveValue('Mystery');
  await expect.poll(() => library.requests.filter(r => r.method === 'catalog.search').at(-1)?.params.type).toBe('Manga');
  const query = library.requests.filter(r => r.method === 'catalog.search').at(-1)!.params;
  expect(query.seasonYear).toBeUndefined();
  expect(query.genres).toEqual(['Mystery']);
  await page.setViewportSize({ width: 320, height: 900 });
  const scope = page.getByRole('combobox', { name: 'Discover collection' });
  await expect(scope).toHaveValue('');
  await expect(scope.locator('option', { hasText: 'This year' })).toHaveCount(0);
  await scope.selectOption('Manhwa');
  await expect.poll(() => library.requests.filter(r => r.method === 'catalog.search').at(-1)?.params.countryCode).toBe('KR');
  await page.getByRole('button', { name: 'Anime', exact: true }).click();
  await expect(scope).toHaveValue('');
  await expect.poll(() => library.requests.filter(r => r.method === 'catalog.search').at(-1)?.params.type).toBe('Anime');
  expect(library.requests.filter(r => r.method === 'catalog.search').at(-1)?.params.countryCode).toBeUndefined();
});
