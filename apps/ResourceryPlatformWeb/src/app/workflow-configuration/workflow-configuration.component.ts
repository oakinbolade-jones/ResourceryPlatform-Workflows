import { Component } from '@angular/core';
import { LocalizationService } from '@abp/ng.core';
import { startWith } from 'rxjs';

@Component({
  selector: 'app-workflow-configuration',
  templateUrl: './workflow-configuration.component.html',
  styleUrls: ['./workflow-configuration.component.scss'],
})
export class WorkflowConfigurationComponent {
  // The ABP localization pipe is pure; its language argument invalidates cached text on a language change.
  readonly language$ = this.localization.languageChange$.pipe(startWith('initial'));

  constructor(private readonly localization: LocalizationService) {}

  readonly capabilities = [
    { id: 'designer', title: 'Designer', description: 'DesignerDescription', icon: 'fa-project-diagram' },
    { id: 'roles', title: 'Roles', description: 'RolesDescription', icon: 'fa-users' },
    { id: 'sla', title: 'Sla', description: 'SlaDescription', icon: 'fa-clock' },
    { id: 'localization', title: 'Localization', description: 'LocalizationDescription', icon: 'fa-language' },
  ];
}