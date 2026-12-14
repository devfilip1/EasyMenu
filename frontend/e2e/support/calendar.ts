import type { Locator, Page } from '@playwright/test';
import { expect } from '@playwright/test';
import { calendarDayLabel } from './api';

/** The reservation calendar once its available days are loaded. */
export async function reservationCalendar(page: Page): Promise<Locator> {
  const calendar = page.locator('app-date-calendar');
  await expect(calendar.locator('button[data-day]:not([disabled])').first()).toBeVisible();
  return calendar;
}

/** The button of `date` (yyyy-MM-dd), moving forward month by month until it is shown. */
export async function calendarDay(page: Page, date: string): Promise<Locator> {
  const calendar = await reservationCalendar(page);
  const day = calendar.getByRole('button', { name: calendarDayLabel(date), exact: true });
  for (let i = 0; i < 4 && (await day.count()) === 0; i++) {
    await calendar.getByRole('button', { name: /pr[óo]ximo m[êe]s/i }).click();
  }
  return day;
}

/** Picks `date` in the calendar. */
export async function pickDate(page: Page, date: string): Promise<void> {
  await (await calendarDay(page, date)).click();
}

/** Types each name in "Convidados" and presses Enter, as a guest would. */
export async function addGuests(page: Page, names: string[]): Promise<void> {
  const field = page.getByRole('textbox', { name: 'Convidados', exact: true });
  for (const name of names) {
    await field.fill(name);
    await field.press('Enter');
  }
}
