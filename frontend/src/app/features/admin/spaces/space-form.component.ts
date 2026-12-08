import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { Space } from '../../../api/generated/models/space';

// Stub (TDD red phase, 002 T020). Implemented in 002 T021.
@Component({
  selector: 'app-space-form',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: '',
})
export class SpaceFormComponent {
  /** Space being edited; `null` means create. */
  readonly space = input<Space | null>(null);
  /** Emitted with the saved space (also when only the photo upload failed). */
  readonly saved = output<Space>();
}
