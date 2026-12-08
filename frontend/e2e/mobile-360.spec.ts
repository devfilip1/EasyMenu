import type { Locator, Page } from '@playwright/test';
import { createSpace, placeOrder, placeReservation, spaceAvailability } from './support/api';
import { expect, test } from './support/fixtures';

/**
 * SC-008 (T091; 002 SC-007 T047: reservation and admin pages): pages are fully usable on a
 * 360 px wide phone: no horizontal scroll and every visible button is a touch target at least
 * 44 px tall.
 */
test.use({ viewport: { width: 360, height: 740 }, hasTouch: true });

const MIN_TARGET = 44;

async function expectNoHorizontalScroll(page: Page): Promise<void> {
  const { scrollWidth, clientWidth } = await page.evaluate(() => ({
    scrollWidth: document.documentElement.scrollWidth,
    clientWidth: document.documentElement.clientWidth,
  }));
  expect(scrollWidth, `scrollWidth ${scrollWidth} > clientWidth ${clientWidth}`).toBeLessThanOrEqual(clientWidth);
}

async function expectTouchTargets(scope: Locator): Promise<void> {
  const buttons = scope.getByRole('button');
  const count = await buttons.count();
  const small: string[] = [];
  for (let i = 0; i < count; i++) {
    const button = buttons.nth(i);
    if (!(await button.isVisible())) continue;
    const box = await button.boundingBox();
    if (box && box.height < MIN_TARGET) {
      const name = (await button.getAttribute('aria-label')) ?? (await button.innerText()).trim();
      small.push(`"${name}" is ${box.height.toFixed(1)} px tall`);
    }
  }
  expect(small, `buttons shorter than ${MIN_TARGET} px`).toEqual([]);
}

test('public menu at 360 px', async ({ page, seeded }) => {
  await page.goto(`/m/${seeded.slug}`);
  await expect(page.getByTestId('menu-item-card').first()).toBeVisible();

  await expectNoHorizontalScroll(page);
  await expectTouchTargets(page.locator('body'));
});

test('cart at 360 px', async ({ page, seeded }) => {
  await page.goto(`/m/${seeded.slug}`);
  const card = (name: string) => page.getByTestId('menu-item-card').filter({ hasText: name });
  await card('Caipirinha').getByRole('button', { name: /adicionar/i }).click();
  await card('Batata frita').getByRole('button', { name: /adicionar/i }).click();
  await page.getByRole('button', { name: /ver carrinho/i }).click();
  const sheet = page.locator('app-cart-sheet');
  await expect(sheet.getByTestId('cart-line')).toHaveCount(2);

  await expectNoHorizontalScroll(page);
  await expectTouchTargets(sheet);
});

test('order page at 360 px', async ({ page, seeded, request }) => {
  const order = await placeOrder(request, seeded.slug, [
    { menuItemId: seeded.items.caipirinha.id, quantity: 2 },
    { menuItemId: seeded.items.batata.id, quantity: 1 },
  ]);

  await page.goto(`/pedido/${order.publicToken}`);
  await expect(page.getByTestId('pickup-code')).toHaveText(order.pickupCode);

  await expectNoHorizontalScroll(page);
  await expectTouchTargets(page.locator('body'));
});

// ---- 002 (space reservations), T047

test('reservation form at 360 px', async ({ page, seeded, request }) => {
  await createSpace(request, seeded.owner, { name: 'Camarote 1', capacity: 12, priceCents: 50000 });

  await page.goto(`/m/${seeded.slug}/reservar`);
  await page
    .getByTestId('space-option')
    .filter({ hasText: 'Camarote 1' })
    .getByRole('button', { name: /escolher/i })
    .click();
  await expect(page.getByLabel(/telefone/i)).toBeVisible();

  await expectNoHorizontalScroll(page);
  await expectTouchTargets(page.locator('body'));
});

test('reservation page at 360 px', async ({ page, seeded, request }) => {
  const space = await createSpace(request, seeded.owner, { name: 'Camarote 1', priceCents: 50000 });
  const date = (await spaceAvailability(request, seeded.slug, space.id)).availableDates[0];
  const reservation = await placeReservation(request, seeded.slug, { spaceId: space.id, date });

  await page.goto(`/reserva/${reservation.publicToken}`);
  await expect(page.getByTestId('reservation-code')).toHaveText(reservation.code);

  await expectNoHorizontalScroll(page);
  await expectTouchTargets(page.locator('body'));
});

test('admin spaces at 360 px', async ({ ownerPage: page, seeded, request }) => {
  await createSpace(request, seeded.owner, { name: 'Camarote 1', capacity: 12, priceCents: 50000 });

  await page.goto('/admin/espacos');
  await expect(page.getByTestId('space-row').first()).toBeVisible();

  await expectNoHorizontalScroll(page);
  await expectTouchTargets(page.locator('body'));
});

test('admin reservations with the cancel dialog open at 360 px', async ({ ownerPage: page, seeded, request }) => {
  const space = await createSpace(request, seeded.owner, { name: 'Camarote 1', priceCents: 50000 });
  const date = (await spaceAvailability(request, seeded.slug, space.id)).availableDates[0];
  const reservation = await placeReservation(request, seeded.slug, { spaceId: space.id, date });

  await page.goto('/admin/reservas');
  const row = page.getByTestId('reservation-row').filter({ hasText: reservation.code });
  await expect(row).toBeVisible();
  await expectNoHorizontalScroll(page);
  await expectTouchTargets(page.locator('body'));

  await row.getByRole('button', { name: /cancelar reserva/i }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible();
  await expectNoHorizontalScroll(page);
  await expectTouchTargets(dialog);
});
