/// <reference types="jasmine" />
import { CommonModule } from '@angular/common';
import { ConfigStateService, PermissionService, RestService } from '@abp/ng.core';
import { IdentityUserService } from '@abp/ng.identity/proxy';
import { Pipe, PipeTransform } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { BehaviorSubject, Subject, of, throwError } from 'rxjs';
import {
  ServiceWorkflowInstanceService, ServiceWorkflowService, ServiceWorkflowStepService,
  ServiceWorkflowTaskDto, ServiceWorkflowTaskService, ServiceWorkflowTaskStatus as Status,
} from '../proxy/workflow/service-workflows';
import { WorkflowTrackingComponent, sameId, taskTone } from './workflow-tracking.component';
import { IncomingCorrespondenceService } from '../proxy/workflow/incoming-correspondences/incoming-correspondence.service';

@Pipe({ name: 'abpLocalization' })
class TestLocalizationPipe implements PipeTransform {
  transform(value: { defaultValue: string }): string { return value.defaultValue; }
}

describe('legacy workflow tracking', () => {
  const me = 'a0d0e0f0-1234-4321-8765-123456789abc';
  const other = 'b0d0e0f0-1234-4321-8765-123456789abc';
  const task = (id: string, assigneeUserId?: string, extra: Partial<ServiceWorkflowTaskDto> = {}) =>
    ({ id, assigneeUserId, serviceWorkflowInstanceId: 'instance', serviceWorkflowStepId: 'step1', title: id, ...extra } as ServiceWorkflowTaskDto);
  let user$: BehaviorSubject<any>;
  let permissions: jasmine.SpyObj<PermissionService>;
  let tasks: jasmine.SpyObj<ServiceWorkflowTaskService>;
  let identityUsers: jasmine.SpyObj<IdentityUserService>;
  let correspondence: jasmine.SpyObj<IncomingCorrespondenceService>;
  let instances: jasmine.SpyObj<ServiceWorkflowInstanceService>;
  let workflows: jasmine.SpyObj<ServiceWorkflowService>;
  let steps: jasmine.SpyObj<ServiceWorkflowStepService>;
  let component: WorkflowTrackingComponent;

  beforeEach(() => {
    user$ = new BehaviorSubject<any>({ isAuthenticated: true, id: me, tenantId: 'default-tenant', name: 'Ada', surName: 'Doe' });
    permissions = jasmine.createSpyObj('PermissionService', ['getGrantedPolicy']);
    permissions.getGrantedPolicy.and.returnValue(true);
    tasks = jasmine.createSpyObj('ServiceWorkflowTaskService', ['getMyTasks', 'getList', 'getDashboardTasks']);
    identityUsers = jasmine.createSpyObj('IdentityUserService', ['get']);
    correspondence = jasmine.createSpyObj('IncomingCorrespondenceService', ['getDashboard']);
    correspondence.getDashboard.and.returnValue(of({ skipCount: 0, hasMore: false, items: [] }));
    identityUsers.get.and.callFake((id: string) => of({ id, name: id === other ? 'Grace' : 'Ada', surname: 'Doe', userName: id } as any));
    instances = jasmine.createSpyObj('ServiceWorkflowInstanceService', ['get']);
    workflows = jasmine.createSpyObj('ServiceWorkflowService', ['get']);
    steps = jasmine.createSpyObj('ServiceWorkflowStepService', ['get']);
    tasks.getDashboardTasks.and.returnValue(of({ totalCount: 0, items: [] }));
    component = new WorkflowTrackingComponent({ getOne$: () => user$.asObservable() } as unknown as ConfigStateService, permissions, tasks, correspondence, identityUsers, instances, workflows, steps);
  });

  afterEach(() => component.ngOnDestroy());

  it('requires an authenticated tenant and loads tenant-wide tasks instead of only personal tasks', () => {
    user$.next({ isAuthenticated: false, id: me });
    component.ngOnInit();
    expect(tasks.getDashboardTasks).not.toHaveBeenCalled();
    user$.next({ isAuthenticated: true, id: me, tenantId: '' });
    expect(tasks.getDashboardTasks).not.toHaveBeenCalled();
    tasks.getDashboardTasks.and.returnValue(of({ totalCount: 3, items: [task('mine', me.toUpperCase()), task('other', other), task('unassigned')] }));
    user$.next({ isAuthenticated: true, id: me, tenantId: 'default-tenant', name: 'Ada', surName: 'Doe' });
    expect(tasks.getDashboardTasks).toHaveBeenCalledOnceWith(0, 100, undefined, { skipHandleError: true });
    expect(tasks.getList).not.toHaveBeenCalled();
    expect(tasks.getMyTasks).not.toHaveBeenCalled();
    expect(component.tasks.map(x => x.id)).toEqual(['mine', 'other', 'unassigned']);
    expect(identityUsers.get).not.toHaveBeenCalledWith(me.toUpperCase());
    expect(identityUsers.get).toHaveBeenCalledWith(other);
    expect(sameId('', '')).toBeFalse();
  });

  it('cancels a stale list request and clears data when identity changes', () => {
    const pending = new Subject<any>();
    tasks.getDashboardTasks.and.returnValue(pending);
    component.ngOnInit();
    user$.next({ isAuthenticated: false });
    pending.next({ totalCount: 1, items: [task('old', me)] });
    expect(component.tasks).toEqual([]);
    expect(component.loading).toBeFalse();
    expect(component.identityMissing).toBeTrue();
  });

  it('distinguishes failure from empty and retries', () => {
    tasks.getDashboardTasks.and.returnValues(throwError(() => new Error('failed')), of({ totalCount: 0, items: [] }));
    component.ngOnInit();
    expect(component.error).toBeTrue();
    component.refresh();
    expect(component.error).toBeFalse();
    expect(component.tasks).toEqual([]);
  });

  it('loads ordered workflow steps and all authorized assignees for the instance', () => {
    const own = task('mine', me);
    tasks.getDashboardTasks.and.returnValue(of({ totalCount: 2, items: [own, task('other', other)] }));
    instances.get.and.returnValue(of({ id: 'instance', serviceWorkflowId: 'workflow' } as any));
    workflows.get.and.returnValue(of({ id: 'workflow', steps: [{ id: 'step2', name: 'Second', order: 2 }, { id: 'step1', name: 'First', order: 1 }] } as any));
    steps.get.and.callFake((id: string) => id === 'step1'
      ? of({ id, name: 'First', order: 1, tatType: 'Days', tatUnit: '2', output: 'Document' } as any)
      : throwError(() => new Error('failed')));
    component.ngOnInit();
    component.select(own);
    expect(component.steps.map(x => x.name)).toEqual(['First', 'Second']);
    expect(component.steps[0].output).toBe('Document');
    expect(component.stepDetailsUnavailable).toBeTrue();
    expect(component.tasksForStep(component.steps[0]).map(x => x.id)).toEqual(['mine', 'other']);
    expect(component.tasksForStep(component.steps[1])).toEqual([]);
  });

  it('does not fetch forbidden detail APIs or select tasks outside the filtered list', () => {
    const own = task('mine', me);
    tasks.getDashboardTasks.and.returnValue(of({ totalCount: 1, items: [own] }));
    permissions.getGrantedPolicy.and.returnValue(false);
    component.ngOnInit();
    component.select(task('other', other));
    expect(instances.get).not.toHaveBeenCalled();
    component.select(own);
    expect(component.detailUnavailable).toBeTrue();
    expect(instances.get).not.toHaveBeenCalled();
  });

  it('cancels in-flight detail requests on logout', () => {
    const own = task('mine', me);
    const pending = new Subject<any>();
    tasks.getDashboardTasks.and.returnValue(of({ totalCount: 1, items: [own] }));
    instances.get.and.returnValue(pending);
    component.ngOnInit();
    component.select(own);
    expect(component.detailLoading).toBeTrue();
    user$.next({ isAuthenticated: false });
    pending.next({ id: 'instance', serviceWorkflowId: 'workflow' });
    expect(component.selected).toBeUndefined();
    expect(component.instance).toBeUndefined();
    expect(workflows.get).not.toHaveBeenCalled();
  });

  it('uses the limited embedded steps without requesting step details when permission is missing', () => {
    const own = task('mine', me);
    tasks.getDashboardTasks.and.returnValue(of({ totalCount: 1, items: [own] }));
    permissions.getGrantedPolicy.and.callFake(policy => policy !== 'Workflows.ServiceWorkflowSteps');
    instances.get.and.returnValue(of({ id: 'instance', serviceWorkflowId: 'workflow' } as any));
    workflows.get.and.returnValue(of({ id: 'workflow', steps: [{ id: 'step1', name: 'First', order: 1 }] } as any));
    component.ngOnInit();
    component.select(own);
    expect(component.stepDetailsUnavailable).toBeTrue();
    expect(component.steps[0].name).toBe('First');
    expect(steps.get).not.toHaveBeenCalled();
  });

  it('uses only known statuses and valid due dates for colors', () => {
    const now = Date.parse('2026-01-02T00:00:00Z');
    expect(taskTone(task('x', me, { status: Status.Completed, dueDate: '2025-01-01' }), now)).toBe('completed');
    expect(taskTone(task('x', me, { status: Status.InProgress }), now)).toBe('progress');
    expect(taskTone(task('x', me, { status: Status.Pending, dueDate: '2026-01-01' }), now)).toBe('danger');
    expect(taskTone(task('x', me, { status: Status.Rejected, dueDate: '2025-01-01' }), now)).toBe('danger');
    expect(taskTone(task('x', me, { status: Status.Blocked }), now)).toBe('danger');
    expect(taskTone(task('x', me, { status: 99 as Status, dueDate: '2025-01-01' }), now)).toBe('neutral');
    expect(taskTone(task('x', me, { status: Status.Pending, dueDate: 'invalid' }), now)).toBe('neutral');
  });

  it('uses explicit blocked, in-progress, completed and unknown colors for workflow steps', () => {
    component.selected = task('selected', me);
    const step = { id: 'step1', order: 1 } as any;
    component.instanceTasks = [task('done', me, { status: Status.Completed })];
    expect(component.stepTone(step)).toBe('completed');
    component.instanceTasks.push(task('working', other, { status: Status.InProgress }));
    expect(component.stepTone(step)).toBe('progress');
    component.instanceTasks.push(task('blocked', other, { status: Status.Blocked }));
    expect(component.stepTone(step)).toBe('danger');
    component.instanceTasksTruncated = true;
    expect(component.stepTone(step)).toBe('neutral');
    component.instanceTasksTruncated = false;
    expect(component.stepTone({ id: 'other', order: 2 })).toBe('neutral');
  });

  it('displays real correspondence submission and unassigned review without inventing approval', async () => {
    correspondence.getDashboard.and.returnValue(of({ skipCount: 0, hasMore: false, items: [{
      id: 'record', requestId: 'request', title: 'Incoming letter', creationTime: '2026-01-01', revision: 0,
    }] }));
    await TestBed.configureTestingModule({
      imports: [CommonModule], declarations: [WorkflowTrackingComponent, TestLocalizationPipe],
      providers: [
        { provide: ConfigStateService, useValue: { getOne$: () => user$.asObservable() } },
        { provide: PermissionService, useValue: permissions }, { provide: ServiceWorkflowTaskService, useValue: tasks },
        { provide: IncomingCorrespondenceService, useValue: correspondence }, { provide: IdentityUserService, useValue: identityUsers },
        { provide: ServiceWorkflowInstanceService, useValue: instances }, { provide: ServiceWorkflowService, useValue: workflows },
        { provide: ServiceWorkflowStepService, useValue: steps },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(WorkflowTrackingComponent);
    fixture.detectChanges();
    const buttons = Array.from(fixture.nativeElement.querySelectorAll('.task-card')) as HTMLButtonElement[];
    buttons.find(button => button.textContent?.includes('Incoming letter'))!.click();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.correspondence-step.completed').textContent).toContain('Request submitted');
    expect(fixture.nativeElement.querySelector('.correspondence-step.progress').textContent).toContain('Unassigned');
    expect(fixture.nativeElement.querySelectorAll('.correspondence-step.neutral').length).toBe(2);
    expect(fixture.nativeElement.textContent).toContain('approval and delegation are not yet available');
    fixture.destroy();
  });

  it('renders the task and an accessible actor disclosure without leaking other tasks', async () => {
    const own = task('My task', me, { status: Status.InProgress });
    tasks.getDashboardTasks.and.returnValue(of({ totalCount: 2, items: [own, task('Other assignee task', other)] }));
    permissions.getGrantedPolicy.and.returnValue(false);
    await TestBed.configureTestingModule({
      imports: [CommonModule],
      declarations: [WorkflowTrackingComponent, TestLocalizationPipe],
      providers: [
        { provide: ConfigStateService, useValue: { getOne$: () => user$.asObservable() } },
        { provide: PermissionService, useValue: permissions },
        { provide: ServiceWorkflowTaskService, useValue: tasks },
        { provide: IncomingCorrespondenceService, useValue: correspondence },
        { provide: IdentityUserService, useValue: identityUsers },
        { provide: ServiceWorkflowInstanceService, useValue: instances },
        { provide: ServiceWorkflowService, useValue: workflows },
        { provide: ServiceWorkflowStepService, useValue: steps },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(WorkflowTrackingComponent);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('My task');
    expect(fixture.nativeElement.textContent).toContain('Other assignee task');
    fixture.nativeElement.querySelector('.task-card').click();
    fixture.detectChanges();
    const button: HTMLButtonElement = fixture.nativeElement.querySelector('.task-meta .actor-button');
    expect(button.getAttribute('aria-expanded')).toBe('false');
    button.click();
    fixture.detectChanges();
    expect(button.getAttribute('aria-expanded')).toBe('true');
    expect(fixture.nativeElement.querySelector('#actor-details').textContent).toContain('Ada Doe');
    fixture.componentInstance.showActor(task('unassigned'));
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('#actor-details').textContent).toContain('Unassigned');
    fixture.destroy();
  });

  it('renders a step matrix with only supported task states and actual step details', async () => {
    tasks.getDashboardTasks.and.returnValue(of({ totalCount: 1, items: [task('Finished', me, { status: Status.Completed })] }));
    tasks.getDashboardTasks.withArgs(0, 200, 'instance', { skipHandleError: true }).and.returnValue(of({ totalCount: 1, items: [task('Finished', me, { status: Status.Completed })] }));
    instances.get.and.returnValue(of({ id: 'instance', serviceWorkflowId: 'workflow', status: 1 } as any));
    workflows.get.and.returnValue(of({ id: 'workflow', name: 'Process', steps: [{ id: 'step1', name: 'Review', order: 1 }, { id: 'step2', name: 'Approve', order: 2 }] } as any));
    steps.get.and.callFake((id: string) => of(id === 'step1'
      ? { id, name: 'Review', order: 1, description: 'Examine document', output: 'Reviewed document', tatType: 'Days', tatUnit: '2' } as any
      : { id, name: 'Approve', order: 2 } as any));
    await TestBed.configureTestingModule({
      imports: [CommonModule], declarations: [WorkflowTrackingComponent, TestLocalizationPipe],
      providers: [
        { provide: ConfigStateService, useValue: { getOne$: () => user$.asObservable() } },
        { provide: PermissionService, useValue: permissions }, { provide: ServiceWorkflowTaskService, useValue: tasks },
        { provide: IncomingCorrespondenceService, useValue: correspondence },
        { provide: IdentityUserService, useValue: identityUsers },
        { provide: ServiceWorkflowInstanceService, useValue: instances }, { provide: ServiceWorkflowService, useValue: workflows },
        { provide: ServiceWorkflowStepService, useValue: steps },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(WorkflowTrackingComponent);
    fixture.detectChanges();
    fixture.nativeElement.querySelector('.task-card').click();
    fixture.detectChanges();
    const matrix: HTMLElement = fixture.nativeElement.querySelector('.matrix');
    expect(matrix.textContent).toContain('Examine document');
    expect(matrix.textContent).toContain('Reviewed document');
    expect(matrix.textContent).toContain('Days · 2');
    expect(matrix.querySelector('.status.completed')?.textContent).toContain('Completed');
    expect(matrix.querySelector('.status.neutral')?.textContent).toContain('Unknown');
    expect(matrix.textContent).toContain('Ada Doe');
    fixture.destroy();
  });
});

describe('scoped workflow task service', () => {
  it('uses the dedicated route without sending an assignee or changing the legacy route', () => {
    const rest = jasmine.createSpyObj<RestService>('RestService', ['request']);
    rest.request.and.returnValue(of([]));
    const service = new ServiceWorkflowTaskService(rest);

    service.getDashboardTasks(25, 50, 'instance-id', { skipHandleError: true });
    expect(rest.request).toHaveBeenCalledWith(
      { method: 'GET', url: '/api/workflow/service-workflow-tasks/dashboard', params: { skipCount: 25, maxResultCount: 50, serviceWorkflowInstanceId: 'instance-id' } },
      { apiName: 'Workflow', skipHandleError: true },
    );
    service.getMyTasks({ skipHandleError: true });
    expect(rest.request).toHaveBeenCalledWith(
      { method: 'GET', url: '/api/workflow/service-workflow-tasks/my-tasks' },
      { apiName: 'Workflow', skipHandleError: true },
    );
    service.getList();
    expect(rest.request).toHaveBeenCalledWith(
      { method: 'GET', url: '/api/workflow/service-workflow-tasks' },
      { apiName: 'Workflow' },
    );
  });
});