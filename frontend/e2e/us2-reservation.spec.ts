import type { Locator, Page } from '@playwright/test';
import {
  createSpace,
  placeReservation,
  shortReservationDate,
  spaceAvailability,
  updateSpace,
} from './support/api';
import { expect, test } from './support/fixtures';

/**
 * 002 US2 (T035): a guest reserves a space from the public menu (simulated payment). Runs against
 * the real API (green once 002 T028, T032 and T034 are done).
 *
 * UI contract shared with reserve.page.spec.ts:
 * - /m/{slug} shows the "Reservar espaço" link when there is an active space;
 * - /m/{slug}/reservar: cards `[data-testid="space-option"]` with "Escolher…", the "Data" select
 *   ("sex., 11/12"), "Pessoas", "Nome", "Telefone" and "Confirmar reserva";
 * - /reserva/{publicToken} shows the code in `[data-testid="reservation-code"]`.
 */
const RESERVATION_CODE = /^[2-9A-HJKMNP-Z]{6}$/;
const ALREADY_RESERVED = 'Este espaço já está reservado nesta data. Escolha outra data ou outro espaço.';

async function chooseSpace(page: Page, name: string): Promise<Locator> {
  await page
    .getByTestId('space-option')
    .filter({ hasText: name })
    .getByRole('button', { name: /escolher/i })
    .click();
  const date = page.getByLabel(/^data/i);
  await expect(date.locator('option').filter({ hasText: /\d/ }).first()).toBeAttached();
  return date;
}

async function fillGuest(page: Page): Promise<void> {
  await page.getByLabel(/pessoas/i).fill('4');
  await page.getByLabel(/^(seu )?nome/i).fill('Maria');
  await page.getByLabel(/telefone/i).fill('(11) 98765-4321');
}

test('a guest reserves a space and the date is no longer offered', async ({
  page,
  context,
  seeded,
  request,
}) => {
  const camarote = await createSpace(request, seeded.owner, {
    name: 'Camarote 1',
    capacity: 12,
    priceCents: 50000,
    weekdays: ['friday', 'saturday'],
  });
  await createSpace(request, seeded.owner, { name: 'Mesa VIP', capacity: 6 });
  const open = (await spaceAvailability(request, seeded.slug, camarote.id)).availableDates;
  const friday = open.find((d) => shortReservationDate(d).startsWith('sex.'))!;
  const fridayLabel = shortReservationDate(friday);

  // From the public menu to the reservation page, anonymously.
  await page.goto(`/m/${seeded.slug}`);
  await page.getByRole('link', { name: /reservar espa[çc]o/i }).click();
  await expect(page).toHaveURL(new RegExp(`/m/${seeded.slug}/reservar$`));

  // Camarote 1 on a Friday, 4 people.
  const date = await chooseSpace(page, 'Camarote 1');
  await date.selectOption({ label: fridayLabel });
  await fillGuest(page);
  await page.getByRole('button', { name: /confirmar reserva/i }).click();

  await expect(page).toHaveURL(/\/reserva\/[A-Za-z0-9_-]{43}$/);
  await expect(page.getByTestId('reservation-code')).toHaveText(RESERVATION_CODE);

  // In another tab the reserved date is gone.
  const other = await context.newPage();
  await other.goto(`/m/${seeded.slug}/reservar`);
  const otherDate = await chooseSpace(other, 'Camarote 1');
  await expect(otherDate.locator('option', { hasText: fridayLabel })).toHaveCount(0);
});

test('a date taken while the form is open is refused with the explanation', async ({
  page,
  seeded,
  request,
}) => {
  const camarote = await createSpace(request, seeded.owner, {
    name: 'Camarote 1',
    capacity: 12,
    priceCents: 50000,
    weekdays: ['friday', 'saturday'],
  });
  const target = (await spaceAvailability(request, seeded.slug, camarote.id)).availableDates[0];

  await page.goto(`/m/${seeded.slug}/reservar`);
  const date = await chooseSpace(page, 'Camarote 1');
  await date.selectOption({ label: shortReservationDate(target) });
  await fillGuest(page);

  // Someone else books the same date first.
  await placeReservation(request, seeded.slug, { spaceId: camarote.id, date: target });

  await page.getByRole('button', { name: /confirmar reserva/i }).click();
  await expect(page.getByRole('alert')).toContainText(ALREADY_RESERVED);
  await expect(page).toHaveURL(new RegExp(`/m/${seeded.slug}/reservar$`));
});

test('without active spaces the menu hides "Reservar espaço"', async ({ page, seeded, request }) => {
  const space = await createSpace(request, seeded.owner, { name: 'Mesa VIP' });

  await page.goto(`/m/${seeded.slug}`);
  await expect(page.getByRole('link', { name: /reservar espa[çc]o/i })).toBeVisible();

  await updateSpace(request, seeded.owner, space, { isActive: false });
  await page.reload();

  await expect(page.getByTestId('menu-item-card').first()).toBeVisible();
  await expect(page.getByRole('link', { name: /reservar espa[çc]o/i })).toHaveCount(0);
});
