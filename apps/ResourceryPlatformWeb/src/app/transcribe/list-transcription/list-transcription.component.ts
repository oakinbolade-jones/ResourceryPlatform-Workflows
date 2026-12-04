import { Component, OnInit, TemplateRef, ViewChild } from '@angular/core';
import { LocalizationService, PermissionService } from '@abp/ng.core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranscriptionDto, TranscriptionService } from '../../proxy/workflow/transcriptions';
@Component({
  selector: 'app-list-transcription',
  templateUrl: './list-transcription.component.html',
  styleUrls: ['./list-transcription.component.scss'],
})
export class ListTranscriptionComponent implements OnInit {
  @ViewChild('deleteTranscriptionModal') deleteTranscriptionModal!: TemplateRef<unknown>;

  loading = false;
  error: string | null = null;
  deletingId: string | null = null;
  transcriptions: TranscriptionDto[] = [];
  searchTitle = '';
  searchDate = '';
  searchDateFrom = '';
  searchDateTo = '';
  hasTranscriptionCreatePermission = false;
  hasTranscriptionViewPermission = false;
  hasTranscriptionUpdatePermission = false;
  hasTranscriptionDeletePermission = false;
  pendingDeleteItem: TranscriptionDto | null = null;
  deleteConfirmationTitle = '';
  actionLabel = 'Action';
  untitledTranscriptionLabel = 'Untitled transcription';

  totalCount = 0;
  page = 1;
  pageSize = 10;
  pageSizeOptions = [10, 25, 50, 100];

  constructor(
    private transcriptionService: TranscriptionService,
    private permissionService: PermissionService,
    private localizationService: LocalizationService,
    private modalService: NgbModal
  ) {
    this.actionLabel = this.t('Administration::Transcription:ActionLabel', 'Action');
    this.untitledTranscriptionLabel = this.t('Administration::Transcription:UntitledTranscription', 'Untitled transcription');
  }

  ngOnInit(): void {
    this.hasTranscriptionCreatePermission = this.permissionService.getGrantedPolicy('Workflows.Transcriptions.Create');
    this.hasTranscriptionViewPermission = this.permissionService.getGrantedPolicy('Workflows.Transcriptions.View');
    this.hasTranscriptionUpdatePermission = this.permissionService.getGrantedPolicy('Workflows.Transcriptions.Update');
    this.hasTranscriptionDeletePermission = this.permissionService.getGrantedPolicy('Workflows.Transcriptions.Delete');
    this.loadTranscriptions();

  }

  get filteredTranscriptions(): TranscriptionDto[] {
    return this.transcriptions;
  }

  onTitleSearch(value: string): void {
    this.searchTitle = value;
    this.page = 1;
    this.loadTranscriptions();
  }

  onDateFromSearch(value: string): void {
    this.searchDateFrom = value;
    this.page = 1;
    this.loadTranscriptions();
  }

  onDateToSearch(value: string): void {
    this.searchDateTo = value;
    this.page = 1;
    this.loadTranscriptions();
  }

  clearFilters(): void {
    this.searchTitle = '';
    this.searchDate = '';
    this.searchDateFrom = '';
    this.searchDateTo = '';
    this.page = 1;
    this.loadTranscriptions();
  }

  deleteTranscription(item: TranscriptionDto): void {
    if (!item?.id || this.deletingId) {
      return;
    }

    this.pendingDeleteItem = item;
    this.deleteConfirmationTitle = item.title?.trim() || this.untitledTranscriptionLabel;

    const modalRef = this.modalService.open(this.deleteTranscriptionModal, {
      centered: true,
      backdrop: 'static',
      size: 'md',
    });

    modalRef.result.then(
      () => this.confirmDeleteTranscription(),
      () => {
        this.pendingDeleteItem = null;
        this.deleteConfirmationTitle = '';
      }
    );
  }

  confirmDeleteTranscription(): void {
    if (!this.pendingDeleteItem?.id) {
      return;
    }

    const item = this.pendingDeleteItem;
    const itemId = item.id;
    if (!itemId) {
      return;
    }

    this.deletingId = itemId;
    this.error = null;

    this.transcriptionService.delete(itemId).subscribe({
      next: () => {
        this.transcriptions = this.transcriptions.filter(x => x.id !== item.id);
        this.deletingId = null;
        this.pendingDeleteItem = null;
        this.deleteConfirmationTitle = '';
      },
      error: () => {
        this.error = this.t('Administration::Transcription:DeleteFailedLabel', 'Unable to delete transcription.');
        this.deletingId = null;
        this.pendingDeleteItem = null;
        this.deleteConfirmationTitle = '';
      },
    });
  }

  private t(key: string, fallback: string): string {
    const value = this.localizationService.instant(key);
    return value && value !== key ? value : fallback;
  }

  private loadTranscriptions(): void {
    this.loading = true;
    this.error = null;

    this.transcriptionService.getList({
      skipCount: (this.page - 1) * this.pageSize,
      maxResultCount: this.pageSize,
      sorting: 'creationTime desc',
      title: this.searchTitle.trim() || undefined,
      dateFrom: this.searchDateFrom || undefined,
      dateTo: this.searchDateTo || undefined,
    }).subscribe({
      next: result => {
        this.transcriptions = result.items ?? [];
        this.totalCount = result.totalCount ?? 0;

        if (this.totalCount > 0 && this.page > this.totalPages) {
          this.page = this.totalPages;
          this.loadTranscriptions();
          return;
        }

        this.loading = false;
      },
      error: () => {
        this.error = 'Unable to load transcriptions.';
        this.transcriptions = [];
        this.totalCount = 0;
        this.loading = false;
      },
    });
  }

  private toDateInputValue(value?: string): string {
    if (!value) {
      return '';
    }

    const date = new Date(value);
    if (Number.isNaN(date.getTime())) {
      return '';
    }

    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }

  onPageChange(page: number): void {
    if (page < 1 || page === this.page) {
      return;
    }

    this.page = page;
    this.loadTranscriptions();
  }

  onPageSizeChange(value: string): void {
    const pageSize = Number(value);
    if (!Number.isFinite(pageSize) || pageSize <= 0) {
      return;
    }

    this.pageSize = pageSize;
    this.page = 1;
    this.loadTranscriptions();
  }

  get totalPages(): number {
    return Math.max(1, Math.ceil(this.totalCount / this.pageSize));
  }

  get pageNumbers(): number[] {
    const pages: number[] = [];
    const start = Math.max(1, this.page - 2);
    const end = Math.min(this.totalPages, start + 4);

    for (let pageNumber = start; pageNumber <= end; pageNumber++) {
      pages.push(pageNumber);
    }

    return pages;
  }

  get firstResultNumber(): number {
    return this.totalCount === 0 ? 0 : (this.page - 1) * this.pageSize + 1;
  }

  get lastResultNumber(): number {
    return Math.min(this.page * this.pageSize, this.totalCount);
  }

  isActiveStatus(status?: string): boolean {
    const normalized = (status || '').trim().toLowerCase();
    return normalized !== '' && ![
      'finished', 'done', 'completed', 'success', 'successful', 'succeeded',
      'failed', 'submissionfailed', 'error'
    ].includes(normalized);
  }
}
