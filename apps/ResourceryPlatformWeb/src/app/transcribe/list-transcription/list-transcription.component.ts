import { Component, OnInit, TemplateRef, ViewChild } from '@angular/core';
import { ConfigStateService, LocalizationService, PermissionService } from '@abp/ng.core';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranscriptionDto, TranscriptionService, TranscriptionDistributionDto, TranscriptionDistributionService } from '../../proxy/workflow/transcriptions';
@Component({
  selector: 'app-list-transcription',
  templateUrl: './list-transcription.component.html',
  styleUrls: ['./list-transcription.component.scss'],
})
export class ListTranscriptionComponent implements OnInit {
  @ViewChild('deleteTranscriptionModal') deleteTranscriptionModal!: TemplateRef<unknown>;
  @ViewChild('shareTranscriptionModal') shareTranscriptionModal!: TemplateRef<unknown>;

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
  currentUserId: string | null = null;
  isDcpAdministrator = false;
  pendingDeleteItem: TranscriptionDto | null = null;
  deleteConfirmationTitle = '';
  actionLabel = 'Action';
  untitledTranscriptionLabel = 'Untitled transcription';

  distributionRecipients: TranscriptionDistributionDto[] = [];
  selectedDistributionIds = new Set<string>();
  sharingTranscription: TranscriptionDto | null = null;
  sharing = false;
  distributionLoading = false;
  recipientSearch = '';
  recipientDraft = '';
  selectedRecipientEmails = new Set<string>();
  totalCount = 0;
  page = 1;
  pageSize = 10;
  pageSizeOptions = [10, 25, 50, 100];

  constructor(
    private transcriptionService: TranscriptionService,
    private configStateService: ConfigStateService,
    private permissionService: PermissionService,
    private localizationService: LocalizationService,
    private modalService: NgbModal,
    private distributionService: TranscriptionDistributionService
  ) {
    this.actionLabel = this.t('Administration::Transcription:ActionLabel', 'Action');
    this.untitledTranscriptionLabel = this.t('Administration::Transcription:UntitledTranscription', 'Untitled transcription');
  }

  ngOnInit(): void {
    this.hasTranscriptionCreatePermission = this.permissionService.getGrantedPolicy('Workflows.Transcriptions.Create');
    this.hasTranscriptionViewPermission = this.permissionService.getGrantedPolicy('Workflows.Transcriptions.View');
    this.hasTranscriptionUpdatePermission = this.permissionService.getGrantedPolicy('Workflows.Transcriptions.Update');
    this.hasTranscriptionDeletePermission = this.permissionService.getGrantedPolicy('Workflows.Transcriptions.Delete');
    this.resolveCurrentUserContext();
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
    if (!item?.id || this.deletingId || !this.canDeleteTranscription(item)) {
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
    if (!this.canDeleteTranscription(item)) {
      this.error = 'You are not allowed to delete this transcription.';
      this.pendingDeleteItem = null;
      this.deleteConfirmationTitle = '';
      return;
    }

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

  openShareModal(item: TranscriptionDto): void {
    this.sharingTranscription = item;
    this.selectedDistributionIds.clear();
    this.recipientDraft = '';
    this.selectedRecipientEmails.clear();
    this.distributionLoading = true;
    this.distributionService.getList().subscribe({
      next: recipients => {
        this.distributionRecipients = recipients.filter(x => x.receivesCompletionNotification);
        this.distributionLoading = false;
        this.modalService.open(this.shareTranscriptionModal, { centered: true, size: 'lg' });
      },
      error: () => {
        this.distributionLoading = false;
        this.error = 'Unable to load distribution recipients.';
      }
    });
  }

  toggleRecipient(id: string, checked: boolean): void {
    checked ? this.selectedDistributionIds.add(id) : this.selectedDistributionIds.delete(id);
  }

  toggleAllRecipients(checked: boolean): void {
    this.selectedDistributionIds.clear();
    if (checked) this.distributionRecipients.forEach(x => this.selectedDistributionIds.add(x.id));
  }

  isAllRecipientsSelected(): boolean {
    return this.distributionRecipients.length > 0 && this.distributionRecipients.every(x => this.selectedDistributionIds.has(x.id));
  }

  isRecipientSelected(id: string): boolean {
    return this.selectedDistributionIds.has(id);
  }

  get filteredDistributionRecipients(): TranscriptionDistributionDto[] {
    const search = this.recipientSearch.trim().toLowerCase();
    if (!search) return this.distributionRecipients;
    return this.distributionRecipients.filter(recipient =>
      `${recipient.firstName} ${recipient.surname} ${recipient.email}`.toLowerCase().includes(search)
    );
  }

  addRecipientDraft(): void {
    const email = this.recipientDraft.trim();
    if (!email || !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) return;
    this.selectedRecipientEmails.add(email);
    this.recipientDraft = '';
  }

  removeRecipientEmail(email: string): void {
    this.selectedRecipientEmails.delete(email);
  }

  selectedRecipientCount(): number {
    return this.selectedDistributionIds.size + this.selectedRecipientEmails.size;
  }

  canViewTranscription(item: TranscriptionDto): boolean {
    return !!item?.id;
  }

  canEditTranscription(item: TranscriptionDto): boolean {
    return this.isDcpAdministrator || this.isTranscriptOwner(item);
  }

  canDeleteTranscription(item: TranscriptionDto): boolean {
    return this.isDcpAdministrator || this.isTranscriptOwner(item);
  }

  private isTranscriptOwner(item: TranscriptionDto): boolean {
    const creatorId = this.normalizeId(item?.creatorId);
    const currentUserId = this.normalizeId(this.currentUserId);
    return !!creatorId && !!currentUserId && creatorId === currentUserId;
  }

  private resolveCurrentUserContext(): void {
    const currentUser = this.configStateService.getOne('currentUser');
    this.currentUserId = currentUser?.id ?? null;

    const roles = (currentUser?.roles ?? []) as string[];
    this.isDcpAdministrator = roles.some(role => this.isDcpAdministratorRole(role));
  }

  private isDcpAdministratorRole(role: string | null | undefined): boolean {
    const value = (role ?? '').trim().toLowerCase();
    if (!value) return false;

    // Matches role names like "DCP Administrator" and close variants.
    return value.includes('dcp') && (value.includes('administrator') || value.includes('admin'));
  }

  private normalizeId(value: string | null | undefined): string {
    return (value ?? '').trim().toLowerCase();
  }

  shareTranscription(modal: { close: () => void }): void {
    if (!this.sharingTranscription?.id || this.selectedRecipientCount() === 0) return;
    this.sharing = true;
    this.distributionService.share({
      transcriptionId: this.sharingTranscription.id,
      distributionIds: Array.from(this.selectedDistributionIds),
      recipientEmails: Array.from(this.selectedRecipientEmails),
    }).subscribe({
      next: () => { this.sharing = false; modal.close(); },
      error: () => { this.sharing = false; this.error = 'Unable to share transcription.'; }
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
