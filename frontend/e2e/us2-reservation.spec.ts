import type { Page } from '@playwright/test';
import {
  createSpace,
  placeReservation,
  shortReservationDate,
  spaceAvailability,
  updateSpace,
} from './support/api';
import { addGuests, calendarDay, pickDate } from './support/calendar';
import { expect, test } from './support/fixtures';

/**
 * 002 US2 (T035): a guest reserves a space from the public menu (simulated payment). Runs against
 * the real API (green once 002 T028, T032 and T034 are done).
 *
 * UI contract shared with reserve.page.spec.ts:
 * - /m/{slug} shows the "Reservar espaço" link when there is an active space;
 * - /m/{slug}/reservar: cards `[data-testid="space-option"]` with "Escolher…", the "Data" month calendar
 *   (days named "sexta-feira, 11 de dezembro"), "Convidados" (Enter adds a name to the list), "Nome",
 *   "Telefone" and "Confirmar reserva";
 * - /reserva/{publicToken} shows the code in `[data-testid="reservation-code"]`.
 */
const RESERVATION_CODE = /^[2-9A-HJKMNP-Z]{6}$/;
const ALREADY_RESERVED = 'Este espaço já está reservado nesta data. Escolha outra data ou outro espaço.';

async function chooseSpace(page: Page, name: string): Promise<void> {
  await page
    .getByTestId('space-option')
    .filter({ hasText: name })
    .getByRole('button', { name: /escolher/i })
    .click();
}

async function fillGuest(page: Page): Promise<void> {
  await addGuests(page, ['Ana', 'Bruno', 'Caio']);
  await expect(page.getByTestId('guest-name')).toHaveCount(3);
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

  // From the public menu to the reservation page, anonymously.
  await page.goto(`/m/${seeded.slug}`);
  await page.getByRole('link', { name: /reservar espa[çc]o/i }).click();
  await expect(page).toHaveURL(new RegExp(`/m/${seeded.slug}/reservar$`));

  // Camarote 1 on a Friday, Maria and 3 guests.
  await chooseSpace(page, 'Camarote 1');
  await pickDate(page, friday);
  await fillGuest(page);
  await page.getByRole('button', { name: /confirmar reserva/i }).click();

  await expect(page).toHaveURL(/\/reserva\/[A-Za-z0-9_-]{43}$/);
  await expect(page.getByTestId('reservation-code')).toHaveText(RESERVATION_CODE);
  await expect(page.getByText('4 pessoas')).toBeVisible();
  await expect(page.getByRole('list', { name: 'Lista de convidados' }).getByRole('listitem')).toHaveText([
    'Ana',
    'Bruno',
    'Caio',
  ]);

  // In another tab the reserved date can no longer be picked.
  const other = await context.newPage();
  await other.goto(`/m/${seeded.slug}/reservar`);
  await chooseSpace(other, 'Camarote 1');
  await expect(await calendarDay(other, friday)).toBeDisabled();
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
  await chooseSpace(page, 'Camarote 1');
  await pickDate(page, target);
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
