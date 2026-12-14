import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { queryButton, textOf } from '../../../testing/dom';
import { apiUrl, expectRequest, flushProblem, provideApiTesting, settle } from '../../../testing/http';
import { SLUG } from '../../../testing/public-menu';
import { RESERVATION_TOKEN, publicReservation } from '../../../testing/reservations';
import { getPublicReservation } from '../../api/generated/fn/public-reservations/get-public-reservation';
import { PublicReservation } from '../../api/generated/models/public-reservation';
import { OrderHistoryStore } from '../../core/storage/order-history.store';
import { ReservationPage } from './reservation.page';

const URL = apiUrl(getPublicReservation.PATH, { publicToken: RESERVATION_TOKEN });
const CONTACT_NOTE = 'Para desistir ou mudar a data, fale com o estabelecimento.';

describe('ReservationPage (002 T036)', () => {
  let fixture: ComponentFixture<ReservationPage>;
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
    vi.restoreAllMocks();
  });

  /** Renders for RESERVATION_TOKEN (route input) and answers getPublicReservation. */
  async function render(reservation: PublicReservation | 'not-found' = publicReservation()): Promise<void> {
    fixture = TestBed.createComponent(ReservationPage);
    fixture.componentRef.setInput('publicToken', RESERVATION_TOKEN);
    el = fixture.nativeElement;
    await settle(fixture);
    const req = expectRequest(httpMock, 'GET', URL);
    if (reservation === 'not-found') flushProblem(req, 404, 'reservation_not_found');
    else req.flush(reservation);
    await settle(fixture);
  }

  const status = () => textOf(el.querySelector('[role="status"]'));

  describe('data', () => {
    it('highlights the reservation code', async () => {
      await render();

      expect(textOf(el.querySelector('[data-testid="reservation-code"]'))).toBe('K7P4QX');
    });

    it('shows establishment, space, date, party size, name, price and the masked phone', async () => {
      await render();
      const text = textOf(el);

      expect(text).toContain('Bar do Zé');
      expect(text).toContain('Camarote 1');
      expect(text).toContain('sex., 11/12/2026');
      expect(text).toMatch(/\b4 pessoas\b/);
      expect(text).toContain('Maria');
      expect(text).toContain('R$ 500,00');
      expect(text).toContain('•••• 4321');
    });

    it('lists the guest names', async () => {
      await render();

      const list = el.querySelector('[aria-label="Lista de convidados"]');
      expect(Array.from(list?.querySelectorAll('li') ?? []).map((li) => textOf(li))).toEqual(['Ana', 'Bruno', 'Caio']);
    });

    it('without party size (space without guest list) shows neither people nor guests', async () => {
      await render(publicReservation({ partySize: null, guests: [] }));

      expect(textOf(el)).not.toMatch(/pessoa|convidados/i);
    });

    it('a free reservation shows "Sem custo"', async () => {
      await render(publicReservation({ priceCents: 0 }));

      expect(textOf(el)).toContain('Sem custo');
      expect(textOf(el)).not.toContain('R$ 0,00');
    });

    it('renders the customer name as text', async () => {
      await render(publicReservation({ customerName: '<script>window.__pwned = true</script>Maria' }));

      expect(el.querySelector('script')).toBeNull();
      expect(textOf(el)).toContain('<script>window.__pwned = true</script>Maria');
    });
  });

  describe('status (role="status")', () => {
    it('confirmed shows "Confirmada"', async () => {
      await render();

      expect(status()).toContain('Confirmada');
      expect(status()).not.toContain('Cancelada');
    });

    it('cancelled with a refund shows "Cancelada — valor estornado", the amount and the reason', async () => {
      await render(
        publicReservation({
          status: 'cancelled',
          refundedCents: 50000,
          cancellationReason: 'Evento fechado',
          cancelledAt: '2026-12-09T12:00:00Z',
        }),
      );

      expect(status()).toContain('Cancelada — valor estornado');
      expect(status()).toContain('R$ 500,00');
      expect(textOf(el)).toContain('Evento fechado');
    });

    it('cancelled without value shows just "Cancelada" and the reason', async () => {
      await render(
        publicReservation({
          status: 'cancelled',
          priceCents: 0,
          refundedCents: null,
          cancellationReason: 'Chuva',
          cancelledAt: '2026-12-09T12:00:00Z',
        }),
      );

      expect(status()).toContain('Cancelada');
      expect(status()).not.toContain('estornado');
      expect(textOf(el)).toContain('Chuva');
    });
  });

  it('offers no cancel or change action, only the contact note', async () => {
    await render();

    expect(queryButton(el, /cancelar|alterar|desistir/i)).toBeNull();
    expect(textOf(el)).toContain(CONTACT_NOTE);
  });

  it('404 shows "Reserva não encontrada"', async () => {
    await render('not-found');

    expect(textOf(el)).toContain('Reserva não encontrada');
    expect(el.querySelector('[data-testid="reservation-code"]')).toBeNull();
  });

  it('opening the page remembers the reservation on the device', async () => {
    const remember = vi.spyOn(TestBed.inject(OrderHistoryStore), 'remember').mockImplementation(() => {});
    const reservation = publicReservation();

    await render(reservation);

    expect(remember).toHaveBeenCalledWith({
      kind: 'reservation',
      publicToken: RESERVATION_TOKEN,
      slug: SLUG,
      reservationCode: reservation.code,
      spaceName: reservation.spaceName,
      date: reservation.date,
      createdAt: reservation.createdAt,
    });
  });
});
