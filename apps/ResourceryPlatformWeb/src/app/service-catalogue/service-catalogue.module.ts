import { CommonModule } from '@angular/common';
import { LocalizationModule, authGuard, permissionGuard } from '@abp/ng.core';
import { NgModule } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { RouterModule, Routes } from '@angular/router';
import { ServiceCatalogueListComponent } from './service-catalogue-list.component';
import { ServiceCatalogueDetailComponent } from './service-catalogue-detail.component';
import { ServiceCatalogueFormComponent } from './service-catalogue-form.component';

const routes: Routes = [
  { path: '', component: ServiceCatalogueListComponent, canActivate: [authGuard, permissionGuard], data: { requiredPolicy: 'Workflows.Services', title: 'Administration::ServiceCatalogue:Title' } },
  { path: 'create', component: ServiceCatalogueFormComponent, canActivate: [authGuard, permissionGuard], data: { requiredPolicy: 'Workflows.Services.Create', title: 'Administration::ServiceCatalogue:Create' } },
  { path: ':id/edit', component: ServiceCatalogueFormComponent, canActivate: [authGuard, permissionGuard], data: { requiredPolicy: 'Workflows.Services.Update', title: 'Administration::ServiceCatalogue:Edit' } },
  { path: ':id', component: ServiceCatalogueDetailComponent, canActivate: [authGuard, permissionGuard], data: { requiredPolicy: 'Workflows.Services', title: 'Administration::ServiceCatalogue:Details' } },
];

@NgModule({
  declarations: [ServiceCatalogueListComponent, ServiceCatalogueDetailComponent, ServiceCatalogueFormComponent],
  imports: [CommonModule, ReactiveFormsModule, LocalizationModule, RouterModule.forChild(routes)],
})
export class ServiceCatalogueModule {}