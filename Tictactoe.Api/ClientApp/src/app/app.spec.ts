import { TestBed } from '@angular/core/testing';
import { App } from './app';

// docs/acceptance-criteria/ClientSetup.md (CS-8)
describe('App', () => {
  async function render(): Promise<HTMLElement> {
    await TestBed.configureTestingModule({ imports: [App] }).compileComponents();
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('CS-8 shows the heading "Tic-tac-toe"', async () => {
    const page = await render();

    const heading = page.querySelector('h1');

    expect(heading?.textContent?.trim()).toBe('Tic-tac-toe');
  });
});
