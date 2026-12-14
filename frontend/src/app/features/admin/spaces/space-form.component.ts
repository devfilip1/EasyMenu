import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  effect,
  inject,
  input,
  output,
  signal,
  untracked,
} from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Api } from '../../../api/generated/api';
import { createSpace } from '../../../api/generated/fn/spaces/create-space';
import { deleteSpacePhoto } from '../../../api/generated/fn/spaces/delete-space-photo';
import { updateSpace } from '../../../api/generated/fn/spaces/update-space';
import { uploadSpacePhoto } from '../../../api/generated/fn/spaces/upload-space-photo';
import { Space } from '../../../api/generated/models/space';
import { SpaceRequest } from '../../../api/generated/models/space-request';
import { Weekday } from '../../../api/generated/models/weekday';
import { errorCode, problemFieldErrors, problemMessage } from '../../../core/errors/problem';
import { FieldErrorComponent } from '../../../shared/forms/field-error.component';
import { fieldErrorId, focusFirstInvalid } from '../../../shared/forms/form-a11y';
import { weekdayLabel } from '../../../shared/reservations/reservation-format';
import { formatCentsInput, parseBrlToCents } from '../menu/price-input';

const MIN_CAPACITY = 1;
const MAX_CAPACITY = 500;

/** Week order for the checkboxes and the request: Sunday first. */
const WEEK: readonly Weekday[] = [
  'sunday',
  'monday',
  'tuesday',
  'wednesday',
  'thursday',
  'friday',
  'saturday',
];

type Field = 'name' | 'description' | 'capacity' | 'price' | 'weekdays';

/** API field names (camelCase, from `validation_failed`) mapped to form fields. */
const API_FIELDS: Record<string, Field> = {
  name: 'name',
  description: 'description',
  capacity: 'capacity',
  priceCents: 'price',
  weekdays: 'weekdays',
};

/** Creates or edits a reservable space; the photo is uploaded after the space is saved. */
@Component({
  selector: 'app-space-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ReactiveFormsModule, FieldErrorComponent],
  template: `
    <form [formGroup]="form" (ngSubmit)="submit()" novalidate>
      @if (error()) {
        <p class="alert" role="alert">{{ error() }}</p>
      }

      <div class="field">
        <label for="space-name">Nome</label>
        <input
          id="space-name"
          type="text"
          formControlName="name"
          maxlength="100"
          aria-required="true"
          [attr.aria-invalid]="!!errorFor('name')"
          [attr.aria-describedby]="errorId('name')"
        />
        <app-field-error [id]="errorId('name')" [message]="errorFor('name')" />
      </div>

      <div class="field">
        <label for="space-description">Descrição</label>
        <textarea
          id="space-description"
          formControlName="description"
          maxlength="500"
          rows="2"
          [attr.aria-invalid]="!!errorFor('description')"
          [attr.aria-describedby]="errorId('description')"
        ></textarea>
        <app-field-error [id]="errorId('description')" [message]="errorFor('description')" />
      </div>

      <div class="field-grid">
        <div class="field">
          <label for="space-capacity">Capacidade</label>
          <input
            id="space-capacity"
            type="text"
            inputmode="numeric"
            formControlName="capacity"
            aria-required="true"
            [attr.aria-invalid]="!!errorFor('capacity')"
            [attr.aria-describedby]="'space-capacity-hint ' + errorId('capacity')"
          />
          <span class="hint" id="space-capacity-hint">Pessoas, de 1 a 500.</span>
          <app-field-error [id]="errorId('capacity')" [message]="errorFor('capacity')" />
        </div>

        <div class="field">
          <label for="space-price">Valor</label>
          <input
            id="space-price"
            type="text"
            inputmode="decimal"
            placeholder="0,00"
            formControlName="price"
            aria-required="true"
            [attr.aria-invalid]="!!errorFor('price')"
            [attr.aria-describedby]="'space-price-hint ' + errorId('price')"
          />
          <span class="hint" id="space-price-hint">Use 0 para um espaço sem custo.</span>
          <app-field-error [id]="errorId('price')" [message]="errorFor('price')" />
        </div>
      </div>

      <fieldset
        class="weekdays"
        [attr.aria-invalid]="!!errorFor('weekdays')"
        [attr.aria-describedby]="errorId('weekdays')"
      >
        <legend>Dias que aceitam reserva</legend>
        <div class="days">
          @for (day of week; track day) {
            <label class="check">
              <input
                type="checkbox"
                [checked]="weekdays().has(day)"
                (change)="toggleDay(day, $any($event.target).checked)"
              />{{ dayLabel(day) }}</label
            >
          }
        </div>
        <app-field-error [id]="errorId('weekdays')" [message]="errorFor('weekdays')" />
      </fieldset>

      <div class="field">
        <label class="check"> <input type="checkbox" formControlName="isActive" />Ativo</label>
        <span class="hint">Espaços inativos não aparecem para reserva.</span>
      </div>

      <div class="field">
        <label class="check">
          <input type="checkbox" formControlName="guestListEnabled" />Pedir lista de convidados
        </label>
        <span class="hint">
          O cliente informa o nome de cada convidado; a quantidade de pessoas é você + a lista.
          Desligado, a reserva não pede pessoas.
        </span>
      </div>

      <div class="field">
        <label for="space-photo">Foto</label>
        <input
          id="space-photo"
          type="file"
          accept="image/jpeg,image/png,image/webp"
          [attr.aria-invalid]="!!photoError()"
          [attr.aria-describedby]="'space-photo-hint ' + errorId('photo')"
          (change)="onFile($event)"
        />
        <span class="hint" id="space-photo-hint">JPEG, PNG ou WebP, até 5 MB.</span>
        <app-field-error [id]="errorId('photo')" [message]="photoError()" />
        @if (current()?.photoUrl) {
          <div>
            <button
              class="btn btn-sm btn-danger"
              type="button"
              [disabled]="busy()"
              (click)="removePhoto()"
            >
              Remover foto
            </button>
          </div>
        }
      </div>

      <div>
        <button class="btn btn-primary" type="submit" [disabled]="busy()">Salvar</button>
      </div>
    </form>
  `,
  styles: `
    :host {
      display: block;
    }
    .weekdays {
      margin: 0;
      padding: 0.75rem;
      border: 1px solid var(--border);
      border-radius: var(--radius-sm);
    }
    .weekdays[aria-invalid='true'] {
      border-color: var(--danger);
    }
    legend {
      font-weight: 600;
      padding: 0 0.25rem;
    }
    .days {
      display: flex;
      flex-wrap: wrap;
      gap: 0 1rem;
    }
  `,
})
export class SpaceFormComponent {
  private readonly api = inject(Api);
  private readonly host: HTMLElement = inject(ElementRef).nativeElement;

  /** Space being edited; `null` means create. */
  readonly space = input<Space | null>(null);
  /** Emitted with the saved space (also when only the photo upload failed). */
  readonly saved = output<Space>();

  /** Last photo upload error; the space itself was saved. */
  readonly photoError = signal<string | null>(null);

  protected readonly week = WEEK;
  protected readonly form = inject(NonNullableFormBuilder).group({
    name: ['', [Validators.required, Validators.pattern(/\S/), Validators.maxLength(100)]],
    description: ['', [Validators.maxLength(500)]],
    capacity: ['', [Validators.required]],
    price: ['', [Validators.required]],
    isActive: [true],
    guestListEnabled: [true],
  });

  /** The space as last saved (switches the form to edit mode after a create). */
  protected readonly current = signal<Space | null>(null);
  protected readonly weekdays = signal<ReadonlySet<Weekday>>(new Set());
  protected readonly submitted = signal(false);
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly serverErrors = signal<Partial<Record<Field, string>>>({});
  private file: File | null = null;

  constructor() {
    effect(() => {
      const space = this.space();
      untracked(() => this.reset(space));
    });
  }

  protected errorId(field: Field | 'photo'): string {
    return fieldErrorId('space', field);
  }

  protected dayLabel(day: Weekday): string {
    return weekdayLabel(day);
  }

  protected toggleDay(day: Weekday, checked: boolean): void {
    const next = new Set(this.weekdays());
    if (checked) next.add(day);
    else next.delete(day);
    this.weekdays.set(next);
    this.clearServerError('weekdays');
  }

  protected onFile(event: Event): void {
    const files = (event.target as HTMLInputElement).files;
    this.file = files && files.length > 0 ? files[0] : null;
    this.photoError.set(null);
  }

  protected errorFor(field: Field): string | null {
    const server = this.serverErrors()[field];
    if (server) return server;
    if (!this.submitted()) return null;
    const { controls } = this.form;
    switch (field) {
      case 'name':
        return controls.name.invalid ? 'Informe o nome (até 100 caracteres).' : null;
      case 'description':
        return controls.description.invalid ? 'Use até 500 caracteres.' : null;
      case 'capacity':
        return this.capacity() === null ? problemMessage('invalid_capacity') : null;
      case 'price':
        return this.priceCents() === null ? problemMessage('invalid_space_price') : null;
      case 'weekdays':
        return this.weekdays().size === 0 ? problemMessage('invalid_weekdays') : null;
    }
  }

  protected async submit(): Promise<void> {
    this.submitted.set(true);
    this.error.set(null);
    this.serverErrors.set({});
    const body = this.request();
    if (!body) {
      this.focusFirstError();
      return;
    }
    if (this.busy()) return;

    this.busy.set(true);
    try {
      const current = this.current();
      let saved = current
        ? await this.api.invoke(updateSpace, { id: current.id, body })
        : await this.api.invoke(createSpace, { body });
      this.current.set(saved);
      saved = await this.uploadPhoto(saved);
      this.saved.emit(saved);
    } catch (err) {
      this.showError(err);
    } finally {
      this.busy.set(false);
    }
  }

  protected async removePhoto(): Promise<void> {
    const current = this.current();
    if (!current) return;
    this.busy.set(true);
    this.error.set(null);
    try {
      await this.api.invoke(deleteSpacePhoto, { id: current.id });
      const updated = { ...current, photoUrl: null };
      this.current.set(updated);
      this.saved.emit(updated);
    } catch (err) {
      this.error.set(problemMessage(errorCode(err)));
    } finally {
      this.busy.set(false);
    }
  }

  private async uploadPhoto(space: Space): Promise<Space> {
    const file = this.file;
    this.photoError.set(null);
    if (!file) return space;
    try {
      const updated = await this.api.invoke(uploadSpacePhoto, { id: space.id, body: { file } });
      this.file = null;
      this.current.set(updated);
      return updated;
    } catch (err) {
      this.photoError.set(problemMessage(errorCode(err)));
      return space;
    }
  }

  /** Exactly the SpaceRequest fields, weekdays in week order; `null` while invalid. */
  private request(): SpaceRequest | null {
    const capacity = this.capacity();
    const priceCents = this.priceCents();
    if (this.form.invalid || capacity === null || priceCents === null) return null;
    if (this.weekdays().size === 0) return null;
    const { name, description, isActive, guestListEnabled } = this.form.getRawValue();
    return {
      name: name.trim(),
      description: description.trim() || null,
      capacity,
      priceCents,
      weekdays: WEEK.filter((day) => this.weekdays().has(day)),
      isActive,
      guestListEnabled,
    };
  }

  private capacity(): number | null {
    const text = this.form.controls.capacity.value.trim();
    if (!/^\d+$/.test(text)) return null;
    const value = Number(text);
    return value >= MIN_CAPACITY && value <= MAX_CAPACITY ? value : null;
  }

  private priceCents(): number | null {
    const cents = parseBrlToCents(this.form.controls.price.value);
    return cents !== null && cents >= 0 ? cents : null;
  }

  /** Focus goes to the first invalid control in DOM order (the fieldset comes after the price). */
  private focusFirstError(): void {
    const hasError = (name: string) => !!this.errorFor(name as Field);
    if (focusFirstInvalid(this.form, this.host, hasError)) return;
    if (this.errorFor('weekdays')) {
      this.host.querySelector<HTMLInputElement>('fieldset.weekdays input')?.focus();
    }
  }

  private clearServerError(field: Field): void {
    if (!this.serverErrors()[field]) return;
    this.serverErrors.update(({ [field]: _removed, ...rest }) => rest);
  }

  private showError(err: unknown): void {
    const code = errorCode(err);
    const byCode: Partial<Record<string, Field>> = {
      invalid_capacity: 'capacity',
      invalid_space_price: 'price',
      invalid_weekdays: 'weekdays',
    };
    const field = code ? byCode[code] : undefined;
    if (field) {
      this.serverErrors.set({ [field]: problemMessage(code) });
      this.focusFirstError();
      return;
    }
    const fields = Object.entries(problemFieldErrors(err))
      .filter(([key]) => key in API_FIELDS)
      .map(([key, message]) => [API_FIELDS[key], message]);
    if (fields.length > 0) {
      this.serverErrors.set(Object.fromEntries(fields));
      this.focusFirstError();
    } else {
      this.error.set(problemMessage(code));
    }
  }

  private reset(space: Space | null): void {
    this.current.set(space);
    this.file = null;
    this.submitted.set(false);
    this.error.set(null);
    this.photoError.set(null);
    this.serverErrors.set({});
    this.weekdays.set(new Set(space?.weekdays ?? []));
    this.form.reset({
      name: space?.name ?? '',
      description: space?.description ?? '',
      capacity: space ? String(space.capacity) : '',
      price: space ? formatCentsInput(space.priceCents) : '',
      isActive: space?.isActive ?? true,
      guestListEnabled: space?.guestListEnabled ?? true,
    });
  }
}
