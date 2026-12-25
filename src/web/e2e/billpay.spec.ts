import { expect, test } from '@playwright/test';
import { loginAs } from './helpers';

test.describe('Bill Payment (COBIL00)', () => {
  test('lookup account, confirm balance, submit payment, and show payment history', async ({ page }) => {
    await loginAs(page, 'USER0001');

    await page.goto('/billpay');
    await expect(page.locator('.screen-id')).toContainText('COBIL00');

    // Account 10000000001 has seeded positive balance
    await page.fill('#acctId', '10000000001');
    await page.getByRole('button', { name: /Lookup Account \(Enter\)/i }).click();

    await expect(page.getByText('Current Balance', { exact: true })).toBeVisible();
    await page.selectOption('#confirm', 'Y');
    await expect(page.getByRole('button', { name: /Confirm Payment/i })).toBeEnabled();

    await page.getByRole('button', { name: /Confirm Payment/i }).click();
    await expect(page.locator('.status-bar')).toContainText(/Payment submitted/i);
    await expect(page.locator('table tbody tr').first()).toBeVisible();
  });
});
