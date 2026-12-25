import { expect, test } from '@playwright/test';
import { loginAs } from './helpers';

test.describe('Accounts (COACTVW / COACTUP)', () => {
  test('list -> detail -> edit -> save round-trip', async ({ page }) => {
    await loginAs(page, 'USER0001');

    await page.goto('/accounts');
    await expect(page.locator('.screen-id')).toContainText('COACTVW');
    await expect(page.getByText('10000000001')).toBeVisible();

    // Navigate to detail
    const row = page.locator('tr', { hasText: '10000000001' });
    await row.getByRole('link', { name: 'View' }).click();
    await expect(page).toHaveURL(/\/accounts\/10000000001$/);
    await expect(page.getByRole('heading', { name: 'Account Information' })).toBeVisible();
    await expect(page.locator('.detail-value', { hasText: '10000000001' })).toBeVisible();

    // Navigate to edit
    await page.getByRole('link', { name: /Edit Account/i }).click();
    await expect(page).toHaveURL(/\/accounts\/10000000001\/edit$/);

    const zipInput = page.locator('#addrZip');
    const originalZip = await zipInput.inputValue();
    const updatedZip = originalZip === '10001' ? '10099' : '10001';

    await zipInput.fill(updatedZip);
    await page.getByRole('button', { name: /Save Changes \(PF5\)/i }).click();

    await expect(page).toHaveURL(/\/accounts\/10000000001$/);
    await expect(page.getByText(updatedZip)).toBeVisible();

    // Restore original ZIP
    await page.getByRole('link', { name: /Edit Account/i }).click();
    await expect(page).toHaveURL(/\/accounts\/10000000001\/edit$/);
    await page.locator('#addrZip').fill(originalZip);
    await page.getByRole('button', { name: /Save Changes \(PF5\)/i }).click();
    await expect(page).toHaveURL(/\/accounts\/10000000001$/);
    await expect(page.getByText(originalZip)).toBeVisible();
  });
});
