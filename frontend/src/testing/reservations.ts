import { PublicReservation } from '../app/api/generated/models/public-reservation';
import { PublicSpace } from '../app/api/generated/models/public-space';
import { PublicSpaceList } from '../app/api/generated/models/public-space-list';
import { SpaceAvailability } from '../app/api/generated/models/space-availability';
import { SLUG } from './public-menu';

export const RESERVATION_TOKEN = 'resv_AbCdEfGhIjKlMnOpQrStUvWxYz0123456789-_abc'.slice(0, 43);

/** Camarote 1: up to 12 people, R$ 500,00, Friday and Saturday, with photo. */
export const CAMAROTE_PUBLIC: PublicSpace = {
  id: 'space-camarote',
  name: 'Camarote 1',
  description: 'Vista para o palco',
  photoUrl: '/media/est/camarote.jpg',
  capacity: 12,
  priceCents: 50000,
  weekdays: ['friday', 'saturday'],
  guestListEnabled: true,
};

/** Mesa VIP: up to 6 people, free, every day, no photo. */
export const MESA_PUBLIC: PublicSpace = {
  id: 'space-mesa-vip',
  name: 'Mesa VIP',
  description: null,
  photoUrl: null,
  capacity: 6,
  priceCents: 0,
  weekdays: ['sunday', 'monday', 'tuesday', 'wednesday', 'thursday', 'friday', 'saturday'],
  guestListEnabled: true,
};

export function publicSpaceList(spaces: PublicSpace[] = [CAMAROTE_PUBLIC, MESA_PUBLIC]): PublicSpaceList {
  return {
    establishment: { name: 'Bar do Zé', slug: SLUG },
    today: '2026-12-08',
    maxDate: '2027-02-06',
    spaces,
  };
}

export function availability(spaceId: string, availableDates: string[]): SpaceAvailability {
  return { spaceId, from: '2026-12-08', to: '2027-02-06', availableDates };
}

export function publicReservation(overrides: Partial<PublicReservation> = {}): PublicReservation {
  return {
    publicToken: RESERVATION_TOKEN,
    code: 'K7P4QX',
    status: 'confirmed',
    establishment: { name: 'Bar do Zé', slug: SLUG },
    spaceName: 'Camarote 1',
    date: '2026-12-11',
    partySize: 4,
    guests: ['Ana', 'Bruno', 'Caio'],
    customerName: 'Maria',
    customerPhoneLast4: '4321',
    priceCents: 50000,
    refundedCents: null,
    cancellationReason: null,
    cancelledAt: null,
    createdAt: '2026-12-08T12:00:00Z',
    ...overrides,
  };
}

export function adminReservation(
  overrides: Partial<import('../app/api/generated/models/admin-reservation').AdminReservation> = {},
): import('../app/api/generated/models/admin-reservation').AdminReservation {
  return {
    id: 'resv-1',
    code: 'K7P4QX',
    status: 'confirmed',
    spaceId: 'space-camarote',
    spaceName: 'Camarote 1',
    date: '2026-12-11',
    partySize: 4,
    guests: ['Ana', 'Bruno', 'Caio'],
    customerName: 'Maria',
    customerPhone: '11987654321',
    priceCents: 50000,
    refundedCents: null,
    cancellationReason: null,
    cancelledAt: null,
    createdAt: '2026-12-08T12:00:00Z',
    ...overrides,
  };
}
