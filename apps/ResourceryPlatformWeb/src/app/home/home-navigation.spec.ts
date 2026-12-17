import { AuthService, SessionStateService } from '@abp/ng.core';
import { Component, Pipe, PipeTransform } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingModule } from '@angular/router/testing';
import { HomeComponent } from './home.component';

@Pipe({ name: 'abpLocalization' })
class LocalizationStubPipe implements PipeTransform {
  transform(value: string): string { return value; }
}

@Component({ template: '' })
class RequestStubComponent {}

describe('Home Service Request navigation', () => {
  it('navigates to the request route using the Angular router', async () => {
    await TestBed.configureTestingModule({
      declarations: [HomeComponent, LocalizationStubPipe, RequestStubComponent],
      imports: [RouterTestingModule.withRoutes([{ path: 'request', component: RequestStubComponent }])],
      providers: [
        { provide: AuthService, useValue: { isAuthenticated: true } },
        { provide: SessionStateService, useValue: { setLanguage: () => {} } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(HomeComponent);
    spyOn(fixture.componentInstance, 'ngAfterViewInit');
    fixture.detectChanges();
    const link: HTMLAnchorElement = fixture.nativeElement.querySelector('a[href="/request"]');
    expect(link).withContext('Service Request card should point to /request').not.toBeNull();
    link.click();
    await fixture.whenStable();
    expect(TestBed.inject(Router).url).toBe('/request');
  });
});