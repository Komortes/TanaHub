import type { Page } from '@playwright/test';
import { expect, test } from './fixtures';
import { manga, mangaRoute, provider } from './reading-provider';

const button = (page: Page, name: string) => page.getByRole('button', { name, exact: true });
const select = (page: Page, name: string) => page.getByRole('combobox', { name, exact: true });

test('sources are independent from catalog preferences, check credentials on demand and confirm disconnect', async ({ page, library }) => {
  const { state } = provider(library);
  state.servers = [];
  await page.goto('/#settings');
  await button(page, 'Add source').click();
  const url = page.getByRole('textbox', { name: 'Server URL' });
  await url.fill('https://library.test/extensions.json');
  await expect(page.getByText(/This looks like a repository link/)).toBeVisible();
  await expect(button(page, 'Connect server')).toBeDisabled();
  await url.fill('http://192.168.1.23:4567');
  await select(page, 'Authentication').selectOption('Basic');
  await page.getByRole('textbox', { name: 'Username' }).fill('your-user');
  await page.getByLabel('Password', { exact: true }).fill('one-use-secret');
  await button(page, 'Connect server').click();
  expect(library.requests.some(r => r.method === 'reading.connect')).toBe(false);
  await page.getByRole('checkbox', { name: /I trust this private/ }).check();
  library.failNext('reading.connect', 'Authentication failed.');
  await button(page, 'Connect server').click();
  await expect(page.getByRole('alert')).toHaveText('Authentication failed.');
  await page.getByRole('button', { name: /Komga.*library/ }).click();
  await expect(url).toHaveValue('');
  await expect(page.getByLabel('Komga API key')).toHaveValue('');
  await page.getByRole('button', { name: /Suwayomi.*manga/ }).click();
  await url.fill('http://localhost:4567');
  await button(page, 'Connect server').click();
  await expect(page.getByText('Home connected.')).toBeVisible();
  await button(page, 'Refresh sources for Home').click();
  await expect(page.getByText('Home refreshed.')).toBeVisible();
  await button(page, 'Disconnect Home').click();
  await expect(button(page, 'Cancel')).toBeFocused();
  await button(page, 'Cancel').click();
  await expect(button(page, 'Disconnect Home')).toBeFocused();
  await button(page, 'Disconnect Home').click();
  await button(page, 'Disconnect source').click();
  await expect(page.getByText('Home disconnected. Your library is unchanged.')).toBeVisible();
  expect(library.requests.filter(r => r.method === 'reading.connect').at(-1)?.params).toEqual({
    kind: 'Suwayomi', name: '', address: 'http://localhost:4567', allowInsecureLan: false,
  });
  expect(library.requests.some(r => r.method === 'settings.save')).toBe(false);
  expect(await page.evaluate(() => JSON.stringify([localStorage, sessionStorage]))).not.toContain('one-use-secret');
});

test('edition selection uses the chosen language and commits only an explicit match', async ({ page, library }) => {
  const { edition } = provider(library, false);
  await page.goto(mangaRoute);
  await button(page, 'Chapters').click();
  await select(page, 'Language').selectOption('ru');
  expect(library.requests.filter(r => r.method.startsWith('reading.')).map(r => r.method)).toEqual(['reading.state']);
  await expect(select(page, 'Source')).toHaveValue('39');
  const search = page.getByRole('searchbox', { name: 'Title' });
  await search.fill('夜行');
  await search.press('Enter');
  const match = page.getByRole('button', { name: /K. Writer/ });
  await expect(match).toBeVisible();
  expect(library.requests.some(r => r.method === 'reading.link')).toBe(false);
  await match.click();
  await expect(select(page, 'Linked edition')).toHaveValue(edition.id);
  const sent = library.requests.filter(r => r.method === 'reading.search' || r.method === 'reading.link');
  expect(sent.map(r => r.params)).toEqual([
    { serverId: 'main', sourceId: '39', query: '夜行', page: 1 },
    { mediaId: manga, serverId: 'main', sourceId: '39', externalId: '79', title: edition.title },
  ]);
  await page.getByRole('searchbox', { name: 'Filter chapters' }).fill('4.5');
  await expect(page.locator('.chapter')).toHaveCount(2);
  await button(page, 'Reverse chapter order').click();
  await expect(page.locator('.chapter').first()).toContainText('C');
  await button(page, 'Unlink').click();
  await expect(button(page, 'Cancel')).toBeFocused();
  await button(page, 'Remove link').click();
  await expect(page.getByRole('heading', { name: 'Find an edition' })).toBeVisible();
  expect(library.entries.get(manga)?.progress).toBe(3);
});

test('reading navigates, limits prefetch, persists a page and requires an explicit progress action', async ({ page, library }) => {
  const { edition } = provider(library);
  await page.goto(mangaRoute);
  await button(page, 'Chapters').click();
  await page.locator('.chapter').first().click();
  const reader = page.getByRole('dialog', { name: 'Read Chapter 4', exact: true });
  const position = reader.getByRole('spinbutton', { name: 'Page number' });
  await expect(reader.getByText('Page saved')).toBeVisible();
  await expect(reader.locator('img')).toHaveCount(3);
  expect(library.requests.filter(r => r.method === 'reading.page').map(r => r.params.page)).toEqual([1, 2, 3]);
  await page.keyboard.press('ArrowRight');
  await expect(position).toHaveValue('2');
  await position.fill('7');
  await position.press('Enter');
  await expect.poll(() => edition.bookmark?.page).toBe(7);
  await button(page, 'Zoom in').click();
  await expect(button(page, '125%, reset zoom')).toHaveText('125%');
  await expect(position).toHaveValue('7');
  await expect(reader.locator('img')).toHaveCount(4);
  await page.keyboard.press('Escape');
  await expect(page.getByRole('dialog', { name: 'Chapters' })).toBeVisible();
  await page.keyboard.press('Escape');
  await expect(button(page, 'Chapters')).toBeFocused();
  await page.reload();
  await button(page, 'Resume · Chapter 4 · p. 7').click();
  await expect(reader.getByText('Page saved')).toBeVisible();
  await expect(position).toHaveValue('7');
  await page.keyboard.press('End');
  await expect(position).toHaveValue('12');
  const log = button(page, 'Log +1 (3 → 4)');
  await expect(log).toBeEnabled();
  expect(library.entries.get(manga)?.progress).toBe(3);
  expect(library.requests.some(r => r.method === 'library.progress')).toBe(false);
  await log.click();
  await expect(reader.getByText('Progress updated')).toBeVisible();
  await button(page, 'Next chapter').click();
  await expect(page.getByRole('dialog', { name: 'Read Chapter 4.5' }).getByText('Page saved')).toBeVisible();
  await expect.poll(() => edition.bookmark?.chapterId).toBe('24');
  await button(page, 'Back to chapters').click();
  expect(library.entries.get(manga)?.progress).toBe(4);
  expect(library.requests.filter(r => r.method === 'library.progress')).toHaveLength(1);
});

test('failed page and bookmark saves can be retried without advancing the library', async ({ page, library }) => {
  const { edition } = provider(library);
  await page.goto(mangaRoute);
  await button(page, 'Chapters').click();
  library.failNext('reading.page', 'Denied access to this page.');
  await page.locator('.chapter').first().click();
  await expect(button(page, 'Retry page 1')).toBeVisible();
  expect(edition.bookmark).toBeNull();
  library.failNext('reading.bookmark', 'Cannot save your page.');
  await button(page, 'Retry page 1').click();
  await expect(button(page, 'Retry bookmark')).toBeVisible();
  expect(edition.bookmark).toBeNull();
  await button(page, 'Retry bookmark').click();
  await expect(page.getByText('Page saved')).toBeVisible();
  expect(edition.bookmark?.page).toBe(1);
  expect(library.entries.get(manga)?.progress).toBe(3);
});

async function captureExternal(page: Page) {
  await page.addInitScript(() => {
    window.open = (url, target, features) => {
      document.body.dataset.link = JSON.stringify([String(url), target, features]);
      return null;
    };
  });
}

test('MangaDex is optional, uses a confirmed translation and opens a credited chapter externally', async ({ page, library }) => {
  await captureExternal(page);
  const titleId = 'c0d326f7-21b8-4058-9801-23a7b3cd9598';
  const chapterId = '3b848890-9533-4176-861a-46a66bfaaf7e';
  const source = { id: 'catalog', name: 'MangaDex', language: null };
  const website = { kind: 'MangaDex', id: 'public', name: 'MangaDex', sources: [source] };
  library.override = async ({ method }) => {
    if (method === 'reading.connect') return website;
    if (method === 'reading.search') return { items: [{ id: titleId, title: 'Moon', author: 'K. Writer', translations: ['en', 'ru'] }], hasNextPage: false };
    if (method === 'reading.link') return {
      edition: { id: 'e1', mediaId: manga, serverId: 'public', source: { ...source, id: 'ru', language: 'ru' }, externalId: titleId, title: 'Moon' },
      items: [{ id: chapterId, label: 'Chapter 1.5', group: 'Reader Team', date: '2026-09-10', pageCount: 6 }],
    };
  };
  await page.setViewportSize({ width: 360, height: 610 });
  await page.goto(mangaRoute);
  await button(page, 'Chapters').click();
  await button(page, 'Use MangaDex').click();
  const query = page.getByRole('searchbox', { name: 'Title or MangaDex link' });
  await query.fill('https://mangadex.org/title/' + titleId);
  expect(library.requests.some(r => r.method === 'reading.search')).toBe(false);
  await query.press('Enter');
  const translations = page.getByRole('button', { name: /Moon.*Translations/ });
  await translations.click();
  await select(page, 'Translation').selectOption('ru');
  expect(library.requests.some(r => r.method === 'reading.link')).toBe(false);
  await button(page, 'Link edition').click();
  const item = page.getByRole('button', { name: /Chapter 1.5.*Reader Team/ });
  await expect(item).toBeVisible();
  expect(library.requests.find(r => r.method === 'reading.link')?.params.sourceId).toBe('ru');
  await item.click();
  await expect(page.locator('body')).toHaveAttribute('data-link',
    JSON.stringify(['https://mangadex.org/chapter/' + chapterId, '_blank', 'noopener,noreferrer']));
  expect(library.requests.some(r => ['reading.open', 'reading.bookmark', 'library.progress'].includes(r.method))).toBe(false);
  expect(await page.locator('dialog .content').evaluate(el => el.scrollWidth <= el.clientWidth)).toBe(true);
});

test('streaming links are requested on demand, searchable, and never write episode progress', async ({ page, library }) => {
  await captureExternal(page);
  const animeId = 'anilist:154587';
  const sourceUrl = 'https://stream.test/series';
  const url = sourceUrl + '/17';
  library.override = async ({ method }) => {
    if (method === 'media.watch') return {
      services: [{ url: sourceUrl, title: 'Stream', site: 'Stream' }],
      episodes: [{ url: sourceUrl + '/1', title: 'Episode 1', site: 'Stream' }, { url, title: 'Episode 17 – River', site: 'Stream' }],
    };
  };
  await page.goto('/#title/anilist%3A154587');
  const watch = button(page, 'Where to watch');
  await expect(watch).toBeVisible();
  expect(library.requests.filter(r => r.method === 'media.watch')).toHaveLength(0);
  library.failNext('media.watch', 'Service busy');
  await watch.click();
  await expect(page.getByRole('alert')).toHaveText('Service busy');
  await button(page, 'Try again').click();
  await button(page, 'Stream').click();
  await expect(page.locator('body')).toHaveAttribute('data-link', JSON.stringify([sourceUrl, '_blank', 'noopener,noreferrer']));
  const search = page.getByRole('searchbox', { name: 'Filter episodes' });
  await search.fill('Absent');
  await button(page, 'Clear filter').click();
  await expect(search).toHaveValue('');
  await search.fill('17');
  await expect(page.locator('.episode')).toHaveCount(1);
  await page.locator('.episode').click();
  await expect(page.locator('body')).toHaveAttribute('data-link', JSON.stringify([url, '_blank', 'noopener,noreferrer']));
  await page.keyboard.press('Escape');
  await expect(watch).toBeFocused();
  expect(library.entries.get(animeId)?.progress).toBe(3);
  expect(library.requests.some(r => r.method === 'library.progress')).toBe(false);
});

test('a removed chapter does not silently replace a saved bookmark', async ({ page, library }) => {
  const { edition } = provider(library);
  edition.bookmark = { chapterId: 'missing', label: 'Old chapter', page: 5, pageCount: 10, savedAt: new Date().toISOString() };
  await page.goto(mangaRoute);
  await button(page, 'Resume · Old chapter · p. 5').click();
  await expect(page.getByText(/The bookmarked chapter is missing/)).toBeVisible();
  expect(library.requests.some(r => r.method === 'reading.open')).toBe(false);
  await button(page, 'Close chapters').click();
  expect(edition.bookmark.chapterId).toBe('missing');
});

test('a shortened chapter asks before replacing an out-of-range bookmark', async ({ page, library }) => {
  const { edition } = provider(library);
  edition.bookmark = { chapterId: '24', label: 'Chapter 4.5', page: 5, pageCount: 10, savedAt: new Date().toISOString() };
  await page.goto(mangaRoute);
  await button(page, 'Resume · Chapter 4.5 · p. 5').click();
  await expect(page.getByText(/bookmarked page is no longer available/)).toBeVisible();
  expect(library.requests.some(r => r.method === 'reading.bookmark')).toBe(false);
  await button(page, 'Start at page 1').click();
  await expect.poll(() => edition.bookmark?.page).toBe(1);
});

for (const width of [320, 768, 1280]) {
  test('reader stays operable on a short screen at ' + width + 'px', async ({ page, library }) => {
    const { chapters } = provider(library);
    chapters[0].label = 'A very long title with a subtitle and an extended chapter name '.repeat(2);
    await page.setViewportSize({ width, height: 580 });
    await page.goto(mangaRoute);
    await button(page, 'Chapters').click();
    await page.locator('.chapter').first().click();
    await expect(page.getByText('Page saved')).toBeVisible();
    await page.keyboard.press('End');
    await expect(button(page, 'Next chapter')).toBeVisible();
    await expect.poll(() => page.locator('.reader').evaluate(el =>
      [...el.querySelectorAll('button:not(:disabled), input')].every(button => {
        const rect = button.getBoundingClientRect();
        const point = document.elementFromPoint(rect.x + rect.width / 2, rect.y + rect.height / 2);
        return rect.width >= 44 && rect.height >= 44 && rect.x >= 0 && rect.right <= innerWidth && rect.bottom <= innerHeight && button.contains(point);
      }))).toBe(true);
    await button(page, 'Back to chapters').click();
    await expect(page.locator('.chapter').first()).toBeFocused();
    expect(library.entries.get(manga)?.progress).toBe(3);
  });
}

test('keyboard scrolling and precise jumps keep working after editing the page number', async ({ page, library }) => {
  const { edition } = provider(library);
  await page.setViewportSize({ width: 1200, height: 600 });
  await page.goto(mangaRoute);
  await button(page, 'Chapters').click();
  await page.locator('.chapter').first().click();
  await expect(page.getByText('Page saved')).toBeVisible();
  const viewport = page.getByRole('region', { name: 'Chapter pages' });
  await page.keyboard.press('PageDown');
  await expect.poll(() => viewport.evaluate(node => node.scrollTop)).toBeGreaterThan(300);
  await page.keyboard.press('PageUp');
  await expect.poll(() => viewport.evaluate(node => node.scrollTop)).toBe(0);
  const position = page.getByRole('spinbutton', { name: 'Page number' });
  await position.fill('5');
  await position.press('Enter');
  await expect(viewport).toBeFocused();
  await page.keyboard.press('ArrowRight');
  await expect.poll(() => edition.bookmark?.page).toBe(6);
  await position.fill('11');
  await position.press('Enter');
  await button(page, 'Next page').click();
  await expect(position).toHaveValue('12');
  await expect(button(page, 'Next page')).toBeDisabled();
  await page.keyboard.press('ArrowLeft');
  await expect(position).toHaveValue('11');
  await page.keyboard.press('Home');
  await expect.poll(() => edition.bookmark?.page).toBe(1);
});

test('closing a reader while a bookmark is being saved updates the open list when it finishes', async ({ page, library }) => {
  provider(library);
  const original = library.override!;
  let complete!: () => void;
  const waiting = new Promise<void>(resolve => { complete = resolve; });
  library.override = async request => {
    if (request.method === 'reading.bookmark') await waiting;
    return original(request);
  };
  await page.goto(mangaRoute);
  await button(page, 'Chapters').click();
  await page.locator('.chapter').first().click();
  await expect.poll(() => library.requests.some(r => r.method === 'reading.bookmark')).toBe(true);
  await button(page, 'Back to chapters').click();
  complete();
  await expect(button(page, 'Resume · Chapter 4 Page 1 of 12')).toBeVisible();
  await button(page, 'Close chapters').click();
  await expect(button(page, 'Resume · Chapter 4 · p. 1')).toBeVisible();
});

test('a zoomed-out reader keeps the selected page even when several pages fit in the viewport', async ({ page, library }) => {
  const { edition } = provider(library);
  await page.setViewportSize({ width: 320, height: 840 });
  await page.goto(mangaRoute);
  await button(page, 'Chapters').click();
  await page.locator('.chapter').first().click();
  await expect(page.getByText('Page saved')).toBeVisible();
  await button(page, 'Zoom out').click();
  await button(page, 'Zoom out').click();
  const position = page.getByRole('spinbutton', { name: 'Page number' });
  await position.fill('11');
  await position.press('Enter');
  await expect(page.getByRole('img', { name: 'Page 12' })).toBeVisible();
  await expect(page.getByRole('img', { name: 'Page 10' })).toBeVisible();
  await expect.poll(() => page.locator('.reader .sheet').evaluateAll(sheets => {
    const viewport = sheets[0].closest('.viewport')!.getBoundingClientRect();
    return sheets.filter(sheet => {
      const rect = sheet.getBoundingClientRect();
      return rect.top < viewport.bottom && rect.bottom > viewport.top && !sheet.querySelector('img');
    }).length;
  })).toBe(0);
  expect(await page.locator('.reader img').count()).toBeLessThanOrEqual(6);
  await expect.poll(() => edition.bookmark?.page).toBe(11);
  await expect(position).toHaveValue('11');
  await page.keyboard.press('End');
  await expect(position).toHaveValue('12');
  await page.keyboard.press('ArrowLeft');
  await expect(position).toHaveValue('11');
});

test('the keyboard can reach connection help and return to the start of the dialog', async ({ page, library, tabKey }) => {
  await captureExternal(page);
  const { state } = provider(library, false);
  state.servers = [];
  await page.goto(mangaRoute);
  await button(page, 'Chapters').click();
  await page.getByRole('button', { name: /Suwayomi.*manga/ }).click();
  await button(page, 'Cancel').focus();
  await page.keyboard.press(tabKey);
  const help = page.locator('dialog summary');
  await expect(help).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(page.getByText(/Use the address that opens/)).toBeVisible();
  await page.keyboard.press(tabKey);
  await expect(button(page, 'Suwayomi setup guide')).toBeFocused();
  await page.keyboard.press('Enter');
  await expect(page.locator('body')).toHaveAttribute('data-link', /github.com\/Suwayomi\/Suwayomi-Server/);
  await page.keyboard.press(tabKey);
  await expect(button(page, 'Close chapters')).toBeFocused();
});
