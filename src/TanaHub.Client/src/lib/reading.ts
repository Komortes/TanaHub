import { request } from './api';

export type ServerKind = 'Suwayomi' | 'Komga' | 'MangaDex';
export type Auth = 'None' | 'Basic' | 'ApiKey';
export type Source = { id: string; name: string; language: string | null };
export type Server = {
  id: string; kind: ServerKind; name: string; address: string; authentication: Auth; sources: Source[];
};
export type ReaderView = {
  layout: 'scroll' | 'single' | 'spread'; zoom: number; rightToLeft: boolean; coverAlone: boolean; gapless: boolean;
};
export type Bookmark = {
  chapterId: string; label: string; page: number; pageCount: number; savedAt: string; offset?: number; view?: ReaderView | null;
};
export type Edition = {
  id: string; mediaId: string; serverId: string; source: Source; externalId: string; title: string; bookmark: Bookmark | null;
};
export type ReadingState = { servers: Server[]; editions: Edition[] };
export type Match = { id: string; title: string; author: string | null; language: string | null; translations?: string[] | null };
export type Chapter = { id: string; label: string; group: string | null; date: string | null; pageCount: number | null; number: string | null };
export type Chapters = { edition: Edition; items: Chapter[] };
export type Session = { ticket: string; pageCount: number };
export type LocalBook = { title: string; session: Session; bookmark: Bookmark | null };
export type WatchLink = { site: string; title: string; url: string };
export type WatchOptions = { episodes: WatchLink[]; services: WatchLink[] };

export const reading = {
  async chooseComic() {
    const { invoke } = await import('@tauri-apps/api/core');
    try { return await invoke<LocalBook | null>('pick_comic'); }
    catch (error) { throw new Error(typeof error === 'string' ? error : 'Could not open this CBZ file. Try another comic.'); }
  },
  state: (mediaId?: string) => request<ReadingState>('reading.state', { mediaId }),
  connect: (config: {
    kind: ServerKind; name: string; address: string; username?: string; password?: string; apiKey?: string; allowInsecureLan: boolean;
  }) => request<Server>('reading.connect', config),
  refresh: (serverId: string) => request<Server>('reading.refresh', { serverId }),
  disconnect: (serverId: string) => request('reading.disconnect', { serverId }),
  search: (serverId: string, sourceId: string, query: string, page: number) =>
    request<{ items: Match[]; hasNextPage: boolean }>('reading.search', { serverId, sourceId, query, page }),
  link: (mediaId: string, serverId: string, sourceId: string, match: Match) =>
    request<Chapters>('reading.link', { mediaId, serverId, sourceId, externalId: match.id, title: match.title }),
  unlink: (editionId: string) => request('reading.unlink', { editionId }),
  chapters: (editionId: string) => request<Chapters>('reading.chapters', { editionId }),
  open: (editionId: string, chapterId: string) => request<Session>('reading.open', { editionId, chapterId }),
  page: (ticket: string, page: number) => request<ArrayBuffer>('reading.page', { ticket, page }),
  bookmark: (ticket: string, page: number, offset: number, view: ReaderView) =>
    request<Bookmark>('reading.bookmark', { ticket, page, offset, view }),
  close: (ticket: string) => request('reading.close', { ticket }),
  watch: (mediaId: string) => request<WatchOptions>('media.watch', { mediaId }),
};

export function describe(source: Source) {
  return source.language ? source.name + ' · ' + source.language.toUpperCase() : source.name;
}

export function failure(reason: unknown) {
  return reason instanceof Error ? reason.message : 'Something went wrong. Please try again.';
}
