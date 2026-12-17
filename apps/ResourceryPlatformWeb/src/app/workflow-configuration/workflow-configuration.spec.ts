import { CommonModule } from '@angular/common';
import { ConfigStateService, LocalizationModule, LocalizationService, RoutesService, SessionStateService, authGuard } from '@abp/ng.core';
import { Injector } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Title } from '@angular/platform-browser';
import { RouterStateSnapshot } from '@angular/router';
import { BehaviorSubject, EMPTY, Subject, of } from 'rxjs';
import { APP_ROUTE_PROVIDER } from '../route.provider';
import { SmartServeTitleStrategy } from '../shared/smartserve-title-strategy.service';
import { WorkflowConfigurationComponent } from './workflow-configuration.component';
import { workflowConfigurationLocalizations } from './workflow-configuration.localization';
import { workflowConfigurationRoutes } from './workflow-configuration.module';

describe('workflow configuration overview', () => {
  let language$: BehaviorSubject<string>;
  let languageChange$: Subject<string>;
  let localization: LocalizationService;

  beforeEach(async () => {
    language$ = new BehaviorSubject('en');
    languageChange$ = new Subject<string>();
    const session = {
      getLanguage: () => language$.value,
      getLanguage$: () => language$.asObservable(),
      onLanguageChange$: () => EMPTY,
    } as unknown as SessionStateService;
    const config = {
      getDeep$: () => of({}),
      getAll: () => ({ localization: {} }),
    } as unknown as ConfigStateService;
    localization = new LocalizationService(session, {} as Injector, null as unknown as LocalizationService, config);
    localization.addLocalization(workflowConfigurationLocalizations);
    Object.defineProperty(localization, 'languageChange$', { value: languageChange$ });
    await TestBed.configureTestingModule({
      imports: [CommonModule, LocalizationModule],
      declarations: [WorkflowConfigurationComponent],
      providers: [{ provide: LocalizationService, useValue: localization }],
    }).compileComponents();
  });

  it('renders four genuinely disabled controls with specific accessible explanations and no navigation', () => {
    const fixture = TestBed.createComponent(WorkflowConfigurationComponent);
    fixture.detectChanges();
    const root: HTMLElement = fixture.nativeElement;
    const buttons = root.querySelectorAll<HTMLButtonElement>('.capability button');
    expect(buttons.length).toBe(4);
    buttons.forEach(button => {
      expect(button.disabled).toBeTrue();
      const description = root.querySelector('#' + button.getAttribute('aria-describedby'));
      expect(description?.textContent).toContain('API');
    });
    expect(root.querySelectorAll('a, form, input').length).toBe(0);
    expect(root.textContent).toContain('separate from the new definition model');
    expect(root.textContent).toContain('deadline calculation');
    fixture.destroy();
  });

  it('registers complete translations in the supported cultures and resolves them through ABP', () => {
    const dictionaries = workflowConfigurationLocalizations.map(x => x.resources[0].texts);
    expect(workflowConfigurationLocalizations.map(x => x.culture)).toEqual(['en', 'fr', 'pt-BR']);
    dictionaries.forEach(texts => {
      expect(Object.keys(texts).sort()).toEqual(Object.keys(dictionaries[0]).sort());
      Object.values(texts).forEach(value => expect(value.trim()).not.toBe(''));
    });
    const fixture = TestBed.createComponent(WorkflowConfigurationComponent);
    for (const [culture, title] of [['en', 'Workflow configuration'], ['fr', 'Configuration des workflows'], ['pt-BR', 'Configuração de fluxos de trabalho']]) {
      language$.next(culture);
      languageChange$.next(culture);
      fixture.detectChanges();
      expect(fixture.nativeElement.querySelector('h1').textContent.trim()).toBe(title);
      expect(localization.instant('WorkflowConfiguration::Title')).toBe(title);
      expect(fixture.nativeElement.textContent).not.toContain('WorkflowConfiguration::');
    }
    fixture.destroy();
  });

  it('guards the overview route and registers only its working navigation entry', () => {
    expect(workflowConfigurationRoutes.length).toBe(1);
    expect(workflowConfigurationRoutes[0].canActivate).toContain(authGuard);
    const routes = jasmine.createSpyObj<RoutesService>('RoutesService', ['add']);
    APP_ROUTE_PROVIDER[0].useFactory(routes)();
    const entries = routes.add.calls.mostRecent().args[0];
    const overview = entries.filter(entry => entry.path === '/workflow-configuration');
    expect(overview.length).toBe(1);
    expect(overview[0].name).toBe('WorkflowConfiguration::Title');
    expect(entries.some(entry => entry.path?.startsWith('/workflow-configuration/'))).toBeFalse();
  });
});

describe('workflow configuration browser title', () => {
  it('localizes the overview title while leaving plain titles unchanged', () => {
    const title = jasmine.createSpyObj<Title>('Title', ['setTitle']);
    const localization = { languageChange$: EMPTY, instant: jasmine.createSpy('instant').and.returnValue('Configuration des workflows') };
    TestBed.configureTestingModule({ providers: [SmartServeTitleStrategy,
      { provide: Title, useValue: title }, { provide: LocalizationService, useValue: localization }] });
    const strategy = TestBed.inject(SmartServeTitleStrategy);
    const routeTitle = spyOn(strategy, 'buildTitle').and.returnValue('WorkflowConfiguration::Title');
    strategy.updateTitle({} as RouterStateSnapshot);
    expect(title.setTitle).toHaveBeenCalledWith('Configuration des workflows - SmartServe Platform');
    routeTitle.and.returnValue('Plain title');
    strategy.updateTitle({} as RouterStateSnapshot);
    expect(title.setTitle).toHaveBeenCalledWith('Plain title - SmartServe Platform');
  });
});