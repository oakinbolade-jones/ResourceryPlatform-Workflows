import { CommonModule } from '@angular/common';
import { LocalizationModule, authGuard, permissionGuard } from '@abp/ng.core';
import { NgModule } from '@angular/core';
import { RouterModule, Routes } from '@angular/router';
import { WorkflowTrackingComponent } from './workflow-tracking.component';

const routes: Routes = [
  {
    path: '', component: WorkflowTrackingComponent,
    canActivate: [authGuard, permissionGuard],
    data: { requiredPolicy: 'Workflows.ServiceWorkflowTasks.Update' },
  },
];

@NgModule({
  declarations: [WorkflowTrackingComponent],
  imports: [CommonModule, LocalizationModule, RouterModule.forChild(routes)],
})
export class WorkflowTrackingModule {}