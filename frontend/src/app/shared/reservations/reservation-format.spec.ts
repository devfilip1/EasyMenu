import { WEEKDAY } from '../../api/generated/models/weekday-array';
import { Weekday } from '../../api/generated/models/weekday';
import {
  formatReservationDate,
  formatReservationDateShort,
  isPlausiblePhone,
  maskedPhone,
  phoneDigits,
  weekdayLabel,
  weekdaysSummary,
} from './reservation-format';

describe('reservation-format (002 T014)', () => {
  describe('formatReservationDate / formatReservationDateShort', () => {
    it('formats a yyyy-MM-dd date with the weekday', () => {
      expect(formatReservationDate('2026-12-11')).toBe('sex., 11/12/2026');
      expect(formatReservationDateShort('2026-12-11')).toBe('sex., 11/12');
    });

    // A calendar date, not an instant: `new Date('2026-12-11')` is UTC midnight and shows the
    // previous day in Brazil (UTC-3). These dates catch that shift in any time zone west of UTC.
    it.each([
      ['2026-01-01', 'qui., 01/01/2026', 'qui., 01/01'],
      ['2026-12-13', 'dom., 13/12/2026', 'dom., 13/12'],
      ['2026-12-12', 'sáb., 12/12/2026', 'sáb., 12/12'],
      ['2027-02-28', 'dom., 28/02/2027', 'dom., 28/02'],
      ['2026-03-02', 'seg., 02/03/2026', 'seg., 02/03'],
    ])('%s is not shifted by the time zone', (date, long, short) => {
      expect(formatReservationDate(date)).toBe(long);
      expect(formatReservationDateShort(date)).toBe(short);
    });
  });

  describe('weekdays', () => {
    it.each<[Weekday, string]>([
      ['sunday', 'Domingo'],
      ['monday', 'Segunda'],
      ['tuesday', 'Terça'],
      ['wednesday', 'Quarta'],
      ['thursday', 'Quinta'],
      ['friday', 'Sexta'],
      ['saturday', 'Sábado'],
    ])('weekdayLabel(%s) is "%s"', (day, label) => {
      expect(weekdayLabel(day)).toBe(label);
    });

    it('summarizes in week order with short names', () => {
      expect(weekdaysSummary(['friday', 'saturday'])).toBe('Sex e Sáb');
      expect(weekdaysSummary(['saturday', 'friday'])).toBe('Sex e Sáb');
      expect(weekdaysSummary(['friday'])).toBe('Sex');
      expect(weekdaysSummary(['friday', 'monday', 'wednesday'])).toBe('Seg, Qua e Sex');
      expect(weekdaysSummary(['sunday', 'saturday'])).toBe('Dom e Sáb');
    });

    it('says "Todos os dias" for the 7 days, in any order', () => {
      expect(weekdaysSummary([...WEEKDAY])).toBe('Todos os dias');
      expect(weekdaysSummary([...WEEKDAY].reverse())).toBe('Todos os dias');
    });
  });

  describe('phone', () => {
    it('masks all but the last 4 digits', () => {
      expect(maskedPhone('4321')).toBe('•••• 4321');
    });

    it.each([
      ['(11) 98765-4321', '11987654321'],
      ['11 3333-4444', '1133334444'],
      [' 11987654321 ', '11987654321'],
      ['abc', ''],
    ])('phoneDigits("%s") is "%s"', (phone, digits) => {
      expect(phoneDigits(phone)).toBe(digits);
    });

    it.each([
      ['(11) 98765-4321', true],
      ['(11) 3333-4444', true],
      ['11987654321', true],
      ['987654321', false],
      ['119876543210', false],
      ['', false],
      ['abcdefghijk', false],
    ])('isPlausiblePhone("%s") is %s', (phone, plausible) => {
      expect(isPlausiblePhone(phone)).toBe(plausible);
    });
  });
});
