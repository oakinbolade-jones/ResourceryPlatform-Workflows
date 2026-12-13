import { Component, OnDestroy, OnInit } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { LocalizationService } from '@abp/ng.core';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom, Subscription } from 'rxjs';
import { environment } from '../../../environments/environment';
import { TranscriptionDto, TranscriptionService } from '../../proxy/workflow/transcriptions';

@Component({
  selector: 'app-transcribe-status',
  templateUrl: './transcribe-status.component.html',
  styleUrls: ['./transcribe-status.component.scss'],
})
export class TranscribeStatusComponent implements OnInit, OnDestroy {
  sourceReferenceId = '';
  transcription: TranscriptionDto | null = null;
  status = 'Queued';
  progress = 5;
  loading = true;
  error: string | null = null;
  lastUpdatedUtc: string | null = null;

  private readonly submissionStatusUrl = `${environment.apis.default.url}/api/workflow/transcription/submission-status`;
  private readonly transcriptionStatusUrl = `${environment.apis.default.url}/api/workflow/transcription/transcription-status`;
  private pollHandle: ReturnType<typeof setInterval> | null = null;
  private readonly pollIntervalMs = 10000;
  pollInFlight = false;
  private routeSubscription?: Subscription;

  constructor(
    private route: ActivatedRoute,
    private router: Router,
    private http: HttpClient,
    private transcriptionService: TranscriptionService,
    private localizationService: LocalizationService,
  ) {}

  ngOnInit(): void {
    this.routeSubscription = this.route.paramMap.subscribe(params => {
      this.sourceReferenceId = (params.get('sourceReferenceId') || this.route.snapshot.queryParamMap.get('sourceReferenceId') || '').trim();
      this.status = 'Queued';
      this.progress = 5;
      this.error = null;
      this.lastUpdatedUtc = null;
      this.transcription = null;

      if (!this.sourceReferenceId) {
        this.stopPolling();
        this.loading = false;
        this.error = this.t('Administration::Transcription:SourceReferenceRequired', 'A transcription reference is required.');
        return;
      }

      // On initial load, hydrate record details and pull submission status once.
      this.loading = true;
      void Promise.all([
        this.loadRecord(),
        this.loadSubmissionStatus(),
      ]).finally(() => {
        this.loading = false;
      });

      this.startPolling();
    });
  }

  ngOnDestroy(): void {
    this.stopPolling();
    this.routeSubscription?.unsubscribe();
  }

  get isActive(): boolean {
    return !this.isFailureStatus(this.status) && this.progress < 100;
  }

  get canViewTranscription(): boolean {
    return !!this.transcription?.id && this.progress >= 100 && !this.isFailureStatus(this.status);
  }

  get statusClass(): string {
    const normalized = this.status.trim().toLowerCase();
    if (['finished', 'done', 'completed', 'success', 'successful', 'succeeded'].includes(normalized)) return 'stage-completed';
    if (['failed', 'submissionfailed', 'error'].includes(normalized)) return 'stage-failed';
    if (normalized === 'submitting') return 'stage-submitting';
    if (normalized === 'processing') return 'stage-processing';
    return 'stage-queued';
  }

  get displayStatus(): string {
    return this.status || this.t('Administration::Transcription:UnknownStatusLabel', 'Unknown');
  }

  async refresh(): Promise<void> {
    if (!this.sourceReferenceId || this.pollInFlight) return;

    this.pollInFlight = true;
    this.loading = true;
    this.error = null;

    try {
      // Exactly one submission-status call per user refresh click.
      await this.loadSubmissionStatus();

      // Rehydrate from SQL after submission-status so newly backfilled fields are reflected.
      await this.loadRecord();

      if (this.isCompletedStatus(this.status, this.progress)) {
        this.progress = 100;
      }
    } finally {
      this.loading = false;
      this.pollInFlight = false;
    }
  }

  goToList(): void {
    void this.router.navigate(['/transcribe/list']);
  }

  goToCompletedRecord(): void {
    if (this.transcription?.id) {
      void this.router.navigate(['/transcribe/view', this.transcription.id]);
    }
  }

  private async loadRecord(): Promise<void> {
    try {
      this.transcription = await firstValueFrom(
        this.transcriptionService.getBySourceReferenceId(this.sourceReferenceId),
      );

      if (this.transcription?.status && !this.lastUpdatedUtc) {
        this.status = this.transcription.status;
      }
    } catch {
      // Submission status can be available before the SQL record is visible.
    }
  }

  private async loadSubmissionStatus(): Promise<string | null> {
    try {
      const payload = await firstValueFrom(this.http.get<any>(
        `${this.submissionStatusUrl}?sourceReferenceId=${encodeURIComponent(this.sourceReferenceId)}`,
      )) as any;

      this.status = String(payload?.status || payload?.stage || 'Queued');
      this.lastUpdatedUtc = payload?.lastUpdatedUtc || this.lastUpdatedUtc;
      const responsePercent = Number(payload?.percentage ?? payload?.percent ?? payload?.progress);
      if (Number.isFinite(responsePercent) && responsePercent >= 0) {
        this.progress = Math.max(0, Math.min(100, responsePercent));
      } else {
        this.progress = this.mapSubmissionProgress(this.status);
      }

      if (payload?.language && this.transcription && !this.transcription.language) {
        this.transcription.language = payload.language;
      }

      return this.status;
    } catch (error: any) {
      const statusCode = error?.status;
      if (statusCode === 404) {
        this.status = 'Queued';
        this.progress = Math.max(this.progress, 5);
        return this.status;
      }

      this.error = this.t('Administration::Transcription:StatusPollError', 'Unable to refresh transcription status.');
      return null;
    }
  }

  private async loadUpstreamStatus(): Promise<void> {
    const language = this.transcription?.language || 'en';

    try {
      const payload = await firstValueFrom(this.http.get<any | any[]>(
        `${this.transcriptionStatusUrl}?sourceReferenceId=${encodeURIComponent(this.sourceReferenceId)}&language=${encodeURIComponent(language)}`,
      )) as any;

      const records = this.normalizeUpstreamRecords(payload);
      if (records.length === 0) {
        return;
      }

      const first = records[0];
      const upstreamStatus = String(first?.status || '').trim();
      if (upstreamStatus) {
        this.status = upstreamStatus;
      }

      const upstreamPercent = Number(first?.percent ?? first?.percentage ?? first?.progress ?? 0);
      if (Number.isFinite(upstreamPercent) && upstreamPercent >= 0) {
        this.progress = Math.max(this.progress, Math.min(100, upstreamPercent));
      }

      if (this.isCompletedStatus(this.status, this.progress)) {
        this.progress = 100;
      }

      if (this.isFailureStatus(this.status)) {
        return;
      }

    } catch {
      // Keep the submission status visible when upstream status is temporarily unavailable.
    }
  }

  private startPolling(): void {
    this.stopPolling();

    const pollStatus = async () => {
      if (!this.sourceReferenceId || this.pollInFlight || !this.isActive) {
        if (!this.isActive) {
          this.stopPolling();
        }
        return;
      }

      this.pollInFlight = true;
      try {
        // Keep progress driven by submission-status percentage when available.
        const submissionStatus = await this.loadSubmissionStatus();
        if (submissionStatus === null) {
          await this.loadUpstreamStatus();
        }
      } finally {
        this.pollInFlight = false;
      }
    };

    void pollStatus();
    this.pollHandle = setInterval(() => {
      void pollStatus();
    }, this.pollIntervalMs);
  }

  private stopPolling(): void {
    if (this.pollHandle) {
      clearInterval(this.pollHandle);
      this.pollHandle = null;
    }
  }

  private normalizeUpstreamRecords(payload: any): any[] {
    if (Array.isArray(payload)) {
      return payload.filter(record => record != null);
    }

    if (payload && Array.isArray(payload.value)) {
      return payload.value.filter((record: any) => record != null);
    }

    if (payload && typeof payload === 'object') {
      return [payload];
    }

    return [];
  }

  private mapSubmissionProgress(status: string): number {
    const normalized = status.trim().toLowerCase();
    if (['queued', 'pending', 'draft'].includes(normalized)) return 5;
    if (normalized === 'submitting') return 10;
    if (normalized === 'submitted') return 20;
    if (['processing', 'inprogress'].includes(normalized)) return 40;
    if (this.isCompletedStatus(normalized, 0)) return 100;
    if (this.isFailureStatus(normalized)) return this.progress;
    return this.progress;
  }

  private isCompletedStatus(status: string, percent: number): boolean {
    const normalized = status.trim().toLowerCase();
    return percent >= 100 || ['finished', 'done', 'completed', 'success', 'successful', 'succeeded'].includes(normalized);
  }

  private isFailureStatus(status: string): boolean {
    return ['failed', 'submissionfailed', 'error'].includes(status.trim().toLowerCase());
  }

  private t(key: string, fallback: string): string {
    const value = this.localizationService.instant(key);
    return value && value !== key ? value : fallback;
  }
}
