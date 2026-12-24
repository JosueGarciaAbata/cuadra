import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import * as M from './models';

export interface OrderQuery {
  channel?: string; filter?: M.OrderFilter; search?: string; page?: number; pageSize?: number;
}

@Injectable({ providedIn: 'root' })
export class Api {
  private http = inject(HttpClient);

  login = (email: string, password: string) => this.http.post<M.Session>('/api/auth/login', { email, password });
  channels = () => this.http.get<M.Channel[]>('/api/channels');
  dashboard = (channel: string) => this.http.get<M.Dashboard>('/api/dashboard', { params: channel ? { channel } : {} });
  orders = ({ channel = '', filter = 'all', search = '', page = 1, pageSize = 15 }: OrderQuery) =>
    this.http.get<M.Page<M.Order>>('/api/orders', {
      params: { filter, page, pageSize, ...(channel && { channel }), ...(search && { search }) },
    });
  order = (id: number) => this.http.get<M.OrderDetail>(`/api/orders/${id}`);
  createOrder = (customer: string, amount: number, channel: string) =>
    this.http.post<M.Order>('/api/orders', { customer, amount, channel });
  decide = (id: number, approve: boolean, reason: string | null) =>
    this.http.post<M.Order>(`/api/orders/${id}/decision`, { approve, reason });
  addNote = (id: number, text: string) => this.http.post<void>(`/api/orders/${id}/notes`, { text });
  analyze = (id: number) => this.http.post<M.AgentProposal>(`/api/orders/${id}/analyze`, {});
  exportOrders = () => this.http.get('/api/orders/export', { responseType: 'blob' });
  unmatchedLines = () => this.http.get<M.Line[]>('/api/lines/unmatched');
  matchLine = (id: number, orderIds: number[], reason: string) =>
    this.http.post<void>(`/api/lines/${id}/match`, { orderIds, reason });
  importCsv = (file: File, channel: string) => {
    const body = new FormData();
    body.append('file', file);
    body.append('channel', channel);
    return this.http.post<M.ImportResult>('/api/imports', body);
  };
  imports = () => this.http.get<M.ImportRecord[]>('/api/imports');
  metrics = () => this.http.get<M.Metrics>('/api/metrics');
  rules = () => this.http.get<M.Rules>('/api/rules');
  saveRules = (rules: M.Rules) => this.http.put<void>('/api/rules', rules);
  users = () => this.http.get<M.User[]>('/api/users');
  audit = (page: number) => this.http.get<M.Page<M.Activity>>('/api/audit', { params: { page } });
}
