import { Injectable, computed, effect, signal } from '@angular/core';

export type ThemeId = 'dark' | 'light' | 'emerald' | 'amber';

export interface ChartThemeColors {
  background: string;
  textColor: string;
  gridColor: string;
  borderColor: string;
}

export interface UiThemeOption {
  id: ThemeId;
  label: string;
  mode: 'dark' | 'light';
  swatch: string;
  chart: ChartThemeColors;
}

export const UI_THEMES: UiThemeOption[] = [
  {
    id: 'dark',
    label: 'Midnight Dark',
    mode: 'dark',
    swatch: '#090d16',
    chart: {
      background: '#0b111e',
      textColor: '#94a3b8',
      gridColor: 'rgba(148, 163, 184, 0.08)',
      borderColor: 'rgba(148, 163, 184, 0.18)'
    }
  },
  {
    id: 'light',
    label: 'Daylight Crisp',
    mode: 'light',
    swatch: '#f4f7fb',
    chart: {
      background: '#ffffff',
      textColor: '#334155',
      gridColor: 'rgba(15, 23, 42, 0.07)',
      borderColor: 'rgba(15, 23, 42, 0.18)'
    }
  },
  {
    id: 'emerald',
    label: 'Emerald Forest',
    mode: 'dark',
    swatch: '#0a221a',
    chart: {
      background: '#091b15',
      textColor: '#9bc4b6',
      gridColor: 'rgba(45, 212, 191, 0.08)',
      borderColor: 'rgba(45, 212, 191, 0.2)'
    }
  },
  {
    id: 'amber',
    label: 'Dalal Gold',
    mode: 'dark',
    swatch: '#15120e',
    chart: {
      background: '#16130f',
      textColor: '#c2b59b',
      gridColor: 'rgba(245, 158, 11, 0.08)',
      borderColor: 'rgba(245, 158, 11, 0.2)'
    }
  }
];

const STORAGE_KEY = 'trade-ticker-theme';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  readonly themes = UI_THEMES;
  readonly themeId = signal<ThemeId>(this.loadInitialTheme());

  readonly activeTheme = computed(
    () => this.themes.find((t) => t.id === this.themeId()) ?? this.themes[0]
  );

  constructor() {
    effect(() => {
      const theme = this.activeTheme();
      if (typeof document !== 'undefined') {
        document.documentElement.setAttribute('data-theme', theme.id);
        document.documentElement.style.colorScheme = theme.mode;
      }
      try {
        localStorage.setItem(STORAGE_KEY, theme.id);
      } catch {
        // Ignore storage errors in restricted environments
      }
    });
  }

  setTheme(id: ThemeId): void {
    this.themeId.set(id);
  }

  private loadInitialTheme(): ThemeId {
    try {
      const saved = localStorage.getItem(STORAGE_KEY) as ThemeId | null;
      if (saved && UI_THEMES.some((t) => t.id === saved)) {
        return saved;
      }
    } catch {
      // Ignore storage access errors
    }
    return 'dark';
  }
}
