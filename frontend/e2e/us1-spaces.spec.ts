import path from 'node:path';
import type { Locator, Page } from '@playwright/test';
import { createKitchenMember, loginAs } from './support/api';
import { expect, test } from './support/fixtures';

/**
 * 002 US1 (T024): the Owner registers the reservable spaces. Runs against the real API (green
 * once 002 T017, T019, T021 and T023 are done).
 *
 * UI contract shared with spaces.page.spec.ts / space-form.component.spec.ts:
 * - rows `[data-testid="space-row"]` with "Ativo"/"Inativo", "até N pessoas", price or
 *   "Sem custo", the weekdays summary and the photo; per-row "Editar" and "Remover";
 * - "Novo espaço" opens `app-space-form`: Nome, Descrição, Capacidade, Valor, the
 *   "Dias que aceitam reserva" fieldset (Domingo…Sábado), "Ativo", Foto and "Salvar".
 */
const PHOTO = path.join(__dirname, 'fixtures', 'item.jpg');
const ALL_DAYS = ['Domingo', 'Segunda', 'Terça', 'Quarta', 'Quinta', 'Sexta', 'Sábado'];

const row = (page: Page, name: string) => page.getByTestId('space-row').filter({ hasText: name });
const weekdays = (form: Locator) => form.getByRole('group', { name: 'Dias que aceitam reserva' });

async function openNewSpaceForm(page: Page): Promise<Locator> {
  await page.getByRole('button', { name: /novo espa[çc]o/i }).click();
  const form = page.locator('app-space-form');
  await expect(form).toBeVisible();
  return form;
}

async function fillSpace(
  form: Locator,
  space: { name: string; capacity: string; price: string; days: string[] },
): Promise<void> {
  await form.getByLabel(/^nome/i).fill(space.name);
  await form.getByLabel(/capacidade/i).fill(space.capacity);
  await form.getByLabel(/^valor/i).fill(space.price);
  for (const day of space.days) {
    await weekdays(form).getByRole('checkbox', { name: day, exact: true }).check();
  }
}

async function expectSpaces(page: Page): Promise<void> {
  const camarote = row(page, 'Camarote 1');
  await expect(camarote).toContainText('Ativo');
  await expect(camarote).toContainText('até 12 pessoas');
  await expect(camarote).toContainText(/R\$\s500,00/);
  await expect(camarote).toContainText('Sex e Sáb');
  await expect(camarote.locator('img')).toHaveAttribute('src', /\/media\//);

  const vip = row(page, 'Mesa VIP');
  await expect(vip).toContainText('Inativo');
  await expect(vip).toContainText('até 6 pessoas');
  await expect(vip).toContainText('Sem custo');
  await expect(vip).toContainText('Todos os dias');
}

test('the owner registers, deactivates and finds the spaces again', async ({ ownerPage: page }) => {
  await page.goto('/admin/espacos');

  // Camarote 1: 12 people, R$ 500,00, Friday and Saturday, with photo.
  let form = await openNewSpaceForm(page);
  await fillSpace(form, { name: 'Camarote 1', capacity: '12', price: '500,00', days: ['Sexta', 'Sábado'] });
  await form.getByLabel(/^foto/i).setInputFiles(PHOTO);
  await form.getByRole('button', { name: /salvar/i }).click();
  await expect(row(page, 'Camarote 1')).toBeVisible();
  await expect(row(page, 'Camarote 1').locator('img')).toHaveAttribute('src', /\/media\//);

  // Mesa VIP: without any weekday the form explains the rule.
  form = await openNewSpaceForm(page);
  await fillSpace(form, { name: 'Mesa VIP', capacity: '6', price: '0,00', days: [] });
  await form.getByRole('button', { name: /salvar/i }).click();
  await expect(form).toContainText('Escolha ao menos um dia da semana.');
  await expect(row(page, 'Mesa VIP')).toHaveCount(0);

  for (const day of ALL_DAYS) {
    await weekdays(form).getByRole('checkbox', { name: day, exact: true }).check();
  }
  await form.getByRole('button', { name: /salvar/i }).click();
  await expect(row(page, 'Mesa VIP')).toContainText('Ativo');

  // Deactivate Mesa VIP.
  await row(page, 'Mesa VIP').getByRole('button', { name: /editar/i }).click();
  form = page.locator('app-space-form');
  await form.getByLabel(/^ativo/i).uncheck();
  await form.getByRole('button', { name: /salvar/i }).click();
  await expect(row(page, 'Mesa VIP')).toContainText('Inativo');

  // Everything survives a reload.
  await page.reload();
  await expectSpaces(page);
});

test('kitchen staff cannot open /admin/espacos', async ({ seeded, request, browser, baseURL }) => {
  const kitchenSession = await createKitchenMember(request, seeded.owner);
  const context = await browser.newContext({ baseURL });
  const kitchen = await context.newPage();
  await loginAs(kitchen, kitchenSession);

  await kitchen.goto('/admin/espacos');

  await expect(kitchen).not.toHaveURL(/\/admin/);
  await expect(kitchen.getByTestId('space-row')).toHaveCount(0);
  await context.close();
});
