import { ChangeDetectionStrategy, Component, input } from '@angular/core';

// Stub (TDD red phase, 002 T036). Implemented in 002 T037 (route /reserva/:publicToken).
@Component({
  selector: 'app-reservation-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: '',
})
export class ReservationPage {
  /** Route param `:publicToken` (withComponentInputBinding). */
  readonly publicToken = input.required<string>();
}
