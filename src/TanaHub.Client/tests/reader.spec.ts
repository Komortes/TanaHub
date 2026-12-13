import type { Page } from '@playwright/test';
import { expect, test, type MockLibrary } from './fixtures';
import { manga, mangaRoute, provider } from './reading-provider';

const button = (page: Page, name: string) => page.getByRole('button', { name, exact: true });
const number = (page: Page) => page.getByRole('spinbutton', { name: 'Page number' });
const viewport = (page: Page) => page.getByRole('region', { name: 'Chapter pages' });
const photos = (page: Page) => viewport(page).getByRole('img');
const saved = (page: Page) => page.getByText('Page saved', { exact: true });

async function read(page: Page) {
  await page.goto(mangaRoute);
  await button(page, 'Chapters').click();
  await page.locator('.chapter').first().click();
  await expect(saved(page)).toBeVisible();
}

async function mode(page: Page, layout: string, rightToLeft = false) {
  await button(page, 'Reader settings').click();
  await button(page, layout).click();
  if (rightToLeft) await button(page, 'Right to left').click();
  await button(page, 'Close reader settings').click();
  await expect(saved(page)).toBeVisible();
}

async function longSheets(page: Page, library: MockLibrary) {
  const mock = provider(library);
  const bytes = Buffer.from(await page.evaluate(() => {
    const canvas = document.createElement('canvas');
    canvas.width = 32; canvas.height = 256;
    return canvas.toDataURL('image/png').split(',')[1];
  }), 'base64');
  const original = library.override!;
  library.override = request => request.method === 'reading.page' ? Promise.resolve(bytes) : original(request);
  return mock;
}

test('spreads pair consecutive pages from the cover, reverse visually, and keep the exact saved page', async ({ page, library }) => {
  const { edition } = provider(library);
  await read(page);
  await mode(page, 'Two pages', true);
  await expect(photos(page)).toHaveCount(1);
  await expect(button(page, 'Next page')).toHaveAttribute('aria-keyshortcuts', 'ArrowLeft');
  await page.keyboard.press('ArrowLeft');
  await expect(number(page)).toHaveValue('2');
  await expect(photos(page)).toHaveCount(2);
  await expect.poll(() => photos(page).evaluateAll(images => images.map(img => img.getBoundingClientRect().left)))
    .toEqual([720, 0]);
  await page.keyboard.press('ArrowLeft');
  await expect(number(page)).toHaveValue('4');
  await page.keyboard.press('ArrowRight');
  await expect(number(page)).toHaveValue('2');
  await number(page).fill('3');
  await number(page).press('Enter');
  await expect.poll(() => edition.bookmark?.page).toBe(3);
  await expect(page.getByText('Pages 2–3')).toBeVisible();
  await page.reload();
  await button(page, 'Resume · Chapter 4 · p. 3').click();
  await expect(saved(page)).toBeVisible();
  await expect(number(page)).toHaveValue('3');
  await expect(photos(page)).toHaveCount(2);
  await expect(page.getByText('Pages 2–3')).toBeVisible();
  await button(page, 'Reader settings').click();
  await expect(button(page, 'Right to left')).toHaveAttribute('aria-pressed', 'true');
  await page.getByRole('checkbox', { name: 'Show the first page alone' }).uncheck();
  await page.keyboard.press('Escape');
  await expect(button(page, 'Reader settings')).toBeFocused();
  await expect(page.getByText('Pages 3–4')).toBeVisible();
  await page.keyboard.press('End');
  await expect(page.getByText('Pages 11–12')).toBeVisible();
  await expect(button(page, 'Next page')).toBeDisabled();
  await expect(button(page, 'Log +1 (3 → 4)')).toBeEnabled();
  await page.keyboard.press('Home');
  await expect(page.getByText('Pages 1–2')).toBeVisible();
  await expect(button(page, 'Previous page')).toBeDisabled();
  expect(library.entries.get(manga)?.progress).toBe(3);
});

test('spread falls back to one page on a phone, then returns without re-opening the chapter', async ({ page, library }) => {
  const { edition } = provider(library);
  await read(page);
  await mode(page, 'Two pages');
  await button(page, 'Next page').click();
  await expect(photos(page)).toHaveCount(2);
  await page.setViewportSize({ width: 360, height: 715 });
  await expect(photos(page)).toHaveCount(1);
  await button(page, 'Reader settings').click();
  await expect(page.getByText(/Widen the window/)).toBeVisible();
  await page.keyboard.press('ArrowRight');
  await page.keyboard.press('Escape');
  await expect(number(page)).toHaveValue('2');
  await page.keyboard.press('PageDown');
  await expect(number(page)).toHaveValue('3');
  await page.setViewportSize({ width: 1024, height: 768 });
  await expect(photos(page)).toHaveCount(2);
  await expect(page.getByText('Pages 2–3')).toBeVisible();
  await expect.poll(() => edition.bookmark?.page).toBe(3);
  expect(edition.bookmark?.view?.layout).toBe('spread');
  expect(library.requests.filter(r => r.method === 'reading.open')).toHaveLength(1);
});

test('long, joined pages resume at the same point after resize, zoom, Back and restart', async ({ page, library }) => {
  const { edition } = await longSheets(page, library);
  await page.setViewportSize({ width: 810, height: 650 });
  await read(page);
  await button(page, 'Reader settings').click();
  await page.getByRole('checkbox', { name: 'Join pages without gaps' }).check();
  await button(page, 'Close reader settings').click();
  await page.keyboard.press('ArrowRight');
  await expect(photos(page)).toHaveCount(4);
  const gap = await photos(page).evaluateAll(images => images[1].getBoundingClientRect().top - images[0].getBoundingClientRect().bottom);
  expect(Math.abs(gap)).toBeLessThan(1);
  const fraction = () => viewport(page).evaluate(node => {
    const sheet = node.querySelectorAll<HTMLElement>('.sheet')[1];
    return (node.scrollTop - sheet.offsetTop) / sheet.offsetHeight;
  });
  await viewport(page).evaluate(node => {
    const sheet = node.querySelectorAll<HTMLElement>('.sheet')[1];
    node.scrollTop = sheet.offsetTop + 0.438 * sheet.offsetHeight;
  });
  await expect.poll(() => edition.bookmark?.offset).toBeCloseTo(4380, -1);
  await button(page, 'Zoom in').click();
  await expect.poll(fraction).toBeCloseTo(0.438, 3);
  await page.setViewportSize({ width: 400, height: 780 });
  await expect.poll(fraction).toBeCloseTo(0.438, 3);
  await button(page, 'Back to chapters').click();
  await expect(button(page, 'Resume · Chapter 4 Page 2 of 12')).toBeVisible();
  await page.reload();
  await button(page, 'Resume · Chapter 4 · p. 2').click();
  await expect(photos(page)).toHaveCount(4);
  await expect.poll(fraction).toBeCloseTo(0.438, 3);
  await expect(button(page, '125%, reset zoom')).toBeVisible();
  await button(page, 'Reader settings').click();
  await expect(page.getByRole('checkbox', { name: 'Join pages without gaps' })).toBeChecked();
  await button(page, 'Reset').click();
  await page.keyboard.press('Escape');
  await expect(button(page, '100%, reset zoom')).toBeVisible();
  expect(library.entries.get(manga)?.progress).toBe(3);
});

test('dragging the timeline only loads and bookmarks the final page', async ({ page, library }) => {
  const { edition, chapters } = provider(library);
  chapters[0].pageCount = 100;
  await read(page);
  await expect(photos(page)).toHaveCount(3);
  const seek = page.getByRole('slider', { name: 'Jump to page' });
  const rect = (await seek.boundingBox())!;
  const y = rect.y + rect.height / 2;
  await page.mouse.move(rect.x + 8, y);
  await page.mouse.down();
  await page.mouse.move(rect.x + rect.width * 0.75, y, { steps: 20 });
  await expect(seek).toHaveAttribute('aria-valuetext', /Page 7[456] of 100/);
  expect(edition.bookmark?.page).toBe(1);
  expect(library.requests.filter(r => r.method === 'reading.page')).toHaveLength(3);
  const target = Number(await seek.inputValue());
  await page.mouse.up();
  await expect(seek).toHaveValue(String(target));
  await expect.poll(() => edition.bookmark?.page).toBe(target);
  await expect(number(page)).toHaveValue(String(target));
  expect(library.requests.filter(r => r.method === 'reading.bookmark').map(r => r.params.page)).toEqual([1, target]);
  await expect(viewport(page)).toBeFocused();
  await page.keyboard.press('f');
  await expect(button(page, 'Show controls')).toBeVisible();
  await page.keyboard.press('Escape');
  await seek.press('End');
  await expect.poll(() => edition.bookmark?.page).toBe(100);
  await seek.press('Home');
  await expect.poll(() => edition.bookmark?.page).toBe(1);
});

test('Space reads the next screen, and focus and chapter shortcuts work on a Cyrillic keyboard', async ({ page, library }) => {
  const { edition } = await longSheets(page, library);
  await read(page);
  await expect(viewport(page)).toBeFocused();
  await page.keyboard.press('Space');
  await expect.poll(() => viewport(page).evaluate(node => node.scrollTop)).toBeGreaterThan(300);
  await page.keyboard.press('Shift+Space');
  await expect.poll(() => viewport(page).evaluate(node => node.scrollTop)).toBe(0);
  const shortcut = (key: string, code: string) => viewport(page).dispatchEvent('keydown', { key, code });
  await shortcut('а', 'KeyF');
  await expect(button(page, 'Show controls')).toBeVisible();
  await page.keyboard.press('Escape');
  await shortcut('ъ', 'BracketRight');
  await expect.poll(() => edition.bookmark?.chapterId).toBe('24');
  await shortcut('х', 'BracketLeft');
  await expect.poll(() => edition.bookmark?.chapterId).toBe('23');
  await button(page, 'Reader settings').press('Space');
  await expect(button(page, 'Close reader settings')).toBeFocused();
  await page.keyboard.press('Escape');
  await button(page, 'Back to chapters').press('Space');
  await expect(page.locator('.chapter').first()).toBeFocused();
});

test('clicks, swipes and focus mode respect page direction without hiding the escape route', async ({ page, library }) => {
  provider(library);
  await page.setViewportSize({ width: 720, height: 580 });
  await read(page);
  await mode(page, 'Single page', true);
  await expect(photos(page)).toHaveCount(1);
  await page.mouse.click(100, 280);
  await expect(number(page)).toHaveValue('2');
  await page.mouse.click(650, 280);
  await expect(number(page)).toHaveValue('1');
  await page.mouse.move(160, 280);
  await page.mouse.down();
  await page.mouse.move(410, 280, { steps: 5 });
  await page.mouse.up();
  await expect(number(page)).toHaveValue('2');
  await page.mouse.click(360, 280);
  await expect(button(page, 'Show controls')).toBeVisible();
  await expect(button(page, 'Back to chapters')).toBeHidden();
  await expect(viewport(page)).toBeFocused();
  await page.keyboard.press('ArrowLeft');
  await expect(photos(page)).toHaveAttribute('alt', 'Page 3');
  await page.keyboard.press('Escape');
  await expect(number(page)).toHaveValue('3');
  await page.keyboard.press('f');
  await expect(button(page, 'Show controls')).toBeVisible();
  await button(page, 'Show controls').click();
  await expect(number(page)).toHaveValue('3');
  await page.keyboard.press('End');
  await button(page, 'Hide controls').click();
  await page.keyboard.press('ArrowLeft');
  await expect(button(page, 'Log +1 (3 → 4)')).toBeVisible();
  expect(library.requests.some(r => r.method === 'library.progress')).toBe(false);
});

test('the previous chapter, shortcuts and duplicate chapter labels use IDs and keep the viewing settings', async ({ page, library }) => {
  const { edition } = provider(library);
  await read(page);
  await mode(page, 'Single page');
  await expect(button(page, 'Previous chapter')).toBeDisabled();
  await page.keyboard.press('=');
  await expect(button(page, '125%, reset zoom')).toBeVisible();
  await button(page, 'Next chapter').click();
  await expect.poll(() => edition.bookmark?.chapterId).toBe('24');
  await expect(button(page, '125%, reset zoom')).toBeVisible();
  await expect(photos(page)).toHaveCount(1);
  await expect(page.locator('.reader .title')).toContainText('Chapter 4.5 · B');
  await page.keyboard.press(']');
  await expect.poll(() => edition.bookmark?.chapterId).toBe('25');
  await expect(page.locator('.reader .title')).toContainText('Chapter 4.5 · C');
  await expect(button(page, 'Next chapter')).toBeDisabled();
  await button(page, 'Previous chapter').click();
  await expect.poll(() => edition.bookmark?.chapterId).toBe('24');
  await page.keyboard.press('[');
  await expect.poll(() => edition.bookmark?.chapterId).toBe('23');
  await page.keyboard.press('0');
  await expect(button(page, '100%, reset zoom')).toBeVisible();
  expect(library.entries.get(manga)?.progress).toBe(3);
});

test('a missing half of a spread is retriable and cannot complete the chapter', async ({ page, library }) => {
  const { edition, chapters } = provider(library);
  chapters[0].pageCount = 7;
  await read(page);
  await mode(page, 'Two pages');
  library.failNext('reading.page', 'No access to that page.');
  await number(page).fill('6');
  await number(page).press('Enter');
  await expect(button(page, 'Retry page 6')).toBeVisible();
  await expect(photos(page)).toHaveAttribute('alt', 'Page 7');
  await expect(button(page, 'Log +1 (3 → 4)')).toBeHidden();
  expect(edition.bookmark?.page).toBe(1);
  await button(page, 'Retry page 6').click();
  await expect(button(page, 'Log +1 (3 → 4)')).toBeVisible();
  await expect.poll(() => edition.bookmark?.page).toBe(6);
  await expect(photos(page)).toHaveCount(2);
  expect(library.entries.get(manga)?.progress).toBe(3);
});

test('a pending long-page save is sent before close and the chapter list retains its filter', async ({ page, library }) => {
  const { edition } = await longSheets(page, library);
  await page.goto(mangaRoute);
  await button(page, 'Chapters').click();
  const filter = page.getByRole('searchbox', { name: 'Filter chapters' });
  await filter.fill('4.5');
  await button(page, 'Reverse chapter order').click();
  await page.locator('.chapter').first().click();
  await expect(saved(page)).toBeVisible();
  await viewport(page).evaluate(node => {
    node.scrollTop = node.querySelector<HTMLElement>('.sheet')!.offsetHeight * 0.65;
  });
  await expect(saved(page)).toBeHidden();
  await page.keyboard.press('Escape');
  await expect(filter).toHaveValue('4.5');
  await expect(page.locator('.chapter').first()).toBeFocused();
  await expect.poll(() => edition.bookmark?.offset).toBeCloseTo(6500, -1);
  const calls = library.requests.map(r => r.method);
  expect(calls.lastIndexOf('reading.bookmark')).toBeLessThan(calls.lastIndexOf('reading.close'));
});

test('the native picker can cancel, retry and read a standalone CBZ without a catalog match', async ({ page, library }) => {
  await page.addInitScript(() => {
    let calls = 0;
    Object.assign(window, { __TAURI_INTERNALS__: {
      transformCallback: () => 1,
      unregisterCallback: () => {},
      invoke: async (command: string, args: Record<string, unknown> = {}) => {
        if (command === 'pick_comic') {
          if (Object.keys(args).length) throw new Error('The caller must not provide a file path');
          if (++calls === 1) return null;
          if (calls === 2) throw 'Unable to open the selected comic.';
          return {
            title: 'Вечерний поезд', session: { ticket: 'file', pageCount: 6 },
            bookmark: { chapterId: 'cbz', label: 'Local comic', page: 3, pageCount: 6, offset: 0,
              view: { layout: 'single', zoom: 125, gapless: false, rightToLeft: true, coverAlone: true } },
          };
        }
        if (command === 'backend_request') {
          const reply = await fetch('/api/rpc', {
            method: 'POST', headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ method: args.method, params: args.params }),
          });
          return args.method === 'reading.page' ? reply.arrayBuffer() : (await reply.json()).result;
        }
        return null;
      },
    } });
  });
  const { chapters } = provider(library);
  chapters[0].id = 'file';
  library.entries.clear();
  await page.setViewportSize({ width: 360, height: 660 });
  await page.goto('/#library');
  const open = button(page, 'Open CBZ');
  await open.click();
  await expect(open).toBeFocused();
  await open.click();
  await expect(page.getByRole('alert')).toHaveText('Unable to open the selected comic.');
  await button(page, 'Choose another file').click();
  await expect(page.getByRole('dialog', { name: 'Read Вечерний поезд' })).toBeVisible();
  await expect(number(page)).toHaveValue('3');
  await expect(button(page, '125%, reset zoom')).toBeVisible();
  await expect(button(page, 'Next chapter')).toHaveCount(0);
  await page.keyboard.press('ArrowLeft');
  await expect(number(page)).toHaveValue('4');
  await page.keyboard.press('End');
  await expect(saved(page)).toBeVisible();
  await expect(page.getByRole('button', { name: /Log \+1/ })).toHaveCount(0);
  await button(page, 'Back to library').click();
  await expect(open).toBeFocused();
  await expect.poll(() => library.requests.some(r => r.method === 'reading.close' && r.params.ticket === 'file')).toBe(true);
  expect(library.requests.some(r => ['reading.open', 'reading.local', 'reading.link', 'library.add', 'library.progress'].includes(r.method))).toBe(false);
  expect(library.entries.size).toBe(0);
});

test.describe('touch reading', () => {
  test.use({ hasTouch: true });
  test('single pages turn by tapping the outer edges, and a center tap hides and restores controls', async ({ page, library }) => {
    provider(library);
    await page.setViewportSize({ width: 375, height: 700 });
    await read(page);
    await mode(page, 'Single page');
    await page.touchscreen.tap(340, 250);
    await expect(number(page)).toHaveValue('2');
    await page.touchscreen.tap(180, 250);
    await expect(button(page, 'Show controls')).toBeVisible();
    await page.touchscreen.tap(20, 250);
    await expect(photos(page)).toHaveAttribute('alt', 'Page 1');
    await page.touchscreen.tap(180, 250);
    await expect(number(page)).toHaveValue('1');
  });
});

test('drag and keyboard pan an enlarged page without turning it, with a timed way back to controls', async ({ page, library }) => {
  const { edition } = provider(library);
  await page.setViewportSize({ width: 650, height: 720 });
  await read(page);
  await mode(page, 'Single page');
  await button(page, 'Zoom in').click();
  await button(page, 'Zoom in').click();
  const offsets = () => viewport(page).evaluate(node => [node.scrollLeft, node.scrollTop]);
  await expect.poll(async () => (await offsets())[0]).toBeGreaterThan(100);
  const x = (await offsets())[0];
  await page.mouse.move(350, 380);
  await page.mouse.down();
  await page.mouse.move(245, 283, { steps: 6 });
  await page.mouse.up();
  await expect.poll(async () => (await offsets())[0]).toBeGreaterThan(x + 95);
  await expect.poll(async () => (await offsets())[1]).toBeGreaterThan(90);
  await expect.poll(() => edition.bookmark?.offset).toBeGreaterThan(900);
  await page.keyboard.press('Shift+ArrowLeft');
  await expect.poll(async () => (await offsets())[0]).toBeCloseTo(x + 25, -1);
  await expect(number(page)).toHaveValue('1');
  await button(page, 'Hide controls').click();
  const reveal = button(page, 'Show controls');
  await expect(reveal).toHaveCSS('opacity', '0');
  await page.mouse.move(230, 240);
  await expect(reveal).toHaveCSS('opacity', '1');
  await page.keyboard.press('Escape');
  await expect(number(page)).toHaveValue('1');
});
