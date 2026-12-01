import AxeBuilder from '@axe-core/playwright';
import { expect, test } from '@playwright/test';
import { isDark, isLight, themeToggle } from './support/theme';

// docs/acceptance-criteria/GlacierTheme.md: everything that needs real CSS and a real browser.

test.describe('theme follows the OS (TH-1)', () => {
  test.describe('dark OS', () => {
    test.use({ colorScheme: 'dark' });
    test('TH-1 a dark OS gets the dark theme', async ({ page }) => {
      await page.goto('/');
      await expect.poll(() => isDark(page)).toBe(true);
    });
  });

  test.describe('light OS', () => {
    test.use({ colorScheme: 'light' });
    test('TH-1 a light OS gets the light theme', async ({ page }) => {
      await page.goto('/');
      await expect.poll(() => isLight(page)).toBe(true);
    });
  });
});

test.describe('toggle', () => {
  test.use({ colorScheme: 'light' });

  test('TH-2 a click switches the page to the other theme at once, and back', async ({ page }) => {
    await page.goto('/');
    await expect(themeToggle(page)).toHaveAccessibleName('Switch to dark theme');

    await themeToggle(page).click();
    await expect.poll(() => isDark(page)).toBe(true);
    await expect(themeToggle(page)).toHaveAccessibleName('Switch to light theme');

    await themeToggle(page).click();
    await expect.poll(() => isLight(page)).toBe(true);
  });

  test('TH-3 after a click, a later OS change does not override the choice', async ({ page }) => {
    await page.goto('/');
    await themeToggle(page).click(); // dark

    await page.emulateMedia({ colorScheme: 'dark' });
    await page.emulateMedia({ colorScheme: 'light' });

    await expect.poll(() => isDark(page)).toBe(true);
  });

  test('TH-4 the choice is remembered after a reload', async ({ page }) => {
    await page.goto('/');
    await themeToggle(page).click(); // dark

    await page.reload();

    await expect.poll(() => isDark(page)).toBe(true);
    await expect(themeToggle(page)).toHaveAccessibleName('Switch to light theme');
  });

  test('TH-5 the toggle works when the browser refuses to store anything', async ({ page }) => {
    await page.addInitScript(() => {
      const refuse = (): never => {
        throw new DOMException('Storage is blocked', 'SecurityError');
      };
      Storage.prototype.getItem = refuse;
      Storage.prototype.setItem = refuse;
    });
    const errors: string[] = [];
    page.on('pageerror', (error) => errors.push(error.message));
    await page.goto('/');

    await themeToggle(page).click();

    await expect.poll(() => isDark(page)).toBe(true);
    expect(errors).toEqual([]);
  });
});

for (const scheme of ['light', 'dark'] as const) {
  test.describe(`${scheme} theme`, () => {
    test.use({ colorScheme: scheme });

    test(`TH-8 has no accessibility violations, contrast included (${scheme})`, async ({ page }) => {
      await page.goto('/');
      await expect(themeToggle(page)).toBeVisible();

      const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa']).analyze();

      expect(results.violations.map((v) => `${v.id}: ${v.nodes.map((n) => n.target.join(' ')).join(', ')}`)).toEqual([]);
    });
  });
}

test.describe('TH-9 keyboard and focus', () => {
  test('the toggle can be reached with Tab, shows a focus ring and works with Enter and Space', async ({ page }) => {
    await page.goto('/');

    await page.keyboard.press('Tab');
    await expect(themeToggle(page)).toBeFocused();
    const outline = await themeToggle(page).evaluate((el) => {
      const style = getComputedStyle(el);
      return { style: style.outlineStyle, width: parseFloat(style.outlineWidth) };
    });
    expect(outline.style).not.toBe('none');
    expect(outline.width).toBeGreaterThan(0);

    const before = await isDark(page);
    await page.keyboard.press('Enter');
    await expect.poll(() => isDark(page)).toBe(!before);
    await page.keyboard.press('Space');
    await expect.poll(() => isDark(page)).toBe(before);
  });
});

test.describe('TH-10 reduced motion', () => {
  test.use({ reducedMotion: 'reduce' });

  test('transitions are instant', async ({ page }) => {
    await page.goto('/');

    const durations = await page.evaluate(() =>
      [document.body, ...document.querySelectorAll('button')].map((el) => getComputedStyle(el).transitionDuration),
    );

    expect(durations.length).toBeGreaterThan(1);
    for (const duration of durations) {
      expect(duration.split(',').every((d) => parseFloat(d) === 0)).toBe(true);
    }
  });
});

test.describe('TH-12 layout', () => {
  test.describe('phone', () => {
    test.use({ viewport: { width: 390, height: 844 } });

    test('no horizontal scrolling, nothing cut off, toggle reachable', async ({ page }) => {
      await page.goto('/');

      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
      expect(overflow).toBeLessThanOrEqual(0);

      const box = await themeToggle(page).boundingBox();
      expect(box).not.toBeNull();
      expect(box!.x).toBeGreaterThanOrEqual(0);
      expect(box!.x + box!.width).toBeLessThanOrEqual(390);
      await themeToggle(page).click();
      await expect(themeToggle(page)).toBeVisible();
    });
  });

  test.describe('wide screen', () => {
    test.use({ viewport: { width: 1920, height: 1080 } });

    test('the content is centered with a maximum width', async ({ page }) => {
      await page.goto('/');

      const main = await page.locator('main').boundingBox();
      expect(main).not.toBeNull();
      expect(main!.width).toBeLessThan(1920);
      const left = main!.x;
      const right = 1920 - (main!.x + main!.width);
      expect(Math.abs(left - right)).toBeLessThanOrEqual(2);
    });
  });
});
