import { expect, Page } from '@playwright/test';

export function getSeedPassword(): string {
  const password = process.env['E2E_PASSWORD'] || process.env['SeedData__DefaultUserPassword'];
  if (!password) {
    throw new Error('Set E2E_PASSWORD or SeedData__DefaultUserPassword before running Playwright E2E tests.');
  }
  return password;
}

export async function loginAs(page: Page, userId: string, password = getSeedPassword()): Promise<void> {
  await page.goto('/login');
  await page.fill('#userId', userId);
  await page.fill('#password', password);
  await page.getByRole('button', { name: /Sign In/i }).click();
  await expect(page).not.toHaveURL(/\/login$/);
}

export async function signOut(page: Page): Promise<void> {
  const signOutBtn = page.getByRole('button', { name: /Sign Out/i });
  if (await signOutBtn.isVisible()) {
    await signOutBtn.click();
    await expect(page).toHaveURL(/\/login$/);
  }
}
