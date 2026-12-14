import { HttpTestingController, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, UrlTree } from '@angular/router';
import { environment } from '../../../environments/environment';
import {
  alertText,
  button,
  byLabel,
  describedErrorText,
  expectFieldError,
  isRequired,
  rowWith,
  rows,
  snapshotDescribedBy,
  textOf,
  typeInto,
} from '../../../testing/dom';
import {
  apiUrl,
  expectNoRequest,
  expectRequest,
  flushProblem,
  provideApiTesting,
  settle,
} from '../../../testing/http';
import { SLUG } from '../../../testing/public-menu';
import {
  CAMAROTE_PUBLIC,
  MESA_PUBLIC,
  RESERVATION_TOKEN,
  availability,
  publicReservation,
  publicSpaceList,
} from '../../../testing/reservations';
import { getPublicSpaces } from '../../api/generated/fn/public-reservations/get-public-spaces';
import { getSpaceAvailability } from '../../api/generated/fn/public-reservations/get-space-availability';
import { placeReservation } from '../../api/generated/fn/public-reservations/place-reservation';
import { ErrorCode } from '../../api/generated/models/error-code';
import { problemMessage } from '../../core/errors/problem';
import { OrderHistoryStore } from '../../core/storage/order-history.store';
import { PLACEHOLDER_ITEM_IMAGE } from '../../shared/media-url.pipe';
import { ReservePage } from './reserve.page';

const SPACE = 'space-option';
const SPACES_URL = apiUrl(getPublicSpaces.PATH, { slug: SLUG });
const RESERVE_URL = apiUrl(placeReservation.PATH, { slug: SLUG });
const availabilityUrl = (spaceId: string) => apiUrl(getSpaceAvailability.PATH, { slug: SLUG, spaceId });
const PHONE_HINT = 'Usado só para o estabelecimento falar com você sobre a reserva.';

/** Fridays and Saturdays available for the Camarote. */
const CAMAROTE_DATES = ['2026-12-11', '2026-12-12', '2026-12-18'];

describe('ReservePage (002 T033)', () => {
  let fixture: ComponentFixture<ReservePage>;
  let el: HTMLElement;
  let httpMock: HttpTestingController;
  let router: Router;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: provideApiTesting() });
    httpMock = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
  });

  afterEach(() => {
    httpMock.verify();
    localStorage.clear();
    vi.restoreAllMocks();
  });

  /** Renders for SLUG (route input) and answers getPublicSpaces. */
  async function render(list: ReturnType<typeof publicSpaceList> | 'not-found' = publicSpaceList()): Promise<void> {
    fixture = TestBed.createComponent(ReservePage);
    fixture.componentRef.setInput('slug', SLUG);
    el = fixture.nativeElement;
    await settle(fixture);
    const req = expectRequest(httpMock, 'GET', SPACES_URL);
    if (list === 'not-found') flushProblem(req, 404, 'establishment_not_found');
    else req.flush(list);
    await settle(fixture);
  }

  const option = (name: string) => rowWith(el, SPACE, name);
  const calendar = () => {
    const found = el.querySelector<HTMLElement>('app-date-calendar');
    if (!found) throw new Error('No date calendar');
    return found;
  };
  /** Day buttons of the calendar that can be picked, by accessible name. */
  const enabledDays = () =>
    Array.from(calendar().querySelectorAll<HTMLButtonElement>('button[data-day]'))
      .filter((b) => !b.disabled)
      .map((b) => b.getAttribute('aria-label'));
  const day = (label: RegExp) => button(calendar(), label);
  const pressedDays = () => Array.from(calendar().querySelectorAll('button[data-day][aria-pressed="true"]'));
  const monthTitle = () => textOf(calendar().querySelector('[data-testid="calendar-month"]'));
  const guestInput = () => byLabel(el, /convidados/i);
  const guestNames = () => Array.from(el.querySelectorAll('[data-testid="guest-name"]')).map((li) => textOf(li));
  const customerName = () => byLabel(el, /^(seu )?nome/i);
  const phone = () => byLabel(el, /telefone/i);
  const confirm = () => button(el, /confirmar reserva/i);

  /** Chooses a space and answers its availability. */
  async function choose(name: string, dates: string[]): Promise<void> {
    const space = name === 'Camarote 1' ? CAMAROTE_PUBLIC : MESA_PUBLIC;
    button(option(name), /escolher/i).click();
    await settle(fixture);
    expectRequest(httpMock, 'GET', availabilityUrl(space.id)).flush(availability(space.id, dates));
    await settle(fixture);
  }

  /** Types a guest name and presses Enter. */
  async function addGuest(name: string): Promise<void> {
    typeInto(guestInput(), name);
    guestInput().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
    await settle(fixture);
  }

  async function fillForm(
    values: { day?: RegExp; guests?: string[]; name?: string; phone?: string } = {},
  ): Promise<void> {
    day(values.day ?? /11 de dezembro/).click();
    await settle(fixture);
    for (const guest of values.guests ?? ['Ana', 'Bruno', 'Caio']) await addGuest(guest);
    typeInto(customerName(), values.name ?? 'Maria');
    typeInto(phone(), values.phone ?? '(11) 98765-4321');
    await settle(fixture);
  }

  async function submit(): Promise<TestRequest> {
    confirm().click();
    await settle(fixture);
    return expectRequest(httpMock, 'POST', RESERVE_URL);
  }

  describe('spaces', () => {
    it('lists the spaces with name, description, capacity, price and photo', async () => {
      await render();

      expect(rows(el, SPACE)).toHaveLength(2);
      const camarote = textOf(option('Camarote 1'));
      expect(camarote).toContain('Vista para o palco');
      expect(camarote).toContain('até 12 pessoas');
      expect(camarote).toContain('R$ 500,00');
      expect(option('Camarote 1').querySelector('img')?.getAttribute('src')).toBe(
        `${environment.apiUrl}${CAMAROTE_PUBLIC.photoUrl}`,
      );

      const mesa = textOf(option('Mesa VIP'));
      expect(mesa).toContain('até 6 pessoas');
      expect(mesa).toContain('Sem custo');
      expect(option('Mesa VIP').querySelector('img')?.getAttribute('src')).toBe(PLACEHOLDER_ITEM_IMAGE);
    });

    it('404 shows "Estabelecimento não encontrado"', async () => {
      await render('not-found');

      expect(textOf(el)).toContain('Estabelecimento não encontrado');
      expect(rows(el, SPACE)).toEqual([]);
    });

    it('an empty list shows "Nenhum espaço disponível para reserva no momento"', async () => {
      await render(publicSpaceList([]));

      expect(textOf(el)).toContain('Nenhum espaço disponível para reserva no momento');
    });

    it('renders space names as text', async () => {
      await render(publicSpaceList([{ ...CAMAROTE_PUBLIC, name: '<b>Camarote</b>' }]));

      expect(textOf(el)).toContain('<b>Camarote</b>');
      expect(Array.from(el.querySelectorAll('b')).some((b) => textOf(b) === 'Camarote')).toBe(false);
    });
  });


  describe('space and date (calendar)', () => {
    it('choosing a space shows a month calendar where only the available days can be picked', async () => {
      await render();

      await choose('Camarote 1', CAMAROTE_DATES);

      expect(monthTitle()).toMatch(/dezembro de 2026/i);
      expect(enabledDays()).toEqual([
        expect.stringMatching(/sexta-feira, 11 de dezembro/),
        expect.stringMatching(/sábado, 12 de dezembro/),
        expect.stringMatching(/sexta-feira, 18 de dezembro/),
      ]);
      expect(day(/quinta-feira, 10 de dezembro/).disabled).toBe(true);
      expect(isRequired(calendar())).toBe(true);
    });

    it('picking a day marks it as chosen', async () => {
      await render();
      await choose('Camarote 1', CAMAROTE_DATES);

      day(/12 de dezembro/).click();
      await settle(fixture);

      expect(pressedDays()).toEqual([day(/12 de dezembro/)]);
    });

    it('moves between the months that have available days', async () => {
      await render();
      await choose('Camarote 1', ['2026-12-18', '2027-01-08']);
      const previous = () => button(calendar(), /m[êe]s anterior/i);
      const next = () => button(calendar(), /pr[óo]ximo m[êe]s/i);
      expect(previous().disabled).toBe(true);

      next().click();
      await settle(fixture);

      expect(monthTitle()).toMatch(/janeiro de 2027/i);
      expect(enabledDays()).toEqual([expect.stringMatching(/8 de janeiro/)]);
      expect(next().disabled).toBe(true);
      expect(previous().disabled).toBe(false);
    });

    it('a space without available dates shows a message', async () => {
      await render();

      await choose('Camarote 1', []);

      expect(textOf(el)).toMatch(/nenhuma data dispon[ií]vel/i);
    });

    it('switching the space clears the chosen date', async () => {
      await render();
      await choose('Camarote 1', CAMAROTE_DATES);
      day(/11 de dezembro/).click();
      await settle(fixture);

      await choose('Mesa VIP', ['2026-12-09', '2026-12-10']);

      expect(pressedDays()).toEqual([]);
      expect(enabledDays()).not.toContain(expect.stringMatching(/11 de dezembro/));
    });

    it('choosing a space scrolls to the form and focuses its title (the form sits below the list)', async () => {
      const scroll = vi.fn();
      Object.defineProperty(HTMLElement.prototype, 'scrollIntoView', { value: scroll, configurable: true, writable: true });
      await render();

      await choose('Camarote 1', CAMAROTE_DATES);

      const title = Array.from(el.querySelectorAll('h2')).find((h) => /reserva de camarote 1/i.test(textOf(h)));
      expect(title).toBeDefined();
      expect(document.activeElement).toBe(title);
      expect(scroll.mock.contexts).toContain(title);
    });
  });

  describe('guest list', () => {
    beforeEach(async () => {
      await render();
      await choose('Mesa VIP', ['2026-12-09']);
    });

    it('Enter adds the typed name to the list below, clears the field and does not submit', async () => {
      await addGuest('  Ana  ');
      await addGuest('Bruno');

      expect(guestNames()).toEqual([expect.stringContaining('Ana'), expect.stringContaining('Bruno')]);
      expect(guestInput().value).toBe('');
      expectNoRequest(httpMock, 'POST', RESERVE_URL);
      expect(textOf(el)).toMatch(/3 de 6 pessoas/);
    });

    it('ignores a blank name', async () => {
      await addGuest('   ');

      expect(guestNames()).toEqual([]);
    });

    it('"Adicionar" adds the name too (for keyboards without Enter)', async () => {
      typeInto(guestInput(), 'Ana');
      button(el, /^adicionar convidado/i).click();
      await settle(fixture);

      expect(guestNames()).toEqual([expect.stringContaining('Ana')]);
    });

    it('removes a guest', async () => {
      await addGuest('Ana');
      await addGuest('Bruno');

      button(el, /remover ana/i).click();
      await settle(fixture);

      expect(guestNames()).toEqual([expect.stringContaining('Bruno')]);
    });

    it('stops at the capacity, counting whoever reserves', async () => {
      for (const guest of ['A', 'B', 'C', 'D', 'E']) await addGuest(guest);
      const baseline = snapshotDescribedBy(guestInput());

      await addGuest('F');

      expect(guestNames()).toHaveLength(5);
      expectFieldError(guestInput(), undefined, baseline);
      expect(textOf(el)).toMatch(/até 6 pessoas/i);
    });

    it('rejects a name with more than 60 characters', async () => {
      const baseline = snapshotDescribedBy(guestInput());

      await addGuest('x'.repeat(61));

      expect(guestNames()).toEqual([]);
      expectFieldError(guestInput(), undefined, baseline);
    });

    it('is hidden when the space does not ask for people, and no guests are sent', async () => {
      TestBed.resetTestingModule();
      TestBed.configureTestingModule({ providers: provideApiTesting() });
      httpMock = TestBed.inject(HttpTestingController);
      router = TestBed.inject(Router);
      vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
      await render(publicSpaceList([{ ...MESA_PUBLIC, guestListEnabled: false }]));
      await choose('Mesa VIP', ['2026-12-09']);

      expect(el.querySelector('#reserve-guest')).toBeNull();
      expect(textOf(el)).not.toMatch(/convidados/i);

      day(/9 de dezembro/).click();
      typeInto(customerName(), 'Maria');
      typeInto(phone(), '11987654321');
      await settle(fixture);
      const req = await submit();
      expect((req.request.body as Record<string, unknown>)['guests']).toEqual([]);
      req.flush(publicReservation({ partySize: null, guests: [] }), { status: 201, statusText: 'Created' });
      await settle(fixture);
    });
  });

  describe('form (accessibility convention)', () => {
    beforeEach(async () => {
      await render();
      await choose('Camarote 1', CAMAROTE_DATES);
    });

    it('marks date, name and phone as required and the form as novalidate', () => {
      for (const control of [calendar(), customerName(), phone()]) {
        expect(isRequired(control), control.outerHTML.slice(0, 60)).toBe(true);
      }
      expect(isRequired(guestInput())).toBe(false);
      expect(el.querySelector('form')?.hasAttribute('novalidate')).toBe(true);
    });

    it('links the fixed privacy note to the phone field', () => {
      expect(describedErrorText(phone())).toContain(PHONE_HINT);
    });

    it('an empty submit links each field to its error and focuses the calendar', async () => {
      const controls = [calendar(), customerName(), phone()];
      const baselines = controls.map((c) => snapshotDescribedBy(c));

      confirm().click();
      await settle(fixture);

      expectNoRequest(httpMock, 'POST', RESERVE_URL);
      controls.forEach((c, i) => expectFieldError(c, undefined, baselines[i]));
      expect(calendar().contains(document.activeElement)).toBe(true);
    });

    it.each([
      ['a name with more than 60 characters', { name: 'x'.repeat(61) }, () => customerName()],
      ['a blank name', { name: '   ' }, () => customerName()],
      ['an implausible phone', { phone: '1234' }, () => phone()],
    ])('rejects %s without calling the API', async (_case, values, control) => {
      const baseline = snapshotDescribedBy(control());
      await fillForm(values);

      confirm().click();
      await settle(fixture);

      expectNoRequest(httpMock, 'POST', RESERVE_URL);
      expectFieldError(control(), undefined, baseline);
      expect(document.activeElement).toBe(control());
    });
  });

  describe('submit', () => {
    beforeEach(async () => {
      await render();
      await choose('Camarote 1', CAMAROTE_DATES);
      await fillForm();
    });

    it('sends only spaceId, date, guests, customerName and customerPhone', async () => {
      const req = await submit();

      const body = req.request.body as Record<string, unknown>;
      expect(Object.keys(body).sort()).toEqual(['customerName', 'customerPhone', 'date', 'guests', 'spaceId']);
      expect(body).toMatchObject({
        spaceId: CAMAROTE_PUBLIC.id,
        date: '2026-12-11',
        guests: ['Ana', 'Bruno', 'Caio'],
        customerName: 'Maria',
      });
      expect(['(11) 98765-4321', '11987654321']).toContain(body['customerPhone']);
      req.flush(publicReservation(), { status: 201, statusText: 'Created' });
      await settle(fixture);
    });

    it('a name still typed in the guest field joins the list on submit', async () => {
      typeInto(guestInput(), 'Davi');
      await settle(fixture);

      const req = await submit();

      expect((req.request.body as Record<string, unknown>)['guests']).toEqual(['Ana', 'Bruno', 'Caio', 'Davi']);
      req.flush(publicReservation(), { status: 201, statusText: 'Created' });
      await settle(fixture);
    });

    it('disables "Confirmar reserva" while sending', async () => {
      const req = await submit();
      expect(confirm().disabled).toBe(true);

      flushProblem(req, 400, 'invalid_phone');
      await settle(fixture);
      expect(confirm().disabled).toBe(false);
    });

    it('201 remembers the reservation on the device and opens /reserva/{publicToken}', async () => {
      const remember = vi.spyOn(TestBed.inject(OrderHistoryStore), 'remember').mockImplementation(() => {});

      const req = await submit();
      const created = publicReservation();
      req.flush(created, { status: 201, statusText: 'Created' });
      await settle(fixture);

      expect(remember).toHaveBeenCalledWith({
        kind: 'reservation',
        publicToken: RESERVATION_TOKEN,
        slug: SLUG,
        reservationCode: created.code,
        spaceName: created.spaceName,
        date: created.date,
        createdAt: created.createdAt,
      });
      const target = vi.mocked(router.navigateByUrl).mock.calls.at(-1)?.[0];
      const url = target instanceof UrlTree ? router.serializeUrl(target) : target;
      expect(url).toBe(`/reserva/${RESERVATION_TOKEN}`);
    });

    it.each<ErrorCode>(['space_already_reserved', 'date_not_available', 'space_unavailable'])(
      '409 %s: role="alert", reloads spaces and availability and clears the date',
      async (code) => {
        const req = await submit();
        flushProblem(req, 409, code);
        await settle(fixture);

        expect(alertText(el)).toContain(problemMessage(code));
        expectRequest(httpMock, 'GET', SPACES_URL).flush(publicSpaceList());
        await settle(fixture);
        expectRequest(httpMock, 'GET', availabilityUrl(CAMAROTE_PUBLIC.id)).flush(
          availability(CAMAROTE_PUBLIC.id, ['2026-12-12', '2026-12-18']),
        );
        await settle(fixture);

        expect(pressedDays()).toEqual([]);
        expect(enabledDays()).not.toContain(expect.stringMatching(/11 de dezembro/));
        expect(router.navigateByUrl).not.toHaveBeenCalled();
      },
    );

    it.each<[ErrorCode, () => HTMLElement]>([
      ['invalid_phone', () => phone()],
      ['party_size_exceeds_capacity', () => guestInput()],
      ['invalid_reservation_date', () => calendar()],
    ])('400 %s is the error of its field', async (code, control) => {
      const req = await submit();
      flushProblem(req, 400, code);
      await settle(fixture);

      expectFieldError(control(), problemMessage(code));
    });

    it('429 shows the rate limit message', async () => {
      const req = await submit();
      flushProblem(req, 429, 'rate_limited');
      await settle(fixture);

      expect(alertText(el)).toContain(problemMessage('rate_limited'));
      expect(confirm().disabled).toBe(false);
    });
  });
});
