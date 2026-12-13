import { test, expect, media } from './fixtures';

const title = "Frieren: Beyond Journey's End";
const id = 'anilist:154587';

test('unit tags distinguish totals, unknown lengths and personal progress without duplicating counts', async ({ page, library }) => {
  library.catalog.get('anilist:128547')!.totalUnits = 1;
  const releasing = media('anilist:911', 'New series', { totalUnits: null, releaseStatus: 'Releasing' });
  library.catalog.set(releasing.id, releasing);
  await page.goto('/#discover');
  for (const view of ['Grid', 'List']) {
    await page.getByRole('button', { name: view + ' view', exact: true }).click();
    const saved = page.getByRole('article', { name: title });
    await expect(saved.locator('.unit-tag')).toHaveText(/EP 3\s*\/\s*28/);
    await expect(saved).not.toContainText('28 episodes');
    const other = page.getByRole('article', { name: 'Odd Taxi' });
    await expect(other.locator('.unit-tag')).toHaveAttribute('title', '1 episode');
    await expect(other.locator('.unit-tag')).not.toHaveCSS('background-color', 'rgba(0, 0, 0, 0)');
    const ongoing = page.getByRole('article', { name: 'New series' });
    await expect(ongoing.locator('.unit-tag')).toHaveCount(0);
    await expect(ongoing.locator('.ongoing')).toHaveText('Releasing');
  }
  await page.getByRole('button', { name: 'Open Odd Taxi', exact: true }).click();
  await expect(page.locator('.title-signals .unit-tag')).toHaveText('1 episode');
});

test('manga shows its format once and a chapter tag in grid, list and details', async ({ page, library }) => {
  const manga = media('anilist:905', 'Short story', { type: 'Manga', format: 'Manga', year: 2020, totalUnits: 12 });
  library.catalog.set(manga.id, manga);
  await page.goto('/#discover');
  await page.getByRole('button', { name: 'Manga', exact: true }).click();
  const card = page.getByRole('article', { name: 'Short story' });
  for (const view of ['Grid', 'List']) {
    await page.getByRole('button', { name: view + ' view', exact: true }).click();
    await expect(card.locator('.unit-tag')).toHaveAttribute('title', '12 chapters');
  }
  await card.getByRole('button', { name: 'Open Short story' }).click();
  await expect(page.locator('.title-eyebrow').getByText('Manga', { exact: true })).toHaveCount(1);
  await expect(page.locator('.title-signals .unit-tag')).toHaveText('12 chapters');
});

for (const width of [320, 768, 1440]) {
  test('shelf actions stay aligned and large enough in grid and list at ' + width + 'px', async ({ page, library }) => {
    await page.setViewportSize({ width, height: 900 });
    library.entries.get(id)!.score = 0;
    await page.goto('/#discover');
    for (const layout of ['Grid', 'List']) {
      await page.getByRole('button', { name: layout + ' view', exact: true }).click();
      const tracked = page.getByRole('article', { name: title, exact: true });
      const untracked = page.getByRole('article', { name: 'Odd Taxi', exact: true });
      const rate = tracked.getByRole('button', { name: 'Rate ' + title });
      const increment = tracked.getByRole('button', { name: 'Add episode to ' + title });
      const add = untracked.getByRole('button', { name: 'Add Odd Taxi to library' });
      await expect(rate).toHaveAccessibleDescription('Your rating is 0 out of 10');
      await expect(increment).toHaveAccessibleDescription('Log episode 4');
      await expect(untracked).toContainText('Community');
      await expect(untracked).toContainText('86/100');
      for (const action of [rate, increment, add]) {
        const bounds = await action.boundingBox();
        expect(bounds!.width).toBeGreaterThanOrEqual(44);
        expect(bounds!.height).toBeGreaterThanOrEqual(44);
      }
      const progress = (await tracked.locator('.progress-text').boundingBox())!;
      const plus = (await increment.boundingBox())!;
      expect(progress.x + progress.width).toBeLessThan(plus.x);
      expect(progress.y).toBeGreaterThanOrEqual(plus.y);
      expect(progress.y + progress.height).toBeLessThanOrEqual(plus.y + plus.height);
      expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(width);
    }
  });
}

test('logging a chapter from a filtered second page keeps the position, rating trigger and other results', async ({ page, library }) => {
  const template = library.entries.get('anilist:30002')!;
  for (let index = 0; index < 52; index++) {
    const item = media('anilist:extra-' + index, 'Saga ' + index, { type: 'Manga', format: 'Manga' });
    library.catalog.set(item.id, item);
    library.entries.set(item.id, { ...template, mediaId: item.id, media: item });
  }
  await page.goto('/#library');
  await page.getByRole('searchbox').fill('Saga');
  await page.getByRole('button', { name: 'Load more titles' }).click();
  const chapter = page.getByRole('button', { name: 'Add chapter to Saga 51', exact: true });
  await chapter.press('Enter');
  await expect(page.getByRole('article', { name: 'Saga 51' })).toContainText('CH 4');
  await expect(chapter).toBeFocused();
  await expect(page.getByRole('article')).toHaveCount(52);
  const rating = page.getByRole('button', { name: 'Rate Saga 51' });
  await rating.click();
  await page.getByRole('slider', { name: 'Your rating out of 10' }).press('End');
  await page.getByRole('button', { name: 'Save rating' }).click();
  await expect(rating).toContainText('10');
  await expect(rating).toBeFocused();
  expect(library.requests.filter(r => r.method === 'library.list' && r.params.search === 'Saga').map(r => r.params.page)).toEqual([1, 2]);
});

test('starting a planned title moves focus to the next title or the empty filter action', async ({ page, library }) => {
  for (const mediaId of [id, 'anilist:30002']) {
    Object.assign(library.entries.get(mediaId)!, { status: 'Planning', progress: 0 });
  }
  library.override = async request => {
    if (request.method !== 'library.progress') return undefined;
    const saved = library.entries.get(String(request.params.mediaId))!;
    const updated = { ...saved, status: 'Watching' as const, progress: 1 };
    library.entries.set(saved.mediaId, updated);
    return updated;
  };
  await page.goto('/#library');
  await page.getByRole('button', { name: 'Planning', exact: true }).click();
  await expect(page.getByRole('article')).toHaveCount(2);
  await page.getByRole('button', { name: 'Add episode to ' + title }).press('Enter');
  await expect(page.getByRole('button', { name: 'Open Berserk', exact: true })).toBeFocused();
  await page.getByRole('button', { name: 'Add chapter to Berserk' }).press('Enter');
  await expect(page.getByRole('button', { name: 'Reset filters', exact: true })).toBeFocused();
  await expect(page.getByRole('button', { name: 'Planning', exact: true })).toHaveAttribute('aria-pressed', 'true');
});

test('Home specifies the next unit to log and stops at the known total without changing status', async ({ page, library }) => {
  library.entries.get(id)!.progress = 27;
  await page.goto('/#home');
  const episode = page.getByRole('button', { name: 'Add episode to ' + title });
  const chapter = page.getByRole('button', { name: 'Add chapter to Berserk' });
  await expect(episode).toContainText('Log episode 28');
  await expect(chapter).toContainText('Log chapter 4');
  await episode.click();
  await expect(episode).toHaveText('All episodes logged');
  await expect(episode).toBeDisabled();
  expect(library.entries.get(id)!.status).toBe('Watching');
  await chapter.click();
  await expect(chapter).toContainText('Log chapter 5');
  expect(library.requests.filter(r => r.method === 'library.progress')).toHaveLength(2);
});

test('Home shows a committed last episode and a changed rating even if the dashboard refresh fails', async ({ page, library }) => {
  library.entries.get(id)!.progress = 27;
  await page.goto('/#home');
  const card = page.getByRole('article', { name: title, exact: true });
  const episode = card.getByRole('button', { name: 'Add episode to ' + title });
  await expect(episode).toHaveText('Log episode 28');
  library.failNext('home.get', 'Dashboard refresh failed.');
  await episode.press('Enter');
  await expect(page.getByRole('alert')).toContainText('Dashboard refresh failed.');
  await expect(episode).toHaveText('All episodes logged');
  await expect(episode).toBeDisabled();
  await expect(card.getByRole('button', { name: 'Open ' + title })).toBeFocused();
  await expect(page.getByRole('button', { name: 'Open recent ' + title })).toContainText('EP 28');

  const rating = card.getByRole('button', { name: 'Rate ' + title });
  await rating.click();
  await page.getByRole('slider', { name: 'Your rating out of 10' }).press('Home');
  library.failNext('home.get', 'Dashboard still unavailable.');
  await page.getByRole('button', { name: 'Save rating' }).click();
  await expect(page.getByRole('alert')).toContainText('Dashboard still unavailable.');
  await expect(rating).toHaveAccessibleDescription('Your rating is 0 out of 10');
  await expect(rating).toBeFocused();
  await page.getByRole('button', { name: 'Try again' }).click();
  await expect(page.getByRole('alert')).toHaveCount(0);
  await expect(episode).toBeDisabled();
  expect(library.requests.filter(r => r.method === 'library.progress')).toHaveLength(1);
});
