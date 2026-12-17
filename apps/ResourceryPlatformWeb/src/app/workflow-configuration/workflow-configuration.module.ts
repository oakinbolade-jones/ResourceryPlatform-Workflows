import { CommonModule } from '@angular/common';
import { LocalizationModule, authGuard } from '@abp/ng.core';
import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { WorkflowConfigurationComponent } from './workflow-configuration.component';

export const workflowConfigurationRoutes: Routes = [
  { path: '', pathMatch: 'full', component: WorkflowConfigurationComponent,
    canActivate: [authGuard], data: { title: 'WorkflowConfiguration::Title' } },
];

@NgModule({
  declarations: [WorkflowConfigurationComponent],
  imports: [CommonModule, LocalizationModule, RouterModule.forChild(workflowConfigurationRoutes)],
})
export class WorkflowConfigurationModule {}