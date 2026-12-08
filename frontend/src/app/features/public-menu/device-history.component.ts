import { ChangeDetectionStrategy, Component, input } from '@angular/core';

// Stub (TDD red phase, 002 T038). Implemented in 002 T039.
@Component({
  selector: 'app-device-history',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: '',
})
export class DeviceHistoryComponent {
  /** Establishment whose orders and reservations on this device are listed. */
  readonly slug = input.required<string>();
}
