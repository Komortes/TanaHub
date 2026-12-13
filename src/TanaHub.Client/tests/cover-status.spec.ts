import type { Locator } from '@playwright/test';
import { expect, test } from './fixtures';
import { statuses, statusLabel } from '../src/lib/types';

const oddTaxi = 'anilist:128547';
const berserk = 'anilist:30002';
const title = "Frieren: Beyond Journey's End";

async function bounds(locator: Locator) {
  await expect(locator).toBeVisible();
  return (await locator.boundingBox())!;
}

for (const width of [320, 1440]) {
  test('the corner button adds once without moving the caption or stealing the poster at ' + width + 'px', async ({ page, library }) => {
    await page.setViewportSize({ width, height: 900 });
    library.entries.clear();
    await page.goto('/#discover');
    const card = page.getByRole('article', { name: 'Odd Taxi' });
    const add = card.getByRole('button', { name: 'Add Odd Taxi to library' });
    const poster = card.getByRole('button', { name: 'Open Odd Taxi' });
    const change = card.getByRole('button', { name: 'Planning, change status for Odd Taxi' });
    for (const view of ['List', 'Grid']) {
      await page.getByRole('button', { name: view + ' view', exact: true }).click();
      await add.scrollIntoViewIfNeeded();
      const art = await bounds(poster);
      const target = await bounds(add);
      const disc = await bounds(add.locator('.status-disc'));
      expect(target.width).toBeGreaterThanOrEqual(44);
      expect(target.height).toBeGreaterThanOrEqual(44);
      expect(disc.width).toBeLessThanOrEqual(view === 'List' ? 28 : 32);
      expect(disc.width).toBe(disc.height);
      expect(disc.x).toBeGreaterThan(art.x + art.width / 2 - disc.width / 2);
      expect(disc.x + disc.width).toBeLessThanOrEqual(art.x + art.width);
      expect(disc.y).toBeGreaterThanOrEqual(art.y);
      expect(disc.y + disc.height).toBeLessThan(art.y + art.height / 2);
      await poster.click();
      await expect(page.getByRole('heading', { name: 'Odd Taxi' })).toBeVisible();
      await page.getByRole('button', { name: 'Back', exact: true }).click();
      await expect(poster).toBeFocused();
    }
    await add.scrollIntoViewIfNeeded();
    const before = await bounds(card);
    const caption = await bounds(card.locator('.title-button'));
    await add.click();
    await expect(change).toBeVisible();
    await expect(add).toHaveCount(0);
    await expect(card.getByRole('button', { name: 'Add episode to Odd Taxi' })).toBeEnabled();
    expect((await bounds(card)).height).toBeCloseTo(before.height);
    expect((await bounds(card.locator('.title-button'))).y - (await bounds(card)).y).toBeCloseTo(caption.y - before.y);
    expect(library.requests.filter(r => r.method === 'library.add').map(r => r.params)).toEqual([{ mediaId: oddTaxi, status: 'Planning' }]);
    expect(library.entries.get(oddTaxi)?.progress).toBe(0);
  });
}

test('adding with a pointer keeps the cover in place even when progress is below the fold', async ({ page, library }) => {
  library.entries.clear();
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await page.setViewportSize({ width: 1440, height: 465 });
  await page.goto('/#discover');
  const add = page.getByRole('button', { name: 'Add Odd Taxi to library' });
  const before = await bounds(add);
  // A locator click can scroll the target to the centre before the press.
  await page.mouse.click(before.x + before.width / 2, before.y + before.height / 2);
  const marker = page.getByRole('button', { name: 'Planning, change status for Odd Taxi' });
  await expect(marker).toBeFocused();
  expect((await bounds(marker)).y).toBeCloseTo(before.y);
  expect(await page.evaluate(() => window.scrollY)).toBe(0);
});

test('the status menu identifies each manga state, follows the keyboard and saves only an explicit change', async ({ page, library }) => {
  await page.goto('/#discover');
  await page.getByRole('button', { name: 'Manga', exact: true }).click();
  const reading = page.getByRole('button', { name: 'Reading, change status for Berserk' });
  await reading.press('Enter');
  const menu = page.getByRole('menu', { name: 'Library status for Berserk' });
  await expect(reading).toHaveAttribute('aria-expanded', 'true');
  await expect(menu.getByRole('menuitemradio', { checked: true })).toHaveText('Reading');
  await expect(menu.getByRole('menuitemradio', { checked: true })).toBeFocused();
  await expect(menu.getByRole('menuitemradio')).toHaveText(statuses.map(value => statusLabel(value, 'Manga')));
  await page.keyboard.press('ArrowUp');
  await expect(menu.getByRole('menuitemradio', { name: 'Rereading' })).toBeFocused();
  await page.keyboard.press('Home');
  await page.keyboard.press('ArrowDown');
  await expect(menu.getByRole('menuitemradio', { name: 'Planning' })).toBeFocused();
  await page.keyboard.press('Escape');
  await expect(reading).toBeFocused();
  await expect(menu).toHaveCount(0);
  expect(library.requests.some(r => r.method === 'library.status')).toBe(false);

  await reading.click();
  await menu.getByRole('menuitemradio', { name: 'Paused' }).click();
  const paused = page.getByRole('button', { name: 'Paused, change status for Berserk' });
  await expect(paused).toBeFocused();
  await expect(menu).toHaveCount(0);
  await paused.click();
  await menu.getByRole('menuitemradio', { name: 'Paused' }).click();
  expect(library.requests.filter(r => r.method === 'library.status').map(r => r.params)).toEqual([{ mediaId: berserk, status: 'Paused' }]);
  expect(library.entries.get(berserk)).toMatchObject({ status: 'Paused', progress: 3, score: null });
  await page.getByRole('button', { name: 'My library', exact: true }).click();
  await expect(page.getByRole('button', { name: 'Paused, change status for Berserk' })).toHaveText('Paused');
});

test('a failed save keeps the original marker available for retry and an outside action closes the picker', async ({ page, library }) => {
  library.failNext('library.add', 'Save failed.');
  await page.goto('/#discover');
  const add = page.getByRole('button', { name: 'Add Odd Taxi to library' });
  await add.press('Enter');
  await expect(page.getByRole('alert')).toContainText('Save failed.');
  await expect(add).toBeFocused();
  await add.press('Enter');
  const change = page.getByRole('button', { name: 'Planning, change status for Odd Taxi' });
  await change.click();
  await page.getByRole('searchbox').click();
  await expect(page.getByRole('searchbox')).toBeFocused();
  await expect(page.getByRole('menu')).toHaveCount(0);
  library.failNext('library.status', 'Status unavailable.');
  await change.click();
  await page.getByRole('menuitemradio', { name: 'Watching', exact: true }).click();
  await expect(page.getByRole('alert')).toContainText('Status unavailable.');
  await expect(change).toBeFocused();
  await change.click();
  await page.getByRole('menuitemradio', { name: 'Watching', exact: true }).click();
  await expect(page.getByRole('button', { name: 'Watching, change status for Odd Taxi' })).toBeFocused();
  expect(library.requests.filter(r => r.method === 'library.add')).toHaveLength(2);
});

test('the shelf label can move a title out of the selected list and restore keyboard focus', async ({ page, library }) => {
  await page.goto('/#library');
  await page.getByRole('button', { name: 'Anime', exact: true }).click();
  await page.getByRole('button', { name: 'Watching', exact: true }).click();
  const trigger = page.getByRole('button', { name: 'Watching, change status for ' + title });
  await trigger.press('Enter');
  await page.getByRole('menuitemradio', { name: 'Completed' }).click();
  await expect(trigger).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Open Demon Slayer: Kimetsu no Yaiba', exact: true })).toBeFocused();
  expect(library.entries.get('anilist:154587')).toMatchObject({ status: 'Completed', progress: 3, score: 9 });
  await page.getByRole('button', { name: 'Completed', exact: true }).click();
  await expect(page.getByRole('button', { name: 'Completed, change status for ' + title })).toBeVisible();
});

test('right-click and ArrowDown let an unsaved title go straight to a list without a preliminary write', async ({ page, library }) => {
  await page.goto('/#discover');
  const add = page.getByRole('button', { name: 'Add Odd Taxi to library' });
  await expect(add).toHaveAccessibleDescription(/Add to Planning/);
  const menu = page.getByRole('menu', { name: 'Add Odd Taxi to library' });
  await add.press('ArrowDown');
  await expect(menu.getByRole('menuitemradio', { name: 'Planning' })).toBeFocused();
  await expect(menu.getByRole('menuitemradio', { checked: true })).toHaveCount(0);
  await page.keyboard.press('Escape');
  await expect(add).toBeFocused();
  await add.click({ button: 'right' });
  await expect(menu).toBeVisible();
  expect(library.requests.some(r => r.method === 'library.add')).toBe(false);
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('Enter');
  await expect(page.getByRole('button', { name: 'Completed, change status for Odd Taxi' })).toBeFocused();
  await expect(page.getByRole('status').filter({ hasText: 'Added to Completed' })).toBeVisible();
  expect(library.requests.filter(r => ['library.add', 'library.status'].includes(r.method)).map(r => [r.method, r.params]))
    .toEqual([['library.add', { mediaId: oddTaxi, status: 'Completed' }]]);
  expect(library.entries.get(oddTaxi)?.progress).toBe(0);
});

test('the menu fits a short narrow window and tabbing out follows the card order', async ({ page, library, tabKey }) => {
  await page.setViewportSize({ width: 320, height: 380 });
  await page.goto('/#discover');
  const card = page.getByRole('article', { name: 'Demon Slayer: Kimetsu no Yaiba' });
  const control = card.getByRole('button', { name: /change status/ });
  await control.click();
  const menu = page.getByRole('menu');
  const rect = await bounds(menu);
  expect(rect.x).toBeGreaterThanOrEqual(0);
  expect(rect.x + rect.width).toBeLessThanOrEqual(320);
  expect(rect.y + rect.height).toBeLessThanOrEqual(380);
  const navigation = await bounds(page.getByRole('navigation', { name: 'Main navigation' }));
  expect(rect.y).toBeGreaterThanOrEqual(navigation.y + navigation.height);
  await page.keyboard.press('End');
  await expect(menu.getByRole('menuitemradio', { name: 'Rewatching' })).toBeInViewport({ ratio: .99 });
  await page.keyboard.press(tabKey);
  await expect(menu).toHaveCount(0);
  await expect(card.getByRole('button', { name: 'Demon Slayer: Kimetsu no Yaiba', exact: true })).toBeFocused();
  await control.press('Enter');
  await page.keyboard.press('Shift+' + tabKey);
  await expect(card.getByRole('button', { name: 'Open Demon Slayer: Kimetsu no Yaiba' })).toBeFocused();
  expect(library.requests.some(r => r.method === 'library.status')).toBe(false);
});

test('a late status save locks the card, updates the actual list and respects a new focus choice', async ({ page, library }) => {
  let finish!: () => void;
  const wait = new Promise<void>(resolve => { finish = resolve; });
  library.override = async request => { if (request.method === 'library.status') await wait; return undefined; };
  await page.goto('/#discover');
  const card = page.getByRole('article', { name: title, exact: true });
  const marker = card.getByRole('button', { name: /change status/ });
  await marker.click();
  await page.getByRole('menuitemradio', { name: 'Paused' }).click();
  await expect(marker).toBeDisabled();
  await expect(marker).toHaveAccessibleName('Watching, change status for ' + title);
  await expect(card.getByRole('button', { name: 'Rate ' + title })).toBeDisabled();
  await expect(card.getByRole('button', { name: 'Add episode to ' + title })).toBeDisabled();
  await page.getByRole('searchbox').focus();
  finish();
  await expect(marker).toHaveAccessibleName('Paused, change status for ' + title);
  await expect(page.getByRole('searchbox')).toBeFocused();
  expect(library.requests.filter(r => r.method === 'library.status')).toHaveLength(1);
});

test('the six library states have distinct shapes and colours, including on a missing cover', async ({ page, library }) => {
  const template = library.entries.get('anilist:154587')!;
  const anime = [...library.catalog.values()].filter(item => item.type === 'Anime');
  for (const [index, status] of statuses.entries()) {
    const item = anime[index];
    item.posterUrl = null;
    library.entries.set(item.id, { ...template, mediaId: item.id, media: item, status });
  }
  await page.goto('/#discover');
  await expect(page.locator('.status-disc')).toHaveCount(6);
  const marks = await page.locator('.status-disc').evaluateAll(nodes => nodes.map(node => ({
    icon: node.querySelector('svg')?.innerHTML, colour: getComputedStyle(node).backgroundColor,
  })));
  expect(new Set(marks.map(mark => mark.icon)).size).toBe(6);
  expect(new Set(marks.map(mark => mark.colour)).size).toBe(6);
  await page.getByRole('button', { name: 'Planning, change status for Demon Slayer: Kimetsu no Yaiba' }).click();
  await expect(page.getByRole('menuitemradio', { checked: true })).toHaveText('Planning');
});

test('a large manga count and the cover-size reset fit a compact shelf and list', async ({ page, library }) => {
  const item = library.catalog.get(berserk)!;
  item.totalUnits = 1200;
  Object.assign(library.entries.get(berserk)!, { progress: 1100, score: 10 });
  await page.setViewportSize({ width: 320, height: 830 });
  await page.goto('/#discover');
  await page.getByRole('button', { name: 'Manga', exact: true }).click();
  await page.getByRole('button', { name: 'Display options', exact: true }).click();
  const slider = page.getByRole('slider', { name: 'Cover size' });
  const reset = page.getByRole('button', { name: 'Reset cover size' });
  await expect(reset).toBeDisabled();
  await slider.press('Home');
  await expect(slider).toHaveAttribute('aria-valuetext', '140 pixels maximum');
  const ratio = page.getByRole('article', { name: 'Berserk' }).locator('.progress-text');
  await expect(ratio).toHaveAttribute('title', 'CH 1100 / 1200');
  expect(await ratio.evaluate(el => el.scrollWidth <= el.clientWidth && el.scrollHeight <= el.clientHeight)).toBe(true);
  await page.getByRole('button', { name: 'List view' }).click();
  await expect(slider).toHaveAttribute('aria-valuetext', '56 pixels');
  await slider.press('End');
  await expect(slider).toHaveAttribute('aria-valuetext', '88 pixels');
  await reset.click();
  await expect(slider).toHaveValue('170');
  await expect(slider).toHaveAttribute('aria-valuetext', '68 pixels');
  await expect(slider).toBeFocused();
  await expect(reset).toBeDisabled();
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBe(320);
  await page.reload();
  await page.getByRole('button', { name: 'Display options', exact: true }).click();
  await expect(slider).toHaveValue('170');
  await expect(page.getByRole('button', { name: 'List view' })).toHaveAttribute('aria-pressed', 'true');
});

test.describe('touch controls', () => {
  test.use({ hasTouch: true, viewport: { width: 360, height: 626 } });

  test('a tap on the marker adds, then lets the user change status without moving the poster', async ({ page, library }) => {
    library.entries.clear();
    await page.emulateMedia({ reducedMotion: 'reduce' });
    await page.goto('/#discover');
    const card = page.getByRole('article', { name: title, exact: true });
    const add = card.getByRole('button', { name: 'Add ' + title + ' to library' });
    const target = await bounds(add);
    const tap = () => page.touchscreen.tap(target.x + target.width / 2, target.y + target.height / 2);
    await tap();
    await expect(card.getByRole('button', { name: 'Planning, change status for ' + title })).toBeVisible();
    await tap();
    await page.getByRole('menuitemradio', { name: 'Watching', exact: true }).tap();
    const marker = card.getByRole('button', { name: 'Watching, change status for ' + title });
    await expect(marker).toBeVisible();
    expect((await bounds(marker)).y).toBeCloseTo(target.y);
    expect(library.entries.get('anilist:154587')).toMatchObject({ status: 'Watching', progress: 0 });
  });
});

test('the title page and schedule use the saved status after the library check completes', async ({ page, library }) => {
  let resume!: () => void;
  const wait = new Promise<void>(resolve => { resume = resolve; });
  library.override = async request => { if (request.method === 'library.get') await wait; return undefined; };
  await page.goto('/#discover');
  await page.getByRole('button', { name: 'Watching, change status for ' + title }).click();
  await page.getByRole('menuitemradio', { name: 'Paused' }).click();
  await expect(page.getByRole('button', { name: 'Paused, change status for ' + title })).toBeVisible();
  await page.getByRole('button', { name: 'Open ' + title, exact: true }).click();
  const status = page.getByRole('combobox', { name: 'Library status', exact: true });
  await expect(page.getByText('Checking library…', { exact: true })).toBeVisible();
  await expect(status).toBeDisabled();
  resume();
  await expect(status).toBeEnabled();
  await expect(status).toHaveValue('Paused');
  await expect(page.locator('.status-field[data-status="Paused"] svg')).toBeVisible();
  await page.getByRole('button', { name: 'Back', exact: true }).click();
  await page.getByRole('navigation', { name: 'Main navigation' }).getByRole('button', { name: 'Schedule' }).click();
  // The fixture airs its first episode one hour into the requested window.
  await page.getByRole('button', { name: 'Tomorrow', exact: true }).click();
  await expect(page.locator('.library-badge[data-status="Paused"]')).toHaveText('Paused');
});

test('the previous save confirmation cannot cover the bottom status option', async ({ page, library }) => {
  library.entries.clear();
  await page.setViewportSize({ width: 1440, height: 584 });
  await page.goto('/#discover');
  const card = page.getByRole('article', { name: 'The Apothecary Diaries' });
  await card.getByRole('button', { name: 'Add The Apothecary Diaries to library' }).click();
  await expect(page.getByRole('status').filter({ hasText: 'Added to Planning' })).toBeVisible();
  await card.getByRole('button', { name: /change status/ }).click();
  const last = page.getByRole('menuitemradio', { name: 'Rewatching' });
  await expect(last).toBeVisible();
  expect(await last.evaluate(item => {
    const rect = item.getBoundingClientRect();
    return item.contains(document.elementFromPoint(rect.x + rect.width / 2, rect.y + rect.height / 2));
  })).toBe(true);
  await last.click();
  await expect(card.getByRole('button', { name: /Rewatching, change status/ })).toBeFocused();
});
