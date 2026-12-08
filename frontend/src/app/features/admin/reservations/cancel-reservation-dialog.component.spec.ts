import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import {
  accessibleNameOf,
  button,
  byLabel,
  expectFieldError,
  inPoliteLiveRegion,
  isRequired,
  snapshotDescribedBy,
  textOf,
  typeInto,
} from '../../../../testing/dom';
import {
  apiUrl,
  expectNoRequest,
  expectRequest,
  flushProblem,
  provideApiTesting,
  settle,
} from '../../../../testing/http';
import { adminReservation } from '../../../../testing/reservations';
import { cancelReservation } from '../../../api/generated/fn/reservations/cancel-reservation';
import { AdminReservation } from '../../../api/generated/models/admin-reservation';
import { problemMessage } from '../../../core/errors/problem';
import { CancelReservationDialogComponent } from './cancel-reservation-dialog.component';

const RESERVATION = adminReservation();
const CANCEL_URL = apiUrl(cancelReservation.PATH, { reservationId: RESERVATION.id });

describe('CancelReservationDialogComponent (002 T043)', () => {
  let fixture: ComponentFixture<CancelReservationDialogComponent>;
  let host: HTMLElement;
  let httpMock: HttpTestingController;
  let cancelled: AdminReservation[];
  let closed: number;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: provideApiTesting() });
    httpMock = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(CancelReservationDialogComponent);
    host = fixture.nativeElement;
    document.body.appendChild(host); // focus needs a connected element
    fixture.componentRef.setInput('reservation', RESERVATION);
    cancelled = [];
    closed = 0;
    fixture.componentInstance.cancelled.subscribe((r) => cancelled.push(r));
    fixture.componentInstance.closed.subscribe(() => closed++);
    await settle(fixture);
  });

  afterEach(() => {
    host.remove();
    httpMock.verify();
  });

  const dialog = () => {
    const found = host.querySelector<HTMLElement>('[role="dialog"]');
    if (!found) throw new Error('No role="dialog"');
    return found;
  };
  const reason = () => byLabel<HTMLTextAreaElement>(dialog(), /motivo/i);
  const confirm = () => button(dialog(), /confirmar cancelamento/i);

  async function submit(text: string): Promise<void> {
    typeInto(reason(), text);
    await settle(fixture);
    confirm().click();
    await settle(fixture);
  }

  describe('accessibility', () => {
    it('is a modal dialog named after the reservation', () => {
      expect(dialog().getAttribute('aria-modal')).toBe('true');
      const name = accessibleNameOf(dialog());
      expect(name).toMatch(/cancelar reserva/i);
      expect(name).toContain('K7P4QX');
    });

    it('starts with the focus on the reason field', () => {
      expect(document.activeElement).toBe(reason());
    });

    it('Esc closes it without cancelling', async () => {
      dialog().dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      await settle(fixture);

      expect(closed).toBe(1);
      expect(cancelled).toEqual([]);
      expectNoRequest(httpMock, 'PUT', CANCEL_URL);
    });

    it('the reason is required (aria-required) and the form is novalidate', () => {
      expect(isRequired(reason())).toBe(true);
      expect(dialog().querySelector('form')?.hasAttribute('novalidate')).toBe(true);
    });
  });

  describe('validation', () => {
    it.each(['', '   ', 'x'.repeat(201)])('rejects the reason "%s" without calling the API', async (text) => {
      const baseline = snapshotDescribedBy(reason());

      await submit(text);

      expectNoRequest(httpMock, 'PUT', CANCEL_URL);
      expectFieldError(reason(), undefined, baseline);
      expect(document.activeElement).toBe(reason());
    });

    it('accepts a 200-character reason', async () => {
      await submit('x'.repeat(200));

      expectRequest(httpMock, 'PUT', CANCEL_URL).flush(adminReservation({ status: 'cancelled' }));
      await settle(fixture);
    });
  });

  describe('cancel', () => {
    it('calls cancelReservation with the reason and emits the cancelled reservation', async () => {
      await submit('Evento fechado');

      const req = expectRequest(httpMock, 'PUT', CANCEL_URL);
      expect(req.request.body).toEqual({ reason: 'Evento fechado' });
      expect(confirm().disabled).toBe(true);
      const result = adminReservation({
        status: 'cancelled',
        refundedCents: 50000,
        cancellationReason: 'Evento fechado',
        cancelledAt: '2026-12-09T12:00:00Z',
      });
      req.flush(result);
      await settle(fixture);

      expect(cancelled).toEqual([result]);
    });

    it('400 cancellation_reason_required is the reason field error, in a polite live region', async () => {
      await submit('ok');

      flushProblem(expectRequest(httpMock, 'PUT', CANCEL_URL), 400, 'cancellation_reason_required');
      await settle(fixture);

      const error = expectFieldError(reason(), problemMessage('cancellation_reason_required'));
      expect(inPoliteLiveRegion(error)).toBe(true);
      expect(cancelled).toEqual([]);
      expect(confirm().disabled).toBe(false);
    });

    it('shows the reservation being cancelled', () => {
      const text = textOf(dialog());
      expect(text).toContain('Camarote 1');
      expect(text).toContain('Maria');
    });
  });
});
