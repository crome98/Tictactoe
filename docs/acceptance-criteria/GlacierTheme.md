# Glacier theme and app shell — acceptance criteria

**Status:** agreed and implemented (2026-12-02)
**Requirements:** U1 (liquid-glass, futuristic look), U2 (dark and light, following the OS, with a toggle), U3 (palette "Glacier": navy, ice, gold), U7 (works on a phone). Style sample: https://claude.ai/artifact/Xex8QabLeycJbhxQDsKXbw
**Tested in:** Vitest for the toggle's behaviour (DOM in, DOM out), Playwright (real browser, real CSS) for everything that needs real styles: OS theme, contrast, reduced motion, phone width. The look itself (how glass feels) is checked by eye, not by a test.

## Theme choice

- **TH-1** On the first visit the app follows the operating system: a dark OS gets the dark theme, a light OS the light theme. Nothing is stored yet.
- **TH-2** The header has a theme toggle: a real `<button>` whose accessible name says what a click does ("Switch to dark theme" / "Switch to light theme"). Clicking it switches the page to the other theme at once.
- **TH-3** After the user has clicked, their choice wins over the OS, also when the OS setting changes later.
- **TH-4** The choice is remembered: after a reload the same theme is shown and the toggle's name matches it.
- **TH-5** If the browser refuses to store the choice (private mode, blocked storage), the toggle still works for the current visit and nothing breaks.
- **TH-6** The theme is applied with `data-theme="light"` or `"dark"` on the root element, the hook already used by `themes/light.css` and `themes/dark.css`. Without a stored choice no attribute is set and the CSS follows the OS.
  *Tested through the page: the page colors change, not the attribute (the attribute is the mechanism).*

## Look

- **TH-7** Every screen sits on the Glacier background (a soft navy/ice gradient made from theme tokens) and shows content on glass panels: translucent surface, thin light border, background blur, soft shadow. A reusable `.glass` class in the global styles gives any panel this look, so components do not repeat it.
  *Checked by eye and review (new tokens: `--color-glass`, `--color-glass-border`, `--shadow-glass`, defined in both themes).*
- **TH-8** Text is readable in both themes: the page passes an automated accessibility check with no color-contrast violations (AA: 4.5:1 for normal text, 3:1 for large text), for the title, body text, muted text and the toggle.
- **TH-9** The toggle and every other control show a visible focus ring and can be used with the keyboard (Tab, Enter/Space).
- **TH-10** When the user prefers reduced motion, the theme change and all transitions are instant (no animated transitions).
  *Tested in the browser: with reduced motion emulated, the computed transition duration is 0.*

## Layout (the shell)

- **TH-11** The app shell is a header (title "Tic-tac-toe" as the page's single `h1`, toggle on the right) above a main area that holds the routed screen.
- **TH-12** At phone width (390 px) there is no horizontal scrolling, nothing is cut off, and the toggle stays reachable. On a wide screen the content is centered with a maximum width.

## Deliberately not required

- A third "system" option in the toggle: two states (light, dark) were chosen. The first visit follows the OS, one click picks the other theme, and the choice stays.
- Preventing a one-frame flash of the OS theme before a stored override is applied.
- Game screens, the board, animations beyond transitions: later slices.
- Custom fonts from the network (the system font stack stays; the app makes no outside requests).
