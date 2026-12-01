import { ApplicationRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { MockOsTheme, MockStorage } from '../../testing/mock-browser';
import { App } from '../app';

// docs/acceptance-criteria/GlacierTheme.md (TH-1 – TH-5, TH-11): what the user sees and does, nothing inside the app.
describe('Theme toggle', () => {
  const toDark = 'Switch to dark theme';
  const toLight = 'Switch to light theme';

  let os: MockOsTheme;
  let storage: MockStorage;

  beforeEach(() => {
    storage = new MockStorage();
    storage.install();
  });

  afterEach(() => {
    os.uninstall();
    storage.uninstall();
    document.documentElement.removeAttribute('data-theme');
  });

  function osPrefers(dark: boolean): void {
    os = new MockOsTheme(dark);
    os.install();
  }

  /** Opens the app as a fresh page load would: new injector, same browser storage. */
  async function openApp(): Promise<HTMLElement> {
    TestBed.resetTestingModule();
    await TestBed.configureTestingModule({ imports: [App] }).compileComponents();
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  function nameOf(button: HTMLElement): string {
    return (button.getAttribute('aria-label') ?? button.textContent ?? '').trim();
  }

  /** The theme toggle's accessible name, or undefined when the page has no such button. */
  function toggleName(page: HTMLElement): string | undefined {
    return [...page.querySelectorAll('button')].map(nameOf).find((name) => /^Switch to (dark|light) theme$/.test(name));
  }

  async function clickToggle(page: HTMLElement): Promise<void> {
    [...page.querySelectorAll('button')].find((b) => toggleName(page) === nameOf(b))?.click();
    await TestBed.inject(ApplicationRef).whenStable();
  }

  it('TH-1 offers the dark theme when the OS is light and nothing is stored', async () => {
    osPrefers(false);

    const page = await openApp();

    expect(toggleName(page)).toBe(toDark);
  });

  it('TH-1 offers the light theme when the OS is dark and nothing is stored', async () => {
    osPrefers(true);

    const page = await openApp();

    expect(toggleName(page)).toBe(toLight);
  });

  it('TH-2 a click switches to the other theme and the toggle offers the way back', async () => {
    osPrefers(false);
    const page = await openApp();

    await clickToggle(page);
    expect(toggleName(page)).toBe(toLight);

    await clickToggle(page);
    expect(toggleName(page)).toBe(toDark);
  });

  it('TH-2 the toggle is a real button', async () => {
    osPrefers(false);

    const page = await openApp();

    const button = [...page.querySelectorAll('button')].find((b) => nameOf(b) === toDark);
    expect(button).toBeDefined();
    expect(button?.disabled).toBe(false);
  });

  it('TH-3 after a click the OS changing does not override the choice', async () => {
    osPrefers(true);
    const page = await openApp();
    await clickToggle(page); // user picks light while the OS is dark
    expect(toggleName(page)).toBe(toDark);

    os.setDark(false);
    os.setDark(true);
    await TestBed.inject(ApplicationRef).whenStable();

    expect(toggleName(page)).toBe(toDark);
  });

  it('TH-3 before any click the app follows the OS when it changes', async () => {
    osPrefers(false);
    const page = await openApp();
    expect(toggleName(page)).toBe(toDark);

    os.setDark(true);
    await TestBed.inject(ApplicationRef).whenStable();

    expect(toggleName(page)).toBe(toLight);
  });

  it('TH-4 the choice is still there after a reload', async () => {
    osPrefers(false);
    const first = await openApp();
    await clickToggle(first); // dark

    const reloaded = await openApp();

    expect(toggleName(reloaded)).toBe(toLight);
  });

  it('TH-4 the remembered choice beats the OS on the next visit', async () => {
    osPrefers(true);
    const first = await openApp();
    await clickToggle(first); // light, against the OS
    os.uninstall();
    osPrefers(true);

    const reloaded = await openApp();

    expect(toggleName(reloaded)).toBe(toDark);
  });

  it('TH-5 when the browser refuses storage the toggle still works for this visit', async () => {
    storage.uninstall();
    storage = new MockStorage(true);
    storage.install();
    osPrefers(false);
    const page = await openApp();

    await clickToggle(page);

    expect(toggleName(page)).toBe(toLight);
  });

  it('TH-11 the page has one heading "Tic-tac-toe" and the toggle in the header', async () => {
    osPrefers(false);

    const page = await openApp();

    expect([...page.querySelectorAll('h1')].map((h) => h.textContent?.trim())).toEqual(['Tic-tac-toe']);
    expect(page.querySelector('header button')).not.toBeNull();
    expect(page.querySelector('header h1')?.textContent?.trim()).toBe('Tic-tac-toe');
    expect(page.querySelector('main')).not.toBeNull();
  });
});
