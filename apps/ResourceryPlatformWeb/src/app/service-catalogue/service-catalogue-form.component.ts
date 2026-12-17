import { PermissionService } from '@abp/ng.core';
import { Component, OnDestroy, OnInit } from '@angular/core';
import { AbstractControl, FormBuilder, ValidationErrors, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { Subject, takeUntil } from 'rxjs';
import { CreateUpdateServiceDto, ServiceCenterDto, ServiceCenterService, WorkflowService } from '../proxy/workflow/services';

function nonBlank(control: AbstractControl): ValidationErrors | null {
  return typeof control.value === 'string' && control.value.trim().length ? null : { required: true };
}

@Component({ selector: 'app-service-catalogue-form', templateUrl: './service-catalogue-form.component.html', styleUrls: ['./service-catalogue.scss'] })
export class ServiceCatalogueFormComponent implements OnInit, OnDestroy {
  readonly id = this.route.snapshot.paramMap.get('id');
  readonly canReadCenters: boolean;
  centers: ServiceCenterDto[] = [];
  centersLoading = false;
  centersError = false;
  loading = false;
  loadError = false;
  saving = false;
  saveError = false;
  readonly form = this.fb.nonNullable.group({
    serviceCenterId: ['', [nonBlank, Validators.pattern(/^(?!00000000-0000-0000-0000-000000000000$)[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i)]],
    name: ['', [nonBlank, Validators.maxLength(128)]],
    code: ['', [nonBlank, Validators.maxLength(128)]],
    displayName: ['', [nonBlank, Validators.maxLength(256)]],
    description: ['', [nonBlank, Validators.maxLength(1024)]],
    isActive: [true],
  });
  private readonly destroyed = new Subject<void>();

  constructor(private fb: FormBuilder, private api: WorkflowService, private centerApi: ServiceCenterService,
    private route: ActivatedRoute, private router: Router, permissions: PermissionService) {
    this.canReadCenters = permissions.getGrantedPolicy('Workflows.ServiceCenters');
  }

  ngOnInit(): void {
    if (this.canReadCenters) this.loadCenters();
    if (this.id) this.loadService();
  }
  ngOnDestroy(): void { this.destroyed.next(); this.destroyed.complete(); }

  loadCenters(): void {
    if (this.centersLoading) return;
    this.centersLoading = true;
    this.centersError = false;
    this.centerApi.getList({ skipHandleError: true }).pipe(takeUntil(this.destroyed)).subscribe({
      next: centers => { this.centers = centers; this.centersLoading = false; },
      error: () => { this.centers = []; this.centersError = true; this.centersLoading = false; },
    });
  }

  loadService(): void {
    if (!this.id || this.loading) return;
    this.loading = true;
    this.loadError = false;
    this.api.get(this.id, { skipHandleError: true }).pipe(takeUntil(this.destroyed)).subscribe({
      next: service => {
        this.form.patchValue({ serviceCenterId: service.serviceCenterId || '', name: service.name || '', code: service.code || '', displayName: service.displayName || '', description: service.description || '', isActive: service.isActive });
        this.loading = false;
      },
      error: () => { this.loadError = true; this.loading = false; },
    });
  }

  get centerIsMissing(): boolean {
    const id = this.form.controls.serviceCenterId.value;
    return !!id && !this.centers.some(center => center.id === id);
  }

  save(): void {
    if (this.saving || this.loading || this.loadError) return;
    this.form.markAllAsTouched();
    if (this.form.invalid) return;
    const value = this.form.getRawValue();
    const input: CreateUpdateServiceDto = { serviceCenterId: value.serviceCenterId, name: value.name.trim(), code: value.code.trim(), displayName: value.displayName.trim(), description: value.description.trim(), isActive: value.isActive };
    this.saving = true;
    this.saveError = false;
    const request = this.id ? this.api.update(this.id, input, { skipHandleError: true }) : this.api.create(input, { skipHandleError: true });
    request.pipe(takeUntil(this.destroyed)).subscribe({
      next: service => { this.saving = false; void this.router.navigate(['/service-catalogue', service.id]); },
      error: () => { this.saving = false; this.saveError = true; },
    });
  }
}