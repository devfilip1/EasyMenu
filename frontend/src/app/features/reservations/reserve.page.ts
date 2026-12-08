import { ChangeDetectionStrategy, Component, input } from '@angular/core';

// Stub (TDD red phase, 002 T033). Implemented in 002 T034 (route /m/:slug/reservar).
@Component({
  selector: 'app-reserve-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: '',
})
export class ReservePage {
  /** Route param `:slug` (withComponentInputBinding). */
  readonly slug = input.required<string>();
}
