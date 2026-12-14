import { Component, ElementRef, OnDestroy, OnInit, ViewChild } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { TranscriptionDto, TranscriptionService } from '../../proxy/workflow/transcriptions';
import { environment } from '../../../environments/environment';
import { HttpClient, HttpErrorResponse, HttpResponse } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { LocalizationService, PermissionService } from '@abp/ng.core';

type TranscriptWord = {
  id: number;
  lineId: number;
  text: string;
  start: number;
  end: number;
  startOffset: number;
  endOffset: number;
  localStart: number;
  localEnd: number;
};

type TranscriptSegment = {
  text: string;
  word?: TranscriptWord;
  isSearchMatch?: boolean;
  searchMatchIndex?: number;
};

type TranscriptLine = {
  id: number;
  text: string;
  startOffset: number;
  endOffset: number;
  words: TranscriptWord[];
  segments: TranscriptSegment[];
};

@Component({
  selector: 'app-view-transcription',
  templateUrl: './view-transcription.component.html',
  styleUrls: ['./view-transcription.component.scss'],
})
export class ViewTranscriptionComponent implements OnInit, OnDestroy {
  @ViewChild('videoPlayer') videoPlayer?: ElementRef<HTMLVideoElement>;
  @ViewChild('transcriptScrollHost') transcriptScrollHost?: ElementRef<HTMLDivElement>;

  transcriptionId: string | null = null;
  transcription: TranscriptionDto | null = null;
  loading = true;
  error: string | null = null;
  mediaUrl: string | null = null;
  mediaError: string | null = null;
  transcriptLines: TranscriptLine[] = [];
  hasTranscript = false;
  transcriptParseError: string | null = null;
  activeWordId: number | null = null;
  activeLineId: number | null = null;
  hoveredWordId: number | null = null;
  hoveredLineId: number | null = null;

  searchQuery = '';
  searchMatchCount = 0;
  currentMatchIndex = -1;
  downloadError: string | null = null;
  downloadingFormat: 'docx' | 'pdf' | 'txt' |  null = null;
  hasTranscriptionCreatePermission = false;
  hasTranscriptionUpdatePermission = false;
  hasTranscriptionDeletePermission = false;
  downloadMenuLanguage: string | null = null;
  translationText = '';
  translationLanguage = '';
  translationError: string | null = null;
  translatingTranscript = false;
  summaryText = '';
  summaryLanguage = '';
  summaryError: string | null = null;
  summarizing = false;
  translatingSummary = false;
  summaryMenuLanguage: string | null = null;
  selectedSummaryType: string | null = null;
  translatedPreviewText: string | null = null;
  translatedPreviewLanguage: string | null = null;
  summaryPreviewText: string | null = null;
  summaryPreviewLanguage: string | null = null;
  summaryPreviewType: string | null = null;
  activeBottomTab: 'translation' | 'summarization' | 'reporting' = 'translation';
  reportEditorHtml = '';
  reportPrompt = '';
  reportAttachments: File[] = [];
  reportError: string | null = null;
  reportStatus: string | null = null;
  reportGenerating = false;
  reportTitle = '';
  reportType = 'Meeting Report';
  reportDetailLevel = 'Detailed';
  reportLanguage: string | null = null;

  private allWords: TranscriptWord[] = [];
  private playbackFrame: number | null = null;
  private searchMatchPositions: Array<{ lineId: number }> = [];
  private attemptedSourceReferenceFallback = false;
  private readonly downloadResultEndpoint = `${environment.apis.default.url}/api/workflow/transcription/download-result`;
  private readonly translationEndpoint = `${environment.apis.default.url}/api/workflow/translations/translate`;
  private readonly summaryEndpoint = `${environment.apis.default.url}/api/workflow/summarization/summarize`;
  private readonly textSummaryEndpoint = `${environment.apis.default.url}/api/workflow/summarization/text/summarize`;
  private readonly reportEndpoint = `${environment.apis.default.url}/api/workflow/summarization/report`;
  private readonly translationLanguageCodes = ['en', 'fr', 'pt'] as const;
  private readonly summaryLanguageCodes = ['en', 'fr', 'pt'] as const;
  private readonly availableSummaryTypes = [
    {
      value: 'ExecutiveSummary',
      labelKey: 'Administration::Transcription:SummaryTypeExecutiveSummary'
    },
    {
      value: 'AbstractiveSummary',
      labelKey: 'Administration::Transcription:SummaryTypeAbstractiveSummary'
    },
    {
      value: 'ExtractiveSummary',
      labelKey: 'Administration::Transcription:SummaryTypeExtractiveSummary'
    },
    {
      value: 'DetailedMinutes',
      labelKey: 'Administration::Transcription:SummaryTypeDetailedMinutes'
    }
  ] as const;

  private autoplayAttempted = false;

  constructor(
    private route: ActivatedRoute,
    private transcriptionService: TranscriptionService,
    private http: HttpClient,
    private permissionService: PermissionService,
    private localizationService: LocalizationService
  ) { }

  ngOnInit(): void {
    this.hasTranscriptionCreatePermission = this.permissionService.getGrantedPolicy('Workflows.Transcriptions.Create');
    this.hasTranscriptionUpdatePermission = this.permissionService.getGrantedPolicy('Workflows.Transcriptions.Update');
    this.hasTranscriptionDeletePermission = this.permissionService.getGrantedPolicy('Workflows.Transcriptions.Delete');
    this.selectedSummaryType = this.availableSummaryTypes[3].value;
    this.transcriptionId = this.route.snapshot.paramMap.get('id') ?? '';
    const sourceReferenceId = this.route.snapshot.queryParamMap.get('sourceReferenceId') ?? '';

    if (this.transcriptionId && this.transcriptionId !== 'lookup') {
      this.loadTranscriptionById(this.transcriptionId);
      return;
    }

    if (sourceReferenceId) {
      this.loadTranscriptionBySourceReferenceId(sourceReferenceId);
      return;
    }

    this.error = 'Missing transcription identifier.';
    this.loading = false;
  }

  ngOnDestroy(): void {
    this.stopPlaybackTracking();
  }

  private loadTranscriptionById(transcriptionId: string): void {
    if (!transcriptionId) {
      this.error = 'Transcription id is missing.';
      this.loading = false;
      return;
    }

    this.loading = true;
    this.error = null;
    this.attemptedSourceReferenceFallback = false;

    this.transcriptionService.get(transcriptionId).subscribe({
      next: transcription => {
        if (!transcription) {
          this.handleLoadError('Transcription was not found.');
          return;
        }

        this.bindLoadedTranscription(transcription);
      },
      error: error => {
        if (this.shouldFallbackToSourceReferenceLookup(error, transcriptionId)) {
          this.attemptedSourceReferenceFallback = true;
          this.loadTranscriptionBySourceReferenceId(transcriptionId);
          return;
        }

        this.handleLoadError('Unable to load transcription.');
      },
    });
  }

  private loadTranscriptionBySourceReferenceId(sourceReferenceId: string): void {
    this.loading = true;
    this.error = null;

    this.transcriptionService.getBySourceReferenceId(sourceReferenceId).subscribe({
      next: transcription => {
        if (!transcription) {
          this.handleLoadError('Transcription was not found.');
          return;
        }

        this.transcriptionId = transcription.id ?? this.transcriptionId;
        this.bindLoadedTranscription(transcription);
      },
      error: () => {
        this.handleLoadError('Unable to load transcription.');
      },
    });
  }

  private shouldFallbackToSourceReferenceLookup(error: unknown, transcriptionId: string): boolean {
    if (this.attemptedSourceReferenceFallback) {
      return false;
    }

    if (!transcriptionId?.trim()) {
      return false;
    }

    if (!(error instanceof HttpErrorResponse)) {
      return false;
    }

    const code = this.extractApiErrorCode(error);
    const isNotFoundCode = code === 'Workflow:Transcriptions:TranscriptionNotFound';
    const isHttpNotFound = error.status === 404;

    return isNotFoundCode || isHttpNotFound;
  }

  private extractApiErrorCode(error: HttpErrorResponse): string {
    const payload = error.error as { error?: { code?: string } } | null;
    return payload?.error?.code ?? '';
  }

  private bindLoadedTranscription(transcription: TranscriptionDto | null): void {
    if (!transcription) {
      this.handleLoadError('Transcription was not found.');
      return;
    }

    this.transcription = transcription;
    this.mediaError = null;
    this.mediaUrl = this.resolveMediaUrl(transcription);
    this.translatedPreviewText = null;
    this.translatedPreviewLanguage = null;
    this.summaryPreviewText = null;
    this.summaryPreviewLanguage = null;
    this.summaryPreviewType = null;
    this.bindTranscriptFromField(transcription);
    this.loading = false;

    this.reportTitle = this.transcription?.title?.trim() || 'Transcription Report';
    this.reportLanguage = this.normalizeLanguageCode(this.transcription?.language ?? 'en');
  }

  private handleLoadError(message: string): void {
    this.error = message;
    this.transcription = null;
    this.mediaUrl = null;
    this.mediaError = null;
    this.hasTranscript = false;
    this.transcriptLines = [];
    this.allWords = [];
    this.loading = false;
  }

  private resolveMediaUrl(transcription: TranscriptionDto): string | null {
    const linkToVideo = (transcription.linkToVideo ?? '').trim();
    if (!linkToVideo) {
      return null;
    }

    try {
      const parsedUrl = new URL(linkToVideo, window.location.origin);

      return parsedUrl.toString();
    } catch {
      return linkToVideo;
    }
  }

  private bindTranscriptFromField(transcription: TranscriptionDto): void {
    this.transcriptParseError = null;
    this.transcriptLines = [];
    this.allWords = [];
    this.activeWordId = null;
    this.activeLineId = null;
    this.hoveredWordId = null;
    this.hoveredLineId = null;

    const rawField = ((transcription as unknown as { transcript?: string }).transcript ?? '').trim();
    if (!rawField) {
      this.hasTranscript = false;
      return;
    }

    const parsed = this.tryParseTranscriptPayload(rawField);
    if (!parsed) {
      this.hasTranscript = false;
      this.transcriptParseError = 'Transcript JSON could not be parsed.';
      return;
    }

    const transcriptText = this.extractTranscriptText(parsed).replace(/\s+$/, '');
    const normalizedWords = this.extractWords(parsed);

    if (!transcriptText) {
      this.hasTranscript = false;
      this.transcriptParseError = 'Transcript JSON is missing transcript text.';
      return;
    }

    this.buildTranscriptLines(transcriptText, normalizedWords);
    this.hasTranscript = this.transcriptLines.length > 0;
  }

  private tryParseTranscriptPayload(rawValue: string): any | null {
    let current: any = rawValue;

    for (let depth = 0; depth < 3; depth++) {
      if (typeof current !== 'string') {
        break;
      }

      const text = current.trim();
      if (!text) {
        return null;
      }

      try {
        current = JSON.parse(text);
      } catch {
        return null;
      }
    }

    return current && typeof current === 'object' ? current : null;
  }

  private extractTranscriptText(payload: any): string {
    if (typeof payload.transcript === 'string') {
      return payload.transcript;
    }

    if (payload.result && typeof payload.result.transcript === 'string') {
      return payload.result.transcript;
    }

    if (Array.isArray(payload.results) && payload.results.length > 0) {
      const first = payload.results[0];
      if (first && typeof first.transcript === 'string') {
        return first.transcript;
      }
    }

    return '';
  }

  private extractWords(payload: any): Array<{ start: number; end: number; startOffset: number; endOffset: number; text: string }> {
    const source =
      (Array.isArray(payload.words) && payload.words) ||
      (payload.result && Array.isArray(payload.result.words) && payload.result.words) ||
      (Array.isArray(payload.results) && payload.results[0] && Array.isArray(payload.results[0].words) && payload.results[0].words) ||
      (Array.isArray(payload.word_alignment) && payload.word_alignment) ||
      (Array.isArray(payload.results) && payload.results[0] && Array.isArray(payload.results[0].word_alignment) && payload.results[0].word_alignment) ||
      [];

    const normalized: Array<{ start: number; end: number; startOffset: number; endOffset: number; text: string }> = [];

    for (const item of source) {
      const start = Number(item?.start ?? item?.startTime ?? item?.start_time ?? 0);
      const end = Number(item?.end ?? item?.endTime ?? item?.end_time ?? 0);
      const startOffset = Number(item?.startOffset ?? item?.start_offset ?? -1);
      const endOffset = Number(item?.endOffset ?? item?.end_offset ?? -1);
      const text = String(item?.word ?? item?.text ?? '').trim();

      if (!Number.isFinite(start) || !Number.isFinite(end) || !Number.isFinite(startOffset) || !Number.isFinite(endOffset)) {
        continue;
      }

      if (startOffset < 0 || endOffset <= startOffset) {
        continue;
      }

      normalized.push({ start, end, startOffset, endOffset, text });
    }

    return normalized.sort((a, b) => a.startOffset - b.startOffset);
  }

  private buildTranscriptLines(
    transcriptText: string,
    words: Array<{ start: number; end: number; startOffset: number; endOffset: number; text: string }>
  ): void {
    const rawLines = transcriptText.split('\n');
    let offsetCursor = 0;

    const lines: TranscriptLine[] = rawLines.map((lineText, index) => {
      const lineStart = offsetCursor;
      const lineEnd = lineStart + lineText.length;
      offsetCursor = lineEnd + 1;
      return {
        id: index + 1,
        text: lineText,
        startOffset: lineStart,
        endOffset: lineEnd,
        words: [],
        segments: [],
      };
    });

    const allWords: TranscriptWord[] = [];
    let wordId = 1;

    for (const line of lines) {
      const lineWords = words
        .filter(word => word.startOffset >= line.startOffset && word.endOffset <= line.endOffset)
        .map(word => {
          const localStart = Math.max(0, word.startOffset - line.startOffset);
          const localEnd = Math.min(line.text.length, Math.max(localStart, word.endOffset - line.startOffset));
          const text = line.text.slice(localStart, localEnd) || word.text;
          const mapped: TranscriptWord = {
            id: wordId++,
            lineId: line.id,
            text,
            start: word.start,
            end: word.end,
            startOffset: word.startOffset,
            endOffset: word.endOffset,
            localStart,
            localEnd,
          };
          allWords.push(mapped);
          return mapped;
        });

      line.words = lineWords;
      line.segments = this.buildLineSegments(line.text, lineWords);
    }

    this.transcriptLines = lines;
    this.allWords = allWords.sort((a, b) => a.start - b.start);
  }

  private buildLineSegments(lineText: string, words: TranscriptWord[]): TranscriptSegment[] {
    if (!words.length) {
      return [{ text: lineText }];
    }

    const segments: TranscriptSegment[] = [];
    let cursor = 0;

    for (const word of words) {
      if (word.localStart > cursor) {
        segments.push({ text: lineText.slice(cursor, word.localStart) });
      }

      segments.push({
        text: lineText.slice(word.localStart, word.localEnd),
        word,
      });

      cursor = word.localEnd;
    }

    if (cursor < lineText.length) {
      segments.push({ text: lineText.slice(cursor) });
    }

    return segments;
  }

  onVideoPlay(): void {
    const player = this.videoPlayer?.nativeElement;
    if (player) {
      player.muted = false;
      player.volume = 1;
    }

    this.startPlaybackTracking();
  }

  onVideoPause(): void {
    this.stopPlaybackTracking();
  }

  onVideoSeeked(): void {
    this.syncToVideoTime();
  }

  onLineHover(lineId: number | null): void {
    this.hoveredLineId = lineId;
  }

  onWordHover(wordId: number | null, lineId: number | null): void {
    this.hoveredWordId = wordId;
    this.hoveredLineId = lineId;
  }

  onWordClick(word: TranscriptWord): void {
    const player = this.videoPlayer?.nativeElement;
    if (!player) {
      return;
    }

    player.currentTime = Math.max(0, word.start || 0);
    const playResult = player.play();
    if (playResult && typeof playResult.then === 'function') {
      playResult.catch(() => {
        // Preserve the user's current mute and volume settings.
      });
    }
    this.syncToVideoTime();
  }

  onVideoError(): void {
    const mediaElement = this.videoPlayer?.nativeElement;
    const mediaErrorCode = mediaElement?.error?.code;

    if (mediaErrorCode === MediaError.MEDIA_ERR_SRC_NOT_SUPPORTED) {
      this.mediaError =
        'The media source is not supported or could not be loaded. Verify format and HTTPS availability.';
      return;
    }

    this.mediaError =
      'Unable to load media for playback. Verify the media URL is reachable and served over HTTPS.';
  }

  onVideoCanPlay(): void {
    this.mediaError = null;
    this.tryStartAutoplay();
  }

  onVideoLoadedMetadata(): void {
    this.tryStartAutoplay();
  }

  onVideoLoadedData(): void {
    this.tryStartAutoplay();
  }

  private tryStartAutoplay(): void {
    const player = this.videoPlayer?.nativeElement;
    if (!player) {
      return;
    }

    player.muted = true;
    player.volume = 1;

    if (!player.paused) {
      player.muted = false;
      return;
    }

    const playResult = player.play();
    if (playResult && typeof playResult.catch === 'function') {
      playResult.catch(() => {
        // Browser policy or media availability may prevent immediate playback.
      });
    }
  }

  onLineClick(line: TranscriptLine): void {
    const firstWord = line.words[0];
    if (!firstWord) {
      return;
    }
    this.onWordClick(firstWord);
  }

  get translationOptions(): Array<{ code: string; labelKey: string }> {
    const sourceLanguage = this.normalizeLanguageCode(this.transcription?.language ?? 'en');
    const isSourceLanguageSupported = this.translationLanguageCodes.includes(
      sourceLanguage as (typeof this.translationLanguageCodes)[number]
    );

    const languages =
      sourceLanguage === 'xx' || !isSourceLanguageSupported
        ? [...this.translationLanguageCodes]
        : this.translationLanguageCodes.filter(code => code !== sourceLanguage);

    return [
      { code: '', labelKey: 'Administration::Transcription:SelectTranslationLanguageLabel' },
      ...languages.map(code => ({ code, labelKey: this.resolveLanguageLabelKey(code) })),
    ];
  }

  get summaryLanguageOptions(): Array<{ code: string; labelKey: string }> {
    return [
      { code: '', labelKey: 'Administration::Transcription:SelectSummaryLanguageLabel' },
      ...this.summaryLanguageCodes.map(code => ({ code, labelKey: this.resolveLanguageLabelKey(code) })),
    ];
  }

  get summaryTypeOptions(): Array<{ value: string; labelKey: string }> {
    return [
      { value: '', labelKey: 'Administration::Transcription:SelectSummaryTypePlaceholder' },
      ...this.availableSummaryTypes,
    ];
  }

  canDownload(format: 'docx' | 'pdf' | 'txt'): boolean {
    if (!this.transcription) {
      return false;
    }

    const transcriptValue = (this.transcription as unknown as { transcript?: string }).transcript;
    const hasTranscript = !!(transcriptValue && transcriptValue.trim());
    return hasTranscript;
  }

  toggleTranslationMenu(languageCode: string): void {
    this.downloadMenuLanguage = this.downloadMenuLanguage === languageCode ? null : languageCode;
  }

  closeTranslationMenu(): void {
    this.downloadMenuLanguage = null;
  }

  private resolveLanguageLabelKey(languageCode: string): string {
    switch (languageCode) {
      case 'fr':
        return 'Administration::Transcription:LanguageFrench';
      case 'pt':
        return 'Administration::Transcription:LanguagePortuguese';
      default:
        return 'Administration::Transcription:LanguageEnglish';
    }
  }

  private appendPreviewEntry(
    existingText: string | null,
    selectionLabel: string,
    content: string
  ): string {
    const trimmedContent = content.trim();
    if (!trimmedContent) {
      return existingText ?? '';
    }

    const divider = '----------------------------------------';
    const entry = `${selectionLabel}\n${divider}\n${trimmedContent}`;

    if (!existingText || !existingText.trim()) {
      return entry;
    }

    return `${existingText.trim()}\n\n${entry}`;
  }

  private normalizeLanguageCode(language: string | null | undefined): string {
    const normalized = (language ?? '').trim().toLowerCase();
    if (!normalized) {
      return 'en';
    }

    const withoutRegion = normalized.split('-')[0];
    return withoutRegion || 'en';
  }

  private getTranscriptText(): string {
    if (this.transcriptLines.length > 0) {
      return this.transcriptLines.map(line => line.text).join('\n').trim();
    }

    const transcriptValue = (this.transcription as unknown as { transcript?: string }).transcript ?? '';
    return transcriptValue.trim();
  }

  private summarizeTranscriptText(inputText?: string, summaryType: string = 'DetailedMinutes'): string {
    const transcriptText = (inputText ?? this.getTranscriptText()).trim();
    if (!transcriptText) {
      return '';
    }

    const normalizedText = transcriptText.replace(/\s+/g, ' ').trim();
    const sentences = normalizedText.split(/(?<=[.!?])\s+/).map(part => part.trim()).filter(Boolean);

    const limits = summaryType === 'ExecutiveSummary'
      ? { sentenceCount: 4, characterCount: 1800 }
      : summaryType === 'AbstractiveSummary'
        ? { sentenceCount: 8, characterCount: 3200 }
        : summaryType === 'ExtractiveSummary'
          ? { sentenceCount: 12, characterCount: 4800 }
          : { sentenceCount: 20, characterCount: 10000 };

    if (!sentences.length) {
      return normalizedText.slice(0, limits.characterCount);
    }

    const summarySentences = sentences.slice(0, Math.min(limits.sentenceCount, sentences.length));
    const summaryText = summarySentences.join(' ');
    return summaryText.length > limits.characterCount
      ? `${summaryText.slice(0, limits.characterCount - 3).trim()}...`
      : summaryText;
  }

  private async summarizeText(text: string, targetLanguage: string, summaryType: string): Promise<string> {
    if (!text.trim()) {
      throw new Error('No transcript text is available to summarize.');
    }

    const payload = {
      transcript: text,
      summaryType,
      language: targetLanguage,
    };

    try {
      const response = await firstValueFrom(
        this.http.post<{ summary?: string; Summary?: string }>(this.summaryEndpoint, payload)
      );

      let summaryText = (response?.summary ?? response?.Summary ?? '').trim();
      if (summaryText) {
        const normalizedTargetLanguage = this.normalizeLanguageCode(targetLanguage);
        if (normalizedTargetLanguage && normalizedTargetLanguage !== 'en') {
          summaryText = await this.translateText(summaryText, 'xx', normalizedTargetLanguage);
        }

        return summaryText;
      }
    } catch (error) {
      console.warn('Summary endpoint call failed; falling back to local summary generation.', error);
    }

    let fallbackSummary = this.summarizeTranscriptText(text, summaryType);
    if (!fallbackSummary.trim()) {
      throw new Error('The summarization service returned no summary content.');
    }

    const normalizedFallbackTargetLanguage = this.normalizeLanguageCode(targetLanguage);
    if (normalizedFallbackTargetLanguage && normalizedFallbackTargetLanguage !== 'en') {
      fallbackSummary = await this.translateText(
        fallbackSummary,
        'xx',
        normalizedFallbackTargetLanguage
      );
    }

    return fallbackSummary;
  }

  private async translateText(
    text: string,
    sourceLanguage: string,
    targetLanguage: string
  ): Promise<string> {
    if (!text.trim()) {
      throw new Error('No transcript text is available to translate.');
    }

    const payload = {
      text,
      sourceLanguage: sourceLanguage === 'xx' ? null : sourceLanguage,
      targetLanguage,
    };

    const response = await firstValueFrom(
      this.http.post<{ translatedText?: string }>(this.translationEndpoint, payload)
    );

    const translatedText = response?.translatedText ?? '';
    if (!translatedText.trim()) {
      throw new Error(this.t('Transcription:EmptyTranslation', 'The translation service returned no translated text.'));
    }

    return translatedText;
  }

  async translateTranscript(targetLanguage: string): Promise<void> {
    if (!targetLanguage) {
      return;
    }

    this.translationError = null;
    this.translatingTranscript = true;
    try {
      this.translationText = await this.translateTranscriptText(targetLanguage);
      this.translationLanguage = targetLanguage;
    } catch (error) {
      this.translationError = error instanceof Error
        ? error.message
        : this.t('Transcription:TranslateFailed', 'Unable to translate the transcription.');
    } finally {
      this.translatingTranscript = false;
    }
  }

  private async translateTranscriptText(targetLanguage: string): Promise<string> {
    const sourceLanguage = this.normalizeLanguageCode(this.transcription?.language ?? 'en');
    return this.translateText(this.getTranscriptText(), sourceLanguage, targetLanguage);
  }

  private t(key: string, fallback: string): string {
    const normalizedKey = `Administration::${key}`;
    const value = this.localizationService.instant(normalizedKey);
    return value && value !== normalizedKey ? value : fallback;
  }

  async summarizeTranscript(): Promise<void> {
    const transcriptText = this.getTranscriptText();
    if (!transcriptText) {
      this.summaryError = 'No transcript text is available to summarize.';
      return;
    }

    this.summaryError = null;
    this.summarizing = true;
    try {
      const language = this.normalizeLanguageCode(this.transcription?.language ?? 'en');
      const response = await firstValueFrom(
        this.http.post<{ summary?: string; language?: string }>(this.textSummaryEndpoint, {
          text: transcriptText,
          language: language === 'xx' ? null : language,
          sentenceCount: 20,
        })
      );

      this.summaryText = response?.summary?.trim() ?? '';
      this.summaryLanguage = response?.language ?? language;
      if (!this.summaryText) {
        throw new Error('The summarization service returned no summary.');
      }
    } catch (error) {
      this.summaryError =
        error instanceof Error ? error.message : 'Unable to summarize the transcription.';
    } finally {
      this.summarizing = false;
    }
  }

  async generateSummaryFromSelection(): Promise<void> {
    const transcriptText = this.getTranscriptText();
    if (!transcriptText) {
      this.summaryError = 'No transcript text is available to summarize.';
      return;
    }

    const language = this.normalizeLanguageCode(
      this.summaryMenuLanguage || this.transcription?.language || 'en'
    );
    const summaryType = this.selectedSummaryType || this.availableSummaryTypes[0].value;

    this.summaryError = null;
    this.summarizing = true;

    try {
      const sourceLanguage = this.normalizeLanguageCode(this.transcription?.language ?? 'en');
      const textToSummarize =
        sourceLanguage === language
          ? transcriptText
          : await this.translateText(transcriptText, sourceLanguage, language);

      this.summaryText = await this.summarizeText(textToSummarize, language, summaryType);
      this.summaryLanguage = language;
    } catch (error) {
      this.summaryError =
        error instanceof Error ? error.message : 'Unable to summarize the transcription.';
    } finally {
      this.summarizing = false;
    }
  }

  async translateSummary(targetLanguage: string): Promise<void> {
    if (!this.summaryText || !targetLanguage) {
      return;
    }

    this.summaryError = null;
    this.translatingSummary = true;
    try {
      this.summaryText = await this.translateText(
        this.summaryText,
        this.summaryLanguage || this.normalizeLanguageCode(this.transcription?.language ?? 'en'),
        targetLanguage
      );
      this.summaryLanguage = targetLanguage;
    } catch (error) {
      this.summaryError =
        error instanceof Error ? error.message : 'Unable to translate the summary.';
    } finally {
      this.translatingSummary = false;
    }
  }

  async downloadResult(
    format: 'docx' | 'pdf' | 'txt',
    translatedTextOverride?: string,
    targetLanguageOverride?: string
  ): Promise<void> {
    if (translatedTextOverride) {
      this.downloadError = null;
      const targetLanguage = targetLanguageOverride ?? this.normalizeLanguageCode(this.transcription?.language ?? 'en');
      const fileName = this.resolveTranslatedFileName(format, targetLanguage);
      const mimeType = this.resolveDownloadMimeType(format);
      const blob = this.createTranslatedFileBlob(format, translatedTextOverride);
      this.triggerDownload(blob, fileName, mimeType);
      this.closeTranslationMenu();
      return;
    }

    if (!this.transcription) {
      return;
    }

    const sourceReferenceId = (this.transcription.sourceReferenceId ?? '').trim();
    const transcriptionId = (this.transcription.id ?? '').trim();
    if (!sourceReferenceId && !transcriptionId) {
      this.downloadError = 'Download is unavailable because transcription identifiers are missing.';
      return;
    }

    const language = (this.transcription.language ?? 'en').trim() || 'en';
    const identifierQuery = sourceReferenceId
      ? `sourceReferenceId=${encodeURIComponent(sourceReferenceId)}`
      : `transcriptionId=${encodeURIComponent(transcriptionId)}`;
    const url =
      `${this.downloadResultEndpoint}?${identifierQuery}` +
      `&language=${encodeURIComponent(language)}` +
      `&resultKey=${encodeURIComponent(format)}`;

    this.downloadError = null;
    this.downloadingFormat = format;

    try {
      const response = await firstValueFrom(
        this.http.get(url, {
          observe: 'response',
          responseType: 'blob',
        })
      );

      const blob = response.body;
      if (!blob) {
        throw new Error('Download failed because the response body was empty.');
      }

      const objectUrl = window.URL.createObjectURL(blob);

      const fileName = this.resolveFileName(response, format);
      const link = document.createElement('a');
      link.href = objectUrl;
      link.download = fileName;
      document.body.appendChild(link);
      link.click();
      document.body.removeChild(link);
      window.URL.revokeObjectURL(objectUrl);
    } catch (error) {
      this.downloadError =
        error instanceof Error ? error.message : 'Unable to download the selected transcription file.';
    } finally {
      this.downloadingFormat = null;
    }
  }

  async downloadTranslatedResult(languageCode: string, format: 'docx' | 'pdf' | 'txt'): Promise<void> {
    try {
      this.downloadError = null;
      this.downloadingFormat = format;
      const normalizedLanguageCode = this.normalizeLanguageCode(languageCode);
      const translatedText = await this.translateTranscriptText(normalizedLanguageCode);
      this.translatedPreviewText = this.appendPreviewEntry(
        this.translatedPreviewText,
        `Language: ${normalizedLanguageCode.toUpperCase()}`,
        translatedText
      );
      this.translatedPreviewLanguage = normalizedLanguageCode;
      this.downloadResult(format, translatedText, normalizedLanguageCode);
    } catch (error) {
      this.downloadError =
        error instanceof Error ? error.message : 'Unable to translate and download the selected transcription text.';
    } finally {
      this.downloadingFormat = null;
    }
  }

  async downloadSummaryResult(
    languageCode: string,
    summaryType: string,
    format: 'docx' | 'pdf' | 'txt'
  ): Promise<void> {
    try {
      this.downloadError = null;
      this.downloadingFormat = format;
      const normalizedLanguageCode = this.normalizeLanguageCode(languageCode);
      const sourceLanguage = this.normalizeLanguageCode(this.transcription?.language ?? 'en');
      const transcriptText = this.getTranscriptText();
      const textToSummarize =
        sourceLanguage === normalizedLanguageCode
          ? transcriptText
          : await this.translateText(transcriptText, sourceLanguage, normalizedLanguageCode);

      const summaryText = await this.summarizeText(
        textToSummarize,
        normalizedLanguageCode,
        summaryType
      );
      this.summaryPreviewText = this.appendPreviewEntry(
        this.summaryPreviewText,
        `Language: ${normalizedLanguageCode.toUpperCase()} | Type: ${summaryType}`,
        summaryText
      );
      this.summaryPreviewLanguage = normalizedLanguageCode;
      this.summaryPreviewType = summaryType;
      this.downloadResult(format, summaryText, normalizedLanguageCode);
    } catch (error) {
      this.downloadError =
        error instanceof Error ? error.message : 'Unable to summarize and download the selected transcription text.';
    } finally {
      this.downloadingFormat = null;
    }
  }

  private resolveDownloadMimeType(format: 'docx' | 'pdf' | 'txt'): string {
    switch (format) {
      case 'docx':
        return 'application/vnd.openxmlformats-officedocument.wordprocessingml.document';
      case 'pdf':
        return 'application/pdf';
      default:
        return 'text/plain;charset=utf-8';
    }
  }

  private createTranslatedFileBlob(format: 'docx' | 'pdf' | 'txt', translatedText: string): Blob {
    const normalizedText = translatedText.replace(/\r\n/g, '\n');

    if (format === 'pdf') {
      return new Blob([this.buildPdfContent(normalizedText)], { type: 'application/pdf' });
    }

    if (format === 'docx') {
      return new Blob([normalizedText], { type: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document' });
    }

    return new Blob([normalizedText], { type: 'text/plain;charset=utf-8' });
  }

  private buildPdfContent(text: string): string {
    const lines = text.split('\n');
    const pageWidth = 595;
    const pageHeight = 842;
    const margin = 50;
    const fontSize = 12;
    const lineHeight = 18;
    const escapedText = lines
      .map(line => line.replace(/\\/g, '\\\\').replace(/\(/g, '\\(').replace(/\)/g, '\\)'))
      .join(') Tj\nBT /F1 ' + fontSize + ' Tf 50 ');

    let content = '';
    lines.forEach((line, index) => {
      const y = pageHeight - margin - index * lineHeight;
      const safeLine = line.replace(/\\/g, '\\\\').replace(/\(/g, '\\(').replace(/\)/g, '\\)');
      content += `BT /F1 ${fontSize} Tf 50 ${y} Td (${safeLine}) Tj ET\n`;
    });

    const objects = [
      '<< /Type /Catalog /Pages 2 0 R >>',
      '<< /Type /Pages /Kids [3 0 R] /Count 1 >>',
      '<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>',
      `<< /Length ${content.length} >>\nstream\n${content}endstream`,
      '<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>',
    ];

    let pdf = '%PDF-1.4\n';
    const offsets: number[] = [];
    objects.forEach((obj, index) => {
      offsets.push(pdf.length);
      pdf += `${index + 1} 0 obj\n${obj}\nendobj\n`;
    });

    const xrefStart = pdf.length;
    pdf += `xref\n0 ${objects.length + 1}\n0000000000 65535 f \n`;
    offsets.forEach(offset => pdf += `${String(offset).padStart(10, '0')} 00000 n \n`);
    pdf += `trailer\n<< /Size ${objects.length + 1} /Root 1 0 R >>\nstartxref\n${xrefStart}\n%%EOF`;

    return pdf;
  }

  private triggerDownload(blob: Blob, fileName: string, mimeType: string): void {
    const objectUrl = window.URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = objectUrl;
    link.download = fileName;
    link.type = mimeType;
    document.body.appendChild(link);
    link.click();
    document.body.removeChild(link);
    window.URL.revokeObjectURL(objectUrl);
  }

  setBottomTab(tab: 'translation' | 'summarization' | 'reporting'): void {
    this.activeBottomTab = tab;
  }

  onReportEditorInput(event: Event): void {
    const target = event.target as HTMLElement | null;
    this.reportEditorHtml = target?.innerHTML ?? '';
  }

  onReportFilesSelected(event: Event): void {
    const input = event.target as HTMLInputElement | null;
    const files = input?.files;
    if (!files || files.length === 0) {
      return;
    }

    const incoming = Array.from(files);
    this.reportAttachments = [...this.reportAttachments, ...incoming];

    if (input) {
      input.value = '';
    }
  }

  removeReportAttachment(index: number): void {
    if (index < 0 || index >= this.reportAttachments.length) {
      return;
    }

    this.reportAttachments = this.reportAttachments.filter((_, idx) => idx !== index);
  }

  async generateReportDraft(): Promise<void> {
    const transcriptText = this.getTranscriptText();

    if (!transcriptText.trim()) {
      this.reportError = 'No transcript text is available to generate a report.';
      this.reportStatus = null;
      return;
    }

    this.reportError = null;
    this.reportStatus = 'Preparing transcript and sample files...';
    this.reportGenerating = true;

    try {
      const formData = new FormData();
      formData.append('prompt', this.reportPrompt.trim());
      formData.append('transcript', transcriptText);
      formData.append('summary', this.summaryText.trim());
      formData.append('translation', this.translationText.trim());
      formData.append('title', (this.reportTitle.trim() || 'Transcription Report'));
      formData.append('language', this.reportLanguage || 'en');
      formData.append('detailLevel', this.reportDetailLevel);
      formData.append('reportType', this.reportType);

      for (const file of this.reportAttachments) {
        formData.append('files', file, file.name);
      }

      const response = await firstValueFrom(
        this.http.post<{ reportHtml?: string; reportText?: string }>(this.reportEndpoint, formData)
      );

      const reportHtml = (response?.reportHtml ?? '').trim();
      if (!reportHtml) {
        throw new Error('The report service returned no report content.');
      }

      this.reportEditorHtml = reportHtml;
      this.reportStatus = 'Report generated from the transcript and attached samples. Review and edit it before downloading.';
    } catch (error) {
      console.error('Report generation failed.', error);
      this.reportError = error instanceof Error
        ? error.message
        : 'Unable to generate report draft.';
    } finally {
      this.reportGenerating = false;
    }
  }

  downloadReport(format: 'docx' | 'pdf'): void {
    const reportText = this.htmlToPlainText(this.reportEditorHtml).trim();
    if (!reportText) {
      this.reportError = 'Report content is empty. Generate or edit report content before downloading.';
      return;
    }

    this.reportError = null;
    const fileName = this.resolveReportFileName(format);
    const mimeType = this.resolveDownloadMimeType(format);
    const blob = this.createTranslatedFileBlob(format, reportText);
    this.triggerDownload(blob, fileName, mimeType);
  }

  private resolveReportFileName(format: 'docx' | 'pdf'): string {
    const now = new Date();
    const timestamp = [
      now.getFullYear().toString(),
      (now.getMonth() + 1).toString().padStart(2, '0'),
      now.getDate().toString().padStart(2, '0'),
      now.getHours().toString().padStart(2, '0'),
      now.getMinutes().toString().padStart(2, '0'),
      now.getSeconds().toString().padStart(2, '0'),
    ].join('');

    return `${timestamp}-transcription-report.${format}`;
  }

  private htmlToPlainText(html: string): string {
    if (!html.trim()) {
      return '';
    }

    const container = document.createElement('div');
    container.innerHTML = html;
    return (container.textContent || container.innerText || '').trim();
  }

  private escapeHtml(value: string): string {
    return value
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  private resolveTranslatedFileName(format: 'docx' | 'pdf' | 'txt', languageCode: string): string {
    const baseDate = this.transcription?.dateOfTranscription
      ? new Date(this.transcription.dateOfTranscription)
      : new Date();

    const timestamp = [
      baseDate.getFullYear().toString(),
      (baseDate.getMonth() + 1).toString().padStart(2, '0'),
      baseDate.getDate().toString().padStart(2, '0'),
      baseDate.getHours().toString().padStart(2, '0'),
      baseDate.getMinutes().toString().padStart(2, '0'),
      baseDate.getSeconds().toString().padStart(2, '0'),
    ].join('');

    const slug = (this.transcription?.title ?? 'transcription').trim().toLowerCase().replace(/[^a-z0-9]+/g, '') || 'transcription';
    return `${timestamp}-${slug}_${languageCode}.${format}`;
  }

  private resolveFileName(_response: HttpResponse<Blob>, format: 'docx' | 'pdf' | 'txt'): string {
    const baseDate = this.transcription?.dateOfTranscription
      ? new Date(this.transcription.dateOfTranscription)
      : new Date();

    const timestamp = [
      baseDate.getFullYear().toString(),
      (baseDate.getMonth() + 1).toString().padStart(2, '0'),
      baseDate.getDate().toString().padStart(2, '0'),
      baseDate.getHours().toString().padStart(2, '0'),
      baseDate.getMinutes().toString().padStart(2, '0'),
      baseDate.getSeconds().toString().padStart(2, '0'),
    ].join('');

    let slug = (this.transcription?.title ?? 'transcription').trim().toLowerCase();
    slug = slug.replace(/transription/g, 'transcription').replace(/transcriptiontion/g, 'transcription');
    slug = slug.replace(/[^a-z0-9]+/g, '');
    if (!slug) {
      slug = 'transcription';
    }

    const language = ((this.transcription?.language ?? 'en').trim().toLowerCase() || 'en').replace(
      /[^a-z0-9]+/g,
      ''
    );

    return `${timestamp}-${slug}_${language || 'en'}.${format}`;
  }

  isLineActive(lineId: number): boolean {
    return this.activeLineId === lineId;
  }

  isWordActive(wordId: number): boolean {
    return this.activeWordId === wordId;
  }

  trackByLine = (_: number, line: TranscriptLine): number => line.id;

  trackBySegment = (_: number, segment: TranscriptSegment): string =>
    segment.word ? `word-${segment.word.id}` : `txt-${segment.text}`;

  onSearchChange(query: string): void {
    this.searchQuery = query;
    this.searchMatchPositions = [];
    this.currentMatchIndex = -1;

    const q = query.trim().toLowerCase();
    if (!q) {
      this.searchMatchCount = 0;
      return;
    }

    for (const line of this.transcriptLines) {
      const text = line.text.toLowerCase();
      let idx = 0;
      while ((idx = text.indexOf(q, idx)) !== -1) {
        this.searchMatchPositions.push({ lineId: line.id });
        idx += q.length;
      }
    }

    this.searchMatchCount = this.searchMatchPositions.length;
    if (this.searchMatchCount > 0) {
      this.currentMatchIndex = 0;
      this.scrollToSearchMatch(0);
    }
  }

  clearSearch(): void {
    this.searchQuery = '';
    this.searchMatchCount = 0;
    this.currentMatchIndex = -1;
    this.searchMatchPositions = [];
  }

  navigateSearch(dir: 1 | -1): void {
    if (!this.searchMatchCount) {
      return;
    }
    this.currentMatchIndex =
      (this.currentMatchIndex + dir + this.searchMatchCount) % this.searchMatchCount;
    this.scrollToSearchMatch(this.currentMatchIndex);
  }

  getDisplaySegments(
    line: TranscriptLine
  ): Array<TranscriptSegment> {
    const q = this.searchQuery.trim().toLowerCase();
    if (!q) {
      return line.segments;
    }

    // Count how many matches exist in lines before this one
    let globalOffset = 0;
    for (const l of this.transcriptLines) {
      if (l.id === line.id) {
        break;
      }
      const t = l.text.toLowerCase();
      let i = 0;
      while ((i = t.indexOf(q, i)) !== -1) {
        globalOffset++;
        i += q.length;
      }
    }

    const result: Array<TranscriptSegment> = [];
    let localMatchIdx = 0;

    for (const seg of line.segments) {
      const lower = seg.text.toLowerCase();
      const parts: Array<TranscriptSegment> = [];
      let cursor = 0;
      let matchPos = lower.indexOf(q, cursor);

      while (matchPos !== -1) {
        if (matchPos > cursor) {
          parts.push({ text: seg.text.slice(cursor, matchPos), word: seg.word });
        }
        parts.push({
          text: seg.text.slice(matchPos, matchPos + q.length),
          word: seg.word,
          isSearchMatch: true,
          searchMatchIndex: globalOffset + localMatchIdx,
        });
        localMatchIdx++;
        cursor = matchPos + q.length;
        matchPos = lower.indexOf(q, cursor);
      }

      if (cursor < seg.text.length) {
        parts.push({ text: seg.text.slice(cursor), word: seg.word });
      }

      result.push(...(parts.length ? parts : [{ text: seg.text, word: seg.word }]));
    }

    return result;
  }

  private scrollToSearchMatch(index: number): void {
    setTimeout(() => {
      const host = this.transcriptScrollHost?.nativeElement;
      if (!host) {
        return;
      }
      const el = host.querySelector(`[data-search-idx="${index}"]`) as HTMLElement | null;
      if (el) {
        el.scrollIntoView({ block: 'center', behavior: 'smooth' });
      }
    }, 0);
  }

  private startPlaybackTracking(): void {
    this.stopPlaybackTracking();

    const step = () => {
      this.syncToVideoTime();
      this.playbackFrame = requestAnimationFrame(step);
    };

    this.playbackFrame = requestAnimationFrame(step);
  }

  private stopPlaybackTracking(): void {
    if (this.playbackFrame !== null) {
      cancelAnimationFrame(this.playbackFrame);
      this.playbackFrame = null;
    }
  }

  private syncToVideoTime(): void {
    const player = this.videoPlayer?.nativeElement;
    if (!player || !this.allWords.length) {
      this.activeWordId = null;
      this.activeLineId = null;
      return;
    }

    const t = player.currentTime;
    const activeWord = this.allWords.find(word => t >= word.start && t <= word.end);

    this.activeWordId = activeWord?.id ?? null;
    this.activeLineId = activeWord?.lineId ?? null;

    if (activeWord) {
      this.scrollActiveWordIntoView(activeWord.id);
    }
  }

  private scrollActiveWordIntoView(wordId: number): void {
    const host = this.transcriptScrollHost?.nativeElement;
    if (!host) {
      return;
    }

    const target = host.querySelector(`[data-word-id="${wordId}"]`) as HTMLElement | null;
    if (!target) {
      return;
    }

    const hostRect = host.getBoundingClientRect();
    const targetRect = target.getBoundingClientRect();
    const thresholdTop = hostRect.top + 40;
    const thresholdBottom = hostRect.bottom - 40;

    if (targetRect.top < thresholdTop || targetRect.bottom > thresholdBottom) {
      target.scrollIntoView({ block: 'center', behavior: 'smooth' });
    }
  }
}
