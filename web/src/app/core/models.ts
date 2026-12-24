export type Role = 'Admin' | 'Analyst' | 'Auditor';
export type Status =
  | 'Matched' | 'Review' | 'Unmatched' | 'NoMoney'
  | 'Duplicate' | 'MissedWebhook' | 'Approved' | 'Rejected';
export type OrderFilter = 'all' | 'matched' | 'review' | 'problems' | 'pending';
export type ChannelType = 'Gateway' | 'Bank' | 'Wallet';

export interface Session { token: string; name: string; role: Role; merchant: string }
export interface Channel { name: string; type: ChannelType; orders: number; pending: number }
export interface Order {
  id: number; number: number | string; customer: string; amount: number; date: string;
  channel: string; status: Status; payer: string | null; received: number | null;
  score: number | null; ageDays: number;
}
export interface Signal { name: string; detail: string; points: number }
export interface AgentProposal {
  recommendation: 'approve' | 'reject' | 'investigate';
  explanation: string; confidence: number; model: string; createdAt: string;
}
export interface Note { author: string; text: string; at: string }
export interface OrderDetail { order: Order; signals: Signal[]; proposal: AgentProposal | null; notes: Note[] }
export interface Line { id: number; date: string; description: string; amount: number; channel: string }
export interface Page<T> { items: T[]; total: number }
export interface Activity { at: string; actor: string; action: string }
export interface Dashboard {
  merchant: string; period: string;
  kpis: { matchedPct: number; matchedAuto: number; matchedHuman: number; received: number; unexplained: number; pending: number; oldestDays: number };
  daily: { date: string; amount: number }[];
  reconciliation: { sold: number; missing: number; shortfall: number; duplicates: number; unknown: number; received: number };
  attention: { order: Order; suggestion: string }[];
  channels: { name: string; matched: number; total: number }[];
  activity: Activity[];
}
export interface Metrics {
  weekly: { label: string; matchedPct: number }[];
  causes: { status: Status; count: number }[];
  outcomes: { matched: number; review: number; problems: number };
  byType: { type: ChannelType; amount: number }[];
  aging: { label: string; count: number }[];
  agent: {
    approvalWeekly: { label: string; pct: number }[];
    costDaily: { date: string; cost: number }[];
    monthCost: number; calls: number;
  };
}
export interface ImportResult { matched: number; unmatched: number; invalid: number }
export interface ImportRecord { at: string; channel: string; fileName: string; lines: number; matched: number; invalid: number }
export interface Rules { auto: number; agent: number; tolerance: number; days: number }
export interface User { name: string; email: string; role: Role }
