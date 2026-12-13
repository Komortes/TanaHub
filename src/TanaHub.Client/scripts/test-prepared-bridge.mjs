import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { once } from 'node:events';
import { mkdtemp, rename, rm, writeFile } from 'node:fs/promises';
import { createServer } from 'node:http';
import { dirname, join, resolve } from 'node:path';
import { tmpdir } from 'node:os';
import { fileURLToPath } from 'node:url';
import { BridgeRpc } from './dev-bridge.ts';

const clientRoot = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const target = execFileSync('rustc', ['--print', 'host-tuple'], { encoding: 'utf8' }).trim();
const extension = process.platform === 'win32' ? '.exe' : '';
const binary = process.env.TANAHUB_TEST_BRIDGE_BINARY ?? join(clientRoot, 'src-tauri', 'binaries', `TanaHub.Bridge-${target}${extension}`);
const temporary = await mkdtemp(join(tmpdir(), 'tanahub-prepared-bridge-'));
const previousData = process.env.TANAHUB_DATA_DIRECTORY;
const previousExtraction = process.env.DOTNET_BUNDLE_EXTRACT_BASE_DIR;
process.env.TANAHUB_DATA_DIRECTORY = join(temporary, 'data');
process.env.DOTNET_BUNDLE_EXTRACT_BASE_DIR = join(temporary, 'runtime');
const bridge = new BridgeRpc(binary);
const view = { layout: 'scroll', zoom: 125, gapless: true, coverAlone: true, rightToLeft: false };
const local = join(temporary, 'Комикс.cbz');
const renamed = join(temporary, 'Moved.cbz');

// Exercise the real .NET stdout framing without a live provider or personal files.
async function checkReading() {
  const png = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=', 'base64');
  const demo = createServer((request, response) => {
    const path = request.url.split('?')[0];
    if (request.headers['x-api-key'] !== 'test-only') return response.writeHead(401).end();
    if (path === '/api/v1/books/B/pages/1') return response.writeHead(200, { 'Content-Type': 'image/png' }).end(png);
    const payload = {
      '/api/v1/libraries': [{ id: 'L', name: 'Books' }],
      '/api/v1/series/list': { last: true, content: [{ id: 'S', libraryId: 'L', name: 'Demo' }] },
      '/api/v1/books/list': { last: true, content: [{ id: 'B', libraryId: 'L', seriesId: 'S', name: 'Extra' }] },
      '/api/v1/books/B/pages': [{ number: 1, mediaType: 'image/png' }],
    }[path];
    if (!payload) return response.writeHead(404).end();
    response.writeHead(200, { 'Content-Type': 'application/json' }).end(JSON.stringify(payload));
  });
  demo.listen(0, '127.0.0.1');
  try {
    await once(demo, 'listening');
    assert.deepEqual(await bridge.request('reading.state', {}), { servers: [], editions: [] });
    const address = 'http://127.0.0.1:' + demo.address().port;
    const server = await bridge.request('reading.connect', { kind: 'Komga', address, apiKey: 'test-only' });
    const source = { serverId: server.id, sourceId: server.sources[0].id };
    const match = (await bridge.request('reading.search', { ...source, query: 'Demo' })).items[0];
    const list = await bridge.request('reading.link', {
      ...source, mediaId: 'mal:manga:999999999', externalId: match.id, title: match.title,
    });
    const { ticket } = await bridge.request('reading.open', { editionId: list.edition.id, chapterId: list.items[0].id });
    await assert.rejects(bridge.request('reading.page', { ticket, page: 2 }), /outside/);
    assert.deepEqual(await bridge.request('reading.page', { ticket, page: 1 }), png);
    const mark = await bridge.request('reading.bookmark', { ticket, page: 1 });
    assert.equal(mark.label, 'Extra');
    assert.equal(mark.offset, 0);
    await bridge.request('reading.bookmark', { ticket, page: 1, offset: 4870, view });
    await assert.rejects(bridge.request('reading.bookmark', { ticket, page: 1, offset: 10001 }), /offset/);
    await assert.rejects(bridge.request('reading.bookmark', { ticket, page: 1, view: { ...view, zoom: 114 } }), /zoom/);
    await assert.rejects(bridge.request('reading.bookmark', { ticket, page: 1, view: { ...view, gapless: 1 } }), /boolean/);
    await bridge.request('reading.close', { ticket });
    // A one-page, uncompressed CBZ containing the PNG above. No zip executable needed.
    await writeFile(local, Buffer.from('UEsDBBQAAAAAAAAAIQAzMwpxRAAAAEQAAAAFAAAAMS5wbmeJUE5HDQoaCgAAAA1JSERSAAAAAQAAAAEIBAAAALUcDAIAAAALSURBVHjaY2T4DwABBQEBJxjjZgAAAABJRU5ErkJgglBLAQIUAxQAAAAAAAAAIQAzMwpxRAAAAEQAAAAFAAAAAAAAAAAAAACAAQAAAAAxLnBuZ1BLBQYAAAAAAQABADMAAABnAAAAAAA=', 'base64'));
    const comic = await bridge.request('reading.local', { path: local });
    assert.equal(comic.title, 'Комикс');
    assert.ok(!JSON.stringify(comic).includes(temporary));
    const position = { ticket: comic.session.ticket, page: 1 };
    assert.deepEqual(await bridge.request('reading.page', position), png);
    await bridge.request('reading.bookmark', { ...position, offset: 3200, view });
    await bridge.request('reading.close', { ticket: comic.session.ticket });
    await rename(local, renamed);
    return server.id;
  } finally {
    demo.close();
    demo.closeAllConnections();
  }
}

let restarted;
try {
  const empty = await bridge.request('library.list', {});
  assert.equal(empty.items.length, 0);
  const added = await bridge.request('library.add', { mediaId: 'anilist:154587' });
  assert.equal(added.media.title, "Frieren: Beyond Journey's End");
  assert.equal(added.status, 'Planning');
  const started = await bridge.request('library.progress', { mediaId: added.mediaId });
  assert.equal(started.status, 'Watching');
  assert.ok(started.startedAt);
  const firstHome = await bridge.request('home.get', {});
  assert.equal(firstHome.continueItems[0].mediaId, added.mediaId);
  await Promise.all([
    bridge.request('library.progress', { mediaId: added.mediaId, amount: 3 }),
    bridge.request('library.score', { mediaId: added.mediaId, score: 9 }),
    bridge.request('library.notes', { mediaId: added.mediaId, notes: 'Продолжить вечером' }),
  ]);
  await assert.rejects(bridge.request('library.score', { mediaId: added.mediaId, score: 11 }), /score|оцен|0.*10/i);
  const xml = '<myanimelist><manga><manga_mangadb_id>999999999</manga_mangadb_id><manga_title>История &amp; звёзды</manga_title><manga_chapters>52</manga_chapters></manga></myanimelist>';
  const preview = await bridge.request('library.import.preview', { xml });
  assert.equal(preview.items[0].media.title, 'История & звёзды');
  assert.equal((await bridge.request('library.list', {})).totalCount, 1);
  await bridge.request('library.import.apply', { xml });
  const serverId = await checkReading();
  bridge.close();
  restarted = new BridgeRpc(binary);
  const state = await restarted.request('reading.state', { mediaId: 'mal:manga:999999999' });
  const moved = await restarted.request('reading.local', { path: renamed });
  assert.equal(moved.bookmark.offset, 3200);
  assert.deepEqual(moved.bookmark.view, view);
  await restarted.request('reading.close', { ticket: moved.session.ticket });
  assert.equal(state.editions[0].bookmark.page, 1);
  assert.equal(state.editions[0].bookmark.offset, 4870);
  assert.deepEqual(state.editions[0].bookmark.view, view);
  assert.ok(!JSON.stringify(state).includes('test-only'));
  await restarted.request('reading.disconnect', { serverId });
  assert.deepEqual(await restarted.request('reading.state', { mediaId: 'mal:manga:999999999' }), { servers: [], editions: [] });
  const saved = await restarted.request('library.get', { mediaId: added.mediaId });
  assert.equal(saved.progress, 4);
  assert.equal(saved.score, 9);
  assert.equal(saved.notes, 'Продолжить вечером');
  assert.equal(saved.status, 'Watching');
  const imported = await restarted.request('library.get', { mediaId: 'mal:manga:999999999' });
  assert.equal(imported.media.title, 'История & звёзды');
  assert.equal(imported.media.totalUnits, 52);
  await restarted.request('library.progress.set', { mediaId: added.mediaId, progress: 2147483647 });
  await assert.rejects(restarted.request('library.progress', { mediaId: added.mediaId, amount: 1 }), /range|progress/i);
  const summary = await restarted.request('home.get', {});
  assert.equal(summary.insights.episodesWatched, 2147483647);
  assert.ok(summary.insights.estimatedWatchMinutes > 2147483647);
  await restarted.request('library.dates', { mediaId: added.mediaId, startedAt: '2026-10-01T07:00:00Z', completedAt: '2026-10-11T07:00:00Z' });
  await restarted.request('library.review', { mediaId: added.mediaId, review: 'a'.repeat(4000) });
  await assert.rejects(restarted.request('library.review', { mediaId: added.mediaId, review: 'a'.repeat(4001) }), /4,000/i);
  const boundaries = await restarted.request('library.get', { mediaId: added.mediaId });
  assert.equal(boundaries.progress, 2147483647);
  assert.equal(boundaries.review.length, 4000);
  assert.equal(Date.parse(boundaries.startedAt), Date.parse('2026-10-01T07:00:00Z'));
  assert.equal(boundaries.score, 9);
  assert.equal(boundaries.status, 'Watching');
  await restarted.request('library.status', { mediaId: added.mediaId, status: 'Completed' });
  const completed = await restarted.request('library.get', { mediaId: added.mediaId });
  assert.equal(completed.status, 'Completed');
  assert.equal(Date.parse(completed.completedAt), Date.parse('2026-10-11T07:00:00Z'));
  assert.equal(completed.progress, 2147483647);
  if (target === 'aarch64-apple-darwin') {
    // The dynamic resolver failure on Apple Silicon was intermittent and occurred
    // before the first library response. A failed launch must fail the test.
    for (let launch = 0; launch < 8; launch++) {
      restarted.close();
      restarted = new BridgeRpc(binary);
      const library = await restarted.request('library.list', {});
      assert.equal(library.totalCount, 2);
      assert.equal(library.items.find(item => item.mediaId === added.mediaId)?.progress, completed.progress);
    }
  }
} finally {
  bridge.close();
  restarted?.close();
  if (previousData === undefined) delete process.env.TANAHUB_DATA_DIRECTORY;
  else process.env.TANAHUB_DATA_DIRECTORY = previousData;
  if (previousExtraction === undefined) delete process.env.DOTNET_BUNDLE_EXTRACT_BASE_DIR;
  else process.env.DOTNET_BUNDLE_EXTRACT_BASE_DIR = previousExtraction;
  // Windows keeps extracted SQLite DLLs locked briefly while the killed cores exit.
  await rm(temporary, { recursive: true, force: true, maxRetries: 10, retryDelay: 100 });
}
console.log('Prepared .NET sidecar passed: native runtime/SQLite load, reading, binary pages, real RPC mutations, validation, persistence after restart and cleanup. User data was isolated.');
