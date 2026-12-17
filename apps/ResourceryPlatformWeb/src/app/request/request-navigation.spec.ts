import { eLayoutType, LocalizationService, RoutesService } from '@abp/ng.core';
import { FormBuilder } from '@angular/forms';
import { Router } from '@angular/router';
import { throwError } from 'rxjs';
import { IncomingCorrespondenceService } from '../proxy/workflow/incoming-correspondences/incoming-correspondence.service';
import { RequestService } from '../proxy/workflow/requests/request.service';
import { WorkflowService } from '../proxy/workflow/services/workflow.service';
import { APP_ROUTE_PROVIDER } from '../route.provider';
import { AppPopupService } from '../shared/services/app-popup.service';
import { RequestComponent } from './request.component';

describe('Service Request route and service permissions', () => {
  let workflow: jasmine.SpyObj<WorkflowService>;
  let router: jasmine.SpyObj<Router>;
  let component: RequestComponent;

  beforeEach(() => {
    workflow = jasmine.createSpyObj('WorkflowService', ['getList']);
    router = jasmine.createSpyObj('Router', ['navigate']);
    component = new RequestComponent(new FormBuilder(), workflow,
      jasmine.createSpyObj<RequestService>('RequestService', ['create']),
      jasmine.createSpyObj<IncomingCorrespondenceService>('IncomingCorrespondenceService', ['submit']),
      jasmine.createSpyObj<AppPopupService>('AppPopupService', ['show']),
      jasmine.createSpyObj<LocalizationService>('LocalizationService', ['instant']), router);
  });

  it('registers the request route with ABP application layout and no permission policy', () => {
    const routes = jasmine.createSpyObj<RoutesService>('RoutesService', ['add']);
    APP_ROUTE_PROVIDER[0].useFactory(routes)();
    const request = routes.add.calls.mostRecent().args[0].find(route => route.path === '/request');
    expect(request).toBeDefined();
    expect(request?.layout).toBe(eLayoutType.application);
    expect(request?.requiredPolicy).toBeFalsy();
  });

  it('handles a permission failure without displaying a message or navigating away', () => {
    workflow.getList.and.returnValue(throwError(() => ({ status: 403 })));
    component.ngOnInit();
    expect(workflow.getList).toHaveBeenCalledWith({ skipHandleError: true });
    expect(component.services).toEqual([]);
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('handles an authentication failure without adding request-page sign-in messaging', () => {
    workflow.getList.and.returnValue(throwError(() => ({ status: 401 })));
    component.loadServices();
    expect(component.services).toEqual([]);
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('handles network or server failures without adding request-page retry messaging', () => {
    workflow.getList.and.returnValue(throwError(() => ({ status: 500 })));
    component.loadServices();
    expect(router.navigate).not.toHaveBeenCalled();
  });
});