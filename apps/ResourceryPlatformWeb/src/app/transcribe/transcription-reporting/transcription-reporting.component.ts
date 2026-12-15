import { Component, ElementRef, OnInit, TemplateRef, ViewChild } from '@angular/core';
import { ActivatedRoute, Router } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { LocalizationService } from '@abp/ng.core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { firstValueFrom, forkJoin, of } from 'rxjs';
import { catchError } from 'rxjs/operators';
import { environment } from '../../../environments/environment';
import { TranscriptionDto, TranscriptionService } from '../../proxy/workflow/transcriptions';

@Component({
  selector: 'app-transcription-reporting',
  templateUrl: './transcription-reporting.component.html',
  styleUrls: ['./transcription-reporting.component.scss'],
})
export class TranscriptionReportingComponent implements OnInit {
  @ViewChild('orderSelectionModal') orderSelectionModal!: TemplateRef<unknown>;
  @ViewChild('reportEditor') reportEditor?: ElementRef<HTMLDivElement>;

  loading = true;
  error: string | null = null;

  selectedIds: string[] = [];
  selectedTranscriptions: TranscriptionDto[] = [];
  orderedTranscriptions: TranscriptionDto[] = [];

  combinedTranscriptText = '';

  reportEditorHtml = '';
  reportPrompt = '';
  reportAttachments: File[] = [];
  reportError: string | null = null;
  reportStatus: string | null = null;
  reportGenerating = false;
  reportTitle = '';
  reportType = 'Meeting Report';
  reportDetailLevel = 'Detailed';
  reportLanguage = 'en';

  private readonly reportEndpoint = `${environment.apis.default.url}/api/workflow/summarization/report`;

  constructor(
    private route: ActivatedRoute,
    private router: Router,
    private transcriptionService: TranscriptionService,
    private http: HttpClient,
    private modalService: NgbModal,
    private localization: LocalizationService
  ) {}

  ngOnInit(): void {
    this.reportTitle = this.localization.instant('Administration::Transcription:ReportingPageDefaultReportTitle');
    this.selectedIds = this.resolveSelectedIds();

    if (this.selectedIds.length === 0) {
      this.error = this.localization.instant('Administration::Transcription:ReportingPageNoSelectionError');
      this.loading = false;
      return;
    }

    this.loadSelectedTranscriptions();
  }

  openOrderPopup(): void {
    if (this.orderedTranscriptions.length === 0) {
      return;
    }

    this.modalService.open(this.orderSelectionModal, {
      centered: true,
      backdrop: 'static',
      size: 'lg',
    });
  }

  moveSelectionUp(index: number): void {
    if (index <= 0 || index >= this.orderedTranscriptions.length) {
      return;
    }

    const copy = [...this.orderedTranscriptions];
    [copy[index - 1], copy[index]] = [copy[index], copy[index - 1]];
    this.orderedTranscriptions = copy;
  }

  moveSelectionDown(index: number): void {
    if (index < 0 || index >= this.orderedTranscriptions.length - 1) {
      return;
    }

    const copy = [...this.orderedTranscriptions];
    [copy[index], copy[index + 1]] = [copy[index + 1], copy[index]];
    this.orderedTranscriptions = copy;
  }

  applyOrder(modal: { close: () => void }): void {
    this.combinedTranscriptText = this.buildCombinedTranscriptText();
    modal.close();
  }

  goBackToList(): void {
    void this.router.navigate(['/transcribe/list']);
  }

  onReportEditorInput(event: Event): void {
    const target = event.target as HTMLElement | null;
    this.reportEditorHtml = target?.innerHTML ?? '';
  }

  executeReportCommand(command: 'bold' | 'italic' | 'underline' | 'insertUnorderedList' | 'insertOrderedList' | 'formatBlock', value?: string): void {
    const editor = this.reportEditor?.nativeElement;
    if (!editor) {
      return;
    }

    editor.focus();
    document.execCommand(command, false, value);
    this.reportEditorHtml = editor.innerHTML;
  }

  formatReportBlock(tagName: 'p' | 'h2' | 'h3'): void {
    this.executeReportCommand('formatBlock', tagName);
  }

  onReportFilesSelected(event: Event): void {
    const input = event.target as HTMLInputElement | null;
    const files = input?.files;
    if (!files || files.length === 0) {
      return;
    }

    this.reportAttachments = [...this.reportAttachments, ...Array.from(files)];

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
    if (!this.combinedTranscriptText.trim()) {
      this.reportError = this.localization.instant('Administration::Transcription:ReportingPageNoTranscriptError');
      this.reportStatus = null;
      return;
    }

    this.reportError = null;
    this.reportStatus = this.localization.instant('Administration::Transcription:ReportingPagePreparingStatus');
    this.reportGenerating = true;

    try {
      const formData = new FormData();
      formData.append('prompt', this.reportPrompt.trim());
      formData.append('transcript', this.combinedTranscriptText);
      formData.append('summary', '');
      formData.append('translation', '');
      formData.append('title', this.reportTitle.trim() || this.localization.instant('Administration::Transcription:ReportingPageDefaultReportTitle'));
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
        throw new Error(this.localization.instant('Administration::Transcription:ReportingPageEmptyResponseError'));
      }

      this.reportEditorHtml = reportHtml;
      this.reportStatus = this.localization.instant('Administration::Transcription:ReportingPageGeneratedStatus');
    } catch (error) {
      this.reportError = error instanceof Error ? error.message : this.localization.instant('Administration::Transcription:ReportingPageGenerateError');
    } finally {
      this.reportGenerating = false;
    }
  }

  downloadReport(format: 'docx' | 'pdf'): void {
    const reportText = this.htmlToPlainText(this.reportEditorHtml).trim();
    if (!reportText) {
      this.reportError = this.localization.instant('Administration::Transcription:ReportingPageEmptyDownloadError');
      return;
    }

    this.reportError = null;
    const fileName = this.resolveReportFileName(format);
    const mimeType = this.resolveDownloadMimeType(format);
    const blob = this.createFileBlob(format, reportText);
    this.triggerDownload(blob, fileName, mimeType);
  }

  get selectedCount(): number {
    return this.orderedTranscriptions.length;
  }

  private resolveSelectedIds(): string[] {
    const stateIds = Array.isArray(history.state?.selectedIds)
      ? (history.state.selectedIds as unknown[])
      : [];

    const fromState = stateIds
      .map(value => (typeof value === 'string' ? value.trim() : ''))
      .filter(Boolean);

    if (fromState.length > 0) {
      return Array.from(new Set(fromState));
    }

    const fromQuery = (this.route.snapshot.queryParamMap.get('ids') ?? '')
      .split(',')
      .map(value => value.trim())
      .filter(Boolean);

    return Array.from(new Set(fromQuery));
  }

  private loadSelectedTranscriptions(): void {
    this.loading = true;
    this.error = null;

    const requests = this.selectedIds.map(id =>
      this.transcriptionService.get(id).pipe(catchError(() => of(null)))
    );

    forkJoin(requests).subscribe({
      next: items => {
        const validItems = items.filter((item): item is TranscriptionDto => !!item?.id);

        if (validItems.length === 0) {
          this.error = this.localization.instant('Administration::Transcription:ReportingPageLoadError');
          this.loading = false;
          return;
        }

        const byId = new Map(validItems.map(item => [item.id as string, item]));
        this.selectedTranscriptions = this.selectedIds
          .map(id => byId.get(id) ?? null)
          .filter((item): item is TranscriptionDto => !!item);

        this.orderedTranscriptions = [...this.selectedTranscriptions];
        this.combinedTranscriptText = this.buildCombinedTranscriptText();
        this.reportTitle = this.selectedTranscriptions.length === 1
          ? this.localization.instant('Administration::Transcription:ReportingPageSingleReportTitle').replace('{0}', this.resolveTranscriptionTitle(this.selectedTranscriptions[0]))
          : this.localization.instant('Administration::Transcription:ReportingPageDefaultReportTitle');

        this.loading = false;

        queueMicrotask(() => this.openOrderPopup());
      },
      error: () => {
        this.error = this.localization.instant('Administration::Transcription:ReportingPageLoadError');
        this.loading = false;
      },
    });
  }

  private buildCombinedTranscriptText(): string {
    const sections = this.orderedTranscriptions.map((item, index) => {
      const title = this.resolveTranscriptionTitle(item);
      const text = this.extractTranscriptText(item);
      const body = text || this.localization.instant('Administration::Transcription:ReportingPageTranscriptUnavailable');
      return `### ${index + 1}. ${title}\n${body}`;
    });

    return sections.join('\n\n');
  }

  private resolveTranscriptionTitle(item: TranscriptionDto): string {
    return item.title?.trim() || this.localization.instant('Administration::Transcription:ReportingPageUntitledTranscription');
  }

  private extractTranscriptText(item: TranscriptionDto): string {
    const transcriptText = ((item as unknown as { transcript?: string }).transcript ?? '').trim();
    if (transcriptText) {
      return transcriptText;
    }

    return item.description?.trim() || '';
  }

  private resolveDownloadMimeType(format: 'docx' | 'pdf'): string {
    if (format === 'pdf') {
      return 'application/pdf';
    }

    return 'application/vnd.openxmlformats-officedocument.wordprocessingml.document';
  }

  private createFileBlob(format: 'docx' | 'pdf', text: string): Blob {
    const normalizedText = text.replace(/\r\n/g, '\n');

    if (format === 'pdf') {
      return new Blob([this.buildPdfContent(normalizedText)], { type: 'application/pdf' });
    }

    return new Blob([normalizedText], {
      type: 'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
    });
  }

  private buildPdfContent(text: string): string {
    const lines = text.split('\n');
    const pageHeight = 842;
    const margin = 50;
    const fontSize = 12;
    const lineHeight = 18;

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
    offsets.forEach(offset => {
      pdf += `${String(offset).padStart(10, '0')} 00000 n \n`;
    });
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
}
