import { ChangeDetectionStrategy, Component } from '@angular/core';

/** Placeholder for /admin/reservas until the reservations agenda (002 T044) replaces it. */
@Component({
  selector: 'app-reservations-placeholder-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="stack">
      <h1>Reservas</h1>
      <p class="muted">A agenda de reservas estará disponível em breve.</p>
    </div>
  `,
})
export class ReservationsPlaceholderPage {}
