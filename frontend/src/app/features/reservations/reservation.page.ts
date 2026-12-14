import {
  ChangeDetectionStrategy,
  Component,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../../api/generated/api';
import { getPublicReservation } from '../../api/generated/fn/public-reservations/get-public-reservation';
import { PublicReservation } from '../../api/generated/models/public-reservation';
import { errorCode, problemMessage } from '../../core/errors/problem';
import { OrderHistoryStore } from '../../core/storage/order-history.store';
import { BrlPipe } from '../../shared/brl.pipe';
import { formatReservationDate, maskedPhone } from '../../shared/reservations/reservation-format';

/** Guest's reservation page (/reserva/:publicToken): code, details and status. Read-only. */
@Component({
  selector: 'app-reservation-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [BrlPipe, RouterLink],
  template: `
    <main class="page stack">
      @if (error()) {
        <div class="card stack">
          <p class="brand">EasyMenu</p>
          <p class="alert" role="alert">{{ error() }}</p>
        </div>
      } @else if (reservation(); as r) {
        <header>
          <p class="muted">{{ r.establishment.name }}</p>
          <h1>Sua reserva</h1>
        </header>

        <section class="card code-card" aria-labelledby="reservation-code-label">
          <p id="reservation-code-label" class="muted">Código da reserva</p>
          <p class="code" data-testid="reservation-code">{{ r.code }}</p>
          <p
            class="status"
            role="status"
            [attr.data-status]="r.status"
            [class.cancelled]="r.status === 'cancelled'"
          >
            @if (r.status === 'cancelled') {
              @if (r.refundedCents) {
                Cancelada — valor estornado: {{ r.refundedCents | brl }}
              } @else {
                Cancelada
              }
            } @else {
              Confirmada
            }
          </p>
          @if (r.status === 'cancelled' && r.cancellationReason) {
            <p>Motivo: {{ r.cancellationReason }}</p>
          }
        </section>

        <section class="card" aria-labelledby="reservation-details">
          <h2 id="reservation-details">Detalhes</h2>
          <!-- The spaces inside each dd keep the values apart in the text (and for copy/paste). -->
          <!-- prettier-ignore -->
          <dl class="details">
            <dt>Espaço</dt>
            <dd> {{ r.spaceName }} </dd>
            <dt>Data</dt>
            <dd> {{ longDate(r.date) }} </dd>
            @if (r.partySize !== null) {
              <dt>Pessoas</dt>
              <dd> {{ r.partySize }} {{ r.partySize === 1 ? 'pessoa' : 'pessoas' }} </dd>
            }
            @if (r.guests.length > 0) {
              <dt>Convidados</dt>
              <dd>
                <ol class="guests" aria-label="Lista de convidados">
                  @for (guest of r.guests; track $index) {
                    <li>{{ guest }}</li>
                  }
                </ol>
              </dd>
            }
            <dt>Nome</dt>
            <dd> {{ r.customerName }} </dd>
            <dt>Telefone</dt>
            <dd> {{ phone(r.customerPhoneLast4) }} </dd>
            <dt>Valor</dt>
            <dd> {{ r.priceCents > 0 ? (r.priceCents | brl) : 'Sem custo' }} </dd>
          </dl>
        </section>

        <p class="muted">Para desistir ou mudar a data, fale com o estabelecimento.</p>
        <a class="btn" [routerLink]="['/m', r.establishment.slug]">Voltar ao cardápio</a>
      } @else {
        <p class="muted" aria-live="polite">Carregando reserva…</p>
      }
    </main>
  `,
  styles: `
    .guests {
      margin: 0;
      padding-left: 1.25rem;
    }
    .code-card {
      text-align: center;
    }
    .code-card p {
      margin: 0.25rem 0;
    }
    .code {
      font-size: 2.5rem;
      font-weight: 800;
      letter-spacing: 0.15em;
      font-family: ui-monospace, 'SFMono-Regular', Menlo, Consolas, monospace;
      color: var(--primary);
    }
    .status {
      display: inline-block;
      padding: 0.25rem 0.75rem;
      border-radius: 999px;
      font-weight: 700;
      background: var(--success-bg);
      color: var(--success);
    }
    .status.cancelled {
      background: var(--danger-bg);
      color: var(--danger);
    }
    .details {
      display: grid;
      grid-template-columns: auto 1fr;
      gap: 0.35rem 1rem;
      margin: 0;
    }
    .details dt {
      color: var(--text-muted);
    }
    .details dd {
      margin: 0;
      overflow-wrap: anywhere;
    }
  `,
})
export class ReservationPage {
  private readonly api = inject(Api);
  private readonly history = inject(OrderHistoryStore);

  /** Route param `:publicToken` (withComponentInputBinding). */
  readonly publicToken = input.required<string>();

  protected readonly reservation = signal<PublicReservation | null>(null);
  protected readonly error = signal<string | null>(null);

  constructor() {
    effect(() => {
      const publicToken = this.publicToken();
      untracked(() => void this.load(publicToken));
    });
  }

  protected longDate(date: string): string {
    return formatReservationDate(date);
  }

  protected phone(last4: string): string {
    return maskedPhone(last4);
  }

  private async load(publicToken: string): Promise<void> {
    this.reservation.set(null);
    this.error.set(null);
    try {
      const reservation = await this.api.invoke(getPublicReservation, { publicToken });
      this.reservation.set(reservation);
      this.history.remember({
        kind: 'reservation',
        publicToken: reservation.publicToken,
        slug: reservation.establishment.slug,
        reservationCode: reservation.code,
        spaceName: reservation.spaceName,
        date: reservation.date,
        createdAt: reservation.createdAt,
      });
    } catch (err) {
      this.error.set(problemMessage(errorCode(err, 'reservation_not_found')));
    }
  }
}
