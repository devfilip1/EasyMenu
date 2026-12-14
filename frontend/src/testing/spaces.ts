import { Space } from '../app/api/generated/models/space';

/** Camarote 1: 12 people, R$ 500,00, Friday and Saturday, with photo. */
export const CAMAROTE: Space = {
  id: 'space-camarote',
  name: 'Camarote 1',
  description: 'Vista para o palco',
  photoUrl: '/media/est/camarote.jpg',
  capacity: 12,
  priceCents: 50000,
  weekdays: ['friday', 'saturday'],
  guestListEnabled: true,
  isActive: true,
};

/** Mesa VIP: 6 people, free, every day, inactive, no photo. */
export const MESA_VIP: Space = {
  id: 'space-mesa-vip',
  name: 'Mesa VIP',
  description: null,
  photoUrl: null,
  capacity: 6,
  priceCents: 0,
  weekdays: ['sunday', 'monday', 'tuesday', 'wednesday', 'thursday', 'friday', 'saturday'],
  guestListEnabled: true,
  isActive: false,
};
