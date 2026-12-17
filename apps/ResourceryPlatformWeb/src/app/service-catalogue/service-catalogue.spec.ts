import { PermissionService } from '@abp/ng.core';
import { FormBuilder } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { ServiceCenterService, ServiceDto, WorkflowService } from '../proxy/workflow/services';
import { ServiceCatalogueFormComponent } from './service-catalogue-form.component';
import { ServiceCatalogueListComponent } from './service-catalogue-list.component';

describe('legacy service catalogue', () => {
  const centerId = 'c0d0e0f0-1234-4321-8765-123456789abc';
  const serviceId = 'b0d0e0f0-1234-4321-8765-123456789abc';
  let api: jasmine.SpyObj<WorkflowService>;
  let centers: jasmine.SpyObj<ServiceCenterService>;
  let permissions: jasmine.SpyObj<PermissionService>;
  let router: jasmine.SpyObj<Router>;

  beforeEach(() => {
    api = jasmine.createSpyObj('WorkflowService', ['getList', 'get', 'create', 'update']);
    centers = jasmine.createSpyObj('ServiceCenterService', ['getList']);
    permissions = jasmine.createSpyObj('PermissionService', ['getGrantedPolicy']);
    router = jasmine.createSpyObj('Router', ['navigate']);
    router.navigate.and.resolveTo(true);
    permissions.getGrantedPolicy.and.returnValue(false);
  });

  function form(id: string | null): ServiceCatalogueFormComponent {
    const route = { snapshot: { paramMap: { get: () => id } } } as unknown as ActivatedRoute;
    return new ServiceCatalogueFormComponent(new FormBuilder(), api, centers, route, router, permissions);
  }

  it('creates only the supported fields and does not request centers without permission', () => {
    const component = form(null);
    api.create.and.returnValue(of({ id: serviceId } as ServiceDto));
    component.ngOnInit();
    component.form.setValue({ serviceCenterId: centerId, name: ' Internal ', code: ' CODE ', displayName: ' Display ', description: ' Description ', isActive: false });
    component.save();
    expect(centers.getList).not.toHaveBeenCalled();
    expect(api.create).toHaveBeenCalledWith({ serviceCenterId: centerId, name: 'Internal', code: 'CODE', displayName: 'Display', description: 'Description', isActive: false }, { skipHandleError: true });
    expect(router.navigate).toHaveBeenCalledWith(['/service-catalogue', serviceId]);
  });

  it('loads and updates a service without losing its center or active state', () => {
    const component = form(serviceId);
    api.get.and.returnValue(of({ id: serviceId, serviceCenterId: centerId, name: 'Name', code: 'Code', displayName: 'Display', description: 'Description', isActive: false } as ServiceDto));
    api.update.and.returnValue(of({ id: serviceId } as ServiceDto));
    component.ngOnInit();
    component.save();
    expect(api.update).toHaveBeenCalledWith(serviceId, { serviceCenterId: centerId, name: 'Name', code: 'Code', displayName: 'Display', description: 'Description', isActive: false }, { skipHandleError: true });
  });

  it('rejects whitespace and invalid center IDs and retains input after a save error', () => {
    const component = form(null);
    component.form.setValue({ serviceCenterId: 'bad', name: ' ', code: 'Code', displayName: 'Display', description: 'Description', isActive: true });
    component.save();
    expect(api.create).not.toHaveBeenCalled();
    component.form.patchValue({ serviceCenterId: centerId, name: 'Name' });
    api.create.and.returnValue(throwError(() => new Error('failed')));
    component.save();
    expect(component.saveError).toBeTrue();
    expect(component.form.value.name).toBe('Name');
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('allows the existing center ID to be retained if the permitted lookup fails', () => {
    permissions.getGrantedPolicy.and.returnValue(true);
    centers.getList.and.returnValue(throwError(() => new Error('failed')));
    api.get.and.returnValue(of({ id: serviceId, serviceCenterId: centerId, name: 'Name', code: 'Code', displayName: 'Display', description: 'Description', isActive: true } as ServiceDto));
    const component = form(serviceId);
    component.ngOnInit();
    expect(component.centersError).toBeTrue();
    expect(component.form.controls.serviceCenterId.value).toBe(centerId);
    expect(component.form.valid).toBeTrue();
  });

  it('does not update a service that failed to load', () => {
    api.get.and.returnValue(throwError(() => new Error('failed')));
    const component = form(serviceId);
    component.ngOnInit();
    component.save();
    expect(component.loadError).toBeTrue();
    expect(api.update).not.toHaveBeenCalled();
  });

  it('distinguishes a failed list from an empty list and allows retry', () => {
    const component = new ServiceCatalogueListComponent(api, permissions);
    api.getList.and.returnValues(throwError(() => new Error('failed')), of([]));
    component.load();
    expect(component.error).toBeTrue();
    component.load();
    expect(component.error).toBeFalse();
    expect(component.services).toEqual([]);
    expect(component.loading).toBeFalse();
  });
});