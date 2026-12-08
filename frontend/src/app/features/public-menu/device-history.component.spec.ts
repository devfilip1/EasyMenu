import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { rowWith, rows, textOf } from '../../../testing/dom';
import { apiUrl, expectRequest, flushProblem, provideApiTesting, settle } from '../../../testing/http';
import { SLUG } from '../../../testing/public-menu';
import { publicReservation } from '../../../testing/reservations';
import { getPublicReservation } from '../../api/generated/fn/public-reservations/get-public-reservation';
import {
  OrderHistoryEntry,
  OrderHistoryStore,
  ReservationHistoryEntry,
} from '../../core/storage/order-history.store';
import { DeviceHistoryComponent } from './device-history.component';

const ENTRY = 'device-history-entry';

const ORDER: OrderHistoryEntry = {
  publicToken: 'ord_'.padEnd(43, 'o'),
  slug: SLUG,
  pickupCode: 'K7QX',
  createdAt: '2026-12-08T12:00:00Z',
};
const CAMAROTE: ReservationHistoryEntry = {
  kind: 'reservation',
  publicToken: 'res_camarote'.padEnd(43, 'c'),
  slug: SLUG,
  reservationCode: 'K7P4QX',
  spaceName: 'Camarote 1',
  date: '2026-12-11',
  createdAt: '2026-12-08T12:05:00Z',
};
const MESA: ReservationHistoryEntry = {
  kind: 'reservation',
  publicToken: 'res_mesa'.padEnd(43, 'm'),
  slug: SLUG,
  reservationCode: 'M3S4VP',
  spaceName: 'Mesa VIP',
  date: '2026-12-12',
  createdAt: '2026-12-08T12:10:00Z',
};
const OTHER_BAR: ReservationHistoryEntry = { ...CAMAROTE, publicToken: 'res_other'.padEnd(43, 'x'), slug: 'outro-bar' };

const reservationUrl = (token: string) => apiUrl(getPublicReservation.PATH, { publicToken: token });

describe('DeviceHistoryComponent (002 T038)', () => {
  let fixture: ComponentFixture<DeviceHistoryComponent>;
  let el: HTMLElement;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: provideApiTesting() });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
  });

  function remember(...entries: (OrderHistoryEntry | ReservationHistoryEntry)[]): void {
    const store = TestBed.inject(OrderHistoryStore);
    for (const entry of entries) store.remember(entry);
  }

  async function render(): Promise<void> {
    fixture = TestBed.createComponent(DeviceHistoryComponent);
    fixture.componentRef.setInput('slug', SLUG);
    el = fixture.nativeElement;
    await settle(fixture);
  }

  /** The block, found by its heading text. */
  const block = () =>
    Array.from(el.querySelectorAll<HTMLElement>('section')).find((s) =>
      textOf(s.querySelector('h2, h3')).includes('No seu aparelho'),
    );

  it('is not shown without entries for this establishment', async () => {
    remember(OTHER_BAR);

    await render();

    expect(block()).toBeUndefined();
    expect(rows(el, ENTRY)).toEqual([]);
  });

  it('lists the orders of this establishment with the code and a link to the order page', async () => {
    remember(ORDER);

    await render();

    expect(block()).toBeDefined();
    const order = rowWith(el, ENTRY, 'K7QX');
    expect(order.querySelector('a')?.getAttribute('href')).toBe(`/pedido/${ORDER.publicToken}`);
  });

  it('fetches the current status of each reservation and links to its page', async () => {
    remember(ORDER, CAMAROTE, MESA, OTHER_BAR);

    await render();
    expectRequest(httpMock, 'GET', reservationUrl(CAMAROTE.publicToken)).flush(publicReservation());
    expectRequest(httpMock, 'GET', reservationUrl(MESA.publicToken)).flush(
      publicReservation({
        publicToken: MESA.publicToken,
        code: MESA.reservationCode,
        spaceName: 'Mesa VIP',
        date: MESA.date,
        status: 'cancelled',
        cancellationReason: 'Chuva',
      }),
    );
    await settle(fixture);

    expect(rows(el, ENTRY)).toHaveLength(3);

    const camarote = rowWith(el, ENTRY, 'Camarote 1');
    expect(textOf(camarote)).toContain('11/12');
    expect(textOf(camarote)).toContain('Confirmada');
    expect(camarote.querySelector('a')?.getAttribute('href')).toBe(`/reserva/${CAMAROTE.publicToken}`);

    const mesa = rowWith(el, ENTRY, 'Mesa VIP');
    expect(textOf(mesa)).toContain('12/12');
    expect(textOf(mesa)).toContain('Cancelada');
    expect(mesa.querySelector('a')?.getAttribute('href')).toBe(`/reserva/${MESA.publicToken}`);
  });

  it('a failed status lookup shows the entry without status, without breaking the block', async () => {
    remember(CAMAROTE, MESA);

    await render();
    flushProblem(expectRequest(httpMock, 'GET', reservationUrl(CAMAROTE.publicToken)), 500, 'not_found');
    expectRequest(httpMock, 'GET', reservationUrl(MESA.publicToken)).flush(
      publicReservation({ publicToken: MESA.publicToken, spaceName: 'Mesa VIP', date: MESA.date }),
    );
    await settle(fixture);

    const camarote = rowWith(el, ENTRY, 'Camarote 1');
    expect(textOf(camarote)).not.toMatch(/Confirmada|Cancelada/);
    expect(camarote.querySelector('a')?.getAttribute('href')).toBe(`/reserva/${CAMAROTE.publicToken}`);
    expect(textOf(rowWith(el, ENTRY, 'Mesa VIP'))).toContain('Confirmada');
  });

  it('renders stored space names as text', async () => {
    remember({ ...CAMAROTE, spaceName: '<b>Camarote</b>' });

    await render();
    expectRequest(httpMock, 'GET', reservationUrl(CAMAROTE.publicToken)).flush(publicReservation());
    await settle(fixture);

    expect(textOf(el)).toContain('<b>Camarote</b>');
    expect(Array.from(el.querySelectorAll('b')).some((b) => textOf(b) === 'Camarote')).toBe(false);
  });
});
