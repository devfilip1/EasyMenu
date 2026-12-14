import { cancelReservationByCode, createSpace, placeReservation, spaceAvailability } from './support/api';
import { addGuests, reservationCalendar } from './support/calendar';
import { expect, test } from './support/fixtures';

/**
 * 002 US3 (T040): the guest follows the reservation page and finds it again from the menu.
 * Runs against the real API (green once 002 T030, T037 and T039 are done).
 *
 * UI contract shared with reservation.page.spec.ts / device-history.component.spec.ts:
 * - /reserva/{token}: `[data-testid="reservation-code"]`, status in role="status", "•••• 4321";
 * - /m/{slug}: the "No seu aparelho" block with `[data-testid="device-history-entry"]` rows.
 */
test('the reservation page shows the status, survives a cancellation and is linked from the menu', async ({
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
  const date = (await spaceAvailability(request, seeded.slug, camarote.id)).availableDates[0];

  // Reserve through the UI, so the device history records it.
  await page.goto(`/m/${seeded.slug}/reservar`);
  await page
    .getByTestId('space-option')
    .filter({ hasText: 'Camarote 1' })
    .getByRole('button', { name: /escolher/i })
    .click();
  const calendar = await reservationCalendar(page);
  await calendar.locator('button[data-day]:not([disabled])').first().click();
  await addGuests(page, ['Ana', 'Bruno', 'Caio']);
  await page.getByLabel(/^(seu )?nome/i).fill('Maria');
  await page.getByLabel(/telefone/i).fill('(11) 98765-4321');
  await page.getByRole('button', { name: /confirmar reserva/i }).click();
  await expect(page).toHaveURL(/\/reserva\/[A-Za-z0-9_-]{43}$/);
  const reservationUrl = new URL(page.url()).pathname;

  const status = page.getByRole('status');
  await expect(status).toContainText('Confirmada');
  await expect(page.getByText('•••• 4321')).toBeVisible();
  const code = (await page.getByTestId('reservation-code').innerText()).trim();

  // On the same device, the menu lists it under "No seu aparelho".
  const menu = await context.newPage();
  await menu.goto(`/m/${seeded.slug}`);
  const entry = menu.getByTestId('device-history-entry').filter({ hasText: 'Camarote 1' });
  await expect(menu.getByText('No seu aparelho')).toBeVisible();
  await expect(entry).toContainText('Confirmada');
  await entry.getByRole('link').first().click();
  await expect(menu).toHaveURL(new RegExp(`${reservationUrl}$`));
  await menu.close();

  // The owner cancels it.
  await cancelReservationByCode(request, seeded.owner, code, 'Evento fechado');
  await page.reload();
  await expect(status).toContainText('Cancelada — valor estornado');
  await expect(status).toContainText(/R\$\s500,00/);
  await expect(page.getByText('Evento fechado')).toBeVisible();

  // The short code is not a token.
  await page.goto(`/reserva/${code}`);
  await expect(page.getByText('Reserva não encontrada')).toBeVisible();
  expect(date).toMatch(/^\d{4}-\d{2}-\d{2}$/);
});

test('a reservation made elsewhere is not on this device', async ({ page, seeded, request }) => {
  const space = await createSpace(request, seeded.owner, { name: 'Mesa VIP' });
  const date = (await spaceAvailability(request, seeded.slug, space.id)).availableDates[0];
  await placeReservation(request, seeded.slug, { spaceId: space.id, date });

  await page.goto(`/m/${seeded.slug}`);

  await expect(page.getByTestId('menu-item-card').first()).toBeVisible();
  await expect(page.getByTestId('device-history-entry')).toHaveCount(0);
});
