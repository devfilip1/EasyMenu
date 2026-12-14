import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  computed,
  inject,
  signal,
} from '@angular/core';
import { Api } from '../../../api/generated/api';
import { listReservations } from '../../../api/generated/fn/reservations/list-reservations';
import { listSpaces } from '../../../api/generated/fn/spaces/list-spaces';
import { AdminReservation } from '../../../api/generated/models/admin-reservation';
import { AdminReservationPage } from '../../../api/generated/models/admin-reservation-page';
import { ReservationStatus } from '../../../api/generated/models/reservation-status';
import { Space } from '../../../api/generated/models/space';
import { errorCode, problemMessage } from '../../../core/errors/problem';
import { BrlPipe } from '../../../shared/brl.pipe';
import { formatReservationDate } from '../../../shared/reservations/reservation-format';
import { CancelReservationDialogComponent } from './cancel-reservation-dialog.component';

const PAGE_SIZE = 20;

interface Filters {
  from: string;
  to: string;
  spaceId: string;
  status: ReservationStatus | '';
}

interface AgendaDay {
  date: string;
  reservations: AdminReservation[];
}

/** Owner's reservation agenda (/admin/reservas): by day, filterable, with cancellation. */
@Component({
  selector: 'app-agenda-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [BrlPipe, CancelReservationDialogComponent],
  template: `
    <div class="stack">
      <h1>Reservas</h1>

      <div class="filters">
        <div class="field">
          <label for="agenda-from">De</label>
          <input
            id="agenda-from"
            type="date"
            [value]="filters().from"
            (change)="setFilter('from', $any($event.target).value)"
          />
        </div>
        <div class="field">
          <label for="agenda-to">Até</label>
          <input
            id="agenda-to"
            type="date"
            [value]="filters().to"
            (change)="setFilter('to', $any($event.target).value)"
          />
        </div>
        <div class="field">
          <label for="agenda-space">Espaço</label>
          <select id="agenda-space" (change)="setFilter('spaceId', $any($event.target).value)">
            <option value="">Todos os espaços</option>
            @for (space of spaces(); track space.id) {
              <option [value]="space.id" [selected]="filters().spaceId === space.id">
                {{ space.name }}
              </option>
            }
          </select>
        </div>
        <div class="field">
          <label for="agenda-status">Status</label>
          <select id="agenda-status" (change)="setFilter('status', $any($event.target).value)">
            <option value="">Todos</option>
            <option value="confirmed">Confirmada</option>
            <option value="cancelled">Cancelada</option>
          </select>
        </div>
      </div>

      @if (error()) {
        <p class="alert" role="alert">{{ error() }}</p>
      }

      @for (day of days(); track day.date) {
        <section
          class="stack day"
          data-testid="agenda-day"
          [attr.aria-labelledby]="'day-' + day.date"
        >
          <h2 [id]="'day-' + day.date">{{ longDate(day.date) }}</h2>
          <ul class="list">
            @for (r of day.reservations; track r.id) {
              <li
                class="list-row"
                data-testid="reservation-row"
                [class.cancelled]="r.status === 'cancelled'"
              >
                <div class="grow">
                  <div class="row">
                    <strong class="code">{{ r.code }}</strong>
                    <span>{{ r.spaceName }}</span>
                  </div>
                  <p class="line">
                    @if (r.partySize !== null) {
                      {{ r.partySize }} {{ r.partySize === 1 ? 'pessoa' : 'pessoas' }} ·
                    }
                    {{ r.customerName }} ·
                    <a [href]="'tel:' + r.customerPhone">{{ r.customerPhone }}</a> ·
                    {{ r.priceCents > 0 ? (r.priceCents | brl) : 'Sem custo' }}
                  </p>
                  @if (r.guests.length > 0) {
                    <details class="guests">
                      <summary>Convidados ({{ r.guests.length }})</summary>
                      <ol>
                        @for (guest of r.guests; track $index) {
                          <li>{{ guest }}</li>
                        }
                      </ol>
                    </details>
                  }
                  <p class="line status" [attr.data-status]="r.status">
                    @if (r.status === 'cancelled') {
                      @if (r.refundedCents) {
                        Cancelada — valor estornado: {{ r.refundedCents | brl }}
                      } @else {
                        Cancelada
                      }
                      @if (r.cancellationReason) {
                        · Motivo: {{ r.cancellationReason }}
                      }
                    } @else {
                      Confirmada
                    }
                  </p>
                </div>
                @if (r.status === 'confirmed') {
                  <button
                    class="btn btn-sm btn-danger"
                    type="button"
                    [attr.aria-label]="'Cancelar reserva ' + r.code"
                    (click)="openCancel(r, $event)"
                  >
                    Cancelar reserva
                  </button>
                }
              </li>
            }
          </ul>
        </section>
      } @empty {
        @if (result()) {
          <p class="muted">Nenhuma reserva encontrada.</p>
        }
      }

      <nav class="row pager" aria-label="Paginação">
        <button
          class="btn btn-sm"
          type="button"
          [disabled]="page() <= 1 || loading()"
          (click)="goTo(page() - 1)"
        >
          Anterior
        </button>
        <span aria-live="polite">Página {{ page() }} de {{ totalPages() }}</span>
        <button
          class="btn btn-sm"
          type="button"
          [disabled]="page() >= totalPages() || loading()"
          (click)="goTo(page() + 1)"
        >
          Próxima
        </button>
      </nav>
    </div>

    @if (cancelling(); as reservation) {
      <app-cancel-reservation-dialog
        [reservation]="reservation"
        (cancelled)="onCancelled($event)"
        (closed)="closeCancel()"
        (failed)="onCancelFailed($event)"
      />
    }
  `,
  styles: `
    .guests {
      margin: 0.25rem 0;
    }
    .guests ol {
      margin: 0.25rem 0 0;
      padding-left: 1.5rem;
    }
    .guests summary {
      cursor: pointer;
    }
    h1,
    h2 {
      margin: 0;
    }
    .filters {
      display: grid;
      gap: 0.75rem;
      grid-template-columns: repeat(auto-fit, minmax(9rem, 1fr));
    }
    .day h2 {
      font-size: 1.05rem;
    }
    .code {
      letter-spacing: 0.08em;
    }
    .line {
      margin: 0.15rem 0 0;
      overflow-wrap: anywhere;
    }
    .status[data-status='cancelled'] {
      color: var(--danger);
    }
    .list-row.cancelled {
      opacity: 0.85;
    }
    .pager {
      justify-content: center;
    }
  `,
})
export class AgendaPage implements OnInit {
  private readonly api = inject(Api);

  protected readonly spaces = signal<Space[]>([]);
  protected readonly filters = signal<Filters>({ from: '', to: '', spaceId: '', status: '' });
  protected readonly page = signal(1);
  protected readonly result = signal<AdminReservationPage | null>(null);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly cancelling = signal<AdminReservation | null>(null);
  /** The "Cancelar reserva" button that opened the dialog, to give the focus back. */
  private cancelOrigin: HTMLElement | null = null;

  protected readonly totalPages = computed(() =>
    Math.max(1, Math.ceil((this.result()?.totalCount ?? 0) / PAGE_SIZE)),
  );

  /** Reservations grouped by calendar date, ascending (the API order is not relied upon). */
  protected readonly days = computed<AgendaDay[]>(() => {
    const byDate = new Map<string, AdminReservation[]>();
    for (const r of this.result()?.items ?? []) {
      byDate.set(r.date, [...(byDate.get(r.date) ?? []), r]);
    }
    return [...byDate.keys()].sort().map((date) => ({ date, reservations: byDate.get(date)! }));
  });

  async ngOnInit(): Promise<void> {
    void this.loadSpaces();
    await this.load();
  }

  protected longDate(date: string): string {
    return formatReservationDate(date);
  }

  protected setFilter<K extends keyof Filters>(key: K, value: Filters[K]): void {
    this.filters.update((f) => ({ ...f, [key]: value }));
    this.page.set(1);
    void this.load();
  }

  protected goTo(page: number): void {
    this.page.set(page);
    void this.load();
  }

  protected openCancel(reservation: AdminReservation, event: Event): void {
    this.cancelOrigin = event.currentTarget as HTMLElement;
    this.error.set(null);
    this.cancelling.set(reservation);
  }

  protected closeCancel(): void {
    this.cancelling.set(null);
    this.cancelOrigin?.focus();
    this.cancelOrigin = null;
  }

  protected onCancelled(updated: AdminReservation): void {
    this.result.update((r) =>
      r ? { ...r, items: r.items.map((i) => (i.id === updated.id ? updated : i)) } : r,
    );
    this.cancelling.set(null);
    this.cancelOrigin = null;
  }

  /** 409 (e.g. already cancelled) or another error: explain it and reload the agenda. */
  protected async onCancelFailed(err: unknown): Promise<void> {
    this.cancelling.set(null);
    this.cancelOrigin = null;
    this.error.set(problemMessage(errorCode(err)));
    await this.load(false);
  }

  private async loadSpaces(): Promise<void> {
    try {
      this.spaces.set(await this.api.invoke(listSpaces));
    } catch {
      // The space filter just stays with "Todos os espaços".
    }
  }

  /** `from` is sent only when chosen: without it the server starts at today. */
  private async load(clearError = true): Promise<void> {
    const { from, to, spaceId, status } = this.filters();
    this.loading.set(true);
    if (clearError) this.error.set(null);
    try {
      this.result.set(
        await this.api.invoke(listReservations, {
          from: from || undefined,
          to: to || undefined,
          spaceId: spaceId || undefined,
          status: status || undefined,
          page: this.page(),
          pageSize: PAGE_SIZE,
        }),
      );
    } catch (err) {
      this.error.set(problemMessage(errorCode(err)));
    } finally {
      this.loading.set(false);
    }
  }
}
