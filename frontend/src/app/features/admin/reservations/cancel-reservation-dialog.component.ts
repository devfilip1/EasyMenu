import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { AdminReservation } from '../../../api/generated/models/admin-reservation';

// Stub (TDD red phase, 002 T043). Implemented in 002 T044.
@Component({
  selector: 'app-cancel-reservation-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: '',
})
export class CancelReservationDialogComponent {
  /** Reservation being cancelled. */
  readonly reservation = input.required<AdminReservation>();
  /** Emitted with the cancelled reservation returned by the API. */
  readonly cancelled = output<AdminReservation>();
  /** Emitted when the dialog closes without cancelling (Esc or "Voltar"). */
  readonly closed = output<void>();
}
