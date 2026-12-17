import { Rest, RestService } from '@abp/ng.core';
import { Injectable } from '@angular/core';

export interface SubmitIncomingCorrespondenceRequest {
  submissionId: string;
  serviceId: string;
  title: string;
  description: string | null;
}

export interface CorrespondenceDiscovery { id: string; requestId: string; }
export interface CorrespondenceListItem { id: string; requestId: string; title: string; creationTime: string; }
export interface CorrespondenceList { skipCount: number; hasMore: boolean; items: CorrespondenceListItem[]; }
export interface CorrespondenceMinute { id: string; text: string; }
export interface CorrespondenceDetails { id: string; requestId: string; skipCount: number; hasMore: boolean; minutes: CorrespondenceMinute[]; }
export interface CorrespondenceDashboardItem {
  id: string;
  requestId: string;
  title: string;
  creationTime: string;
  requesterUserId?: string;
  revision: number;
}
export interface CorrespondenceDashboardPage { skipCount: number; hasMore: boolean; items: CorrespondenceDashboardItem[]; }

@Injectable({ providedIn: 'root' })
export class IncomingCorrespondenceService {
  private readonly apiName = 'Workflow';
  constructor(private readonly rest: RestService) {}

  submit(input: SubmitIncomingCorrespondenceRequest, config?: Partial<Rest.Config>) {
    return this.rest.request<SubmitIncomingCorrespondenceRequest, CorrespondenceDiscovery>(
      { method: 'POST', url: '/api/workflow/incoming-correspondences', body: input },
      { apiName: this.apiName, ...config });
  }

  getList(skipCount = 0, config?: Partial<Rest.Config>) {
    return this.rest.request<unknown, CorrespondenceList>(
      { method: 'GET', url: '/api/workflow/incoming-correspondences', params: { skipCount } },
      { apiName: this.apiName, ...config });
  }

  getDashboard(skipCount = 0, config?: Partial<Rest.Config>) {
    return this.rest.request<unknown, CorrespondenceDashboardPage>(
      { method: 'GET', url: '/api/workflow/incoming-correspondence-dashboard', params: { skipCount } },
      { apiName: this.apiName, ...config });
  }

  get(id: string, skipCount = 0, config?: Partial<Rest.Config>) {
    return this.rest.request<unknown, CorrespondenceDetails>(
      { method: 'GET', url: `/api/workflow/incoming-correspondences/${encodeURIComponent(id)}`, params: { skipCount } },
      { apiName: this.apiName, ...config });
  }
}