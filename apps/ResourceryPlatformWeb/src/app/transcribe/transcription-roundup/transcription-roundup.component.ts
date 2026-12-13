import { Component, OnInit } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { TranscriptionDistributionService } from '../../proxy/workflow/transcriptions';
import { environment } from '../../../environments/environment';

@Component({
  selector: 'app-transcription-roundup',
  templateUrl: './transcription-roundup.component.html',
  styleUrls: ['./transcription-roundup.component.scss'],
})
export class TranscriptionRoundUpComponent implements OnInit {
  previewHtml: string | null = null;
  previewLoading = false;
  sending = false;
  error: string | null = null;
  success: string | null = null;

  constructor(
    private distributionService: TranscriptionDistributionService,
    private http: HttpClient
  ) {}

  ngOnInit(): void {
    this.previewTemplate();
  }

  previewTemplate(): void {
    this.previewLoading = true;
    this.error = null;
    this.success = null;
    this.http
      .post(
        `${environment.apis.default.url}/api/workflow/transcription-distribution/round-up/preview`,
        {},
        { responseType: 'text' }
      )
      .subscribe({
        next: (html) => {
          this.previewHtml = html;
          this.previewLoading = false;
        },
        error: (response: any) => {
          const serverError =
            response?.error?.error?.message ||
            response?.error?.message ||
            response?.error;
          this.error =
            typeof serverError === 'string'
              ? `Unable to preview the Round Up template. ${serverError}`
              : `Unable to preview the Round Up template. HTTP ${
                  response?.status || 'unknown'
                }.`;
          this.previewLoading = false;
        },
      });
  }

  sendRoundUp(): void {
    this.sending = true;
    this.error = null;
    this.success = null;
    this.distributionService.sendRoundUp().subscribe({
      next: () => {
        this.sending = false;
        this.success = 'Round-Up mail sent successfully.';
      },
      error: (response: any) => {
        const serverError =
          response?.error?.error?.message ||
          response?.error?.message ||
          response?.error;
        this.error =
          typeof serverError === 'string'
            ? `Unable to send the Round-Up mail. ${serverError}`
            : `Unable to send the Round-Up mail. HTTP ${
                response?.status || 'unknown'
              }.`;
        this.sending = false;
      },
    });
  }
}
