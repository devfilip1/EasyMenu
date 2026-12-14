import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  Injector,
  afterNextRender,
  effect,
  inject,
  input,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Api } from '../../api/generated/api';
import { getPublicSpaces } from '../../api/generated/fn/public-reservations/get-public-spaces';
import { getSpaceAvailability } from '../../api/generated/fn/public-reservations/get-space-availability';
import { placeReservation } from '../../api/generated/fn/public-reservations/place-reservation';
import { ErrorCode } from '../../api/generated/models/error-code';
import { PublicSpace } from '../../api/generated/models/public-space';
import { PublicSpaceList } from '../../api/generated/models/public-space-list';
import { errorCode, problemFieldErrors, problemMessage } from '../../core/errors/problem';
import { OrderHistoryStore } from '../../core/storage/order-history.store';
import { BrlPipe } from '../../shared/brl.pipe';
import { FieldErrorComponent } from '../../shared/forms/field-error.component';
import { fieldErrorId, focusFirstInvalid } from '../../shared/forms/form-a11y';
import { MediaUrlPipe } from '../../shared/media-url.pipe';
import { DateCalendarComponent } from '../../shared/reservations/date-calendar.component';
import { isPlausiblePhone, phoneDigits } from '../../shared/reservations/reservation-format';

type Field = 'date' | 'guest' | 'name' | 'phone';

const MAX_NAME = 60;

/** Server codes that belong to one field. */
const FIELD_CODES: Partial<Record<ErrorCode, Field>> = {
  invalid_reservation_date: 'date',
  party_size_exceeds_capacity: 'guest',
  invalid_phone: 'phone',
};

/** Codes meaning the availability changed: reload spaces and dates and choose again. */
const STALE_CODES: ReadonlySet<ErrorCode> = new Set<ErrorCode>([
  'space_already_reserved',
  'date_not_available',
  'space_unavailable',
]);

/** API field names (camelCase, from `validation_failed`) mapped to form fields. */
const API_FIELDS: Record<string, Field> = {
  date: 'date',
  guests: 'guest',
  customerName: 'name',
  customerPhone: 'phone',
};

/** Guest reservation of a space (/m/:slug/reservar): space, date, party and contact. */
@Component({
  selector: 'app-reserve-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    BrlPipe,
    DateCalendarComponent,
    FieldErrorComponent,
    MediaUrlPipe,
    ReactiveFormsModule,
    RouterLink,
  ],
  template: `
    <main class="page stack">
      @if (loadError()) {
        <div class="card stack">
          <p class="brand">EasyMenu</p>
          <p class="alert" role="alert">{{ loadError() }}</p>
        </div>
      } @else if (list(); as current) {
        <header>
          <p class="muted">{{ current.establishment.name }}</p>
          <h1>Reservar espaço</h1>
          <a [routerLink]="['/m', slug()]">Voltar ao cardápio</a>
        </header>

        @if (error()) {
          <p class="alert" role="alert">{{ error() }}</p>
        }

        <section class="stack" aria-labelledby="spaces-title">
          <h2 id="spaces-title">Escolha o espaço</h2>
          @for (space of current.spaces; track space.id) {
            <article
              class="space"
              data-testid="space-option"
              [class.selected]="selected()?.id === space.id"
            >
              <img [src]="space.photoUrl | mediaUrl" [alt]="space.name" loading="lazy" />
              <div class="body">
                <h3>{{ space.name }}</h3>
                @if (space.description) {
                  <p class="muted">{{ space.description }}</p>
                }
                <p class="muted">
                  até {{ space.capacity }} pessoas ·
                  {{ space.priceCents > 0 ? (space.priceCents | brl) : 'Sem custo' }}
                </p>
                <button
                  class="btn btn-sm"
                  type="button"
                  [class.btn-primary]="selected()?.id !== space.id"
                  [attr.aria-pressed]="selected()?.id === space.id"
                  (click)="choose(space)"
                >
                  Escolher {{ space.name }}
                </button>
              </div>
            </article>
          } @empty {
            <p class="card muted">Nenhum espaço disponível para reserva no momento.</p>
          }
        </section>

        @if (selected(); as space) {
          <section class="card stack" aria-labelledby="reserve-form-title">
            <h2 #formTitle id="reserve-form-title" tabindex="-1">Reserva de {{ space.name }}</h2>
            <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
              <div class="field">
                <span class="label" id="reserve-date-label">Data</span>
                <app-date-calendar
                  formControlName="date"
                  aria-labelledby="reserve-date-label"
                  aria-required="true"
                  [available]="dates()"
                  [attr.aria-invalid]="!!errorFor('date')"
                  [attr.aria-describedby]="errorId('date')"
                />
                @if (datesLoaded() && dates().length === 0) {
                  <span class="hint">Nenhuma data disponível para este espaço.</span>
                }
                <app-field-error [id]="errorId('date')" [message]="errorFor('date')" />
              </div>

              @if (space.guestListEnabled) {
                <div class="field">
                  <label for="reserve-guest">Convidados</label>
                  <div class="guest-entry">
                    <input
                      id="reserve-guest"
                      type="text"
                      formControlName="guest"
                      autocomplete="off"
                      enterkeyhint="enter"
                      [attr.maxlength]="maxName + 1"
                      [attr.aria-invalid]="!!errorFor('guest')"
                      [attr.aria-describedby]="'reserve-guest-hint ' + errorId('guest')"
                      (keydown.enter)="onGuestEnter($event)"
                    />
                    <button
                      class="btn btn-sm"
                      type="button"
                      aria-label="Adicionar convidado"
                      (click)="addGuest()"
                    >
                      Adicionar
                    </button>
                  </div>
                  <span class="hint" id="reserve-guest-hint" aria-live="polite">
                    Digite o nome e aperte Enter. {{ 1 + guests().length }} de
                    {{ space.capacity }} pessoas, contando você.
                  </span>
                  <app-field-error [id]="errorId('guest')" [message]="errorFor('guest')" />
                  @if (guests().length > 0) {
                    <ol class="guests" aria-label="Lista de convidados">
                      @for (guest of guests(); track $index) {
                        <li data-testid="guest-name">
                          <span>{{ guest }}</span>
                          <button
                            class="remove"
                            type="button"
                            [attr.aria-label]="'Remover ' + guest"
                            (click)="removeGuest($index)"
                          >
                            ×
                          </button>
                        </li>
                      }
                    </ol>
                  }
                </div>
              }

              <div class="field">
                <label for="reserve-name">Seu nome</label>
                <input
                  id="reserve-name"
                  type="text"
                  formControlName="name"
                  autocomplete="name"
                  [attr.maxlength]="maxName"
                  aria-required="true"
                  [attr.aria-invalid]="!!errorFor('name')"
                  [attr.aria-describedby]="errorId('name')"
                />
                <app-field-error [id]="errorId('name')" [message]="errorFor('name')" />
              </div>

              <div class="field">
                <label for="reserve-phone">Telefone</label>
                <input
                  id="reserve-phone"
                  type="tel"
                  formControlName="phone"
                  autocomplete="tel"
                  inputmode="tel"
                  placeholder="(11) 98765-4321"
                  aria-required="true"
                  [attr.aria-invalid]="!!errorFor('phone')"
                  [attr.aria-describedby]="'reserve-phone-hint ' + errorId('phone')"
                />
                <span class="hint" id="reserve-phone-hint"
                  >Usado só para o estabelecimento falar com você sobre a reserva.</span
                >
                <app-field-error [id]="errorId('phone')" [message]="errorFor('phone')" />
              </div>

              <button class="btn btn-primary btn-block" type="submit" [disabled]="sending()">
                Confirmar reserva
              </button>
              @if (space.priceCents > 0) {
                <p class="muted">
                  Pagamento simulado de {{ space.priceCents | brl }}: nenhuma cobrança real é feita.
                </p>
              }
            </form>
          </section>
        }
      } @else {
        <p class="muted" aria-live="polite">Carregando espaços…</p>
      }
    </main>
  `,
  styles: `
    .space {
      display: flex;
      gap: 0.75rem;
      padding: 0.75rem;
      background: var(--surface);
      border: 1px solid var(--border);
      border-radius: var(--radius);
    }
    .space.selected {
      border-color: var(--primary);
      box-shadow: var(--focus);
    }
    img {
      flex: none;
      width: 88px;
      height: 88px;
      object-fit: cover;
      border-radius: var(--radius-sm);
      background: var(--surface-muted);
    }
    .body {
      flex: 1;
      min-width: 0;
      overflow-wrap: anywhere;
    }
    .body h3,
    .body p {
      margin: 0 0 0.25rem;
    }
    .label {
      font-weight: 600;
    }
    .guest-entry {
      display: flex;
      gap: 0.5rem;
    }
    .guest-entry input {
      flex: 1;
      min-width: 0;
    }
    .guests {
      margin: 0.25rem 0 0;
      padding-left: 1.5rem;
    }
    .guests li {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.5rem;
      padding: 0.25rem 0;
      border-bottom: 1px solid var(--border);
      overflow-wrap: anywhere;
    }
    .remove {
      min-width: 2.75rem;
      min-height: 2.75rem;
      border: none;
      background: none;
      font-size: 1.25rem;
      cursor: pointer;
    }
  `,
})
export class ReservePage {
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  private readonly history = inject(OrderHistoryStore);
  private readonly host: HTMLElement = inject(ElementRef).nativeElement;
  private readonly injector = inject(Injector);
  private readonly formTitle = viewChild<ElementRef<HTMLElement>>('formTitle');

  /** Route param `:slug` (withComponentInputBinding). */
  readonly slug = input.required<string>();

  protected readonly maxName = MAX_NAME;
  protected readonly form = inject(NonNullableFormBuilder).group({
    date: ['', [Validators.required]],
    /** The guest name being typed; Enter moves it to {@link guests}. */
    guest: [''],
    name: ['', [Validators.required, Validators.pattern(/\S/), Validators.maxLength(MAX_NAME)]],
    phone: ['', [Validators.required]],
  });

  protected readonly list = signal<PublicSpaceList | null>(null);
  protected readonly loadError = signal<string | null>(null);
  protected readonly selected = signal<PublicSpace | null>(null);
  protected readonly dates = signal<string[]>([]);
  protected readonly datesLoaded = signal(false);
  protected readonly submitted = signal(false);
  protected readonly sending = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly serverErrors = signal<Partial<Record<Field, string>>>({});
  protected readonly guests = signal<string[]>([]);
  private readonly guestError = signal<string | null>(null);

  constructor() {
    effect(() => {
      const slug = this.slug();
      untracked(() => void this.loadSpaces(slug));
    });
  }

  protected errorId(field: Field): string {
    return fieldErrorId('reserve', field);
  }

  protected errorFor(field: Field): string | null {
    const server = this.serverErrors()[field];
    if (server) return server;
    if (field === 'guest' && this.guestError()) return this.guestError();
    if (!this.submitted()) return null;
    const { controls } = this.form;
    switch (field) {
      case 'date':
        return controls.date.invalid ? 'Escolha uma data.' : null;
      case 'guest':
        return this.guestError() ?? (this.overCapacity() ? this.capacityMessage() : null);
      case 'name':
        return controls.name.invalid ? `Informe seu nome (até ${MAX_NAME} caracteres).` : null;
      case 'phone':
        return isPlausiblePhone(controls.phone.value) ? null : problemMessage('invalid_phone');
    }
  }

  protected async choose(space: PublicSpace): Promise<void> {
    this.selected.set(space);
    this.form.controls.date.setValue('');
    this.serverErrors.set({});
    this.error.set(null);
    this.guestError.set(null);
    // The form renders below the list: bring it into view so the choice visibly does something.
    afterNextRender(() => this.revealForm(), { injector: this.injector });
    await this.loadAvailability(space);
  }

  protected onGuestEnter(event: Event): void {
    event.preventDefault(); // Enter adds the guest; it never submits the form.
    this.addGuest();
  }

  /** Moves the typed name to the list. Returns false when the name cannot be added. */
  protected addGuest(): boolean {
    const control = this.form.controls.guest;
    const name = control.value.trim();
    this.serverErrors.update(({ guest: _, ...rest }) => rest);
    if (!name) {
      this.guestError.set(null);
      return true;
    }
    if (name.length > MAX_NAME) {
      this.guestError.set(`Nome do convidado com até ${MAX_NAME} caracteres.`);
      return false;
    }
    if (1 + this.guests().length >= (this.selected()?.capacity ?? 0)) {
      this.guestError.set(this.capacityMessage());
      return false;
    }
    this.guests.update((list) => [...list, name]);
    control.setValue('');
    this.guestError.set(null);
    return true;
  }

  protected removeGuest(index: number): void {
    this.guests.update((list) => list.filter((_, i) => i !== index));
    this.guestError.set(null);
    this.serverErrors.update(({ guest: _, ...rest }) => rest);
  }

  private guestListOn(): boolean {
    return this.selected()?.guestListEnabled ?? false;
  }

  private overCapacity(): boolean {
    return this.guestListOn() && 1 + this.guests().length > (this.selected()?.capacity ?? 0);
  }

  private capacityMessage(): string {
    return `Este espaço comporta até ${this.selected()?.capacity ?? 0} pessoas, contando você.`;
  }

  private revealForm(): void {
    const title = this.formTitle()?.nativeElement;
    if (!title) return;
    title.scrollIntoView?.({ behavior: 'smooth', block: 'start' });
    title.focus({ preventScroll: true });
  }

  protected async submit(): Promise<void> {
    const space = this.selected();
    if (!space) return;
    this.submitted.set(true);
    this.error.set(null);
    this.serverErrors.set({});
    const guestOk = !this.guestListOn() || (this.addGuest() && !this.overCapacity());
    const phoneOk = isPlausiblePhone(this.form.controls.phone.value);
    if (this.form.invalid || !guestOk || !phoneOk) {
      focusFirstInvalid(this.form, this.host, (name) => !!this.errorFor(name as Field));
      return;
    }
    if (this.sending()) return;

    const slug = this.slug();
    const { date, name, phone } = this.form.getRawValue();
    this.sending.set(true);
    try {
      const reservation = await this.api.invoke(placeReservation, {
        slug,
        body: {
          spaceId: space.id,
          date,
          guests: this.guestListOn() ? this.guests() : [],
          customerName: name.trim(),
          customerPhone: phoneDigits(phone),
        },
      });
      this.history.remember({
        kind: 'reservation',
        publicToken: reservation.publicToken,
        slug,
        reservationCode: reservation.code,
        spaceName: reservation.spaceName,
        date: reservation.date,
        createdAt: reservation.createdAt,
      });
      await this.router.navigateByUrl(`/reserva/${reservation.publicToken}`);
    } catch (err) {
      await this.showError(err);
    } finally {
      this.sending.set(false);
    }
  }

  private async loadSpaces(slug: string): Promise<void> {
    this.loadError.set(null);
    try {
      const list = await this.api.invoke(getPublicSpaces, { slug });
      this.list.set(list);
      // Keep the choice only if the space is still offered (with its current capacity).
      const current = this.selected();
      this.selected.set(current ? (list.spaces.find((s) => s.id === current.id) ?? null) : null);
    } catch (err) {
      this.list.set(null);
      this.loadError.set(problemMessage(errorCode(err, 'establishment_not_found')));
    }
  }

  private async loadAvailability(space: PublicSpace): Promise<void> {
    this.dates.set([]);
    this.datesLoaded.set(false);
    try {
      const availability = await this.api.invoke(getSpaceAvailability, {
        slug: this.slug(),
        spaceId: space.id,
      });
      if (this.selected()?.id !== space.id) return;
      this.dates.set(availability.availableDates);
    } catch (err) {
      this.error.set(problemMessage(errorCode(err)));
    } finally {
      this.datesLoaded.set(true);
    }
  }

  private async showError(err: unknown): Promise<void> {
    const code = errorCode(err);
    const field = code ? FIELD_CODES[code] : undefined;
    if (field) {
      this.serverErrors.set({ [field]: problemMessage(code) });
      return;
    }
    if (code && STALE_CODES.has(code)) {
      // Someone else took the date (or the space changed): show why and offer fresh dates.
      this.error.set(problemMessage(code));
      this.form.controls.date.setValue('');
      await this.loadSpaces(this.slug());
      const space = this.selected();
      if (space) await this.loadAvailability(space);
      return;
    }
    const fields = Object.entries(problemFieldErrors(err))
      .filter(([key]) => key in API_FIELDS)
      .map(([key, message]) => [API_FIELDS[key], message]);
    if (fields.length > 0) this.serverErrors.set(Object.fromEntries(fields));
    else this.error.set(problemMessage(code));
  }
}
