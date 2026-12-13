import { Component, ElementRef, OnDestroy, OnInit, ViewChild, AfterViewInit } from '@angular/core';
import { FormBuilder, FormGroup, Validators } from '@angular/forms';
import { LocalizationService } from '@abp/ng.core';
import { Router } from '@angular/router';
import { environment } from '../../environments/environment';
import { Tooltip as BootstrapTooltip } from 'bootstrap';
import { ApiErrorLocalizationService } from '../shared/api-error-localization.service';

@Component({
  selector: 'app-transcribe',
  templateUrl: './transcribe.component.html',
  styleUrls: ['./transcribe.component.scss'],
})
export class TranscribeComponent implements OnInit, AfterViewInit, OnDestroy {
  @ViewChild('livePreview') livePreviewRef!: ElementRef<HTMLVideoElement>;
  @ViewChild('recordedPlayback') recordedPlaybackRef!: ElementRef<HTMLVideoElement>;

  transcribeForm: FormGroup;
  formatOptions = [
    { value: 'mp4', label: 'MP4' },
    { value: 'mp3', label: 'MP3' },
    { value: 'webm', label: 'WEBM' },
    { value: 'ogg', label: 'OGG' },
    { value: 'mov', label: 'MOV' },
  ];

  isRecording = false;
  isPaused = false;
  isTranscribing = false;
  availableCameras: MediaDeviceInfo[] = [];
  selectedCameraId: string | null = null;
  recordedVideoUrl: string | null = null;
  recordingError: string | null = null;
  recordingInfo: string | null = null;
  saveStatus: string | null = null;
  transcribeStatus: string | null = null;
  stepOneStatus: string | null = null;
  transcriptionPercent = 0;
  transcriptionId: string | null = null;
  transcriptionReferenceId: string | null = null;
  transcriptionResultLinks: { [key: string]: string } | null = null;
  isTranscriptionCompleted = false;
  transcriptionStage: 'queued' | 'submitting' | 'submitted' | 'processing' | 'completed' | 'failed' | null = null;
  currentStep = 1;
  isSavingStepOne = false;
  isStepOneSaved = false;

  private mediaRecorder: MediaRecorder | null = null;
  private recordedChunks: Blob[] = [];
  private videoStream: MediaStream | null = null;
  private objectUrl: string | null = null;
  private recordedBlob: Blob | null = null;
  private recordedExtension = 'webm';
  private activeMimeType = 'video/webm';
  private statusPollingHandle: ReturnType<typeof setInterval> | null = null;
  private isStatusPollRequestInFlight = false;
  private tooltipInstances: Array<{ hide: () => void; dispose: () => void }> = [];

  // Configure where server-side saving should happen.
  // 1) Update saveEndpoint to your API route.
  // 2) Update saveDirectoryHint to the target folder used by your backend.
  private readonly saveEndpoint = `${environment.apis.default.url}/api/workflow/transcription/save-recording`;
  private readonly saveTranscriptionInfoEndpoint = `${environment.apis.default.url}/api/workflow/transcription/save-info`;
  private readonly transcribeSubmitEndpoint = `${environment.apis.default.url}/api/workflow/transcription/submit-to-wipo`;
  private readonly transcribeSubmissionStatusEndpoint = `${environment.apis.default.url}/api/workflow/transcription/submission-status`;
  private readonly transcribeStatusEndpoint = `${environment.apis.default.url}/api/workflow/transcription/transcription-status`;
  private readonly downloadResultEndpoint = `${environment.apis.default.url}/api/workflow/transcription/download-result`;
  private readonly saveDirectoryHint = 'D:/RecordedVideos';
  private readonly transcriptionDraftStorageKey = 'workflow.transcription.draft';
  private readonly maxConsecutiveStatusPollErrors = 3;
  private readonly statusPollingIntervalMs = 12000;
  private readonly supportedLanguageCodes = ['en', 'fr', 'pt', 'xx'];
  private readonly uuidPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[1-5][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/i;

  constructor(
    private fb: FormBuilder,
    private router: Router,
    private localizationService: LocalizationService,
    private apiErrorLocalization: ApiErrorLocalizationService
  ) {
    this.transcribeForm = this.fb.group({
      Title: ['', Validators.required],
      Description: ['', Validators.required],
      DocumentSetUrl: [''],
      EventDate: [new Date().toISOString().split('T')[0], Validators.required],
      ThumbNailImage: [''],
      TranscriptionMode: ['upload', Validators.required],
      Language: ['en', Validators.required],
      OutputFormat: ['mp4', Validators.required],
      VideoFile: [null],
    });
  }

  get selectedMode(): string {
    return this.transcribeForm.get('TranscriptionMode')?.value ?? 'upload';
  }

  ngOnInit(): void {
    if (!this.restoreStepOneDraft()) {
      this.transcriptionReferenceId = this.generateUuid();
      this.persistStepOneDraft();
    }
    void this.loadCameraDevices();

    const stepOneFields = ['Title', 'Description', 'EventDate', 'Language', 'TranscriptionMode'];
    stepOneFields.forEach(fieldName => {
      this.transcribeForm.get(fieldName)?.valueChanges.subscribe(() => {
        this.persistStepOneDraft();

        if (this.isStepOneSaved) {
          this.isStepOneSaved = false;
          this.stepOneStatus = this.t(
            'Administration::Transcription:StepOneChanged',
            'Transcription information changed. Please save again to continue.'
          );
        }
      });
    });
  }

  ngAfterViewInit(): void {
    this.initializeTooltips();
  }

  private initializeTooltips(): void {
    const tooltipTriggerList = Array.from(document.querySelectorAll<HTMLElement>('[data-bs-toggle="tooltip"]'));

    this.tooltipInstances = tooltipTriggerList
      .filter(el => !!el && (el.getAttribute('data-bs-title') !== null || el.getAttribute('title') !== null))
      .map(el => {
        try {
          return BootstrapTooltip.getOrCreateInstance(el) as { hide: () => void; dispose: () => void };
        } catch {
          return null;
        }
      })
      .filter((tooltip): tooltip is { hide: () => void; dispose: () => void } => tooltip !== null);
  }

  private disposeTooltips(): void {
    this.tooltipInstances.forEach(t => {
      try {
        // Calling hide() before dispose() can trigger async listeners after _activeTrigger is nulled.
        t.dispose();
      } catch { /* already removed */ }
    });
    this.tooltipInstances = [];
  }

  ngOnDestroy(): void {
    this.disposeTooltips();
    this.stopStatusPolling();
    this.isStatusPollRequestInFlight = false;
    this.stopStream();
    if (this.objectUrl) {
      URL.revokeObjectURL(this.objectUrl);
    }
  }

  onVideoFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files && input.files.length > 0 ? input.files[0] : null;
    this.transcribeForm.get('VideoFile')?.setValue(file);

    this.stopStatusPolling();
    this.isStatusPollRequestInFlight = false;
    this.isTranscribing = false;
    this.isTranscriptionCompleted = false;
    this.transcriptionStage = null;
    this.transcribeStatus = null;
    this.transcriptionPercent = 0;
    this.transcriptionResultLinks = null;

    if (!this.transcriptionReferenceId) {
      this.transcriptionReferenceId = this.generateUuid();
    }

    this.persistStepOneDraft();
  }

  async loadCameraDevices(): Promise<void> {
    try {
      // Request permission first so labels are populated
      await navigator.mediaDevices.getUserMedia({ video: true, audio: true }).then(s => s.getTracks().forEach(t => t.stop()));
      const devices = await navigator.mediaDevices.enumerateDevices();
      this.availableCameras = devices.filter(d => d.kind === 'videoinput');
      if (this.availableCameras.length > 0 && !this.selectedCameraId) {
        this.selectedCameraId = this.availableCameras[0].deviceId;
      }
    } catch {
      // Permissions not yet granted; cameras will be populated when recording starts
    }
  }

  async startRecording(): Promise<void> {
    this.recordingError = null;
    this.recordingInfo = null;
    this.saveStatus = null;
    this.recordedVideoUrl = null;
    this.recordedChunks = [];
    this.recordedBlob = null;
    this.isPaused = false;
    this.transcribeForm.get('VideoFile')?.setValue(null);

    try {
      const videoConstraint: MediaTrackConstraints | boolean = this.selectedCameraId
        ? { deviceId: { exact: this.selectedCameraId } }
        : true;
      this.videoStream = await navigator.mediaDevices.getUserMedia({ video: videoConstraint, audio: true });

      // Refresh device list now that permission is granted
      if (this.availableCameras.length === 0) {
        await this.loadCameraDevices();
      }
    } catch {
      this.recordingError = this.t(
        'Administration::Transcription:CameraAccessDenied',
        'Camera or microphone access was denied.'
      );
      return;
    }

    // Show live preview
    const liveEl = this.livePreviewRef?.nativeElement;
    if (liveEl) {
      liveEl.srcObject = this.videoStream;
      liveEl.muted = true;
      liveEl.play();
    }

    const requestedFormat = this.transcribeForm.get('OutputFormat')?.value ?? 'mp4';
    const resolved = this.resolveRecordingProfile(requestedFormat);
    this.activeMimeType = resolved.mimeType;
    this.recordedExtension = resolved.extension;
    if (resolved.fallbackMessage) {
      this.recordingInfo = resolved.fallbackMessage;
    }

    this.mediaRecorder = new MediaRecorder(this.videoStream, { mimeType: this.activeMimeType });

    this.mediaRecorder.ondataavailable = (event: BlobEvent) => {
      if (event.data.size > 0) {
        this.recordedChunks.push(event.data);
      }
    };

    this.mediaRecorder.onstop = () => {
      const blob = new Blob(this.recordedChunks, { type: this.activeMimeType });
      if (this.objectUrl) {
        URL.revokeObjectURL(this.objectUrl);
      }
      this.objectUrl = URL.createObjectURL(blob);
      this.recordedVideoUrl = this.objectUrl;
      this.recordedBlob = blob;
      this.transcribeForm.get('VideoFile')?.setValue(blob);
      this.stopStream();
    };

    this.mediaRecorder.start(100);
    this.isRecording = true;
  }

  stopRecording(): void {
    if (this.mediaRecorder && this.isRecording) {
      this.mediaRecorder.stop();
      this.isRecording = false;
      this.isPaused = false;
    }
  }

  pauseRecording(): void {
    if (this.mediaRecorder && this.mediaRecorder.state === 'recording' && !this.isPaused) {
      this.mediaRecorder.pause();
      this.isPaused = true;
    }
  }

  resumeRecording(): void {
    if (this.mediaRecorder && this.mediaRecorder.state === 'paused' && this.isPaused) {
      this.mediaRecorder.resume();
      this.isPaused = false;
    }
  }

  saveRecording(): void {
    if (!this.recordedBlob) {
      return;
    }

    this.saveStatus = this.t('Administration::Transcription:SavingRecording', 'Saving recording to server...');
    const filename = `recording-${new Date().toISOString().replace(/[:.]/g, '-')}.${this.recordedExtension}`;
    const formData = new FormData();
    formData.append('file', this.recordedBlob, filename);
    formData.append('directoryHint', this.saveDirectoryHint);
    formData.append('format', this.recordedExtension);

    fetch(this.saveEndpoint, {
      method: 'POST',
      body: formData,
    })
      .then(async response => {
        if (!response.ok) {
          const friendlyError = await this.apiErrorLocalization.showFriendlyErrorPopupFromResponse(
            response,
            'Administration::Transcription:ApiError:SaveFailed',
            'Unable to save recording at this time.'
          );
          const handledError = new Error(friendlyError.message) as Error & { popupShown?: boolean };
          handledError.popupShown = true;
          throw handledError;
        }
        this.saveStatus = this.t(
          'Administration::Transcription:SavedOnServer',
          `Saved on server (${this.saveDirectoryHint})`
        );
      })
      .catch((error: unknown) => {
        const isHandledError = error instanceof Error && (error as Error & { popupShown?: boolean }).popupShown;
        const fallbackMessage = isHandledError
          ? 'Unable to save recording at this time.'
          : this.apiErrorLocalization.showFriendlyErrorPopupFromNetwork(
              'Administration::Transcription:ApiError:SaveFailed',
              'Unable to save recording at this time.'
            ).message;
        const message = error instanceof Error && error.message ? error.message : fallbackMessage;
        this.saveStatus = `${this.t('Administration::Transcription:SaveFailedLabel', 'Save failed')}: ${message}`;
      });
  }

  async transcribeVideo(): Promise<void> {
    const videoData = this.transcribeForm.get('VideoFile')?.value as Blob | File | null;
    if (!videoData) {
      this.transcribeStatus = this.t(
        'Administration::Transcription:SelectVideoFirst',
        'Please select or record a video first.'
      );
      return;
    }

    this.stopStatusPolling();
    this.isTranscribing = true;
    this.isTranscriptionCompleted = false;
    this.transcriptionStage = 'queued';
    this.transcriptionPercent = 0;
    this.transcriptionResultLinks = null;

    const sourceReferenceId = this.resolveSourceReferenceId(this.transcriptionReferenceId);
    this.transcriptionReferenceId = sourceReferenceId;
    this.persistStepOneDraft();

    const selectedLanguage = this.transcribeForm.get('Language')?.value;
    const language = this.normalizeLanguageCode(selectedLanguage);
    if (typeof selectedLanguage === 'string' && selectedLanguage.trim().toLowerCase() !== language) {
      this.transcribeStatus = this.t(
        'Administration::Transcription:LanguageFallback',
        'Selected language is not currently supported by the status service. Continuing with English.'
      );
    }
    this.transcribeForm.patchValue({ Language: language }, { emitEvent: false });
    const inputFormat = this.getInputFormat(videoData);
    const fileName = `transcribe-${sourceReferenceId}.${inputFormat}`;

    const formData = new FormData();
    formData.append('file', videoData, fileName);
    if (this.transcriptionId) {
      formData.append('transcriptionId', this.transcriptionId);
    }
    formData.append('title', this.transcribeForm.get('Title')?.value ?? 'Untitled Transcription');
    formData.append('description', this.transcribeForm.get('Description')?.value ?? '');
    const eventDate = this.transcribeForm.get('EventDate')?.value;
    formData.append('dateOfTranscription', eventDate);
    formData.append('eventDate', eventDate);
    formData.append('thumbNailImage', this.transcribeForm.get('ThumbNailImage')?.value ?? '');
    formData.append('inputSource', this.selectedMode === 'record' ? 'Recording' : 'Upload');
    formData.append('sourceReferenceId', sourceReferenceId);
    formData.append('language', language);
    formData.append('inputFormat', inputFormat);

    this.transcribeStatus = this.t(
      'Administration::Transcription:SubmittingVideo',
      'Submitting video to transcription service...'
    );

    try {
      const response = await fetch(this.transcribeSubmitEndpoint, {
        method: 'POST',
        body: formData,
      });

      if (!response.ok) {
        const friendlyError = await this.apiErrorLocalization.showFriendlyErrorPopupFromResponse(
          response,
          'Administration::Transcription:ApiError:SubmitFailed',
          'Unable to submit media for transcription right now.'
        );
        const handledError = new Error(friendlyError.message) as Error & { popupShown?: boolean };
        handledError.popupShown = true;
        throw handledError;
      }

      const payload = await response.json();
      if (payload?.transcriptionId) {
        this.transcriptionId = String(payload.transcriptionId);
      }

      const responseSourceReferenceId =
        typeof payload?.sourceReferenceId === 'string' ? payload.sourceReferenceId : sourceReferenceId;
      this.transcriptionReferenceId = this.resolveSourceReferenceId(responseSourceReferenceId);
      this.persistStepOneDraft();

      this.transcribeStatus = this.t(
        'Administration::Transcription:SubmittedWaiting',
        'Submission queued. Waiting for background upload to start...'
      );
      this.beginStatusPolling(this.transcriptionReferenceId, language);
    } catch (error: unknown) {
      const recovered = await this.tryRecoverAfterSubmitNetworkError(sourceReferenceId, language);
      if (recovered) {
        return;
      }

      this.isTranscribing = false;
      const isHandledError = error instanceof Error && (error as Error & { popupShown?: boolean }).popupShown;
      const fallbackMessage = isHandledError
        ? 'Unable to submit media for transcription right now.'
        : this.apiErrorLocalization.showFriendlyErrorPopupFromNetwork(
            'Administration::Transcription:ApiError:SubmitFailed',
            'Unable to submit media for transcription right now.'
          ).message;
      const message = error instanceof Error && error.message ? error.message : fallbackMessage;
      this.transcribeStatus = `${this.t('Administration::Transcription:SubmitFailedLabel', 'Submit failed')}: ${message}`;
    }
  }

  private async tryRecoverAfterSubmitNetworkError(sourceReferenceId: string, language: string): Promise<boolean> {
    try {
      const url = `${this.transcribeSubmissionStatusEndpoint}?sourceReferenceId=${encodeURIComponent(sourceReferenceId)}`;
      const response = await fetch(url);
      if (!response.ok) {
        return false;
      }

      const payload = await response.json();
      if (payload?.transcriptionId) {
        this.transcriptionId = String(payload.transcriptionId);
      }

      const queueStatus = String(payload?.status ?? 'queued').toLowerCase();
      this.updateTranscriptionStageFromStatus(queueStatus, false);
      this.transcriptionPercent = Math.max(this.transcriptionPercent, this.mapQueueStatusToProgress(queueStatus));
      this.transcribeStatus = this.t(
        'Administration::Transcription:SubmittedWaiting',
        'Submission queued. Waiting for background upload to start...'
      );

      this.beginStatusPolling(sourceReferenceId, language);
      return true;
    } catch {
      return false;
    }
  }

  private beginStatusPolling(sourceReferenceId: string, language: string): void {
    this.stopStatusPolling();
    this.isStatusPollRequestInFlight = false;
    const normalizedLanguage = this.normalizeLanguageCode(language);
    let consecutivePollErrors = 0;
    let shouldPollUpstreamStatus = false;

    const poll = async () => {
      if (!shouldPollUpstreamStatus) {
        const submissionState = await this.pollQueuedSubmissionStatus(sourceReferenceId, normalizedLanguage);
        if (submissionState === 'failed') {
          this.stopStatusPolling();
          this.isTranscribing = false;
          this.isTranscriptionCompleted = false;
          return;
        }

        if (submissionState === 'completed') {
          this.stopStatusPolling();
          this.isTranscribing = false;
          this.isTranscriptionCompleted = true;
          return;
        }

        if (submissionState === 'waiting') {
          return;
        }

        shouldPollUpstreamStatus = true;
      }

      const url = `${this.transcribeStatusEndpoint}?sourceReferenceId=${encodeURIComponent(sourceReferenceId)}&language=${encodeURIComponent(normalizedLanguage)}`;

      try {
        const response = await fetch(url);
        if (!response.ok) {
          if (response.status === 404 || response.status === 408 || response.status === 429) {
            this.transcribeStatus = this.t(
              'Administration::Transcription:NoStatusYet',
              'Submission completed. Waiting for upstream transcription progress...'
            );
            this.transcriptionPercent = Math.max(this.transcriptionPercent, 30);
            return;
          }

          const errorMessage = await this.extractPollingErrorMessage(
            response,
            'Unable to check transcription status right now.'
          );
          const handledError = new Error(errorMessage) as Error & { statusCode?: number };
          handledError.statusCode = response.status;
          throw handledError;
        }

        const payload = await response.json();
        consecutivePollErrors = 0;
        const first = Array.isArray(payload) && payload.length > 0 ? payload[0] : null;
        if (!first) {
          this.transcribeStatus = this.t(
            'Administration::Transcription:NoStatusYet',
            'Submission completed. Waiting for upstream transcription progress...'
          );
          this.transcriptionPercent = Math.max(this.transcriptionPercent, 30);
          return;
        }

        const status = String(first.status ?? 'unknown').toLowerCase();
        this.updateTranscriptionStageFromStatus(status, true);
        const percent = Number(first.percent ?? first.percentage ?? first.progress ?? 0);
        this.transcriptionPercent = Number.isFinite(percent)
          ? Math.max(0, Math.min(100, percent))
          : 0;
        this.transcribeStatus = `${this.t('Administration::Transcription:StatusLabel', 'Status')}: ${status} (${this.transcriptionPercent}%)`;

        if (first.transcript_results) {
          const resultLinks = this.buildResultDownloadLinks(
            first.transcript_results as { [key: string]: string },
            sourceReferenceId,
            normalizedLanguage
          );
          this.transcriptionResultLinks = Object.keys(resultLinks).length > 0 ? resultLinks : null;
        }

        if (this.isCompletionStatus(status, this.transcriptionPercent)) {
          this.isTranscribing = false;
          this.isTranscriptionCompleted = true;
          this.transcriptionStage = 'completed';
          this.stopStatusPolling();
          this.transcribeStatus = this.t(
            'Administration::Transcription:CompletedWithPercent',
            `Transcription completed (${this.transcriptionPercent}%).`
          );
        }

        if (this.isFailureStatus(status)) {
          this.isTranscribing = false;
          this.isTranscriptionCompleted = false;
          this.transcriptionStage = 'failed';
          this.stopStatusPolling();
          this.transcribeStatus = this.t(
            'Administration::Transcription:RemoteServiceFailed',
            'Transcription failed on remote service.'
          );
        }
      } catch (error: unknown) {
        const statusCode =
          error instanceof Error
            ? (error as Error & { statusCode?: number }).statusCode
            : undefined;

        if (typeof statusCode === 'number' && statusCode >= 500) {
          this.stopStatusPolling();
          this.isTranscribing = false;
          this.isTranscriptionCompleted = false;
          this.transcriptionStage = 'failed';
        }

        consecutivePollErrors += 1;
        if (consecutivePollErrors >= this.maxConsecutiveStatusPollErrors) {
          this.stopStatusPolling();
          this.isTranscribing = false;
          this.isTranscriptionCompleted = false;
          this.transcriptionStage = 'failed';
        }

        const message = error instanceof Error && error.message
          ? error.message
          : 'Unable to check transcription status right now.';
        this.transcribeStatus = `${this.t('Administration::Transcription:StatusPollError', 'Status poll error')}: ${message}`;
      }
    };

    void poll();
    this.statusPollingHandle = setInterval(() => {
      if (!this.isTranscribing) {
        this.stopStatusPolling();
        return;
      }

      if (this.isStatusPollRequestInFlight) {
        return;
      }

      this.isStatusPollRequestInFlight = true;
      void poll().finally(() => {
        this.isStatusPollRequestInFlight = false;
      });
    }, this.statusPollingIntervalMs);
  }

  private async pollQueuedSubmissionStatus(
    sourceReferenceId: string,
    language: string
  ): Promise<'waiting' | 'ready-for-upstream' | 'completed' | 'failed'> {
    const url = `${this.transcribeSubmissionStatusEndpoint}?sourceReferenceId=${encodeURIComponent(sourceReferenceId)}`;
    const response = await fetch(url);

    if (!response.ok) {
      if (response.status === 404) {
        this.transcribeStatus = this.t(
          'Administration::Transcription:SubmittedWaiting',
          'Submission queued. Waiting for background upload to start...'
        );
        this.transcriptionPercent = Math.max(this.transcriptionPercent, 5);
        return 'waiting';
      }

      if (response.status === 408 || response.status === 429 || response.status === 503 || response.status === 504) {
        this.transcribeStatus = this.t(
          'Administration::Transcription:SubmittedWaiting',
          'Submission queued. Waiting for background upload to start...'
        );
        this.transcriptionPercent = Math.max(this.transcriptionPercent, 5);
        return 'waiting';
      }

      const errorMessage = await this.extractPollingErrorMessage(
        response,
        'Unable to check transcription status right now.'
      );
      const handledError = new Error(errorMessage) as Error & { statusCode?: number };
      handledError.statusCode = response.status;
      throw handledError;
    }

    const payload = await response.json();
    if (payload?.transcriptionId) {
      this.transcriptionId = String(payload.transcriptionId);
    }

    const queueStatus = String(payload?.status ?? 'queued').toLowerCase();
    const queuePercentRaw = Number(payload?.percentage ?? payload?.percent ?? payload?.progress);
    const queuePercent = Number.isFinite(queuePercentRaw)
      ? Math.max(0, Math.min(100, queuePercentRaw))
      : this.mapQueueStatusToProgress(queueStatus);
    this.updateTranscriptionStageFromStatus(queueStatus, false);
    this.transcriptionPercent = Math.max(this.transcriptionPercent, queuePercent);
    this.transcribeStatus = `${this.t('Administration::Transcription:StatusLabel', 'Status')}: ${queueStatus} (${this.transcriptionPercent}%)`;

    const linkJson = typeof payload?.linkJson === 'string' ? payload.linkJson : '';
    const linkSrt = typeof payload?.linkSrt === 'string' ? payload.linkSrt : '';
    const linkHtml = typeof payload?.linkHtml === 'string' ? payload.linkHtml : '';
    const linkTxt = typeof payload?.linkTxt === 'string' ? payload.linkTxt : '';
    const linkDocx = typeof payload?.linkDocx === 'string' ? payload.linkDocx : '';
    const linkVerbatimDocx = typeof payload?.linkVerbatimDocx === 'string' ? payload.linkVerbatimDocx : '';

    const resultLinks = this.buildResultDownloadLinks(
      {
        link_json: linkJson,
        link_srt: linkSrt,
        link_html: linkHtml,
        link_txt: linkTxt,
        link_docx: linkDocx,
        link_verbatimdocx: linkVerbatimDocx,
      },
      sourceReferenceId,
      language
    );
    this.transcriptionResultLinks = Object.keys(resultLinks).length > 0 ? resultLinks : null;

    if (this.isFailureStatus(queueStatus)) {
      this.transcriptionStage = 'failed';
      this.transcribeStatus = this.t(
        'Administration::Transcription:RemoteServiceFailed',
        'Transcription failed on remote service.'
      );
      return 'failed';
    }

    if (this.isCompletionStatus(queueStatus, this.transcriptionPercent)) {
      this.isTranscriptionCompleted = true;
      this.transcriptionStage = 'completed';
      this.transcriptionPercent = 100;
      this.transcribeStatus = this.t(
        'Administration::Transcription:CompletedWithPercent',
        `Transcription completed (${this.transcriptionPercent}%).`
      );
      return 'completed';
    }

    if (this.isSubmissionReadyForUpstreamPolling(queueStatus)) {
      return 'ready-for-upstream';
    }

    return 'waiting';
  }

  private stopStatusPolling(): void {
    if (this.statusPollingHandle) {
      clearInterval(this.statusPollingHandle);
      this.statusPollingHandle = null;
    }

    this.isStatusPollRequestInFlight = false;
  }

  private resetTranscriptionState(): void {
    this.stopStatusPolling();
    this.isStatusPollRequestInFlight = false;
    this.isTranscribing = false;
    this.isTranscriptionCompleted = false;
    this.transcriptionStage = null;
    this.transcribeStatus = null;
    this.transcriptionPercent = 0;
    this.transcriptionId = null;
    this.transcriptionReferenceId = null;
    this.transcriptionResultLinks = null;
  }

  private getInputFormat(videoData: Blob | File): string {
    const mode = this.selectedMode;
    if (mode === 'record') {
      return this.recordedExtension;
    }

    const file = videoData as File;
    const dotIndex = file.name.lastIndexOf('.');
    if (dotIndex > -1 && dotIndex < file.name.length - 1) {
      return file.name.substring(dotIndex + 1).toLowerCase();
    }

    return 'mp4';
  }

  downloadRecording(): void {
    if (!this.objectUrl) {
      return;
    }

    const a = document.createElement('a');
    a.href = this.objectUrl;
    a.download = `recording-${new Date().toISOString().replace(/[:.]/g, '-')}.${this.recordedExtension}`;
    a.click();
  }

  private resolveRecordingProfile(requestedFormat: string): {
    mimeType: string;
    extension: string;
    fallbackMessage: string | null;
  } {
    const candidatesByFormat: Record<string, { mimeType: string; extension: string }[]> = {
      mp4: [
        { mimeType: 'video/mp4;codecs=h264,aac', extension: 'mp4' },
        { mimeType: 'video/mp4', extension: 'mp4' },
      ],
      mp3: [
        { mimeType: 'audio/mpeg', extension: 'mp3' },
        { mimeType: 'audio/mp3', extension: 'mp3' },
      ],
      webm: [
        { mimeType: 'video/webm;codecs=vp9,opus', extension: 'webm' },
        { mimeType: 'video/webm;codecs=vp8,opus', extension: 'webm' },
        { mimeType: 'video/webm', extension: 'webm' },
      ],
      ogg: [
        { mimeType: 'video/ogg;codecs=theora,opus', extension: 'ogg' },
        { mimeType: 'video/ogg', extension: 'ogg' },
      ],
      mov: [{ mimeType: 'video/quicktime', extension: 'mov' }],
    };

    const requestedCandidates = candidatesByFormat[requestedFormat] ?? candidatesByFormat['webm'];
    for (const candidate of requestedCandidates) {
      if (MediaRecorder.isTypeSupported(candidate.mimeType)) {
        return { mimeType: candidate.mimeType, extension: candidate.extension, fallbackMessage: null };
      }
    }

    const fallbackCandidates = candidatesByFormat['webm'];
    for (const candidate of fallbackCandidates) {
      if (MediaRecorder.isTypeSupported(candidate.mimeType)) {
        return {
          mimeType: candidate.mimeType,
          extension: candidate.extension,
          fallbackMessage: this.t(
            'Administration::Transcription:FormatNotSupportedUsing',
            `${requestedFormat.toUpperCase()} is not supported by this browser. Using ${candidate.extension.toUpperCase()} instead.`
          ),
        };
      }
    }

    return {
      mimeType: 'video/webm',
      extension: 'webm',
      fallbackMessage: this.t(
        'Administration::Transcription:FormatNotSupportedFallback',
        `${requestedFormat.toUpperCase()} is not supported by this browser. Using WEBM instead.`
      ),
    };
  }

  private stopStream(): void {
    this.videoStream?.getTracks().forEach(t => t.stop());
    this.videoStream = null;
    const liveEl = this.livePreviewRef?.nativeElement;
    if (liveEl) {
      liveEl.srcObject = null;
    }
  }

  onSubmit(): void {
    if (this.currentStep === 1) {
      void this.saveTranscriptionInfoAndContinue();
      return;
    }

    this.transcribeForm.markAllAsTouched();

    if (this.transcribeForm.invalid) {
      return;
    }

    const value = this.transcribeForm.value;
    console.log('Transcribe submitted:', value);
  }

  async saveTranscriptionInfoAndContinue(): Promise<void> {
    if (this.isStepOneSaved) {
      this.currentStep = 2;
      return;
    }

    this.markStepOneTouched();

    if (!this.isStepOneValid) {
      this.stepOneStatus = this.t(
        'Administration::Transcription:StepOneInvalid',
        'Please complete all required transcription information before continuing.'
      );
      return;
    }

    this.isSavingStepOne = true;
    this.stepOneStatus = this.t(
      'Administration::Transcription:StepOneSaving',
      'Saving transcription information...'
    );

    const payload = {
      transcriptionId: this.transcriptionId,
      sourceReferenceId: this.transcriptionReferenceId,
      title: this.transcribeForm.get('Title')?.value,
      description: this.transcribeForm.get('Description')?.value,
      eventDate: this.transcribeForm.get('EventDate')?.value,
      dateOfTranscription: this.transcribeForm.get('EventDate')?.value,
      language: this.normalizeLanguageCode(this.transcribeForm.get('Language')?.value),
      transcriptionMode: this.transcribeForm.get('TranscriptionMode')?.value,
      documentSetUrl: this.transcribeForm.get('DocumentSetUrl')?.value ?? '',
      thumbNailImage: this.transcribeForm.get('ThumbNailImage')?.value ?? '',
    };

    try {
      const response = await fetch(this.saveTranscriptionInfoEndpoint, {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
        },
        body: JSON.stringify(payload),
      });

      if (!response.ok) {
        const friendlyError = await this.apiErrorLocalization.showFriendlyErrorPopupFromResponse(
          response,
          'Administration::Transcription:ApiError:SaveInfoFailed',
          'Unable to save transcription information right now.'
        );
        const handledError = new Error(friendlyError.message) as Error & { popupShown?: boolean };
        handledError.popupShown = true;
        throw handledError;
      }

      const responsePayload = await response.json();
      if (responsePayload?.transcriptionId) {
        this.transcriptionId = String(responsePayload.transcriptionId);
      }

      this.persistStepOneDraft(payload, true);
      this.stepOneStatus = this.t(
        'Administration::Transcription:StepOneSaved',
        'Transcription information saved. Continue with media upload or recording.'
      );
      this.isStepOneSaved = true;
      this.currentStep = 2;
    } catch (error: unknown) {
      // Keep users moving by saving a local draft if API save is unavailable.
      this.persistStepOneDraft(payload, true);
      const isHandledError = error instanceof Error && (error as Error & { popupShown?: boolean }).popupShown;
      const fallbackMessage = isHandledError
        ? 'Server save unavailable. Draft saved locally and moved to step 2.'
        : this.apiErrorLocalization.showFriendlyErrorPopupFromNetwork(
            'Administration::Transcription:ApiError:SaveInfoFallback',
            'Server save unavailable. Draft saved locally and moved to step 2.'
          ).message;
      const message = error instanceof Error && error.message ? error.message : fallbackMessage;
      this.stepOneStatus = this.t(
        'Administration::Transcription:StepOneSavedLocal',
        `Server save unavailable (${message}). Draft saved locally and moved to step 2.`
      );
      this.isStepOneSaved = true;
      this.currentStep = 2;
    } finally {
      this.isSavingStepOne = false;
    }
  }

  goToStep(step: number): void {
    if (step === 1) {
      this.currentStep = 1;
      return;
    }

    if (step === 2 && this.isStepOneValid) {
      this.currentStep = 2;
    }
  }

  goToPaymentPage(): void {
    void this.router.navigate(['/transcription/transcriber-payment'], {
      state: {
        transcriptionId: this.transcriptionId,
        transcriptionReferenceId: this.transcriptionReferenceId,
        title: this.transcribeForm.get('Title')?.value,
      },
    });
  }

  get canViewTranscription(): boolean {
    return this.transcriptionPercent >= 100 && !this.isFailureStatus((this.transcriptionStage ?? '').toLowerCase()) && (!!this.transcriptionId || !!this.transcriptionReferenceId);
  }

  get viewTranscriptionButtonClass(): string {
    return this.canViewTranscription ? 'btn-success' : 'btn-outline-success disabled';
  }

  get isStepOneValid(): boolean {
    return (
      !!this.transcribeForm.get('Title')?.valid &&
      !!this.transcribeForm.get('Description')?.valid &&
      !!this.transcribeForm.get('EventDate')?.valid &&
      !!this.transcribeForm.get('Language')?.valid
    );
  }

  private markStepOneTouched(): void {
    this.transcribeForm.get('Title')?.markAsTouched();
    this.transcribeForm.get('Description')?.markAsTouched();
    this.transcribeForm.get('EventDate')?.markAsTouched();
    this.transcribeForm.get('Language')?.markAsTouched();
  }

  private persistStepOneDraft(payload?: any, isSaved?: boolean): void {
    const draft = {
      transcriptionId: this.transcriptionId,
      sourceReferenceId: this.transcriptionReferenceId,
      title: this.transcribeForm.get('Title')?.value,
      description: this.transcribeForm.get('Description')?.value,
      eventDate: this.transcribeForm.get('EventDate')?.value,
      dateOfTranscription: this.transcribeForm.get('EventDate')?.value,
      language: this.normalizeLanguageCode(this.transcribeForm.get('Language')?.value),
      transcriptionMode: this.transcribeForm.get('TranscriptionMode')?.value,
      documentSetUrl: this.transcribeForm.get('DocumentSetUrl')?.value ?? '',
      thumbNailImage: this.transcribeForm.get('ThumbNailImage')?.value ?? '',
      isSaved: isSaved ?? this.isStepOneSaved,
      ...payload,
    };

    sessionStorage.setItem(this.transcriptionDraftStorageKey, JSON.stringify(draft));
  }

  private restoreStepOneDraft(): boolean {
    const raw = sessionStorage.getItem(this.transcriptionDraftStorageKey);
    if (!raw) {
      return false;
    }

    try {
      const draft = JSON.parse(raw);
      this.transcribeForm.patchValue({
        Title: draft?.title ?? '',
        Description: draft?.description ?? '',
        EventDate: draft?.eventDate ?? draft?.dateOfTranscription ?? this.transcribeForm.get('EventDate')?.value,
        Language: this.normalizeLanguageCode(draft?.language ?? 'en'),
        TranscriptionMode: draft?.transcriptionMode ?? 'upload',
        DocumentSetUrl: draft?.documentSetUrl ?? '',
        ThumbNailImage: draft?.thumbNailImage ?? '',
      });

      this.transcriptionId = draft?.transcriptionId ?? null;
      this.transcriptionReferenceId = this.resolveSourceReferenceId(
        typeof draft?.sourceReferenceId === 'string' ? draft.sourceReferenceId : null
      );
      draft.sourceReferenceId = this.transcriptionReferenceId;
      this.isStepOneSaved = !!draft?.isSaved;
      sessionStorage.setItem(this.transcriptionDraftStorageKey, JSON.stringify(draft));
      return true;
    } catch {
      sessionStorage.removeItem(this.transcriptionDraftStorageKey);
      return false;
    }
  }

  private resolveSourceReferenceId(candidate: string | null | undefined): string {
    const normalized = (candidate ?? '').trim();
    if (this.isUuid(normalized)) {
      return normalized;
    }

    return this.generateUuid();
  }

  private isUuid(value: string): boolean {
    return this.uuidPattern.test(value);
  }

  private generateUuid(): string {
    const cryptoApi = window.crypto;
    if (typeof cryptoApi?.randomUUID === 'function') {
      return cryptoApi.randomUUID();
    }

    const bytes = new Uint8Array(16);
    if (typeof cryptoApi?.getRandomValues === 'function') {
      cryptoApi.getRandomValues(bytes);
    } else {
      for (let i = 0; i < bytes.length; i++) {
        bytes[i] = Math.floor(Math.random() * 256);
      }
    }

    // Force RFC 4122 version 4 and variant bits.
    bytes[6] = (bytes[6] & 0x0f) | 0x40;
    bytes[8] = (bytes[8] & 0x3f) | 0x80;

    const hex = Array.from(bytes, byte => byte.toString(16).padStart(2, '0'));
    return `${hex[0]}${hex[1]}${hex[2]}${hex[3]}-${hex[4]}${hex[5]}-${hex[6]}${hex[7]}-${hex[8]}${hex[9]}-${hex[10]}${hex[11]}${hex[12]}${hex[13]}${hex[14]}${hex[15]}`;
  }

  private t(key: string, fallback: string): string {
    const normalizedKey = this.normalizeLocalizationKey(key);
    if (!normalizedKey) {
      return fallback;
    }

    const value = this.localizationService.instant(normalizedKey);
    return value && value !== normalizedKey ? value : fallback;
  }

  private normalizeLocalizationKey(key: string): string {
    const trimmed = (key ?? '').trim();
    if (!trimmed) {
      return '';
    }

    return trimmed.includes('::') ? trimmed : `Administration::${trimmed}`;
  }

  private buildResultDownloadLinks(
    transcriptResults: { [key: string]: string },
    sourceReferenceId: string,
    language: string
  ): { [key: string]: string } {
    const normalizedLanguage = this.normalizeLanguageCode(language);

    return Object.keys(transcriptResults).reduce(
      (resultLinks, resultKey) => {
        const upstreamLink = transcriptResults[resultKey];
        if (!upstreamLink) {
          return resultLinks;
        }

        if (this.shouldUseDirectResultLink(resultKey, upstreamLink)) {
          resultLinks[resultKey] = upstreamLink;
          return resultLinks;
        }

        resultLinks[resultKey] =
          `${this.downloadResultEndpoint}?sourceReferenceId=${encodeURIComponent(sourceReferenceId)}` +
          `&language=${encodeURIComponent(normalizedLanguage)}` +
          `&resultKey=${encodeURIComponent(resultKey)}`;

        return resultLinks;
      },
      {} as { [key: string]: string }
    );
  }

  private shouldUseDirectResultLink(resultKey: string, upstreamLink: string): boolean {
    const normalizedKey = resultKey.toLowerCase();
    if (normalizedKey.includes('docx')) {
      return false;
    }

    return /^https?:\/\//i.test(upstreamLink);
  }

  private isCompletionStatus(status: string, percent: number): boolean {
    return status === 'finished' || status === 'done' || status === 'completed' || percent >= 100;
  }

  private isFailureStatus(status: string): boolean {
    return status === 'failed' || status === 'error' || status === 'submissionfailed';
  }

  private isSubmissionReadyForUpstreamPolling(status: string): boolean {
    return (
      status === 'submitted' ||
      status === 'processing' ||
      status === 'finished' ||
      status === 'done' ||
      status === 'completed' ||
      status === 'success' ||
      status === 'successful' ||
      status === 'succeeded'
    );
  }

  private mapQueueStatusToProgress(status: string): number {
    switch (status) {
      case 'queued':
        return 5;
      case 'submitting':
        return 15;
      case 'submitted':
        return 30;
      case 'processing':
        return 40;
      case 'finished':
      case 'done':
      case 'completed':
      case 'success':
      case 'successful':
      case 'succeeded':
        return 100;
      case 'failed':
      case 'error':
      case 'submissionfailed':
        return Math.max(this.transcriptionPercent, 0);
      default:
        return Math.max(this.transcriptionPercent, 5);
    }
  }

  get transcriptionStageLabel(): string {
    switch (this.transcriptionStage) {
      case 'queued':
        return this.t('Administration::Transcription:StageQueued', 'Queued');
      case 'submitting':
        return this.t('Administration::Transcription:StageSubmitting', 'Uploading');
      case 'submitted':
        return this.t('Administration::Transcription:StageSubmitted', 'Submitted');
      case 'processing':
        return this.t('Administration::Transcription:StageProcessing', 'Processing');
      case 'completed':
        return this.t('Administration::Transcription:StageCompleted', 'Completed');
      case 'failed':
        return this.t('Administration::Transcription:StageFailed', 'Failed');
      default:
        return this.t('Administration::Transcription:StageUnknown', 'Unknown');
    }
  }

  get transcriptionStageClass(): string {
    switch (this.transcriptionStage) {
      case 'queued':
        return 'stage-queued';
      case 'submitting':
      case 'submitted':
        return 'stage-submitting';
      case 'processing':
        return 'stage-processing';
      case 'completed':
        return 'stage-completed';
      case 'failed':
        return 'stage-failed';
      default:
        return 'stage-unknown';
    }
  }

  private updateTranscriptionStageFromStatus(status: string, fromUpstreamStatus: boolean): void {
    const normalized = (status ?? '').trim().toLowerCase();

    if (this.isFailureStatus(normalized)) {
      this.transcriptionStage = 'failed';
      return;
    }

    if (this.isCompletionStatus(normalized, this.transcriptionPercent)) {
      this.transcriptionStage = 'completed';
      return;
    }

    if (fromUpstreamStatus) {
      this.transcriptionStage = 'processing';
      return;
    }

    if (normalized === 'queued') {
      this.transcriptionStage = 'queued';
      return;
    }

    if (normalized === 'submitting') {
      this.transcriptionStage = 'submitting';
      return;
    }

    if (normalized === 'submitted') {
      this.transcriptionStage = 'submitted';
      return;
    }

    if (normalized === 'processing') {
      this.transcriptionStage = 'processing';
    }
  }

  private async extractPollingErrorMessage(response: Response, fallback: string): Promise<string> {
    try {
      const payload = await response.clone().json();
      if (payload && typeof payload === 'object') {
        const message = typeof payload.message === 'string' ? payload.message : '';
        const details = typeof payload.details === 'string' ? payload.details : '';
        const combined = [message, details].filter(Boolean).join(' - ').trim();
        if (combined) {
          return combined;
        }
      }
    } catch {
      // Ignore parse failures and fallback to text/body status.
    }

    try {
      const text = (await response.text()).trim();
      if (text) {
        return text;
      }
    } catch {
      // Ignore text read errors.
    }

    return `${fallback} (HTTP ${response.status})`;
  }

  private normalizeLanguageCode(language: unknown): string {
    const code = typeof language === 'string' ? language.trim().toLowerCase() : '';
    return this.supportedLanguageCodes.includes(code) ? code : 'en';
  }

  goToViewPage(): void {
    if (this.transcriptionId) {
      void this.router.navigate(['/transcribe/view', this.transcriptionId]);
      return;
    }

    if (this.transcriptionReferenceId) {
      void this.router.navigate(['/transcribe/view', 'lookup'], {
        queryParams: { sourceReferenceId: this.transcriptionReferenceId },
      });
    }
  }

  goToTranscriptionListPage(): void {
    void this.router.navigate(['/transcribe/list']);
  }

  startNewTranscription(): void {
    this.stopStatusPolling();
    this.isStatusPollRequestInFlight = false;
    this.isTranscribing = false;
    this.isTranscriptionCompleted = false;
    this.transcriptionStage = null;
    this.transcribeStatus = null;
    this.stepOneStatus = null;
    this.transcriptionPercent = 0;
    this.transcriptionId = null;
    this.transcriptionReferenceId = this.generateUuid();
    this.transcriptionResultLinks = null;
    this.isStepOneSaved = false;

    this.transcribeForm.reset({
      Title: '',
      Description: '',
      DocumentSetUrl: '',
      EventDate: new Date().toISOString().split('T')[0],
      ThumbNailImage: '',
      TranscriptionMode: 'upload',
      Language: 'en',
      OutputFormat: 'mp4',
      VideoFile: null,
    });

    sessionStorage.removeItem(this.transcriptionDraftStorageKey);
    this.persistStepOneDraft();
    this.currentStep = 1;
  }
}
