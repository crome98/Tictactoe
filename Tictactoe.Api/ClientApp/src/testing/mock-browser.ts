/** Hand-written stand-ins for browser features jsdom lacks or that tests must control. No mocking library. */

/** The operating system's light/dark preference, as `window.matchMedia('(prefers-color-scheme: dark)')` reports it. */
export class MockOsTheme {
  private readonly queries: MockMediaQueryList[] = [];
  private readonly original = window.matchMedia;

  constructor(private dark: boolean) {}

  install(): void {
    window.matchMedia = (query: string): MediaQueryList => {
      const list = new MockMediaQueryList(query, () => this.matches(query));
      this.queries.push(list);
      return list as unknown as MediaQueryList;
    };
  }

  uninstall(): void {
    window.matchMedia = this.original;
  }

  /** The user changes the OS setting while the page is open. */
  setDark(dark: boolean): void {
    this.dark = dark;
    this.queries.forEach((q) => q.fireChange());
  }

  private matches(query: string): boolean {
    if (query.includes('prefers-color-scheme: dark')) return this.dark;
    if (query.includes('prefers-color-scheme: light')) return !this.dark;
    return false;
  }
}

class MockMediaQueryList {
  onchange: ((this: MediaQueryList, ev: MediaQueryListEvent) => unknown) | null = null;
  private readonly listeners = new Set<(event: MediaQueryListEvent) => void>();

  constructor(
    readonly media: string,
    private readonly read: () => boolean,
  ) {}

  get matches(): boolean {
    return this.read();
  }

  addEventListener(type: string, listener: (event: MediaQueryListEvent) => void): void {
    if (type === 'change') this.listeners.add(listener);
  }

  removeEventListener(type: string, listener: (event: MediaQueryListEvent) => void): void {
    if (type === 'change') this.listeners.delete(listener);
  }

  addListener(listener: (event: MediaQueryListEvent) => void): void {
    this.listeners.add(listener);
  }

  removeListener(listener: (event: MediaQueryListEvent) => void): void {
    this.listeners.delete(listener);
  }

  fireChange(): void {
    const event = { matches: this.matches, media: this.media } as MediaQueryListEvent;
    this.listeners.forEach((listener) => listener(event));
  }
}

/** `window.localStorage` that keeps values in memory, or refuses everything (private mode, blocked storage). */
export class MockStorage implements Storage {
  private readonly values = new Map<string, string>();
  private readonly original = Object.getOwnPropertyDescriptor(window, 'localStorage');

  constructor(private readonly blocked = false) {}

  install(): void {
    Object.defineProperty(window, 'localStorage', { value: this, configurable: true });
  }

  uninstall(): void {
    if (this.original) Object.defineProperty(window, 'localStorage', this.original);
    else Reflect.deleteProperty(window, 'localStorage');
  }

  get length(): number {
    return this.guard(() => this.values.size);
  }

  clear(): void {
    this.guard(() => this.values.clear());
  }

  getItem(key: string): string | null {
    return this.guard(() => this.values.get(key) ?? null);
  }

  key(index: number): string | null {
    return this.guard(() => [...this.values.keys()][index] ?? null);
  }

  removeItem(key: string): void {
    this.guard(() => this.values.delete(key));
  }

  setItem(key: string, value: string): void {
    this.guard(() => this.values.set(key, value));
  }

  private guard<T>(action: () => T): T {
    if (this.blocked) throw new DOMException('Storage is blocked', 'SecurityError');
    return action();
  }
}
