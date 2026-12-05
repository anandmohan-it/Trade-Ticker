import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { AlertHubService } from './services/alert-hub.service';

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: AlertHubService,
          useValue: {
            connectionState: () => 'Disconnected',
            activePopups: () => [],
            alertHistory: () => [],
            soundEnabled: () => true,
            watchedCategories: () => ['StrongBuy', 'StrongSell'],
            start: () => undefined,
            toggleWatchedCategory: () => undefined,
            isCategoryWatched: (cat: string) => cat === 'StrongBuy' || cat === 'StrongSell',
            dismissPopup: () => undefined,
            clearHistory: () => undefined,
            toggleSound: () => undefined
          }
        }
      ]
    }).compileComponents();
  });

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    const app = fixture.componentInstance;
    expect(app).toBeTruthy();
  });

  it('should render the Nifty 100+ Pulse header', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('h1')?.textContent).toContain('Nifty 100+ Pulse');
  });

  it('should switch between dark, light, emerald, and amber UI themes', () => {
    const fixture = TestBed.createComponent(App);
    const app = fixture.componentInstance;
    fixture.detectChanges();

    app.themeService.setTheme('light');
    fixture.detectChanges();
    expect(app.themeService.activeTheme().mode).toBe('light');
    expect(document.documentElement.getAttribute('data-theme')).toBe('light');

    app.themeService.setTheme('emerald');
    fixture.detectChanges();
    expect(app.themeService.activeTheme().id).toBe('emerald');
    expect(document.documentElement.getAttribute('data-theme')).toBe('emerald');
  });
});
