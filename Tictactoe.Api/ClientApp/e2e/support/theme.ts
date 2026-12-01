import { Locator, Page } from '@playwright/test';

/** The theme toggle, found the way a user finds it: a button named "Switch to … theme". */
export function themeToggle(page: Page): Locator {
  return page.getByRole('button', { name: /^Switch to (dark|light) theme$/ });
}

/** Relative luminance (0 = black, 1 = white) of the page background, as the user sees it. */
export async function pageLuminance(page: Page): Promise<number> {
  const css = await page.evaluate(() => getComputedStyle(document.body).backgroundColor);
  const match = /^rgba?\((\d+),\s*(\d+),\s*(\d+)/.exec(css);
  if (!match) throw new Error(`Unexpected background color: ${css}`);
  const [r, g, b] = [match[1], match[2], match[3]].map((v) => {
    const c = Number(v) / 255;
    return c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4);
  });
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

export const isDark = async (page: Page): Promise<boolean> => (await pageLuminance(page)) < 0.2;
export const isLight = async (page: Page): Promise<boolean> => (await pageLuminance(page)) > 0.6;
