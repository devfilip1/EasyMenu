import { HttpTestingController, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import {
  alertText,
  button,
  byLabel,
  chooseOption,
  queryButton,
  rowWith,
  rows,
  textOf,
  typeInto,
} from '../../../../testing/dom';
import { apiUrl, expectRequest, flushProblem, provideApiTesting, settle } from '../../../../testing/http';
import { adminReservation } from '../../../../testing/reservations';
import { CAMAROTE, MESA_VIP } from '../../../../testing/spaces';
import { cancelReservation } from '../../../api/generated/fn/reservations/cancel-reservation';
import { listReservations } from '../../../api/generated/fn/reservations/list-reservations';
import { listSpaces } from '../../../api/generated/fn/spaces/list-spaces';
import { AdminReservation } from '../../../api/generated/models/admin-reservation';
import { AdminReservationPage } from '../../../api/generated/models/admin-reservation-page';
import { AgendaPage } from './agenda.page';

const ROW = 'reservation-row';
const DAY = 'agenda-day';
const LIST_URL = apiUrl(listReservations.PATH);
const SPACES_URL = apiUrl(listSpaces.PATH);

/** Out of order on purpose: the agenda groups by date, ascending. */
const SAT = adminReservation({ id: 'r-sat', code: 'SAT222', date: '2026-12-12', customerName: 'João', customerPhone: '11933334444' });
const FRI_CAMAROTE = adminReservation({ id: 'r-fri-1', code: 'FRI111', date: '2026-12-11' });
const FRI_MESA = adminReservation({
  id: 'r-fri-2',
  code: 'FRI333',
  date: '2026-12-11',
  spaceId: MESA_VIP.id,
  spaceName: 'Mesa VIP',
  priceCents: 0,
  partySize: 2,
  customerName: 'Ana',
});
const CANCELLED_REFUND = adminReservation({
  id: 'r-cancel-1',
  code: 'CAN444',
  date: '2026-12-18',
  status: 'cancelled',
  refundedCents: 50000,
  cancellationReason: 'Evento fechado',
});
const CANCELLED_FREE = adminReservation({
  id: 'r-cancel-2',
  code: 'CAN555',
  date: '2026-12-19',
  spaceName: 'Mesa VIP',
  priceCents: 0,
  status: 'cancelled',
  refundedCents: null,
  cancellationReason: 'Chuva',
});

function page(items: AdminReservation[], pageNumber = 1, totalCount = items.length): AdminReservationPage {
  return { items, page: pageNumber, pageSize: 20, totalCount };
}

describe('AgendaPage (002 T043)', () => {
  let fixture: ComponentFixture<AgendaPage>;
  let el: HTMLElement;
  let httpMock: HttpTestingController;

  const ALL = [SAT, FRI_CAMAROTE, CANCELLED_FREE, FRI_MESA, CANCELLED_REFUND];

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: provideApiTesting() });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
    document.body.innerHTML = '';
  });

  const expectList = (): TestRequest => expectRequest(httpMock, 'GET', LIST_URL);

  async function render(items: AdminReservation[] = ALL, totalCount = items.length): Promise<TestRequest> {
    fixture = TestBed.createComponent(AgendaPage);
    el = fixture.nativeElement;
    document.body.appendChild(el);
    await settle(fixture);
    expectRequest(httpMock, 'GET', SPACES_URL).flush([CAMAROTE, MESA_VIP]);
    const first = expectList();
    first.flush(page(items, 1, totalCount));
    await settle(fixture);
    return first;
  }

  async function answer(req: TestRequest, body: AdminReservationPage): Promise<void> {
    req.flush(body);
    await settle(fixture);
  }

  describe('list', () => {
    it('asks listReservations without "from" (the server starts today)', async () => {
      const first = await render();

      expect(first.request.params.has('from')).toBe(false);
    });

    it('groups by date under "sex., 11/12/2026"-style headings, ascending', async () => {
      await render();

      const days = rows(el, DAY);
      expect(days.map((d) => textOf(d.querySelector('h2, h3')))).toEqual([
        'sex., 11/12/2026',
        'sáb., 12/12/2026',
        'sex., 18/12/2026',
        'sáb., 19/12/2026',
      ]);
      expect(rows(days[0], ROW).map((r) => (textOf(r).includes('FRI111') ? 'FRI111' : 'FRI333')).sort()).toEqual([
        'FRI111',
        'FRI333',
      ]);
    });

    it('shows code, space, party size, name, full phone as tel: link and price', async () => {
      await render();

      const row = rowWith(el, ROW, 'FRI111');
      const text = textOf(row);
      expect(text).toContain('Camarote 1');
      expect(text).toMatch(/\b4 pessoas\b/);
      expect(text).toContain('Maria');
      expect(text).toContain('R$ 500,00');
      expect(row.querySelector('a[href^="tel:"]')?.getAttribute('href')).toBe('tel:11987654321');

      expect(textOf(rowWith(el, ROW, 'FRI333'))).toContain('Sem custo');
    });

    it('lists the guest names of each reservation (to check them at the door)', async () => {
      await render();

      const guests = rowWith(el, ROW, 'FRI111').querySelector('details');
      expect(textOf(guests?.querySelector('summary') ?? null)).toMatch(/convidados \(3\)/i);
      expect(Array.from(guests?.querySelectorAll('li') ?? []).map((li) => textOf(li))).toEqual(['Ana', 'Bruno', 'Caio']);
    });

    it('a reservation without party size (space without guest list) shows no people count nor guests', async () => {
      await render([adminReservation({ id: 'r-x', code: 'NOP555', partySize: null, guests: [] })]);

      const row = rowWith(el, ROW, 'NOP555');
      expect(textOf(row)).not.toMatch(/pessoa/);
      expect(row.querySelector('details')).toBeNull();
    });

    it('shows the status with the reason when cancelled', async () => {
      await render();

      expect(textOf(rowWith(el, ROW, 'FRI111'))).toContain('Confirmada');
      const refunded = textOf(rowWith(el, ROW, 'CAN444'));
      expect(refunded).toContain('Cancelada — valor estornado');
      expect(refunded).toContain('Evento fechado');
      const free = textOf(rowWith(el, ROW, 'CAN555'));
      expect(free).toContain('Cancelada');
      expect(free).not.toContain('estornado');
      expect(free).toContain('Chuva');
    });

    it('offers "Cancelar reserva" only on confirmed reservations', async () => {
      await render();

      expect(queryButton(rowWith(el, ROW, 'FRI111'), /cancelar reserva/i)).not.toBeNull();
      expect(queryButton(rowWith(el, ROW, 'CAN444'), /cancelar reserva/i)).toBeNull();
    });

    it('renders customer names as text', async () => {
      await render([adminReservation({ customerName: '<b>Maria</b>' })]);

      expect(textOf(el)).toContain('<b>Maria</b>');
      expect(Array.from(el.querySelectorAll('b')).some((b) => textOf(b) === 'Maria')).toBe(false);
    });
  });

  describe('filters', () => {
    it('period "De"/"Até" are date inputs that call listReservations with from/to', async () => {
      await render();
      const from = byLabel(el, /^de$/i);
      const to = byLabel(el, /^at[ée]$/i);
      expect(from.type).toBe('date');
      expect(to.type).toBe('date');

      typeInto(from, '2026-11-01');
      await settle(fixture);
      const afterFrom = expectList();
      expect(afterFrom.request.params.get('from')).toBe('2026-11-01');
      await answer(afterFrom, page([FRI_CAMAROTE]));

      typeInto(to, '2026-11-30');
      await settle(fixture);
      const afterTo = expectList();
      expect(afterTo.request.params.get('from')).toBe('2026-11-01');
      expect(afterTo.request.params.get('to')).toBe('2026-11-30');
      await answer(afterTo, page([]));
    });

    it('the "Espaço" select lists the spaces and filters by spaceId', async () => {
      await render();
      const space = byLabel<HTMLSelectElement>(el, /^espa[çc]o/i);
      expect(Array.from(space.options).map((o) => textOf(o))).toEqual(
        expect.arrayContaining(['Camarote 1', 'Mesa VIP']),
      );

      chooseOption(space, /^mesa vip$/i);
      await settle(fixture);

      const req = expectList();
      expect(req.request.params.get('spaceId')).toBe(MESA_VIP.id);
      await answer(req, page([FRI_MESA]));
      expect(rows(el, ROW)).toHaveLength(1);
    });

    it('the "Status" select filters by status', async () => {
      await render();

      chooseOption(byLabel<HTMLSelectElement>(el, /^status/i), /^cancelada/i);
      await settle(fixture);

      const req = expectList();
      expect(req.request.params.get('status')).toBe('cancelled');
      await answer(req, page([CANCELLED_REFUND, CANCELLED_FREE]));
    });

    it('paginates keeping the filters', async () => {
      const many = Array.from({ length: 20 }, (_, i) =>
        adminReservation({ id: `r-${i}`, code: `PAG${String(i).padStart(3, '0')}` }),
      );
      await render(many, 45);
      expect(textOf(el)).toContain('Página 1 de 3');
      expect(button(el, /anterior/i).disabled).toBe(true);

      chooseOption(byLabel<HTMLSelectElement>(el, /^status/i), /^confirmada/i);
      await settle(fixture);
      await answer(expectList(), page(many, 1, 45));

      button(el, /pr[óo]xima/i).click();
      await settle(fixture);
      const second = expectList();
      expect(second.request.params.get('page')).toBe('2');
      expect(second.request.params.get('status')).toBe('confirmed');
      await answer(second, page([adminReservation()], 2, 45));
      expect(textOf(el)).toContain('Página 2 de 3');
    });
  });

  describe('cancel', () => {
    const cancelUrl = (id: string) => apiUrl(cancelReservation.PATH, { reservationId: id });
    const dialog = () => el.querySelector<HTMLElement>('[role="dialog"]');

    async function openDialog(code: string): Promise<HTMLButtonElement> {
      const origin = button(rowWith(el, ROW, code), /cancelar reserva/i);
      origin.focus();
      origin.click();
      await settle(fixture);
      expect(dialog()).not.toBeNull();
      return origin;
    }

    async function confirmWith(reason: string): Promise<void> {
      typeInto(byLabel<HTMLTextAreaElement>(dialog()!, /motivo/i), reason);
      await settle(fixture);
      button(dialog()!, /confirmar cancelamento/i).click();
      await settle(fixture);
    }

    it('success updates the row and closes the dialog', async () => {
      await render();
      await openDialog('FRI111');

      await confirmWith('Evento fechado');
      expectRequest(httpMock, 'PUT', cancelUrl(FRI_CAMAROTE.id)).flush({
        ...FRI_CAMAROTE,
        status: 'cancelled',
        refundedCents: 50000,
        cancellationReason: 'Evento fechado',
      });
      await settle(fixture);

      expect(dialog()).toBeNull();
      const row = textOf(rowWith(el, ROW, 'FRI111'));
      expect(row).toContain('Cancelada — valor estornado');
      expect(row).toContain('Evento fechado');
    });

    it('409 reservation_already_cancelled shows role="alert" and reloads', async () => {
      await render();
      await openDialog('FRI111');

      await confirmWith('Evento fechado');
      flushProblem(expectRequest(httpMock, 'PUT', cancelUrl(FRI_CAMAROTE.id)), 409, 'reservation_already_cancelled');
      await settle(fixture);

      expect(alertText(el)).toContain('Esta reserva já está cancelada.');
      await answer(expectList(), page([{ ...FRI_CAMAROTE, status: 'cancelled', cancellationReason: 'Outro motivo' }]));
      expect(textOf(rowWith(el, ROW, 'FRI111'))).toContain('Cancelada');
    });

    it('closing with Esc returns the focus to the button that opened it', async () => {
      await render();
      const origin = await openDialog('FRI111');

      dialog()!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await settle(fixture);

      expect(dialog()).toBeNull();
      expect(document.activeElement).toBe(origin);
    });
  });
});
