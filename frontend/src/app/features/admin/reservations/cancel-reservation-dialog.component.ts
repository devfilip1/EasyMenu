import {
  AfterViewInit,
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';
import { Api } from '../../../api/generated/api';
import { cancelReservation } from '../../../api/generated/fn/reservations/cancel-reservation';
import { AdminReservation } from '../../../api/generated/models/admin-reservation';
import { errorCode, problemFieldErrors, problemMessage } from '../../../core/errors/problem';
import { FieldErrorComponent } from '../../../shared/forms/field-error.component';
import { fieldErrorId } from '../../../shared/forms/form-a11y';
import { formatReservationDate } from '../../../shared/reservations/reservation-format';

const MAX_REASON = 200;

/** Modal to cancel a confirmed reservation with a reason the guest will see. */
@Component({
  selector: 'app-cancel-reservation-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FieldErrorComponent],
  template: `
    <div class="backdrop" (click)="close()"></div>
    <div
      class="dialog card stack"
      role="dialog"
      aria-modal="true"
      aria-labelledby="cancel-reservation-title"
      (keydown.escape)="close()"
    >
      <h2 id="cancel-reservation-title">Cancelar reserva {{ reservation().code }}</h2>
      <p class="muted">
        {{ reservation().spaceName }} · {{ longDate() }} · {{ reservation().customerName }}
      </p>
      <form novalidate (submit)="$event.preventDefault(); confirm()">
        <div class="field">
          <label for="cancel-reason">Motivo</label>
          <textarea
            #reasonInput
            id="cancel-reason"
            rows="3"
            aria-required="true"
            [attr.maxlength]="maxReason"
            [value]="reason()"
            [attr.aria-invalid]="!!reasonError()"
            [attr.aria-describedby]="'cancel-reason-hint ' + errorId"
            (input)="reason.set($any($event.target).value); serverError.set(null)"
          ></textarea>
          <span class="hint" id="cancel-reason-hint">
            O cliente verá este motivo na página da reserva.
          </span>
          <app-field-error [id]="errorId" [message]="reasonError()" />
        </div>
        <div class="row actions">
          <button class="btn" type="button" (click)="close()">Voltar</button>
          <button class="btn btn-primary" type="submit" [disabled]="sending()">
            Confirmar cancelamento
          </button>
        </div>
      </form>
    </div>
  `,
  styles: `
    .backdrop {
      position: fixed;
      inset: 0;
      background: rgb(0 0 0 / 40%);
      z-index: 30;
    }
    .dialog {
      position: fixed;
      z-index: 31;
      inset: auto 0 0 0;
      max-height: 90dvh;
      overflow-y: auto;
      border-radius: var(--radius) var(--radius) 0 0;
    }
    @media (min-width: 640px) {
      .dialog {
        inset: 10vh auto auto 50%;
        transform: translateX(-50%);
        width: min(480px, calc(100vw - 2rem));
        border-radius: var(--radius);
      }
    }
    h2 {
      margin: 0;
    }
    .actions {
      justify-content: flex-end;
    }
  `,
})
export class CancelReservationDialogComponent implements AfterViewInit {
  private readonly api = inject(Api);

  /** Reservation being cancelled. */
  readonly reservation = input.required<AdminReservation>();
  /** Emitted with the cancelled reservation returned by the API. */
  readonly cancelled = output<AdminReservation>();
  /** Emitted when the dialog closes without cancelling (Esc or "Voltar"). */
  readonly closed = output<void>();
  /** Emitted with any error that is not about the reason (e.g. 409): the agenda handles it. */
  readonly failed = output<unknown>();

  protected readonly maxReason = MAX_REASON;
  protected readonly errorId = fieldErrorId('cancel', 'reason');
  protected readonly reason = signal('');
  protected readonly submitted = signal(false);
  protected readonly sending = signal(false);
  protected readonly serverError = signal<string | null>(null);
  protected readonly longDate = computed(() => formatReservationDate(this.reservation().date));
  protected readonly reasonError = computed(() => {
    const server = this.serverError();
    if (server) return server;
    if (!this.submitted()) return null;
    const text = this.reason().trim();
    if (!text) return problemMessage('cancellation_reason_required');
    return this.reason().length > MAX_REASON ? `Use até ${MAX_REASON} caracteres.` : null;
  });
  private readonly reasonInput = viewChild.required<ElementRef<HTMLTextAreaElement>>('reasonInput');

  ngAfterViewInit(): void {
    this.reasonInput().nativeElement.focus();
  }

  protected close(): void {
    if (!this.sending()) this.closed.emit();
  }

  protected async confirm(): Promise<void> {
    this.submitted.set(true);
    this.serverError.set(null);
    if (this.reasonError()) {
      this.reasonInput().nativeElement.focus();
      return;
    }
    if (this.sending()) return;

    this.sending.set(true);
    try {
      const result = await this.api.invoke(cancelReservation, {
        reservationId: this.reservation().id,
        body: { reason: this.reason().trim() },
      });
      this.cancelled.emit(result);
    } catch (err) {
      const code = errorCode(err);
      const fieldError = problemFieldErrors(err)['reason'];
      if (code === 'cancellation_reason_required' || fieldError) {
        this.serverError.set(fieldError ?? problemMessage(code));
        this.reasonInput().nativeElement.focus();
      } else {
        this.failed.emit(err);
      }
    } finally {
      this.sending.set(false);
    }
  }
}
