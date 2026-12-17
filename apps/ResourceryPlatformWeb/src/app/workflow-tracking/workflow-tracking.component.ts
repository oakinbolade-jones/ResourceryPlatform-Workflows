import { ConfigStateService, PermissionService } from '@abp/ng.core';
import { IdentityUserService } from '@abp/ng.identity/proxy';
import { Component, ElementRef, OnDestroy, OnInit, ViewChild } from '@angular/core';
import { BehaviorSubject, EMPTY, Subject, combineLatest, forkJoin, of } from 'rxjs';
import { catchError, map, mergeMap, switchMap, takeUntil } from 'rxjs/operators';
import { CorrespondenceDashboardItem, IncomingCorrespondenceService } from '../proxy/workflow/incoming-correspondences/incoming-correspondence.service';
import {
  ServiceWorkflowDto, ServiceWorkflowInstanceDto, ServiceWorkflowInstanceService,
  ServiceWorkflowInstanceStatus,
  ServiceWorkflowService, ServiceWorkflowStepDto, ServiceWorkflowStepService,
  ServiceWorkflowTaskDto, ServiceWorkflowTaskService, ServiceWorkflowTaskStatus,
} from '../proxy/workflow/service-workflows';

type Tone = 'completed' | 'progress' | 'danger' | 'neutral';

export function sameId(a?: string | null, b?: string | null): boolean {
  return !!a?.trim() && !!b?.trim() && a.trim().toLowerCase() === b.trim().toLowerCase();
}

// A due date is not an SLA. Unknown and terminal states are never inferred as overdue.
export function taskTone(task: ServiceWorkflowTaskDto, now = Date.now()): Tone {
  if (task.status === ServiceWorkflowTaskStatus.Blocked || task.status === ServiceWorkflowTaskStatus.Rejected) return 'danger';
  if (task.status === ServiceWorkflowTaskStatus.Completed) return 'completed';
  if (task.status === ServiceWorkflowTaskStatus.Pending || task.status === ServiceWorkflowTaskStatus.InProgress) {
    const due = task.dueDate ? Date.parse(task.dueDate) : NaN;
    if (Number.isFinite(due) && due < now) return 'danger';
    if (task.status === ServiceWorkflowTaskStatus.InProgress) return 'progress';
  }
  return 'neutral';
}

@Component({
  selector: 'app-workflow-tracking',
  templateUrl: './workflow-tracking.component.html',
  styleUrls: ['./workflow-tracking.component.scss'],
})
export class WorkflowTrackingComponent implements OnInit, OnDestroy {
  tasks: ServiceWorkflowTaskDto[] = [];
  instanceTasks: ServiceWorkflowTaskDto[] = [];
  correspondenceTasks: CorrespondenceDashboardItem[] = [];
  selectedCorrespondence?: CorrespondenceDashboardItem;
  correspondenceError = false;
  correspondenceHasMore = false;
  correspondenceSkipCount = 0;
  assigneeNames = new Map<string, string>();
  totalTaskCount = 0;
  nextSkipCount = 0;
  readonly taskPageSize = 100;
  selected?: ServiceWorkflowTaskDto;
  instance?: ServiceWorkflowInstanceDto;
  workflow?: ServiceWorkflowDto;
  steps: ServiceWorkflowStepDto[] = [];
  actor?: ServiceWorkflowTaskDto;
  currentUserId = '';
  currentUserName = '';
  loading = false;
  error = false;
  identityMissing = false;
  detailLoading = false;
  detailError = false;
  detailUnavailable = false;
  stepDetailsUnavailable = false;
  instanceTasksTruncated = false;
  readonly taskStatus = ServiceWorkflowTaskStatus;
  readonly instanceStatus = ServiceWorkflowInstanceStatus;
  private readonly refresh$ = new BehaviorSubject<void>(undefined);
  private readonly destroy$ = new Subject<void>();
  private readonly cancelDetail$ = new Subject<void>();
  private readonly cancelNames$ = new Subject<void>();
  private readonly cancelMore$ = new Subject<void>();
  private readonly requestedNames = new Set<string>();
  private readonly namesQueue$ = new Subject<{ id: string; version: number }>();
  private identityVersion = 0;
  @ViewChild('actorDetails') private actorDetails?: ElementRef<HTMLElement>;
  private actorTrigger?: HTMLElement;
  private focusTimer?: ReturnType<typeof setTimeout>;

  constructor(
    private readonly config: ConfigStateService,
    private readonly permissions: PermissionService,
    private readonly taskApi: ServiceWorkflowTaskService,
    private readonly correspondenceApi: IncomingCorrespondenceService,
    private readonly identityUsers: IdentityUserService,
    private readonly instanceApi: ServiceWorkflowInstanceService,
    private readonly workflowApi: ServiceWorkflowService,
    private readonly stepApi: ServiceWorkflowStepService,
  ) {}

  ngOnInit(): void {
    this.namesQueue$.pipe(
      mergeMap(({ id, version }) => version !== this.identityVersion ? EMPTY : this.identityUsers.get(id).pipe(
        map(user => ({ id, name: [user.name, user.surname].filter(Boolean).join(' ').trim() || user.userName || id })),
        catchError(() => of({ id, name: id })),
        takeUntil(this.cancelNames$),
      ), 5),
      takeUntil(this.destroy$),
    ).subscribe(user => this.assigneeNames.set(user.id.toLowerCase(), user.name));
    combineLatest([this.config.getOne$('currentUser'), this.refresh$]).pipe(
      switchMap(([user]) => {
        this.identityVersion++;
        this.cancelDetail$.next();
        this.cancelNames$.next();
        this.cancelMore$.next();
        this.tasks = [];
        this.correspondenceTasks = [];
        this.selectedCorrespondence = undefined;
        this.correspondenceError = false;
        this.correspondenceHasMore = false;
        this.correspondenceSkipCount = 0;
        this.instanceTasks = [];
        this.assigneeNames.clear();
        this.requestedNames.clear();
        this.totalTaskCount = 0;
        this.nextSkipCount = 0;
        this.clearDetail();
        this.error = false;
        this.currentUserId = user?.isAuthenticated ? (user.id?.trim() || '') : '';
        this.currentUserName = this.currentUserId ? ([user?.name, user?.surName].filter(Boolean).join(' ') || user?.userName || '') : '';
        if (this.currentUserId && this.currentUserName) this.assigneeNames.set(this.currentUserId.toLowerCase(), this.currentUserName);
        const tenantId = user?.tenantId?.trim() || '';
        this.identityMissing = !this.currentUserId || !tenantId;
        this.loading = !this.identityMissing;
        if (this.identityMissing) return EMPTY;
        return forkJoin({
          tasks: this.taskApi.getDashboardTasks(0, this.taskPageSize, undefined, { skipHandleError: true }).pipe(
            catchError(() => { this.error = true; return of({ totalCount: 0, items: [] as ServiceWorkflowTaskDto[] }); })),
          correspondence: this.correspondenceApi.getDashboard(0, { skipHandleError: true }).pipe(
            catchError(() => { this.correspondenceError = true; return of({ skipCount: 0, hasMore: false, items: [] as CorrespondenceDashboardItem[] }); })),
        }).pipe(map(result => {
          this.totalTaskCount = result.tasks.totalCount ?? 0;
          this.nextSkipCount = result.tasks.items?.length ?? 0;
          this.correspondenceTasks = result.correspondence.items ?? [];
          this.correspondenceHasMore = result.correspondence.hasMore;
          return result.tasks.items ?? [];
        }));
      }),
      takeUntil(this.destroy$),
    ).subscribe(tasks => { this.tasks = tasks; this.loading = false; this.resolveAssigneeNames(tasks); });
  }

  refresh(): void { this.refresh$.next(); }

  loadCorrespondence(skip: number): void {
    if (skip < 0 || skip > 10000) return;
    this.correspondenceApi.getDashboard(skip, { skipHandleError: true })
      .pipe(takeUntil(this.cancelMore$), takeUntil(this.destroy$))
      .subscribe({
        next: page => {
          this.correspondenceTasks = page.items;
          this.correspondenceSkipCount = page.skipCount;
          this.correspondenceHasMore = page.hasMore;
          this.correspondenceError = false;
        },
        error: () => { this.correspondenceError = true; },
      });
  }

  selectCorrespondence(item: CorrespondenceDashboardItem): void {
    if (!this.correspondenceTasks.includes(item)) return;
    this.cancelDetail$.next();
    this.clearDetail();
    this.selectedCorrespondence = item;
  }

  loadMore(): void {
    if (this.loading || this.nextSkipCount >= this.totalTaskCount || this.nextSkipCount > 10000) return;
    this.loading = true;
    this.taskApi.getDashboardTasks(this.nextSkipCount, this.taskPageSize, undefined, { skipHandleError: true })
      .pipe(takeUntil(this.cancelMore$), takeUntil(this.destroy$))
      .subscribe({
        next: page => {
          const incoming = page.items ?? [];
          this.tasks = [...this.tasks, ...incoming];
          this.totalTaskCount = page.totalCount ?? this.totalTaskCount;
          this.nextSkipCount += incoming.length;
          this.loading = false;
          this.resolveAssigneeNames(incoming);
        },
        error: () => { this.error = true; this.loading = false; },
      });
  }

  select(task: ServiceWorkflowTaskDto): void {
    this.cancelDetail$.next();
    this.clearDetail();
    this.selectedCorrespondence = undefined;
    // Defense in depth: only tasks from the current user's scoped list can be selected.
    if (!this.currentUserId || !this.tasks.includes(task)) return;
    this.selected = task;
    if (!task.serviceWorkflowInstanceId || !this.permissions.getGrantedPolicy('Workflows.ServiceWorkflowInstances')) {
      this.detailUnavailable = true;
      return;
    }
    this.detailLoading = true;
    this.taskApi.getDashboardTasks(0, 200, task.serviceWorkflowInstanceId, { skipHandleError: true }).pipe(
      catchError(() => {
        this.instanceTasksTruncated = true;
        const items = this.tasks.filter(item => sameId(item.serviceWorkflowInstanceId, task.serviceWorkflowInstanceId));
        return of({ totalCount: items.length, items });
      }),
      switchMap(page => {
        this.instanceTasks = page.items ?? [];
        this.instanceTasksTruncated = this.instanceTasksTruncated || page.totalCount > this.instanceTasks.length;
        this.resolveAssigneeNames(this.instanceTasks);
        return this.instanceApi.get(task.serviceWorkflowInstanceId!, { skipHandleError: true });
      }),
      switchMap(instance => {
        this.instance = instance;
        if (!instance.serviceWorkflowId || !this.permissions.getGrantedPolicy('Workflows.ServiceWorkflows')) {
          this.detailUnavailable = true;
          return of(null);
        }
        return this.workflowApi.get(instance.serviceWorkflowId, { skipHandleError: true });
      }),
      switchMap(workflow => {
        if (!workflow) return of([] as ServiceWorkflowStepDto[]);
        this.workflow = workflow;
        const steps = [...(workflow.steps || [])].sort((a, b) => a.order - b.order);
        if (!steps.length) return of(steps);
        // The workflow endpoint maps only ID/name/description/order. The separate
        // step endpoint can provide output and TAT when its permission is granted.
        if (!this.permissions.getGrantedPolicy('Workflows.ServiceWorkflowSteps')) {
          this.stepDetailsUnavailable = true;
          return of(steps);
        }
        return forkJoin(steps.map(step => step.id
          ? this.stepApi.get(step.id, { skipHandleError: true }).pipe(catchError(() => {
              this.stepDetailsUnavailable = true;
              return of(step);
            }))
          : of(step)));
      }),
      catchError(() => { this.detailError = true; return of([] as ServiceWorkflowStepDto[]); }),
      takeUntil(this.cancelDetail$),
      takeUntil(this.destroy$),
    ).subscribe(steps => { this.steps = steps.sort((a, b) => a.order - b.order); this.detailLoading = false; });
  }

  tasksForStep(step: ServiceWorkflowStepDto): ServiceWorkflowTaskDto[] {
    if (!this.selected?.serviceWorkflowInstanceId || !step.id) return [];
    return this.instanceTasks.filter(task => sameId(task.serviceWorkflowInstanceId, this.selected?.serviceWorkflowInstanceId)
      && sameId(task.serviceWorkflowStepId, step.id));
  }

  tone(task: ServiceWorkflowTaskDto): Tone { return taskTone(task); }
  stepTone(step: ServiceWorkflowStepDto): Tone {
    if (this.instanceTasksTruncated) return 'neutral';
    const tasks = this.tasksForStep(step);
    if (!tasks.length) return 'neutral';
    if (tasks.some(task => task.status === ServiceWorkflowTaskStatus.Blocked || task.status === ServiceWorkflowTaskStatus.Rejected)) return 'danger';
    if (tasks.every(task => task.status === ServiceWorkflowTaskStatus.Completed)) return 'completed';
    if (tasks.some(task => task.status === ServiceWorkflowTaskStatus.InProgress || task.status === ServiceWorkflowTaskStatus.Pending)) return 'progress';
    return 'neutral';
  }
  assigneeName(task: ServiceWorkflowTaskDto): string {
    const id = task.assigneeUserId;
    if (!id) return 'Unassigned';
    return this.assigneeNames.get(id.toLowerCase()) || id;
  }
  workflowLeadTime(): string {
    if (!this.workflow?.leadTime) return 'Unavailable';
    return [this.workflow.leadTime, this.workflow.leadTimeType].filter(Boolean).join(' ');
  }
  showActor(task: ServiceWorkflowTaskDto, event?: Event): void {
    this.actor = task;
    this.actorTrigger = event?.currentTarget as HTMLElement | undefined;
    clearTimeout(this.focusTimer);
    this.focusTimer = setTimeout(() => this.actorDetails?.nativeElement.focus());
  }
  closeActor(): void {
    clearTimeout(this.focusTimer);
    this.actor = undefined;
    this.actorTrigger?.focus();
    this.actorTrigger = undefined;
  }

  private clearDetail(): void {
    clearTimeout(this.focusTimer);
    this.actorTrigger = undefined;
    this.selected = undefined;
    this.instance = undefined;
    this.workflow = undefined;
    this.steps = [];
    this.instanceTasks = [];
    this.actor = undefined;
    this.detailLoading = false;
    this.detailError = false;
    this.detailUnavailable = false;
    this.stepDetailsUnavailable = false;
    this.instanceTasksTruncated = false;
  }

  private resolveAssigneeNames(tasks: ServiceWorkflowTaskDto[]): void {
    if (!this.permissions.getGrantedPolicy('AbpIdentity.Users')) return;
    const ids = [...new Set(tasks.map(task => task.assigneeUserId?.trim()).filter((id): id is string => !!id))]
      .filter(id => !this.assigneeNames.has(id.toLowerCase()) && !this.requestedNames.has(id.toLowerCase()));
    if (!ids.length) return;
    ids.forEach(id => this.requestedNames.add(id.toLowerCase()));
    ids.forEach(id => this.namesQueue$.next({ id, version: this.identityVersion }));
  }

  ngOnDestroy(): void {
    clearTimeout(this.focusTimer);
    this.destroy$.next();
    this.destroy$.complete();
    this.cancelDetail$.complete();
    this.cancelNames$.complete();
    this.cancelMore$.complete();
    this.namesQueue$.complete();
    this.refresh$.complete();
  }
}