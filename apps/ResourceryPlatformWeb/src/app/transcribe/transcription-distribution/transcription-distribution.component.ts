import { Component, OnDestroy, OnInit, TemplateRef, ViewChild } from '@angular/core';
import { LocalizationService } from '@abp/ng.core';
import { FormBuilder, Validators } from '@angular/forms';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { GetIdentityUsersInput, IdentityUserDto, IdentityUserService } from '@abp/ng.identity/proxy';
import { Subject, Subscription, debounceTime, distinctUntilChanged, switchMap, EMPTY } from 'rxjs';
import { TranscriptionDistributionDto, TranscriptionDistributionService } from '../../proxy/workflow/transcriptions';

@Component({
  selector: 'app-transcription-distribution',
  templateUrl: './transcription-distribution.component.html',
  styleUrls: ['./transcription-distribution.component.scss'],
})
export class TranscriptionDistributionComponent implements OnInit, OnDestroy {
  @ViewChild('distributionModal') distributionModal!: TemplateRef<unknown>;

  recipients: TranscriptionDistributionDto[] = [];
  tenantUsers: IdentityUserDto[] = [];
  loading = false;
  saving = false;
  editingId: string | null = null;
  error: string | null = null;
  search = '';
  tenantPopupOpen = false;
  tenantSearchLoading = false;

  private tenantSearchSubject = new Subject<string>();
  private tenantSearchSubscription?: Subscription;

  distributionForm = this.fb.group({
    email: ['', [Validators.required, Validators.email]],
    firstName: [''],
    surname: [''],
    phoneNumber: [''],
    receivesCompletionNotification: [true],
  });

  constructor(
    private fb: FormBuilder,
    private modalService: NgbModal,
    private distributionService: TranscriptionDistributionService,
    private identityUserService: IdentityUserService,
    private localization: LocalizationService,
  ) {}

  ngOnInit(): void {
    this.loadRecipients();
    this.tenantSearchSubscription = this.tenantSearchSubject.pipe(
      debounceTime(300),
      distinctUntilChanged(),
      switchMap(search => {
        const filter = search.trim();
        if (!filter) {
          this.tenantSearchLoading = false;
          this.tenantUsers = [];
          this.tenantPopupOpen = false;
          return EMPTY;
        }

        this.tenantSearchLoading = true;
        const input: GetIdentityUsersInput = {
          skipCount: 0,
          maxResultCount: 100,
          sorting: 'surname asc',
          filter,
        };
        return this.identityUserService.getList(input);
      }),
    ).subscribe({
      next: result => {
        this.tenantUsers = (result.items ?? []).filter(user => !!user.email);
        this.tenantSearchLoading = false;
      },
      error: () => {
        this.tenantUsers = [];
        this.tenantSearchLoading = false;
      },
    });
  }

  ngOnDestroy(): void {
    this.tenantSearchSubscription?.unsubscribe();
  }

  loadRecipients(): void {
    this.loading = true;
    this.error = null;
    this.distributionService.getList().subscribe({
      next: recipients => {
        this.recipients = recipients;
        this.loading = false;
      },
      error: () => {
        this.error = this.localization.instant('Administration::Transcription:DistributionUiLoadError');
        this.loading = false;
      },
    });
  }

  openCreateModal(): void {
    this.editingId = null;
    this.search = '';
    this.tenantUsers = [];
    this.tenantPopupOpen = false;
    this.tenantSearchLoading = false;
    this.distributionForm.reset({
      email: '', firstName: '', surname: '', phoneNumber: '', receivesCompletionNotification: true,
    });
    this.modalService.open(this.distributionModal, { centered: true, size: 'lg', backdrop: 'static' });
  }

  openEditModal(recipient: TranscriptionDistributionDto): void {
    this.editingId = recipient.id;
    this.tenantPopupOpen = false;
    this.distributionForm.reset({
      email: recipient.email,
      firstName: recipient.firstName,
      surname: recipient.surname,
      phoneNumber: recipient.phoneNumber,
      receivesCompletionNotification: recipient.receivesCompletionNotification,
    });
    this.modalService.open(this.distributionModal, { centered: true, size: 'lg', backdrop: 'static' });
  }

  onTenantSearchChange(value: string): void {
    this.search = value;
    const hasSearchText = !!value.trim();
    this.tenantPopupOpen = hasSearchText;
    if (!hasSearchText) {
      this.tenantUsers = [];
      this.tenantSearchLoading = false;
    }
    this.tenantSearchSubject.next(value);
  }

  loadTenantUsers(): void {
    if (!this.search.trim()) {
      this.tenantPopupOpen = false;
      this.tenantUsers = [];
      return;
    }
    this.tenantPopupOpen = true;
    this.tenantSearchSubject.next(this.search);
  }

  selectTenantUser(user: IdentityUserDto): void {
    if (!user.email) return;
    this.distributionForm.patchValue({
      email: user.email,
      firstName: user.name ?? '',
      surname: user.surname ?? '',
      phoneNumber: user.phoneNumber ?? '',
    });
    this.search = [user.name, user.surname].filter(Boolean).join(' ');
    this.tenantPopupOpen = false;
    this.tenantUsers = [];
  }

  save(modal: { close: () => void }): void {
    if (this.distributionForm.invalid) {
      this.distributionForm.markAllAsTouched();
      return;
    }
    const value = this.distributionForm.getRawValue();
    const input = {
      email: value.email?.trim() ?? '',
      firstName: value.firstName?.trim() ?? '',
      surname: value.surname?.trim() ?? '',
      phoneNumber: value.phoneNumber?.trim() ?? '',
      receivesCompletionNotification: value.receivesCompletionNotification ?? true,
    };
    this.saving = true;
    const request = this.editingId
      ? this.distributionService.update(this.editingId, input)
      : this.distributionService.create(input);
    request.subscribe({
      next: () => {
        this.saving = false;
        modal.close();
        this.loadRecipients();
      },
      error: () => {
        this.saving = false;
        this.error = this.localization.instant('Administration::Transcription:DistributionUiSaveError');
      },
    });
  }

  deleteRecipient(recipient: TranscriptionDistributionDto): void {
    const confirmationTemplate = this.localization.instant('Administration::Transcription:DistributionUiDeleteConfirm');
    const confirmation = confirmationTemplate.replace('{0}', recipient.email);
    if (!window.confirm(confirmation)) return;
    this.distributionService.delete(recipient.id).subscribe({
      next: () => { this.recipients = this.recipients.filter(x => x.id !== recipient.id); },
      error: () => { this.error = this.localization.instant('Administration::Transcription:DistributionUiDeleteError'); },
    });
  }
}
