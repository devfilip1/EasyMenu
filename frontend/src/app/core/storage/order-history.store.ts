import { Injectable, signal } from '@angular/core';

/** An order bought on this device. Entries saved before 002 have no `kind`. */
export interface OrderHistoryEntry {
  kind?: 'order';
  publicToken: string;
  slug: string;
  pickupCode: string;
  createdAt: string;
}

/** A space reservation made on this device (002, research R11). */
export interface ReservationHistoryEntry {
  kind: 'reservation';
  publicToken: string;
  slug: string;
  reservationCode: string;
  spaceName: string;
  /** Calendar date of the reservation, yyyy-MM-dd. */
  date: string;
  createdAt: string;
}

export type HistoryEntry = OrderHistoryEntry | ReservationHistoryEntry;

/** localStorage key of the guest's recent orders and reservations. */
export const ORDER_HISTORY_KEY = 'easymenu.orders';

/** Orders and reservations together. */
const MAX_ENTRIES = 10;

/**
 * The guest's recent orders and reservations on this device (no account needed), persisted in
 * localStorage. Most recent first, at most 10 entries in total.
 */
@Injectable({ providedIn: 'root' })
export class OrderHistoryStore {
  private readonly list = signal<HistoryEntry[]>(readEntries());

  /** Most recent first, at most 10. */
  readonly entries = this.list.asReadonly();

  remember(entry: HistoryEntry): void {
    const clean = normalize(entry);
    if (!clean) return;
    const others = this.list().filter((e) => e.publicToken !== clean.publicToken);
    const next = [clean, ...others].slice(0, MAX_ENTRIES);
    this.list.set(next);
    try {
      localStorage.setItem(ORDER_HISTORY_KEY, JSON.stringify(next));
    } catch {
      // Storage unavailable: the history lives only in memory.
    }
  }

  /** The latest order (never a reservation) at this establishment. */
  lastForSlug(slug: string): OrderHistoryEntry | null {
    return this.list().find((e): e is OrderHistoryEntry => isOrder(e) && e.slug === slug) ?? null;
  }

  /** Orders and reservations at this establishment, most recent first. */
  entriesForSlug(slug: string): HistoryEntry[] {
    return this.list().filter((e) => e.slug === slug);
  }
}

function isOrder(entry: HistoryEntry): entry is OrderHistoryEntry {
  return entry.kind !== 'reservation';
}

function readEntries(): HistoryEntry[] {
  try {
    const value: unknown = JSON.parse(localStorage.getItem(ORDER_HISTORY_KEY) ?? '[]');
    if (!Array.isArray(value)) return [];
    return value
      .map(normalize)
      .filter((e): e is HistoryEntry => e !== null)
      .slice(0, MAX_ENTRIES);
  } catch {
    return [];
  }
}

/**
 * Validates an entry (stored data is user-editable) and keeps exactly its known fields.
 * Entries without `kind` are orders; a reservation with a missing or mistyped field is dropped.
 */
function normalize(value: unknown): HistoryEntry | null {
  if (typeof value !== 'object' || value === null) return null;
  const e = value as Record<string, unknown>;
  const text = (key: string) => typeof e[key] === 'string';
  if (!text('publicToken') || !text('slug') || !text('createdAt')) return null;

  if (e['kind'] === 'reservation') {
    if (!text('reservationCode') || !text('spaceName') || !text('date')) return null;
    return {
      kind: 'reservation',
      publicToken: e['publicToken'] as string,
      slug: e['slug'] as string,
      reservationCode: e['reservationCode'] as string,
      spaceName: e['spaceName'] as string,
      date: e['date'] as string,
      createdAt: e['createdAt'] as string,
    };
  }
  if (e['kind'] !== undefined && e['kind'] !== 'order') return null;
  if (!text('pickupCode')) return null;
  return {
    kind: 'order',
    publicToken: e['publicToken'] as string,
    slug: e['slug'] as string,
    pickupCode: e['pickupCode'] as string,
    createdAt: e['createdAt'] as string,
  };
}
