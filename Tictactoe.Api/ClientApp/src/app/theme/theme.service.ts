import { DestroyRef, Injectable, computed, effect, inject, signal } from '@angular/core';

export type Theme = 'light' | 'dark';

const STORAGE_KEY = 'tictactoe.theme';

function isTheme(value: unknown): value is Theme {
  return value === 'light' || value === 'dark';
}

/** The remembered choice, or null when there is none or the browser refuses storage. */
function readStoredTheme(): Theme | null {
  try {
    const stored = window.localStorage.getItem(STORAGE_KEY);
    return isTheme(stored) ? stored : null;
  } catch {
    return null;
  }
}

function storeTheme(theme: Theme): void {
  try {
    window.localStorage.setItem(STORAGE_KEY, theme);
  } catch {
    // Private mode or blocked storage: the choice only lasts for this visit (TH-5).
  }
}

/**
 * Light or dark: follows the OS until the user clicks the toggle, then the user's choice wins and is remembered.
 * Acceptance criteria: docs/acceptance-criteria/GlacierTheme.md (TH-1 – TH-6).
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly osPrefersDark = signal(false);
  private readonly choice = signal<Theme | null>(readStoredTheme());

  /** The theme the page shows now. */
  readonly theme = computed<Theme>(() => this.choice() ?? (this.osPrefersDark() ? 'dark' : 'light'));

  constructor() {
    this.followOperatingSystem();

    // data-theme is only set once the user has chosen; until then the CSS follows the OS by itself (TH-6).
    effect(() => {
      const chosen = this.choice();
      if (chosen) document.documentElement.setAttribute('data-theme', chosen);
    });
  }

  toggle(): void {
    const next: Theme = this.theme() === 'dark' ? 'light' : 'dark';
    this.choice.set(next);
    storeTheme(next);
  }

  private followOperatingSystem(): void {
    if (typeof window.matchMedia !== 'function') return;
    const query = window.matchMedia('(prefers-color-scheme: dark)');
    this.osPrefersDark.set(query.matches);

    const onChange = (event: MediaQueryListEvent): void => this.osPrefersDark.set(event.matches);
    query.addEventListener('change', onChange);
    inject(DestroyRef).onDestroy(() => query.removeEventListener('change', onChange));
  }
}
