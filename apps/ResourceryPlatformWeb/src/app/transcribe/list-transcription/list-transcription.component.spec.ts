import { BehaviorSubject, of } from 'rxjs';
import { ListTranscriptionComponent } from './list-transcription.component';

describe('ListTranscriptionComponent reporting access', () => {
  let component: ListTranscriptionComponent;
  let currentUser$: BehaviorSubject<{ id: string; roles: string[] }>;
  let router: { navigate: jasmine.Spy };

  beforeEach(() => {
    currentUser$ = new BehaviorSubject({ id: 'user-id', roles: [] });
    router = { navigate: jasmine.createSpy('navigate').and.returnValue(Promise.resolve(true)) };
    component = new ListTranscriptionComponent(
      { getList: () => of({ items: [], totalCount: 0 }) } as any,
      { getOne$: () => currentUser$.asObservable() } as any,
      { getGrantedPolicy: () => false } as any,
      { instant: (key: string) => key } as any,
      {} as any,
      {} as any,
      router as any
    );
    component.ngOnInit();
  });

  afterEach(() => component.ngOnDestroy());

  it('updates reporting access when the DCP Administrator role arrives or is removed', () => {
    expect(component.canAccessReporting).toBeFalse();
    currentUser$.next({ id: 'user-id', roles: ['DCP Administrator'] });
    expect(component.canAccessReporting).toBeTrue();
    currentUser$.next({ id: 'user-id', roles: [] });
    expect(component.canAccessReporting).toBeFalse();
  });

  it('does not grant reporting access to an Admin without the DCP Administrator role', () => {
    currentUser$.next({ id: 'user-id', roles: ['admin'] });
    expect(component.canAccessDistributionList).toBeTrue();
    expect(component.canAccessReporting).toBeFalse();
  });

  it('prompts an administrator to select a transcription when none is selected', () => {
    currentUser$.next({ id: 'user-id', roles: ['DCP Administrator'] });
    component.openBulkReporting();
    expect(component.reportingSelectionRequired).toBeTrue();
    expect(router.navigate).not.toHaveBeenCalled();
  });

  it('opens reporting with selected transcriptions for a DCP Administrator', () => {
    currentUser$.next({ id: 'user-id', roles: ['DCP Administrator'] });
    component.selectedTranscriptionIds.add('transcription-id');
    component.openBulkReporting();
    expect(router.navigate).toHaveBeenCalledWith(['/transcribe/transcription-reporting'], {
      queryParams: { ids: 'transcription-id' },
      state: { selectedIds: ['transcription-id'] },
    });
  });
});
