import { randomUUID } from 'node:crypto';
import { readFile } from 'node:fs/promises';
import path from 'node:path';
import type { APIRequestContext, APIResponse, Page } from '@playwright/test';
import type {
  AdminReservation,
  AdminReservationPage,
  AuthResponse,
  Category,
  KitchenOrder,
  MenuItem,
  MenuItemRequest,
  PlaceOrderLine,
  PublicOrder,
  PublicReservation,
  RegisterOwnerRequest,
  Space,
  SpaceAvailability,
  SpaceRequest,
  Station,
} from '../../src/app/api/generated/models';

/**
 * Test-data helpers that talk to the real API through Playwright's `request` fixture.
 * Only E2E setup code may call the API directly; the app itself always uses the generated client.
 */
export const API_URL = process.env['E2E_API_URL'] ?? 'http://localhost:5080';

export const DEFAULT_PASSWORD = 'Senha-forte-123';

/** An authenticated owner plus the credentials and slug used to create it. */
export interface OwnerSession extends AuthResponse {
  email: string;
  password: string;
  slug: string;
}

/** Short unique token (lowercase alphanumerics) so parallel tests never collide. */
export function uniqueId(): string {
  return `${Date.now().toString(36)}${randomUUID().replace(/-/g, '').slice(0, 8)}`;
}

/** Valid slug (`^[a-z0-9][a-z0-9-]{1,48}[a-z0-9]$`), unique per call. */
export function uniqueSlug(prefix = 'e2e'): string {
  return `${prefix}-${uniqueId()}`.slice(0, 50);
}

export function uniqueEmail(prefix = 'owner'): string {
  return `${prefix}-${uniqueId()}@e2e.easymenu.test`;
}

function bearer(session: Pick<AuthResponse, 'accessToken'>): Record<string, string> {
  return { Authorization: `Bearer ${session.accessToken}` };
}

async function json<T>(response: APIResponse, action: string): Promise<T> {
  if (!response.ok()) {
    throw new Error(
      `E2E setup failed: ${action} -> HTTP ${response.status()} ${await response.text()}`,
    );
  }
  return (await response.json()) as T;
}

/** POST /api/auth/register-owner with a unique e-mail and slug (overridable). */
export async function registerOwner(
  request: APIRequestContext,
  overrides: Partial<RegisterOwnerRequest> = {},
): Promise<OwnerSession> {
  const body: RegisterOwnerRequest = {
    name: 'Dono E2E',
    email: uniqueEmail(),
    password: DEFAULT_PASSWORD,
    establishmentName: 'Bar E2E',
    slug: uniqueSlug(),
    ...overrides,
  };
  const response = await request.post(`${API_URL}/api/auth/register-owner`, { data: body });
  const auth = await json<AuthResponse>(response, 'registerOwner');
  return { ...auth, email: body.email, password: body.password, slug: body.slug };
}

/** POST /api/auth/login. */
export async function login(
  request: APIRequestContext,
  email: string,
  password: string = DEFAULT_PASSWORD,
): Promise<AuthResponse> {
  const response = await request.post(`${API_URL}/api/auth/login`, {
    data: { email, password },
  });
  return json<AuthResponse>(response, 'login');
}

/** POST /api/categories as the given owner. */
export async function createCategory(
  request: APIRequestContext,
  session: Pick<AuthResponse, 'accessToken'>,
  name = `Categoria ${uniqueId()}`,
): Promise<Category> {
  const response = await request.post(`${API_URL}/api/categories`, {
    headers: bearer(session),
    data: { name },
  });
  return json<Category>(response, 'createCategory');
}

export type CreateItemInput = Pick<MenuItemRequest, 'categoryId'> & Partial<MenuItemRequest>;

/** POST /api/menu-items as the given owner (available kitchen item at R$ 19,90 by default). */
export async function createItem(
  request: APIRequestContext,
  session: Pick<AuthResponse, 'accessToken'>,
  input: CreateItemInput,
): Promise<MenuItem> {
  const body: MenuItemRequest = {
    name: `Item ${uniqueId()}`,
    priceCents: 1990,
    isAvailable: true,
    station: 'kitchen',
    ...input,
  };
  const response = await request.post(`${API_URL}/api/menu-items`, {
    headers: bearer(session),
    data: body,
  });
  return json<MenuItem>(response, 'createItem');
}

/** POST /api/public/establishments/{slug}/orders as a guest (simulated payment). */
export async function placeOrder(
  request: APIRequestContext,
  slug: string,
  items: PlaceOrderLine[],
  customerName?: string,
): Promise<PublicOrder> {
  const response = await request.post(
    `${API_URL}/api/public/establishments/${encodeURIComponent(slug)}/orders`,
    { data: { items, ...(customerName ? { customerName } : {}) } },
  );
  return json<PublicOrder>(response, 'placeOrder');
}

/** PUT /api/menu-items/{id}/availability as the given owner (e.g. sell out an item mid-test). */
export async function setItemAvailability(
  request: APIRequestContext,
  session: Pick<AuthResponse, 'accessToken'>,
  menuItemId: string,
  isAvailable: boolean,
): Promise<MenuItem> {
  const response = await request.put(
    `${API_URL}/api/menu-items/${encodeURIComponent(menuItemId)}/availability`,
    { headers: bearer(session), data: { isAvailable } },
  );
  return json<MenuItem>(response, 'setItemAvailability');
}

/** PUT /api/menu-items/{id}/photo (multipart `file`) as the given owner. */
export async function uploadItemPhoto(
  request: APIRequestContext,
  session: Pick<AuthResponse, 'accessToken'>,
  menuItemId: string,
  filePath: string,
  mimeType = 'image/jpeg',
): Promise<MenuItem> {
  const response = await request.put(
    `${API_URL}/api/menu-items/${encodeURIComponent(menuItemId)}/photo`,
    {
      headers: bearer(session),
      multipart: {
        file: { name: path.basename(filePath), mimeType, buffer: await readFile(filePath) },
      },
    },
  );
  return json<MenuItem>(response, 'uploadItemPhoto');
}

/** GET /api/kitchen/orders (owner or kitchen). */
export async function listKitchenOrders(
  request: APIRequestContext,
  session: Pick<AuthResponse, 'accessToken'>,
): Promise<KitchenOrder[]> {
  const response = await request.get(`${API_URL}/api/kitchen/orders`, { headers: bearer(session) });
  return json<KitchenOrder[]>(response, 'listKitchenOrders');
}

/** The kitchen view (with its id) of an order placed by a guest, found by pickup code. */
export async function kitchenOrderByPickupCode(
  request: APIRequestContext,
  session: Pick<AuthResponse, 'accessToken'>,
  pickupCode: string,
): Promise<KitchenOrder> {
  const order = (await listKitchenOrders(request, session)).find((o) => o.pickupCode === pickupCode);
  if (!order) throw new Error(`E2E setup failed: no kitchen order with pickup code ${pickupCode}`);
  return order;
}

/** PUT /api/kitchen/orders/{orderId}/parts/{station}/status. */
export async function updatePartStatus(
  request: APIRequestContext,
  session: Pick<AuthResponse, 'accessToken'>,
  orderId: string,
  station: Station,
  status: 'in_preparation' | 'ready',
): Promise<KitchenOrder> {
  const response = await request.put(
    `${API_URL}/api/kitchen/orders/${encodeURIComponent(orderId)}/parts/${station}/status`,
    { headers: bearer(session), data: { status } },
  );
  return json<KitchenOrder>(response, 'updatePartStatus');
}

/** localStorage key read by the app's AuthStore (src/app/core/auth/auth.store.ts). */
export const AUTH_STORAGE_KEY = 'easymenu.session';

/**
 * Signs the page in without the login form: stores the session in localStorage before the first
 * navigation, exactly as AuthStore.setSession would. Call it before the first `page.goto`.
 * The session is written once per tab, so a logout followed by a reload stays logged out.
 */
export async function loginAs(page: Page, session: AuthResponse): Promise<void> {
  const stored = { accessToken: session.accessToken, expiresAt: session.expiresAt, user: session.user };
  await page.addInitScript(
    ([key, value]) => {
      const done = '__e2eLoginAs';
      if (window.sessionStorage.getItem(done)) return;
      window.localStorage.setItem(key, value);
      window.sessionStorage.setItem(done, '1');
    },
    [AUTH_STORAGE_KEY, JSON.stringify(stored)] as const,
  );
}

/**
 * POST /api/staff as the owner, then logs the new kitchen member in. Returns the kitchen
 * session (for `loginAs`) and its credentials.
 */
export async function createKitchenMember(
  request: APIRequestContext,
  owner: Pick<AuthResponse, 'accessToken'>,
  password: string = DEFAULT_PASSWORD,
): Promise<AuthResponse & { email: string; password: string }> {
  const email = uniqueEmail('cozinha');
  const response = await request.post(`${API_URL}/api/staff`, {
    headers: bearer(owner),
    data: { name: 'Cozinha E2E', email, password },
  });
  await json<unknown>(response, 'createKitchenMember');
  const session = await login(request, email, password);
  return { ...session, email, password };
}

/** POST /api/spaces as the owner (002). Active, every day, free and for 10 people by default. */
export async function createSpace(
  request: APIRequestContext,
  owner: Pick<AuthResponse, 'accessToken'>,
  space: Partial<SpaceRequest> & Pick<SpaceRequest, 'name'>,
): Promise<Space> {
  const body: SpaceRequest = {
    description: null,
    capacity: 10,
    priceCents: 0,
    weekdays: ['sunday', 'monday', 'tuesday', 'wednesday', 'thursday', 'friday', 'saturday'],
    isActive: true,
    ...space,
  };
  const response = await request.post(`${API_URL}/api/spaces`, { headers: bearer(owner), data: body });
  return json<Space>(response, 'createSpace');
}

/** PUT /api/spaces/{id} as the owner with the full SpaceRequest (e.g. to deactivate). */
export async function updateSpace(
  request: APIRequestContext,
  owner: Pick<AuthResponse, 'accessToken'>,
  space: Space,
  changes: Partial<SpaceRequest>,
): Promise<Space> {
  const { name, description, capacity, priceCents, weekdays, isActive } = { ...space, ...changes };
  const response = await request.put(`${API_URL}/api/spaces/${encodeURIComponent(space.id)}`, {
    headers: bearer(owner),
    data: { name, description, capacity, priceCents, weekdays, isActive },
  });
  return json<Space>(response, 'updateSpace');
}

/** GET …/spaces/{spaceId}/availability (anonymous): the dates still open for reservation. */
export async function spaceAvailability(
  request: APIRequestContext,
  slug: string,
  spaceId: string,
): Promise<SpaceAvailability> {
  const response = await request.get(
    `${API_URL}/api/public/establishments/${encodeURIComponent(slug)}/spaces/${encodeURIComponent(spaceId)}/availability`,
  );
  return json<SpaceAvailability>(response, 'spaceAvailability');
}

/** POST /api/public/establishments/{slug}/reservations as a guest (simulated payment). */
export async function placeReservation(
  request: APIRequestContext,
  slug: string,
  reservation: { spaceId: string; date: string; guests?: string[]; customerName?: string; customerPhone?: string },
): Promise<PublicReservation> {
  const response = await request.post(
    `${API_URL}/api/public/establishments/${encodeURIComponent(slug)}/reservations`,
    {
      data: {
        guests: ['Convidado E2E'],
        customerName: 'Cliente E2E',
        customerPhone: '(11) 98765-4321',
        ...reservation,
      },
    },
  );
  return json<PublicReservation>(response, 'placeReservation');
}

/** Accessible name of a day in the reservation calendar, e.g. "sexta-feira, 11 de dezembro". */
export function calendarDayLabel(date: string): string {
  const [y, m, d] = date.split('-').map(Number);
  return new Intl.DateTimeFormat('pt-BR', { weekday: 'long', day: 'numeric', month: 'long', timeZone: 'UTC' }).format(
    new Date(Date.UTC(y, m - 1, d)),
  );
}

/** "sex., 11/12" for a yyyy-MM-dd date, as the app shows reservation dates (002 T014). */
export function shortReservationDate(date: string): string {
  const [y, m, d] = date.split('-').map(Number);
  const weekday = ['dom.', 'seg.', 'ter.', 'qua.', 'qui.', 'sex.', 'sáb.'][new Date(y, m - 1, d).getDay()];
  return `${weekday}, ${String(d).padStart(2, '0')}/${String(m).padStart(2, '0')}`;
}

/** GET /api/reservations as the owner (002), with optional filters. */
export async function listReservations(
  request: APIRequestContext,
  owner: Pick<AuthResponse, 'accessToken'>,
  params: Record<string, string> = {},
): Promise<AdminReservationPage> {
  const query = new URLSearchParams(params).toString();
  const response = await request.get(`${API_URL}/api/reservations${query ? `?${query}` : ''}`, {
    headers: bearer(owner),
  });
  return json<AdminReservationPage>(response, 'listReservations');
}

/** PUT /api/reservations/{reservationId}/cancel as the owner, found by the reservation code. */
export async function cancelReservationByCode(
  request: APIRequestContext,
  owner: Pick<AuthResponse, 'accessToken'>,
  code: string,
  reason: string,
): Promise<AdminReservation> {
  const page = await listReservations(request, owner, { pageSize: '200' });
  const reservation = page.items.find((r) => r.code === code);
  if (!reservation) throw new Error(`E2E setup failed: no reservation with code ${code}`);
  const response = await request.put(
    `${API_URL}/api/reservations/${encodeURIComponent(reservation.id)}/cancel`,
    { headers: bearer(owner), data: { reason } },
  );
  return json<AdminReservation>(response, 'cancelReservation');
}
