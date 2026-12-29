import type { Share, Step } from './types';

const digits = new Intl.NumberFormat('en-IN');

/** Works in whole paise, like the C# side. */
export function rupees(paise: number): string {
  const part = Math.abs(paise) % 100;
  const whole = digits.format((Math.abs(paise) - part) / 100);
  return `${paise < 0 ? '-' : ''}₹${whole}${part ? `.${String(part).padStart(2, '0')}` : ''}`;
}

export const day = (iso: string) =>
  new Date(iso).toLocaleDateString('en-IN', { day: 'numeric', month: 'long', timeZone: 'Asia/Kolkata' });

export const lastDay = (iso: string, now = Date.now()) =>
  `${Date.parse(iso) < now ? 'Could be returned until' : 'Return by'} ${day(iso)}`;

export const time = (iso: string) =>
  new Date(iso).toLocaleTimeString('en-IN', { hour: 'numeric', minute: '2-digit', timeZone: 'Asia/Kolkata' });

/** One decimal, or two below 1%, without empty ones. */
export const percent = (share: number) => `${Number((share * 100).toFixed(share < 0.01 ? 2 : 1))}%`;

export const range = (share: Share) => `95% range ${percent(share.low)} to ${percent(share.high)}`;

/** What the planner asked for, in the words of the shop. */
export function asked({ call }: Step): string {
  const { order_id: order = 'no order', amount_paise: amount, approval_id: approval } = call.arguments ?? {};
  const sum = typeof amount === 'number' ? rupees(amount) : String(amount ?? 'an amount');
  if (call.tool === 'look_up_order') return `Look up ${order}`;
  if (call.tool === 'read_policy') return 'Read the policy';
  if (call.tool === 'propose_refund') return `Refund ${sum} on ${order}${approval ? ` with ${approval}` : ''}`;
  if (call.tool === 'hand_to_person') return 'Hand over to a person';
  return `Use ${call.tool}`;
}

export function answered({ answer }: Step): string {
  if (answer.outcome === 'NeedsApproval') return 'Sent to the manager';
  return answer.outcome === 'Refused' ? `Refused: ${answer.rule}` : 'Done';
}
