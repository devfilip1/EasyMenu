import {
  ChangeDetectionStrategy,
  Component,
  OnInit,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { Api } from '../../../api/generated/api';
import { deleteSpace } from '../../../api/generated/fn/spaces/delete-space';
import { listSpaces } from '../../../api/generated/fn/spaces/list-spaces';
import { Space } from '../../../api/generated/models/space';
import { errorCode, problemMessage } from '../../../core/errors/problem';
import { BrlPipe } from '../../../shared/brl.pipe';
import { MediaUrlPipe } from '../../../shared/media-url.pipe';
import { weekdaysSummary } from '../../../shared/reservations/reservation-format';
import { SpaceFormComponent } from './space-form.component';

interface Editor {
  /** Changes on every open, so the form is recreated even for the same space. */
  key: number;
  space: Space | null;
}

/** Reservable spaces of the establishment (/admin/espacos): list, create, edit and remove. */
@Component({
  selector: 'app-spaces-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [BrlPipe, MediaUrlPipe, SpaceFormComponent],
  template: `
    <div class="stack">
      <div class="row heading">
        <h1>Espaços</h1>
        <button class="btn btn-primary" type="button" (click)="open(null)">Novo espaço</button>
      </div>
      <p class="muted">Camarotes, mesas e áreas que os clientes podem reservar pelo cardápio.</p>

      @if (error()) {
        <p class="alert" role="alert">{{ error() }}</p>
      }

      @for (editor of editors(); track editor.key) {
        <section class="card stack" aria-labelledby="space-form-title">
          <div class="row heading">
            <h2 id="space-form-title">{{ editor.space ? 'Editar espaço' : 'Novo espaço' }}</h2>
            <button class="btn btn-sm" type="button" (click)="close()">Fechar</button>
          </div>
          <app-space-form [space]="editor.space" (saved)="onSaved($event)" />
        </section>
      }

      <ul class="list">
        @for (space of spaces(); track space.id) {
          <li class="list-row" data-testid="space-row">
            <img
              class="thumb"
              [src]="space.photoUrl | mediaUrl"
              [alt]="space.name"
              loading="lazy"
            />
            <div class="grow">
              <div class="row">
                <strong>{{ space.name }}</strong>
                <span class="badge" [class.active]="space.isActive">
                  {{ space.isActive ? 'Ativo' : 'Inativo' }}
                </span>
              </div>
              <p class="muted details">
                até {{ space.capacity }} pessoas ·
                {{ space.priceCents > 0 ? (space.priceCents | brl) : 'Sem custo' }} ·
                {{ summary(space) }}
              </p>
            </div>
            <div class="actions">
              <button
                class="btn btn-sm"
                type="button"
                [attr.aria-label]="'Editar ' + space.name"
                (click)="open(space)"
              >
                Editar
              </button>
              <button
                class="btn btn-sm btn-danger"
                type="button"
                [attr.aria-label]="'Remover ' + space.name"
                [disabled]="busyId() === space.id"
                (click)="remove(space)"
              >
                Remover
              </button>
            </div>
          </li>
        } @empty {
          @if (loaded()) {
            <li class="muted">Nenhum espaço cadastrado ainda.</li>
          }
        }
      </ul>
    </div>
  `,
  styles: `
    .heading {
      justify-content: space-between;
    }
    h1,
    h2 {
      margin: 0;
    }
    .thumb {
      width: 64px;
      height: 64px;
      object-fit: cover;
      border-radius: var(--radius-sm);
      background: var(--surface-muted);
    }
    .details {
      margin: 0.15rem 0 0;
    }
    .badge.active {
      background: var(--success-bg);
      color: var(--success);
    }
  `,
})
export class SpacesPage implements OnInit {
  private readonly api = inject(Api);

  protected readonly spaces = signal<Space[]>([]);
  protected readonly loaded = signal(false);
  protected readonly editors = signal<Editor[]>([]);
  protected readonly busyId = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  private readonly form = viewChild(SpaceFormComponent);
  private nextKey = 0;

  async ngOnInit(): Promise<void> {
    try {
      this.spaces.set(await this.api.invoke(listSpaces));
    } catch (err) {
      this.error.set(problemMessage(errorCode(err)));
    } finally {
      this.loaded.set(true);
    }
  }

  protected summary(space: Space): string {
    return weekdaysSummary(space.weekdays);
  }

  protected open(space: Space | null): void {
    this.editors.set([{ key: ++this.nextKey, space }]);
    window.scrollTo?.({ top: 0, behavior: 'smooth' });
  }

  protected close(): void {
    this.editors.set([]);
  }

  protected onSaved(space: Space): void {
    this.spaces.update((list) =>
      list.some((s) => s.id === space.id)
        ? list.map((s) => (s.id === space.id ? space : s))
        : [...list, space],
    );
    // Keep the form open when only the photo failed, so the owner sees why.
    if (!this.form()?.photoError()) this.close();
  }

  protected async remove(space: Space): Promise<void> {
    if (!window.confirm(`Remover o espaço "${space.name}"?`)) return;
    this.busyId.set(space.id);
    this.error.set(null);
    try {
      await this.api.invoke(deleteSpace, { id: space.id });
      this.spaces.update((list) => list.filter((s) => s.id !== space.id));
    } catch (err) {
      this.error.set(problemMessage(errorCode(err)));
    } finally {
      this.busyId.set(null);
    }
  }
}
