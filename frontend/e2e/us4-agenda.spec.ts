import type { Page } from '@playwright/test';
import { createSpace, placeReservation, spaceAvailability } from './support/api';
import { expect, test } from './support/fixtures';

/**
 * 002 US4 (T045): the Owner's reservations agenda with filters and cancellation with a reason.
 * Runs against the real API (green once 002 T042 and T044 are done).
 *
 * UI contract shared with agenda.page.spec.ts / cancel-reservation-dialog.component.spec.ts:
 * - days `[data-testid="agenda-day"]` with a heading, rows `[data-testid="reservation-row"]`;
 * - filters "De", "Até" (date), "Espaço" and "Status"; per-row "Cancelar reserva";
 * - the dialog (role="dialog") with "Motivo" and "Confirmar cancelamento".
 */
const row = (page: Page, code: string) => page.getByTestId('reservation-row').filter({ hasText: code });

test('the owner browses, filters and cancels reservations, and the date opens again', async ({
  ownerPage: page,
  seeded,
  request,
}) => {
  const camarote = await createSpace(request, seeded.owner, {
    name: 'Camarote 1',
    capacity: 12,
    priceCents: 50000,
    weekdays: ['friday', 'saturday'],
  });
  const mesa = await createSpace(request, seeded.owner, { name: 'Mesa VIP', capacity: 6 });
  const camaroteDates = (await spaceAvailability(request, seeded.slug, camarote.id)).availableDates;
  const mesaDates = (await spaceAvailability(request, seeded.slug, mesa.id)).availableDates;

  const first = await placeReservation(request, seeded.slug, {
    spaceId: camarote.id,
    date: camaroteDates[0],
    guests: ['Ana', 'Bia', 'Caio'],
    customerName: 'Maria',
  });
  const second = await placeReservation(request, seeded.slug, {
    spaceId: camarote.id,
    date: camaroteDates[1],
    customerName: 'João',
  });
  const third = await placeReservation(request, seeded.slug, {
    spaceId: mesa.id,
    date: mesaDates[0],
    customerName: 'Ana',
  });

  await page.goto('/admin/reservas');

  // Grouped by date, ascending.
  const days = page.getByTestId('agenda-day');
  await expect(row(page, first.code)).toBeVisible();
  await expect(row(page, second.code)).toBeVisible();
  await expect(row(page, third.code)).toBeVisible();
  const headings = await days.locator('h2, h3').allInnerTexts();
  expect(headings.length).toBeGreaterThanOrEqual(2);
  // "sex., 11/12/2026" → "20261211", which must be ascending.
  const keys = headings.map((h) => {
    const [, d, m, y] = /(\d{2})\/(\d{2})\/(\d{4})/.exec(h) ?? [];
    return `${y}${m}${d}`;
  });
  expect(keys).toEqual([...keys].sort());

  // Filter by space.
  await page.getByLabel(/^espa[çc]o/i).selectOption({ label: 'Mesa VIP' });
  await expect(row(page, third.code)).toBeVisible();
  await expect(row(page, first.code)).toHaveCount(0);
  await page.getByLabel(/^espa[çc]o/i).selectOption({ index: 0 });
  await expect(row(page, first.code)).toBeVisible();

  // Filter by period: only the first Camarote date.
  await page.getByLabel(/^de$/i).fill(camaroteDates[0]);
  await page.getByLabel(/^at[ée]$/i).fill(camaroteDates[0]);
  await expect(row(page, first.code)).toBeVisible();
  await expect(row(page, second.code)).toHaveCount(0);

  // Cancelling without a reason is refused.
  await row(page, first.code).getByRole('button', { name: /cancelar reserva/i }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible();
  await dialog.getByRole('button', { name: /confirmar cancelamento/i }).click();
  await expect(dialog).toContainText('Informe o motivo do cancelamento.');

  // With a reason it is cancelled and refunded.
  await dialog.getByLabel(/motivo/i).fill('Evento fechado');
  await dialog.getByRole('button', { name: /confirmar cancelamento/i }).click();
  await expect(dialog).toHaveCount(0);
  await expect(row(page, first.code)).toContainText('Cancelada — valor estornado');
  await expect(row(page, first.code)).toContainText('Evento fechado');

  // The date is open to guests again.
  const reopened = (await spaceAvailability(request, seeded.slug, camarote.id)).availableDates;
  expect(reopened).toContain(camaroteDates[0]);
});
