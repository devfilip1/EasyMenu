import { TestBed } from '@angular/core/testing';
import { ORDER_HISTORY_KEY, OrderHistoryEntry, OrderHistoryStore } from './order-history.store';

/**
 * API expected after 002 T013 (research R11). Declared here so this spec compiles before the
 * store grows it; the real store is cast to it, so a missing member fails at run time.
 */
interface ReservationHistoryEntry {
  kind: 'reservation';
  publicToken: string;
  slug: string;
  reservationCode: string;
  spaceName: string;
  /** yyyy-MM-dd */
  date: string;
  createdAt: string;
}
type AnyHistoryEntry = (OrderHistoryEntry & { kind?: 'order' }) | ReservationHistoryEntry;
interface HistoryApi {
  entries(): AnyHistoryEntry[];
  remember(entry: AnyHistoryEntry): void;
  lastForSlug(slug: string): (OrderHistoryEntry & { kind?: 'order' }) | null;
  entriesForSlug(slug: string): AnyHistoryEntry[];
}

function entry(n: number, slug = 'bar-do-ze'): OrderHistoryEntry {
  return {
    publicToken: `token-${String(n).padStart(2, '0')}`.padEnd(43, 'x'),
    slug,
    pickupCode: `K${String(n).padStart(3, '2')}`,
    createdAt: new Date(Date.UTC(2026, 10, 26, 12, n)).toISOString(),
  };
}

function reservation(n: number, slug = 'bar-do-ze'): ReservationHistoryEntry {
  return {
    kind: 'reservation',
    publicToken: `resv-${String(n).padStart(2, '0')}`.padEnd(43, 'y'),
    slug,
    reservationCode: `K7P4Q${n % 10}`,
    spaceName: 'Camarote 1',
    date: '2026-12-11',
    createdAt: new Date(Date.UTC(2026, 10, 26, 12, n)).toISOString(),
  };
}

const isReservation = (e: AnyHistoryEntry) => e.kind === 'reservation';

describe('OrderHistoryStore', () => {
  let store: OrderHistoryStore;
  let history: HistoryApi;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({});
    store = TestBed.inject(OrderHistoryStore);
    history = store as unknown as HistoryApi;
  });

  afterEach(() => localStorage.clear());

  describe('orders (001)', () => {
    it('remembers an order, most recent first', () => {
      store.remember(entry(1));
      store.remember(entry(2));

      expect(store.entries()).toMatchObject([entry(2), entry(1)]);
    });

    it('keeps only the 10 most recent orders', () => {
      for (let n = 1; n <= 12; n++) store.remember(entry(n));

      const tokens = store.entries().map((e) => e.publicToken);
      expect(tokens).toHaveLength(10);
      expect(tokens).toEqual(Array.from({ length: 10 }, (_, i) => entry(12 - i).publicToken));
    });

    it('does not duplicate an order remembered twice', () => {
      store.remember(entry(1));
      store.remember(entry(1));

      expect(store.entries()).toMatchObject([entry(1)]);
      expect(store.entries()).toHaveLength(1);
    });

    it('persists in localStorage and survives a fresh store', () => {
      store.remember(entry(1));

      expect(localStorage.getItem(ORDER_HISTORY_KEY)).not.toBeNull();
      const fresh = TestBed.runInInjectionContext(() => new OrderHistoryStore());
      expect(fresh.entries()).toMatchObject([entry(1)]);
    });

    it('lastForSlug returns the most recent order of that establishment', () => {
      store.remember(entry(1, 'bar-do-ze'));
      store.remember(entry(2, 'outro-bar'));
      store.remember(entry(3, 'bar-do-ze'));
      store.remember(entry(4, 'outro-bar'));

      expect(store.lastForSlug('bar-do-ze')).toMatchObject(entry(3, 'bar-do-ze'));
      expect(store.lastForSlug('outro-bar')).toMatchObject(entry(4, 'outro-bar'));
      expect(store.lastForSlug('sem-pedidos')).toBeNull();
    });
  });

  describe('reservations (002 T012, research R11)', () => {
    it('remembers a reservation with all its fields', () => {
      history.remember(reservation(1));

      expect(history.entries()).toEqual([reservation(1)]);
    });

    it('reads old entries without kind as orders', () => {
      localStorage.setItem(ORDER_HISTORY_KEY, JSON.stringify([entry(1)]));

      const fresh = TestBed.runInInjectionContext(() => new OrderHistoryStore()) as unknown as HistoryApi;

      expect(fresh.entries()).toHaveLength(1);
      expect(fresh.entries()[0]).toMatchObject(entry(1));
      expect(isReservation(fresh.entries()[0])).toBe(false);
      expect(fresh.lastForSlug('bar-do-ze')).toMatchObject(entry(1));
    });

    it('lastForSlug still returns only orders', () => {
      history.remember(entry(1));
      history.remember(reservation(2)); // newer, same slug

      expect(history.lastForSlug('bar-do-ze')).toMatchObject(entry(1));

      localStorage.clear();
      const onlyReservations = TestBed.runInInjectionContext(() => new OrderHistoryStore()) as unknown as HistoryApi;
      onlyReservations.remember(reservation(3));
      expect(onlyReservations.lastForSlug('bar-do-ze')).toBeNull();
    });

    it('entriesForSlug returns orders and reservations of that slug, most recent first', () => {
      history.remember(entry(1));
      history.remember(reservation(2));
      history.remember(entry(3, 'outro-bar'));
      history.remember(reservation(4, 'outro-bar'));
      history.remember(entry(5));

      const forSlug = history.entriesForSlug('bar-do-ze');
      expect(forSlug.map((e) => e.publicToken)).toEqual([
        entry(5).publicToken,
        reservation(2).publicToken,
        entry(1).publicToken,
      ]);
      expect(forSlug[1]).toEqual(reservation(2));
      expect(history.entriesForSlug('sem-nada')).toEqual([]);
    });

    it('keeps 10 entries in total, orders and reservations together', () => {
      for (let n = 1; n <= 6; n++) history.remember(entry(n));
      for (let n = 7; n <= 12; n++) history.remember(reservation(n));

      const all = history.entries();
      expect(all).toHaveLength(10);
      expect(all.filter(isReservation)).toHaveLength(6);
      expect(all.map((e) => e.publicToken)).not.toContain(entry(1).publicToken);
      expect(all.map((e) => e.publicToken)).not.toContain(entry(2).publicToken);
    });

    it.each([
      ['without reservationCode', { reservationCode: undefined }],
      ['without spaceName', { spaceName: undefined }],
      ['without date', { date: undefined }],
      ['with a numeric date', { date: 20261211 }],
      ['with a numeric reservationCode', { reservationCode: 123456 }],
      ['without publicToken', { publicToken: undefined }],
    ])('drops a stored reservation %s when reading', (_case, broken) => {
      const bad = { ...reservation(1), ...broken };
      localStorage.setItem(ORDER_HISTORY_KEY, JSON.stringify([bad, reservation(2), entry(3)]));

      const fresh = TestBed.runInInjectionContext(() => new OrderHistoryStore()) as unknown as HistoryApi;

      expect(fresh.entries().map((e) => e.publicToken)).toEqual([
        reservation(2).publicToken,
        entry(3).publicToken,
      ]);
    });

    it('keeps the easymenu.orders key and persists reservations there', () => {
      expect(ORDER_HISTORY_KEY).toBe('easymenu.orders');

      history.remember(reservation(1));

      const stored = JSON.parse(localStorage.getItem('easymenu.orders') ?? '[]');
      expect(stored).toEqual([reservation(1)]);
      const fresh = TestBed.runInInjectionContext(() => new OrderHistoryStore()) as unknown as HistoryApi;
      expect(fresh.entries()).toEqual([reservation(1)]);
    });
  });
});
