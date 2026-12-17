import { LocalizationService } from '@abp/ng.core';
import { Component, OnDestroy, OnInit } from '@angular/core';
import { Subject, takeUntil } from 'rxjs';
import { CorrespondenceDetails, CorrespondenceList, CorrespondenceListItem, IncomingCorrespondenceService } from '../../proxy/workflow/incoming-correspondences/incoming-correspondence.service';

@Component({
  selector: 'app-incoming-correspondence',
  templateUrl: './incoming-correspondence.component.html',
  styleUrl: './incoming-correspondence.component.scss'
})
export class IncomingCorrespondenceComponent implements OnInit, OnDestroy {
  page: CorrespondenceList | null = null;
  selected: CorrespondenceListItem | null = null;
  details: CorrespondenceDetails | null = null;
  loading = false;
  loadingDetails = false;
  listError = false;
  detailsError = false;
  private listVersion = 0;
  private detailsVersion = 0;
  private readonly destroyed = new Subject<void>();

  constructor(private readonly api: IncomingCorrespondenceService, private readonly localization: LocalizationService) {}

  ngOnInit(): void { this.load(); }
  ngOnDestroy(): void { this.destroyed.next(); this.destroyed.complete(); }

  load(skip = 0): void {
    if (skip < 0 || skip > 10000) return;
    const version = ++this.listVersion;
    this.loading = true;
    this.listError = false;
    this.api.getList(skip, { skipHandleError: true }).pipe(takeUntil(this.destroyed)).subscribe({
      next: page => { if (version === this.listVersion) { this.page = page; this.loading = false; } },
      error: () => { if (version === this.listVersion) { this.listError = true; this.loading = false; } },
    });
  }

  select(item: CorrespondenceListItem, skip = 0): void {
    if (skip < 0 || skip > 10000) return;
    const version = ++this.detailsVersion;
    this.selected = item;
    this.details = null;
    this.loadingDetails = true;
    this.detailsError = false;
    this.api.get(item.id, skip, { skipHandleError: true }).pipe(takeUntil(this.destroyed)).subscribe({
      next: details => { if (version === this.detailsVersion) { this.details = details; this.loadingDetails = false; } },
      error: () => { if (version === this.detailsVersion) { this.detailsError = true; this.loadingDetails = false; } },
    });
  }

  t(key: string, fallback: string): string {
    const translated = this.localization.instant(`Administration::Correspondence:${key}`);
    return translated && translated !== `Administration::Correspondence:${key}` ? translated : fallback;
  }
}
