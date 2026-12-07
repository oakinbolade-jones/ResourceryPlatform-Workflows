import { Rest, RestService } from '@abp/ng.core';
import { Injectable } from '@angular/core';
import type { CreateUpdateTranscriptionDistributionDto, PreviewShareTranscriptionDto, RoundOffTranscriptionDto, ShareTranscriptionDto, TranscriptionDistributionDto } from './distribution.models';

@Injectable({ providedIn: 'root' })
export class TranscriptionDistributionService {
  apiName = 'Workflow';

  getList = (config?: Partial<Rest.Config>) =>
    this.restService.request<any, TranscriptionDistributionDto[]>(
      { method: 'GET', url: '/api/workflow/transcription-distribution' },
      { apiName: this.apiName, ...config }
    );

  create = (input: CreateUpdateTranscriptionDistributionDto, config?: Partial<Rest.Config>) =>
    this.restService.request<any, TranscriptionDistributionDto>(
      { method: 'POST', url: '/api/workflow/transcription-distribution', body: input },
      { apiName: this.apiName, ...config }
    );

  update = (id: string, input: CreateUpdateTranscriptionDistributionDto, config?: Partial<Rest.Config>) =>
    this.restService.request<any, TranscriptionDistributionDto>(
      { method: 'PUT', url: `/api/workflow/transcription-distribution/${id}`, body: input },
      { apiName: this.apiName, ...config }
    );

  delete = (id: string, config?: Partial<Rest.Config>) =>
    this.restService.request<any, void>(
      { method: 'DELETE', url: `/api/workflow/transcription-distribution/${id}` },
      { apiName: this.apiName, ...config }
    );

  share = (input: ShareTranscriptionDto, config?: Partial<Rest.Config>) =>
    this.restService.request<any, void>(
      { method: 'POST', url: '/api/workflow/transcription-distribution/share', body: input },
      { apiName: this.apiName, ...config }
    );

  previewShare = (input: PreviewShareTranscriptionDto, config?: Partial<Rest.Config>) =>
    this.restService.request<any, string>(
      { method: 'POST', url: '/api/workflow/transcription-distribution/preview-share', body: input },
      { apiName: this.apiName, ...config }
    );

  roundOff = (input: RoundOffTranscriptionDto, config?: Partial<Rest.Config>) =>
    this.restService.request<any, void>(
      { method: 'POST', url: '/api/workflow/transcription-distribution/round-off', body: input },
      { apiName: this.apiName, ...config }
    );

  previewRoundOffTemplate = (config?: Partial<Rest.Config>) =>
    this.restService.request<any, string>(
      {
        method: 'POST',
        url: '/api/workflow/transcription-distribution/round-off/preview',
        responseType: 'text' as 'json',
      },
      { apiName: this.apiName, ...config }
    );

  sendRoundOff = (config?: Partial<Rest.Config>) =>
    this.restService.request<any, void>(
      { method: 'POST', url: '/api/workflow/transcription-distribution/round-off/send' },
      { apiName: this.apiName, ...config }
    );

  constructor(private restService: RestService) {}
}
