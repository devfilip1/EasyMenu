import { HttpTestingController, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, UrlTree } from '@angular/router';
import { environment } from '../../../environments/environment';
import {
  alertText,
  button,
  byLabel,
  chooseOption,
  describedErrorText,
  expectFieldError,
  firstInvalidControl,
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
  const dateSelect = () => byLabel<HTMLSelectElement>(el, /^data/i);
  const people = () => byLabel(el, /pessoas/i);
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

  async function fillForm(values: { date?: RegExp; people?: string; name?: string; phone?: string } = {}): Promise<void> {
    chooseOption(dateSelect(), values.date ?? /^sex\., 11\/12$/);
    typeInto(people(), values.people ?? '4');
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

  describe('space and date', () => {
    it('choosing a space loads its availability into the "Data" select', async () => {
      await render();

      await choose('Camarote 1', CAMAROTE_DATES);

      const texts = Array.from(dateSelect().options).map((o) => textOf(o)).filter((t) => /\d/.test(t));
      expect(texts).toEqual(['sex., 11/12', 'sáb., 12/12', 'sex., 18/12']);
    });

    it('a space without available dates shows a message', async () => {
      await render();

      await choose('Camarote 1', []);

      expect(textOf(el)).toMatch(/nenhuma data dispon[ií]vel/i);
    });

    it('switching the space clears the chosen date', async () => {
      await render();
      await choose('Camarote 1', CAMAROTE_DATES);
      chooseOption(dateSelect(), /^sex\., 11\/12$/);
      await settle(fixture);

      await choose('Mesa VIP', ['2026-12-09', '2026-12-10']);

      const select = dateSelect();
      expect(textOf(select.selectedOptions[0] ?? null)).not.toMatch(/\d/);
      expect(Array.from(select.options).map((o) => textOf(o))).not.toContain('sex., 11/12');
    });
  });

  describe('form (accessibility convention)', () => {
    beforeEach(async () => {
      await render();
      await choose('Camarote 1', CAMAROTE_DATES);
    });

    it('marks date, people, name and phone as required and the form as novalidate', () => {
      for (const control of [dateSelect(), people(), customerName(), phone()]) {
        expect(isRequired(control), control.outerHTML.slice(0, 60)).toBe(true);
      }
      expect(el.querySelector('form')?.hasAttribute('novalidate')).toBe(true);
    });

    it('links the fixed privacy note to the phone field', () => {
      expect(describedErrorText(phone())).toContain(PHONE_HINT);
    });

    it('an empty submit links each field to its error and focuses the first one', async () => {
      const controls = [dateSelect(), people(), customerName(), phone()];
      const baselines = controls.map((c) => snapshotDescribedBy(c));

      confirm().click();
      await settle(fixture);

      expectNoRequest(httpMock, 'POST', RESERVE_URL);
      controls.forEach((c, i) => expectFieldError(c, undefined, baselines[i]));
      expect(document.activeElement).toBe(firstInvalidControl(el));
    });

    it.each([
      ['people above the capacity', { people: '13' }, () => people()],
      ['zero people', { people: '0' }, () => people()],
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

    it('sends only spaceId, date, partySize, customerName and customerPhone', async () => {
      const req = await submit();

      const body = req.request.body as Record<string, unknown>;
      expect(Object.keys(body).sort()).toEqual(['customerName', 'customerPhone', 'date', 'partySize', 'spaceId']);
      expect(body).toMatchObject({ spaceId: CAMAROTE_PUBLIC.id, date: '2026-12-11', partySize: 4, customerName: 'Maria' });
      expect(['(11) 98765-4321', '11987654321']).toContain(body['customerPhone']);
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

        const select = dateSelect();
        expect(textOf(select.selectedOptions[0] ?? null)).not.toMatch(/\d/);
        expect(Array.from(select.options).map((o) => textOf(o))).not.toContain('sex., 11/12');
        expect(router.navigateByUrl).not.toHaveBeenCalled();
      },
    );

    it.each<[ErrorCode, () => HTMLElement]>([
      ['invalid_phone', () => phone()],
      ['party_size_exceeds_capacity', () => people()],
      ['invalid_reservation_date', () => dateSelect()],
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
