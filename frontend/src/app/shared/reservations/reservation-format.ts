import { Weekday } from '../../api/generated/models/weekday';

// Stubs (TDD red phase, 002 T014). Implemented in 002 T015.

/** "sex., 11/12/2026" for a yyyy-MM-dd date (a calendar date: never shifted by time zone). */
export function formatReservationDate(_date: string): string {
  throw new Error('Not implemented');
}

/** "sex., 11/12" for a yyyy-MM-dd date. */
export function formatReservationDateShort(_date: string): string {
  throw new Error('Not implemented');
}

/** "Sexta" for 'friday'. */
export function weekdayLabel(_day: Weekday): string {
  throw new Error('Not implemented');
}

/** "Sex e Sáb", or "Todos os dias" for the 7 days. */
export function weekdaysSummary(_days: Weekday[]): string {
  throw new Error('Not implemented');
}

/** "•••• 4321" from the last 4 digits. */
export function maskedPhone(_last4: string): string {
  throw new Error('Not implemented');
}

/** Digits only: "(11) 98765-4321" → "11987654321". */
export function phoneDigits(_phone: string): string {
  throw new Error('Not implemented');
}

/** UX check only (10 or 11 digits after cleaning); the server is the rule. */
export function isPlausiblePhone(_phone: string): boolean {
  throw new Error('Not implemented');
}
