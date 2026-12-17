import { PermissionService } from '@abp/ng.core';
import { Component, OnDestroy, OnInit } from '@angular/core';
import { Subject, takeUntil } from 'rxjs';
import { ServiceDto, WorkflowService } from '../proxy/workflow/services';

@Component({ selector: 'app-service-catalogue-list', templateUrl: './service-catalogue-list.component.html', styleUrls: ['./service-catalogue.scss'] })
export class ServiceCatalogueListComponent implements OnInit, OnDestroy {
  services: ServiceDto[] = [];
  loading = false;
  error = false;
  readonly canCreate: boolean;
  private readonly destroyed = new Subject<void>();

  constructor(private api: WorkflowService, permissions: PermissionService) {
    this.canCreate = permissions.getGrantedPolicy('Workflows.Services.Create');
  }

  ngOnInit(): void { this.load(); }
  ngOnDestroy(): void { this.destroyed.next(); this.destroyed.complete(); }

  load(): void {
    if (this.loading) return;
    this.loading = true;
    this.error = false;
    this.api.getList({ skipHandleError: true }).pipe(takeUntil(this.destroyed)).subscribe({
      next: items => { this.services = items; this.loading = false; },
      error: () => { this.error = true; this.loading = false; },
    });
  }
}