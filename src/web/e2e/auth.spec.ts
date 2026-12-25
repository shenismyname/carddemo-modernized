import { expect, test } from '@playwright/test';
import { loginAs, signOut } from './helpers';

test.describe('Authentication (COSGN00)', () => {
  test('admin user can sign in to /admin and sign out', async ({ page }) => {
    await loginAs(page, 'ADMIN001');
    await expect(page).toHaveURL(/\/admin$/);
    await expect(page.locator('.user-id')).toHaveText('ADMIN001');
    await signOut(page);
  });

  test('regular user can sign in to /menu and sign out', async ({ page }) => {
    await loginAs(page, 'USER0001');
    await expect(page).toHaveURL(/\/menu$/);
    await expect(page.locator('.user-id')).toHaveText('USER0001');
    await signOut(page);
  });
});
