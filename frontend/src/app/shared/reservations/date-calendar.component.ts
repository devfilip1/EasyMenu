import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  effect,
  forwardRef,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';

/** A month as `YYYY-MM`. */
type Month = string;

interface DayCell {
  date: string;
  day: number;
  label: string;
  available: boolean;
}

const WEEKDAY_HEADS = ['D', 'S', 'T', 'Q', 'Q', 'S', 'S'];

const dayLabel = new Intl.DateTimeFormat('pt-BR', {
  weekday: 'long',
  day: 'numeric',
  month: 'long',
  timeZone: 'UTC',
});
const monthLabel = new Intl.DateTimeFormat('pt-BR', {
  month: 'long',
  year: 'numeric',
  timeZone: 'UTC',
});

/** UTC midnight of an ISO date (`YYYY-MM-DD`), so labels never shift with the browser time zone. */
function utc(date: string): Date {
  const [y, m, d] = date.split('-').map(Number);
  return new Date(Date.UTC(y, m - 1, d));
}

function iso(y: number, m: number, d: number): string {
  return `${y}-${String(m).padStart(2, '0')}-${String(d).padStart(2, '0')}`;
}

function shiftMonth(month: Month, delta: number): Month {
  const [y, m] = month.split('-').map(Number);
  const date = new Date(Date.UTC(y, m - 1 + delta, 1));
  return iso(date.getUTCFullYear(), date.getUTCMonth() + 1, 1).slice(0, 7);
}

/**
 * Month calendar for picking one of the `available` dates (ISO `YYYY-MM-DD`); every other day is disabled.
 * A form control (value = ISO date or ''): the host takes `aria-invalid`/`aria-describedby`/`aria-required`
 * from the form, and focusing it moves focus to the chosen (or first available) day.
 */
@Component({
  selector: 'app-date-calendar',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => DateCalendarComponent),
      multi: true,
    },
  ],
  host: { role: 'group', tabindex: '-1', '(focus)': 'focusDay()' },
  template: `
    <div class="head">
      <button
        type="button"
        class="nav"
        aria-label="Mês anterior"
        [disabled]="disabled() || !canGoBack()"
        (click)="move(-1)"
      >
        ‹
      </button>
      <p class="month" data-testid="calendar-month" aria-live="polite">{{ title() }}</p>
      <button
        type="button"
        class="nav"
        aria-label="Próximo mês"
        [disabled]="disabled() || !canGoForward()"
        (click)="move(1)"
      >
        ›
      </button>
    </div>
    <div class="grid">
      @for (head of heads; track $index) {
        <span class="weekday" aria-hidden="true">{{ head }}</span>
      }
      @for (cell of cells(); track $index) {
        @if (cell) {
          <button
            type="button"
            class="day"
            data-day
            [class.selected]="cell.date === value()"
            [disabled]="disabled() || !cell.available"
            [attr.aria-pressed]="cell.date === value()"
            [attr.aria-label]="cell.label"
            (click)="pick(cell.date)"
          >
            {{ cell.day }}
          </button>
        } @else {
          <span></span>
        }
      }
    </div>
  `,
  styles: `
    :host {
      display: block;
      padding: 0.5rem;
      border: 1px solid var(--border);
      border-radius: var(--radius);
      background: var(--surface);
    }
    :host([aria-invalid='true']) {
      border-color: var(--danger, #b42318);
    }
    .head {
      display: flex;
      align-items: center;
      justify-content: space-between;
      margin-bottom: 0.5rem;
    }
    .month {
      margin: 0;
      font-weight: 600;
    }
    .month::first-letter {
      text-transform: uppercase;
    }
    .nav {
      min-width: 2.75rem;
      min-height: 2.75rem;
      border: none;
      background: none;
      font-size: 1.5rem;
      cursor: pointer;
    }
    .nav:disabled {
      opacity: 0.3;
      cursor: default;
    }
    .grid {
      display: grid;
      grid-template-columns: repeat(7, 1fr);
      gap: 0.25rem;
      text-align: center;
    }
    .weekday {
      font-size: 0.8rem;
      color: var(--muted, #666);
    }
    .day {
      min-height: 2.75rem;
      border: 1px solid var(--border);
      border-radius: var(--radius-sm);
      background: var(--surface);
      font: inherit;
      font-weight: 600;
      cursor: pointer;
    }
    .day:disabled {
      border-color: transparent;
      background: none;
      font-weight: 400;
      opacity: 0.35;
      cursor: default;
    }
    .day.selected {
      background: var(--primary);
      border-color: var(--primary);
      color: var(--on-primary, #fff);
    }
  `,
})
export class DateCalendarComponent implements ControlValueAccessor {
  private readonly host: HTMLElement = inject(ElementRef).nativeElement;

  /** Dates that can be picked, ISO `YYYY-MM-DD`, ascending. */
  readonly available = input<string[]>([]);

  protected readonly heads = WEEKDAY_HEADS;
  protected readonly value = signal('');
  protected readonly disabled = signal(false);
  private readonly month = signal<Month>('');

  private readonly availableSet = computed(() => new Set(this.available()));
  private readonly firstMonth = computed(() => this.available()[0]?.slice(0, 7) ?? '');
  private readonly lastMonth = computed(() => this.available().at(-1)?.slice(0, 7) ?? '');

  protected readonly canGoBack = computed(() => !!this.month() && this.month() > this.firstMonth());
  protected readonly canGoForward = computed(
    () => !!this.month() && this.month() < this.lastMonth(),
  );

  protected readonly title = computed(() =>
    this.month() ? monthLabel.format(utc(`${this.month()}-01`)) : '',
  );

  /** Leading blanks (to start on the right weekday) followed by the days of the month. */
  protected readonly cells = computed<(DayCell | null)[]>(() => {
    const month = this.month();
    if (!month) return [];
    const [y, m] = month.split('-').map(Number);
    const first = new Date(Date.UTC(y, m - 1, 1));
    const days = new Date(Date.UTC(y, m, 0)).getUTCDate();
    const cells: (DayCell | null)[] = Array.from({ length: first.getUTCDay() }, () => null);
    for (let d = 1; d <= days; d++) {
      const date = iso(y, m, d);
      cells.push({
        date,
        day: d,
        label: dayLabel.format(utc(date)),
        available: this.availableSet().has(date),
      });
    }
    return cells;
  });

  private onChange: (value: string) => void = () => {};
  private onTouched: () => void = () => {};

  constructor() {
    // New availability (another space or a reload): show the month of the choice or of the first free day.
    effect(() => {
      const first = this.firstMonth();
      untracked(() => {
        const chosen = this.value();
        this.month.set(chosen && this.availableSet().has(chosen) ? chosen.slice(0, 7) : first);
      });
    });
  }

  writeValue(value: string | null): void {
    this.value.set(value ?? '');
    if (value && this.availableSet().has(value)) this.month.set(value.slice(0, 7));
  }

  registerOnChange(fn: (value: string) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(disabled: boolean): void {
    this.disabled.set(disabled);
  }

  protected move(delta: number): void {
    this.month.update((month) => shiftMonth(month, delta));
  }

  protected pick(date: string): void {
    this.value.set(date);
    this.onChange(date);
    this.onTouched();
  }

  /** Focus lands on a day, not on the group. */
  protected focusDay(): void {
    const days = Array.from(
      this.host.querySelectorAll<HTMLButtonElement>('button[data-day]:not(:disabled)'),
    );
    const target = days.find((b) => b.getAttribute('aria-pressed') === 'true') ?? days[0];
    target?.focus();
  }
}
