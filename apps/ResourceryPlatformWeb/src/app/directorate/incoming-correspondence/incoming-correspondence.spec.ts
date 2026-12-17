import { LocalizationService } from '@abp/ng.core';
import { FormBuilder } from '@angular/forms';
import { Router } from '@angular/router';
import { of, Subject, throwError } from 'rxjs';
import { IncomingCorrespondenceService } from '../../proxy/workflow/incoming-correspondences/incoming-correspondence.service';
import { RequestService } from '../../proxy/workflow/requests/request.service';
import { WorkflowService } from '../../proxy/workflow/services/workflow.service';
import { RequestComponent } from '../../request/request.component';
import { AppPopupService } from '../../shared/services/app-popup.service';
import { IncomingCorrespondenceComponent } from './incoming-correspondence.component';

describe('incoming correspondence pilot', () => {
  let api: jasmine.SpyObj<IncomingCorrespondenceService>;
  let localization: jasmine.SpyObj<LocalizationService>;
  let router: jasmine.SpyObj<Router>;

  beforeEach(() => {
    api = jasmine.createSpyObj('IncomingCorrespondenceService', ['submit', 'getList', 'get']);
    localization = jasmine.createSpyObj('LocalizationService', ['instant']);
    localization.instant.and.callFake((key: string) => key);
    router = jasmine.createSpyObj('Router', ['navigate']);
    router.navigate.and.resolveTo(true);
  });

  it('submits through the correspondence API and retries the same ID and payload after failure', () => {
    const requests = jasmine.createSpyObj<RequestService>('RequestService', ['create']);
    const component = new RequestComponent(new FormBuilder(), jasmine.createSpyObj<WorkflowService>('WorkflowService', ['getList']), requests, api,
      jasmine.createSpyObj<AppPopupService>('AppPopupService', ['show']), localization, router);
    component.services = [{ id: 'service-id', code: 'RICR', name: 'Incoming' } as any];
    component.requestForm.patchValue({ ServiceId: 'service-id', Description: 'Details' });
    component.onServiceChange();
    component.requestForm.patchValue({ RequestTitle: 'Subject' });
    api.submit.and.returnValues(throwError(() => new Error('connection lost')), of({ id: 'id', requestId: 'id' }));
    component.onSubmit();
    expect(component.correspondenceError).toContain('could not be confirmed');
    const first = api.submit.calls.mostRecent().args[0];
    component.requestForm.patchValue({ Description: 'Changed' });
    component.onSubmit();
    expect(api.submit).toHaveBeenCalledTimes(1);
    component.requestForm.patchValue({ Description: 'Details' });
    component.onSubmit();
    expect(api.submit.calls.mostRecent().args[0]).toEqual(first);
    expect(requests.create).not.toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/directorate/incoming-correspondence']);
  });

  it('distinguishes load errors from empty pages and retries', () => {
    const component = new IncomingCorrespondenceComponent(api, localization);
    api.getList.and.returnValues(throwError(() => new Error('failed')), of({ skipCount: 0, hasMore: false, items: [] }));
    component.load();
    expect(component.listError).toBeTrue();
    component.load();
    expect(component.listError).toBeFalse();
    expect(component.page?.items).toEqual([]);
  });

  it('ignores stale detail responses when a different record is selected', () => {
    const component = new IncomingCorrespondenceComponent(api, localization);
    const first = new Subject<any>();
    const second = new Subject<any>();
    api.get.and.returnValues(first, second);
    const item = (id: string) => ({ id, requestId: id, title: id, creationTime: '' });
    component.select(item('first'));
    component.select(item('second'));
    second.next({ id: 'second', requestId: 'second', skipCount: 0, hasMore: false, minutes: [] });
    first.next({ id: 'first', requestId: 'first', skipCount: 0, hasMore: false, minutes: [] });
    expect(component.details?.id).toBe('second');
    component.ngOnDestroy();
  });
});