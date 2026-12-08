import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { Api } from '../../api/generated/api';
import { getPublicReservation } from '../../api/generated/fn/public-reservations/get-public-reservation';
import { ReservationStatus } from '../../api/generated/models/reservation-status';
import {
  HistoryEntry,
  OrderHistoryStore,
  ReservationHistoryEntry,
} from '../../core/storage/order-history.store';
import { formatReservationDateShort } from '../../shared/reservations/reservation-format';

const STATUS_LABELS: Record<ReservationStatus, string> = {
  confirmed: 'Confirmada',
  cancelled: 'Cancelada',
};

/**
 * "No seu aparelho": the guest's orders and reservations at this establishment, kept on this
 * device. Reservations show their current status, fetched when the block opens.
 */
@Component({
  selector: 'app-device-history',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  template: `
    @if (entries().length > 0) {
      <section class="card stack" aria-labelledby="device-history-title">
        <h2 id="device-history-title">No seu aparelho</h2>
        <ul class="list">
          @for (entry of entries(); track entry.publicToken) {
            <li class="entry" data-testid="device-history-entry">
              @if (entry.kind === 'reservation') {
                <span class="grow">
                  <strong>{{ entry.spaceName }}</strong>
                  <span class="muted"> · {{ shortDate(entry.date) }}</span>
                  @if (statuses()[entry.publicToken]; as status) {
                    <span class="status" [attr.data-status]="status"> · {{ label(status) }}</span>
                  }
                </span>
                <a [routerLink]="['/reserva', entry.publicToken]">Ver reserva</a>
              } @else {
                <span class="grow">
                  Pedido <strong>{{ entry.pickupCode }}</strong>
                </span>
                <a [routerLink]="['/pedido', entry.publicToken]">Ver pedido</a>
              }
            </li>
          }
        </ul>
      </section>
    }
  `,
  styles: `
    :host {
      display: block;
    }
    h2 {
      margin: 0;
      font-size: 1.05rem;
    }
    .entry {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.25rem 0.75rem;
      padding: 0.5rem 0;
      border-bottom: 1px solid var(--border);
    }
    .entry a {
      min-height: 44px;
      display: inline-flex;
      align-items: center;
    }
    .grow {
      flex: 1 1 12rem;
      min-width: 0;
      overflow-wrap: anywhere;
    }
    .status[data-status='cancelled'] {
      color: var(--danger);
    }
  `,
})
export class DeviceHistoryComponent {
  private readonly api = inject(Api);
  private readonly history = inject(OrderHistoryStore);

  /** Establishment whose orders and reservations on this device are listed. */
  readonly slug = input.required<string>();

  protected readonly entries = computed<HistoryEntry[]>(() =>
    this.history.entriesForSlug(this.slug()),
  );
  /** Current status per reservation token; missing while loading or when the lookup failed. */
  protected readonly statuses = signal<Record<string, ReservationStatus>>({});
  private readonly requested = new Set<string>();

  constructor() {
    effect(() => {
      const reservations = this.entries().filter(
        (e): e is ReservationHistoryEntry => e.kind === 'reservation',
      );
      untracked(() => {
        for (const reservation of reservations) void this.loadStatus(reservation.publicToken);
      });
    });
  }

  protected shortDate(date: string): string {
    return formatReservationDateShort(date);
  }

  protected label(status: ReservationStatus): string {
    return STATUS_LABELS[status] ?? status;
  }

  /** One lookup per reservation; a failure only leaves that entry without status. */
  private async loadStatus(publicToken: string): Promise<void> {
    if (this.requested.has(publicToken)) return;
    this.requested.add(publicToken);
    try {
      const reservation = await this.api.invoke(getPublicReservation, { publicToken });
      this.statuses.update((all) => ({ ...all, [publicToken]: reservation.status }));
    } catch {
      // Shown without status.
    }
  }
}
