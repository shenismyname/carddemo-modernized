import { expect, test } from '@playwright/test';
import { getSeedPassword, loginAs, signOut } from './helpers';

test.describe('Admin User Unlock (COUSR00)', () => {
  test('admin sees locked user status and unlocks user so they can sign in again', async ({ page, request }) => {
    // Trigger lockout on USER0002 with 4 failed login attempts (MaxAttemptsBeforeBackoff = 3)
    for (let i = 0; i < 4; i++) {
      await request.post('http://localhost:4200/api/auth/login', {
        data: { userId: 'USER0002', password: 'WrongPassword123!' },
      });
    }

    // Sign in as admin and open user list
    await loginAs(page, 'ADMIN001');
    await page.goto('/admin/users');
    await expect(page.locator('.screen-id')).toContainText('COUSR00');

    const userRow = page.locator('tr', { hasText: 'USER0002' });
    await expect(userRow).toBeVisible();
    await expect(userRow.getByText('Locked')).toBeVisible();

    const unlockBtn = userRow.getByRole('button', { name: 'Unlock' });
    await expect(unlockBtn).toBeVisible();
    await unlockBtn.click();

    await expect(page.locator('.status-bar')).toContainText("User 'USER0002' unlocked.");
    await expect(userRow.getByText('Active')).toBeVisible();
    await expect(userRow.getByRole('button', { name: 'Unlock' })).toHaveCount(0);

    // Verify USER0002 can sign in again
    await signOut(page);
    await loginAs(page, 'USER0002', getSeedPassword());
    await expect(page).toHaveURL(/\/menu$/);
  });
});
