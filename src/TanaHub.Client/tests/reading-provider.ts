import type { Chapter, Edition, ReaderView, Server } from '../src/lib/reading';
import type { MockLibrary } from './fixtures';

export const manga = 'anilist:30002';
export const mangaRoute = '/#title/anilist%3A30002';
const image = Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=', 'base64');

export function provider(library: MockLibrary, linked = true) {
  const sources = [{ id: '-3', name: 'Books', language: 'en' }, { id: '39', name: 'Books', language: 'ru' }];
  const server: Server = { id: 'main', name: 'Home', kind: 'Suwayomi', address: 'http://localhost:4567', authentication: 'None', sources };
  const edition: Edition = { id: 'local', mediaId: manga, serverId: server.id, source: sources[1], externalId: '79', title: 'The other spelling', bookmark: null };
  const chapters: Chapter[] = [
    { id: '23', label: 'Chapter 4', date: '2026-09-10', group: 'A', pageCount: 12, number: '4' },
    { id: '24', label: 'Chapter 4.5', date: null, group: 'B', pageCount: 3, number: '4.5' },
    { id: '25', label: 'Chapter 4.5', date: null, group: 'C', pageCount: 3, number: '4.5' },
  ];
  const state = { servers: [server], editions: linked ? [edition] : [] };
  library.override = async ({ method, params }) => {
    switch (method) {
      case 'reading.state': return state;
      case 'reading.connect':
        state.servers = [server];
        return server;
      case 'reading.refresh': return server;
      case 'reading.disconnect':
        state.servers = []; state.editions = [];
        return { disconnected: true };
      case 'reading.search': return { items: [{ id: '79', title: edition.title, author: 'K. Writer', language: 'ru' }], hasNextPage: false };
      case 'reading.link':
        state.editions = [edition];
        return { edition, items: chapters };
      case 'reading.chapters': return { edition, items: chapters };
      case 'reading.unlink':
        state.editions = [];
        return { unlinked: true };
      case 'reading.open': return { ticket: params.chapterId, pageCount: chapters.find(item => item.id === params.chapterId)?.pageCount };
      case 'reading.page': return image;
      case 'reading.bookmark': {
        const chapter = chapters.find(item => item.id === params.ticket)!;
        edition.bookmark = {
          chapterId: chapter.id, label: chapter.label, page: Number(params.page), pageCount: chapter.pageCount!,
          savedAt: new Date().toISOString(), offset: Number(params.offset), view: params.view as ReaderView,
        };
        return edition.bookmark;
      }
      case 'reading.close': return { closed: true };
    }
  };
  return { edition, chapters, server, state };
}
