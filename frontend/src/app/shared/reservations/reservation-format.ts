import { Weekday } from '../../api/generated/models/weekday';

/** Week order used by the app: Sunday first, as `Date.getDay()`. */
const WEEK: readonly Weekday[] = [
  'sunday',
  'monday',
  'tuesday',
  'wednesday',
  'thursday',
  'friday',
  'saturday',
];

const LABELS: Record<Weekday, string> = {
  sunday: 'Domingo',
  monday: 'Segunda',
  tuesday: 'Terça',
  wednesday: 'Quarta',
  thursday: 'Quinta',
  friday: 'Sexta',
  saturday: 'Sábado',
};

const SHORT: Record<Weekday, string> = {
  sunday: 'Dom',
  monday: 'Seg',
  tuesday: 'Ter',
  wednesday: 'Qua',
  thursday: 'Qui',
  friday: 'Sex',
  saturday: 'Sáb',
};

/** Abbreviations used next to a date, as pt-BR `Intl` writes them ("sex.", "sáb."). */
const DATE_PREFIX: Record<Weekday, string> = {
  sunday: 'dom.',
  monday: 'seg.',
  tuesday: 'ter.',
  wednesday: 'qua.',
  thursday: 'qui.',
  friday: 'sex.',
  saturday: 'sáb.',
};

interface CalendarDate {
  year: number;
  month: number;
  day: number;
  weekday: Weekday;
}

/**
 * Parses yyyy-MM-dd as a calendar date. `new Date('yyyy-MM-dd')` would be UTC midnight, which is
 * the previous day in Brazil, so the weekday comes from local components instead.
 */
function parseDate(date: string): CalendarDate {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(date.trim());
  if (!match) throw new Error(`Invalid calendar date "${date}" (expected yyyy-MM-dd)`);
  const [year, month, day] = [Number(match[1]), Number(match[2]), Number(match[3])];
  const weekday = WEEK[new Date(year, month - 1, day).getDay()];
  return { year, month, day, weekday };
}

const pad = (n: number) => String(n).padStart(2, '0');

/** "sex., 11/12/2026" for a yyyy-MM-dd date (a calendar date: never shifted by time zone). */
export function formatReservationDate(date: string): string {
  const d = parseDate(date);
  return `${DATE_PREFIX[d.weekday]}, ${pad(d.day)}/${pad(d.month)}/${d.year}`;
}

/** "sex., 11/12" for a yyyy-MM-dd date. */
export function formatReservationDateShort(date: string): string {
  const d = parseDate(date);
  return `${DATE_PREFIX[d.weekday]}, ${pad(d.day)}/${pad(d.month)}`;
}

/** "Sexta" for 'friday'. */
export function weekdayLabel(day: Weekday): string {
  return LABELS[day];
}

/** "Sex e Sáb", or "Todos os dias" for the 7 days. Always in week order (Sunday first). */
export function weekdaysSummary(days: Weekday[]): string {
  const chosen = WEEK.filter((day) => days.includes(day));
  if (chosen.length === WEEK.length) return 'Todos os dias';
  const names = chosen.map((day) => SHORT[day]);
  if (names.length <= 1) return names.join('');
  return `${names.slice(0, -1).join(', ')} e ${names[names.length - 1]}`;
}

/** "•••• 4321" from the last 4 digits. */
export function maskedPhone(last4: string): string {
  return `•••• ${last4}`;
}

/** Digits only: "(11) 98765-4321" → "11987654321". */
export function phoneDigits(phone: string): string {
  return phone.replace(/\D/g, '');
}

/** UX check only (10 or 11 digits after cleaning); the server is the rule. */
export function isPlausiblePhone(phone: string): boolean {
  const digits = phoneDigits(phone).length;
  return digits === 10 || digits === 11;
}
