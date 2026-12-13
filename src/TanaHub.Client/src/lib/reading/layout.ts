import type { ReaderView } from '../reading';

export function defaultView(): ReaderView {
  return { layout: 'scroll', zoom: 100, rightToLeft: false, coverAlone: true, gapless: false };
}

export const spreadWidth = 680;

// Keep exact page IDs for jumps and bookmarks, even on the second half of a pair.
export function pageGroup(page: number, total: number, view: ReaderView, wide: boolean) {
  const pair = view.layout === 'spread' && wide;
  const start = view.coverAlone ? 2 : 1;
  const first = !pair || page < start ? page : page - (page - start) % 2;
  const last = pair && first >= start ? Math.min(first + 1, total) : first;
  const previous = Math.max(1, first - (pair ? 2 : 1));
  return { first, last, previous, next: Math.min(last + 1, total) };
}

export type PageGroup = ReturnType<typeof pageGroup>;
