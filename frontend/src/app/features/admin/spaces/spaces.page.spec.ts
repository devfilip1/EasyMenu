import { HttpTestingController } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { environment } from '../../../../environments/environment';
import { alertText, button, rowWith, rows, textOf } from '../../../../testing/dom';
import {
  apiUrl,
  expectNoRequest,
  expectRequest,
  flushNoContent,
  flushProblem,
  provideApiTesting,
  settle,
} from '../../../../testing/http';
import { CAMAROTE, MESA_VIP } from '../../../../testing/spaces';
import { deleteSpace } from '../../../api/generated/fn/spaces/delete-space';
import { listSpaces } from '../../../api/generated/fn/spaces/list-spaces';
import { PLACEHOLDER_ITEM_IMAGE } from '../../../shared/media-url.pipe';
import { SpacesPage } from './spaces.page';

const ROW = 'space-row';
const LIST_URL = apiUrl(listSpaces.PATH);
const FUTURE_RESERVATIONS =
  'Este espaço tem reservas confirmadas a partir de hoje. Desative-o ou cancele as reservas antes de remover.';

describe('SpacesPage (002 T020)', () => {
  let fixture: ComponentFixture<SpacesPage>;
  let el: HTMLElement;
  let httpMock: HttpTestingController;

  beforeEach(async () => {
    TestBed.configureTestingModule({ providers: provideApiTesting() });
    httpMock = TestBed.inject(HttpTestingController);

    fixture = TestBed.createComponent(SpacesPage);
    el = fixture.nativeElement;
    await settle(fixture);
    expectRequest(httpMock, 'GET', LIST_URL).flush([CAMAROTE, MESA_VIP]);
    await settle(fixture);
  });

  afterEach(() => {
    httpMock.verify();
    vi.restoreAllMocks();
  });

  describe('list', () => {
    it('shows one row per space', () => {
      expect(rows(el, ROW)).toHaveLength(2);
    });

    it('shows name, status, capacity, price and weekdays', () => {
      const camarote = textOf(rowWith(el, ROW, 'Camarote 1'));
      expect(camarote).toContain('Ativo');
      expect(camarote).not.toContain('Inativo');
      expect(camarote).toContain('até 12 pessoas');
      expect(camarote).toContain('R$ 500,00');
      expect(camarote).toContain('Sex e Sáb');

      const vip = textOf(rowWith(el, ROW, 'Mesa VIP'));
      expect(vip).toContain('Inativo');
      expect(vip).toContain('até 6 pessoas');
      expect(vip).toContain('Sem custo');
      expect(vip).not.toContain('R$ 0,00');
      expect(vip).toContain('Todos os dias');
    });

    it('shows the photo, or the placeholder when there is none', () => {
      expect(rowWith(el, ROW, 'Camarote 1').querySelector('img')?.getAttribute('src')).toBe(
        `${environment.apiUrl}${CAMAROTE.photoUrl}`,
      );
      expect(rowWith(el, ROW, 'Mesa VIP').querySelector('img')?.getAttribute('src')).toBe(PLACEHOLDER_ITEM_IMAGE);
    });

    it('renders names as text', async () => {
      TestBed.resetTestingModule();
      TestBed.configureTestingModule({ providers: provideApiTesting() });
      httpMock = TestBed.inject(HttpTestingController);
      fixture = TestBed.createComponent(SpacesPage);
      el = fixture.nativeElement;
      await settle(fixture);
      expectRequest(httpMock, 'GET', LIST_URL).flush([{ ...CAMAROTE, name: '<b>Camarote</b>' }]);
      await settle(fixture);

      expect(textOf(el)).toContain('<b>Camarote</b>');
      expect(Array.from(el.querySelectorAll('b')).some((b) => textOf(b) === 'Camarote')).toBe(false);
    });
  });

  describe('remove', () => {
    const url = apiUrl(deleteSpace.PATH, { id: CAMAROTE.id });

    it('asks for confirmation and does nothing when cancelled', async () => {
      const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);

      button(rowWith(el, ROW, 'Camarote 1'), /remover/i).click();
      await settle(fixture);

      expect(confirm).toHaveBeenCalled();
      expectNoRequest(httpMock, 'DELETE', url);
    });

    it('calls deleteSpace after confirmation and removes the row', async () => {
      vi.spyOn(window, 'confirm').mockReturnValue(true);

      button(rowWith(el, ROW, 'Camarote 1'), /remover/i).click();
      await settle(fixture);
      flushNoContent(expectRequest(httpMock, 'DELETE', url));
      await settle(fixture);

      expect(rows(el, ROW)).toHaveLength(1);
      expect(textOf(el)).not.toContain('Camarote 1');
    });

    it('409 space_has_future_reservations shows the message in role="alert" and keeps the row', async () => {
      vi.spyOn(window, 'confirm').mockReturnValue(true);

      button(rowWith(el, ROW, 'Camarote 1'), /remover/i).click();
      await settle(fixture);
      flushProblem(expectRequest(httpMock, 'DELETE', url), 409, 'space_has_future_reservations');
      await settle(fixture);

      expect(alertText(el)).toContain(FUTURE_RESERVATIONS);
      expect(rows(el, ROW)).toHaveLength(2);
    });
  });
});
