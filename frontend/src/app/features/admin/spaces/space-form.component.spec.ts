import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import {
  button,
  byLabel,
  expectFieldError,
  firstInvalidControl,
  inPoliteLiveRegion,
  isRequired,
  setFiles,
  snapshotDescribedBy,
  textOf,
  typeInto,
} from '../../../../testing/dom';
import {
  apiUrl,
  expectNoRequest,
  expectRequest,
  flushNoContent,
  flushProblem,
  provideApiTesting,
  settle,
} from '../../../../testing/http';
import { CAMAROTE } from '../../../../testing/spaces';
import { createSpace } from '../../../api/generated/fn/spaces/create-space';
import { deleteSpacePhoto } from '../../../api/generated/fn/spaces/delete-space-photo';
import { updateSpace } from '../../../api/generated/fn/spaces/update-space';
import { uploadSpacePhoto } from '../../../api/generated/fn/spaces/upload-space-photo';
import { ErrorCode } from '../../../api/generated/models/error-code';
import { Space } from '../../../api/generated/models/space';
import { problemMessage } from '../../../core/errors/problem';
import { SpaceFormComponent } from './space-form.component';

const CREATE_URL = apiUrl(createSpace.PATH);
const NO_WEEKDAY = 'Escolha ao menos um dia da semana.';
const DAY_LABELS = ['Domingo', 'Segunda', 'Terça', 'Quarta', 'Quinta', 'Sexta', 'Sábado'];

describe('SpaceFormComponent (002 T020)', () => {
  let fixture: ComponentFixture<SpaceFormComponent>;
  let el: HTMLElement;
  let httpMock: HttpTestingController;
  let saved: Space[];

  async function render(space: Space | null = null): Promise<void> {
    fixture = TestBed.createComponent(SpaceFormComponent);
    fixture.componentRef.setInput('space', space);
    el = fixture.nativeElement;
    saved = [];
    fixture.componentInstance.saved.subscribe((s) => saved.push(s));
    await settle(fixture);
  }

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: provideApiTesting() });
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  const name = () => byLabel(el, /^nome/i);
  const description = () => byLabel<HTMLTextAreaElement>(el, /descri[çc][ãa]o/i);
  const capacity = () => byLabel(el, /capacidade/i);
  const price = () => byLabel(el, /^valor/i);
  const active = () => byLabel(el, /^ativo/i);
  const guestList = () => byLabel(el, /pedir lista de convidados/i);
  const photo = () => byLabel(el, /^foto/i);
  const save = () => button(el, /salvar/i);
  const weekdaysGroup = (): HTMLFieldSetElement => {
    const fieldset = Array.from(el.querySelectorAll('fieldset')).find(
      (f) => textOf(f.querySelector('legend')) === 'Dias que aceitam reserva',
    );
    if (!fieldset) throw new Error('No <fieldset> with legend "Dias que aceitam reserva"');
    return fieldset;
  };
  const day = (label: string) => byLabel(weekdaysGroup(), new RegExp(`^${label}$`, 'i'));

  async function fill(values: { name?: string; capacity?: string; price?: string; days?: string[] } = {}): Promise<void> {
    typeInto(name(), values.name ?? 'Camarote 1');
    typeInto(description(), 'Vista para o palco');
    typeInto(capacity(), values.capacity ?? '12');
    typeInto(price(), values.price ?? '500,00');
    for (const label of values.days ?? ['Sábado', 'Sexta']) {
      const box = day(label);
      if (!box.checked) box.click();
    }
    await settle(fixture);
  }

  async function submit(): Promise<void> {
    save().click();
    await settle(fixture);
  }

  describe('structure and accessibility', () => {
    it('marks name, capacity and price as required and the form as novalidate', async () => {
      await render();

      for (const control of [name(), capacity(), price()]) expect(isRequired(control)).toBe(true);
      expect(isRequired(description())).toBe(false);
      expect(el.querySelector('form')?.hasAttribute('novalidate')).toBe(true);
    });

    it('groups the 7 weekdays in a fieldset with the legend "Dias que aceitam reserva"', async () => {
      await render();

      const boxes = Array.from(weekdaysGroup().querySelectorAll<HTMLInputElement>('input[type="checkbox"]'));
      expect(boxes).toHaveLength(7);
      for (const label of DAY_LABELS) expect(day(label).type).toBe('checkbox');
    });

    it('isActive is a checkbox, on by default', async () => {
      await render();

      expect(active().type).toBe('checkbox');
      expect(active().checked).toBe(true);
    });

    it('"Pedir lista de convidados" is a checkbox, on by default', async () => {
      await render();

      expect(guestList().type).toBe('checkbox');
      expect(guestList().checked).toBe(true);
    });

    it('an empty submit links each missing field to its error and focuses the first one', async () => {
      await render();
      const required = [name(), capacity(), price()];
      const baselines = required.map((c) => snapshotDescribedBy(c));

      await submit();

      expectNoRequest(httpMock, 'POST', CREATE_URL);
      required.forEach((c, i) => expectFieldError(c, undefined, baselines[i]));
      expect(document.activeElement).toBe(firstInvalidControl(el));
    });

    it('no weekday shows "Escolha ao menos um dia da semana." on the fieldset and focuses it', async () => {
      await render();
      await fill({ days: [] });

      await submit();

      expectNoRequest(httpMock, 'POST', CREATE_URL);
      const error = expectFieldError(weekdaysGroup(), NO_WEEKDAY);
      expect(inPoliteLiveRegion(error)).toBe(true);
      expect(weekdaysGroup().contains(document.activeElement)).toBe(true);
    });

    it.each(['0', '501', 'abc'])('capacity "%s" is invalid (1 to 500)', async (value) => {
      await render();
      const baseline = snapshotDescribedBy(capacity());
      await fill({ capacity: value });

      await submit();

      expectNoRequest(httpMock, 'POST', CREATE_URL);
      expectFieldError(capacity(), undefined, baseline);
      expect(document.activeElement).toBe(capacity());
    });

    it.each(['-1', 'abc'])('price "%s" is invalid', async (value) => {
      await render();
      const baseline = snapshotDescribedBy(price());
      await fill({ price: value });

      await submit();

      expectNoRequest(httpMock, 'POST', CREATE_URL);
      expectFieldError(price(), undefined, baseline);
    });
  });

  describe('create', () => {
    it('creates through createSpace with only the SpaceRequest fields', async () => {
      await render();
      await fill();

      await submit();

      const req = expectRequest(httpMock, 'POST', CREATE_URL);
      expect(req.request.body).toEqual({
        name: 'Camarote 1',
        description: 'Vista para o palco',
        capacity: 12,
        priceCents: 50000,
        weekdays: ['friday', 'saturday'],
        isActive: true,
        guestListEnabled: true,
      });
      req.flush(CAMAROTE, { status: 201, statusText: 'Created' });
      await settle(fixture);

      expect(saved).toEqual([CAMAROTE]);
    });

    it.each(['0', '0,00'])('accepts the price "%s" (no cost)', async (value) => {
      await render();
      await fill({ price: value });

      await submit();

      const req = expectRequest(httpMock, 'POST', CREATE_URL);
      expect(req.request.body.priceCents).toBe(0);
      req.flush({ ...CAMAROTE, priceCents: 0 }, { status: 201, statusText: 'Created' });
      await settle(fixture);
    });

    it('sends isActive false when unchecked', async () => {
      await render();
      await fill();
      active().click();
      await settle(fixture);

      await submit();

      const req = expectRequest(httpMock, 'POST', CREATE_URL);
      expect(req.request.body.isActive).toBe(false);
      req.flush({ ...CAMAROTE, isActive: false }, { status: 201, statusText: 'Created' });
      await settle(fixture);
    });

    it('sends guestListEnabled false when unchecked', async () => {
      await render();
      await fill();
      guestList().click();
      await settle(fixture);

      await submit();

      const req = expectRequest(httpMock, 'POST', CREATE_URL);
      expect(req.request.body.guestListEnabled).toBe(false);
      req.flush({ ...CAMAROTE, guestListEnabled: false }, { status: 201, statusText: 'Created' });
      await settle(fixture);
    });
  });

  describe('edit', () => {
    it('prefills the fields and updates through updateSpace', async () => {
      await render(CAMAROTE);

      expect(name().value).toBe('Camarote 1');
      expect(capacity().value).toBe('12');
      expect(price().value).toBe('500,00');
      expect(day('Sexta').checked).toBe(true);
      expect(day('Sábado').checked).toBe(true);
      expect(day('Domingo').checked).toBe(false);
      expect(active().checked).toBe(true);
      expect(guestList().checked).toBe(true);

      typeInto(name(), 'Camarote Premium');
      await settle(fixture);
      await submit();

      expectNoRequest(httpMock, 'POST', CREATE_URL);
      const req = expectRequest(httpMock, 'PUT', apiUrl(updateSpace.PATH, { id: CAMAROTE.id }));
      expect(req.request.body).toEqual({
        name: 'Camarote Premium',
        description: 'Vista para o palco',
        capacity: 12,
        priceCents: 50000,
        weekdays: ['friday', 'saturday'],
        isActive: true,
        guestListEnabled: true,
      });
      const updated = { ...CAMAROTE, name: 'Camarote Premium' };
      req.flush(updated);
      await settle(fixture);

      expect(saved).toEqual([updated]);
    });
  });

  describe('photo', () => {
    const jpeg = () => new File([new Uint8Array([0xff, 0xd8, 0xff])], 'camarote.jpg', { type: 'image/jpeg' });
    const photoUrl = apiUrl(uploadSpacePhoto.PATH, { id: CAMAROTE.id });

    it('uploads the selected file after the space is saved', async () => {
      await render();
      await fill();
      setFiles(photo(), [jpeg()]);
      await settle(fixture);
      await submit();

      const create = expectRequest(httpMock, 'POST', CREATE_URL);
      expectNoRequest(httpMock, 'PUT', photoUrl);
      create.flush({ ...CAMAROTE, photoUrl: null }, { status: 201, statusText: 'Created' });
      await settle(fixture);

      const upload = expectRequest(httpMock, 'PUT', photoUrl);
      expect(upload.request.body).toBeInstanceOf(FormData);
      expect(((upload.request.body as FormData).get('file') as File).name).toBe('camarote.jpg');
      upload.flush(CAMAROTE);
      await settle(fixture);

      expect(saved.at(-1)).toEqual(CAMAROTE);
    });

    it.each<[number, ErrorCode]>([
      [400, 'invalid_image_type'],
      [413, 'image_too_large'],
    ])('%i %s is the photo field error and the space stays saved', async (status, code) => {
      await render();
      await fill();
      setFiles(photo(), [jpeg()]);
      await settle(fixture);
      await submit();

      const created = { ...CAMAROTE, photoUrl: null };
      expectRequest(httpMock, 'POST', CREATE_URL).flush(created, { status: 201, statusText: 'Created' });
      await settle(fixture);
      flushProblem(expectRequest(httpMock, 'PUT', photoUrl), status, code);
      await settle(fixture);

      const error = expectFieldError(photo(), problemMessage(code));
      expect(inPoliteLiveRegion(error)).toBe(true);
      expect(saved).toEqual([created]);
    });

    it('"Remover foto" calls deleteSpacePhoto', async () => {
      await render(CAMAROTE);

      button(el, /remover foto/i).click();
      await settle(fixture);

      flushNoContent(expectRequest(httpMock, 'DELETE', apiUrl(deleteSpacePhoto.PATH, { id: CAMAROTE.id })));
      await settle(fixture);
    });
  });
});
