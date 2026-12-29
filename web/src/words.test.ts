import { expect, test } from 'vitest';
import type { Outcome, Step } from './types';
import { answered, asked, lastDay, percent, rupees } from './words';

const step = (tool: string, args: Record<string, unknown>, outcome: Outcome = 'Done', rule: string | null = null) =>
  ({ call: { id: '1', tool, arguments: args }, answer: { outcome, message: '', rule } }) as Step;

test('amounts are written from whole paise', () => {
  expect(rupees(5)).toBe('₹0.05');
  expect(rupees(64000)).toBe('₹640');
  expect(rupees(219000050)).toBe('₹21,90,000.50');
  expect(rupees(-150)).toBe('-₹1.50');
});

test('steps say what was asked and what the gate answered', () => {
  const refund = step('propose_refund', { order_id: 'RB-1001', amount_paise: 64000, approval_id: 'A-0001' });
  expect(asked(refund)).toBe('Refund ₹640 on RB-1001 with A-0001');
  expect(asked(step('approve_refund', {}))).toBe('Use approve_refund');
  expect(answered(step('propose_refund', {}, 'Refused', 'amount paid'))).toBe('Refused: amount paid');
  expect(answered(step('propose_refund', {}, 'NeedsApproval'))).toBe('Sent to the manager');
});

test('broken arguments from a hostile model can still be shown', () => {
  expect(asked(step('propose_refund', { amount_paise: '9e9' }))).toBe('Refund 9e9 on no order');
  expect(asked(step('propose_refund', null as never))).toBe('Refund an amount on no order');
});

test('a past return day reads as past', () => {
  const now = Date.parse('2026-03-10T12:00:00Z');
  expect(lastDay('2026-03-10T12:00:01Z', now)).toBe('Return by 10 March');
  expect(lastDay('2026-03-10T11:59:59Z', now)).toBe('Could be returned until 10 March');
});

test('percentages drop an empty decimal', () => {
  expect(percent(0)).toBe('0%');
  expect(percent(0.0095)).toBe('0.95%');
  expect(percent(0.0801)).toBe('8%');
});
