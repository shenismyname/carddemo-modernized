import { expect, test } from '@playwright/test';
import { loginAs } from './helpers';

test.describe('Reports (CORPT00)', () => {
  test('monthly preset and custom date range queries return grouped results with totals', async ({ page }) => {
    await loginAs(page, 'USER0001');

    await page.goto('/reports');
    await expect(page.locator('.screen-id')).toContainText('CORPT00');

    // Monthly preset
    await page.selectOption('#preset', 'monthly');
    await page.getByRole('button', { name: /Run Report \(Enter\)/i }).click();
    await expect(page.getByText('Total Transactions')).toBeVisible();
    await expect(page.getByText('Grand Total')).toBeVisible();

    // Custom date range covering seeded transactions (within last 60 days through tomorrow)
    const now = new Date();
    const from = new Date(now.getTime() - 60 * 24 * 60 * 60 * 1000).toISOString().slice(0, 10);
    const to = new Date(now.getTime() + 2 * 24 * 60 * 60 * 1000).toISOString().slice(0, 10);

    await page.selectOption('#preset', 'custom');
    await page.fill('#from', from);
    await page.fill('#to', to);
    await page.getByRole('button', { name: /Run Report \(Enter\)/i }).click();

    await expect(page.getByText('Total Transactions')).toBeVisible();
    await expect(page.locator('table tbody tr').first()).toBeVisible();
  });
});
