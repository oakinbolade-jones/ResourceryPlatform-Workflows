import { PermissionService } from '@abp/ng.core';
import { Component, OnDestroy, OnInit } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { Subject, takeUntil } from 'rxjs';
import { ServiceDto, WorkflowService } from '../proxy/workflow/services';

@Component({ selector: 'app-service-catalogue-detail', templateUrl: './service-catalogue-detail.component.html', styleUrls: ['./service-catalogue.scss'] })
export class ServiceCatalogueDetailComponent implements OnInit, OnDestroy {
  service: ServiceDto | null = null;
  loading = false;
  error = false;
  readonly canUpdate: boolean;
  private readonly destroyed = new Subject<void>();

  constructor(private api: WorkflowService, private route: ActivatedRoute, permissions: PermissionService) {
    this.canUpdate = permissions.getGrantedPolicy('Workflows.Services.Update');
  }

  ngOnInit(): void { this.load(); }
  ngOnDestroy(): void { this.destroyed.next(); this.destroyed.complete(); }

  load(): void {
    if (this.loading) return;
    this.loading = true;
    this.error = false;
    this.api.get(this.route.snapshot.paramMap.get('id')!, { skipHandleError: true }).pipe(takeUntil(this.destroyed)).subscribe({
      next: service => { this.service = service; this.loading = false; },
      error: () => { this.service = null; this.error = true; this.loading = false; },
    });
  }
}