import { expect, test } from '@playwright/test';
import { loginAs } from './helpers';

test.describe('Transactions (COTRN00 / COTRN01 / COTRN02)', () => {
  test('list -> detail -> add transaction with cached type/category dropdowns', async ({ page }) => {
    await loginAs(page, 'USER0001');

    await page.goto('/transactions');
    await expect(page.locator('.screen-id')).toContainText('COTRN00');
    await expect(page.getByText('0000000000000001')).toBeVisible();

    // View detail
    const row = page.locator('tr', { hasText: '0000000000000001' });
    await row.getByRole('link', { name: 'View' }).click();
    await expect(page).toHaveURL(/\/transactions\/0000000000000001$/);
    await expect(page.getByText('WHOLE FOODS MARKET')).toBeVisible();

    // Add new transaction
    await page.goto('/transactions/new');
    await expect(page.locator('.screen-id')).toContainText('COTRN02');

    // Wait for types dropdown to populate
    await expect(page.locator('#typeCd option')).not.toHaveCount(1);

    await page.fill('#cardNum', '4000123400000001');
    await page.selectOption('#typeCd', '01');
    await expect(page.locator('#catCd option')).not.toHaveCount(1);
    await page.selectOption('#catCd', { index: 1 });
    await page.fill('#source', 'POS');
    await page.fill('#description', 'Playwright E2E Coffee');
    await page.fill('#amt', '12.50');
    await page.fill('#merchantId', '500000099');
    await page.fill('#merchantName', 'E2E ROASTERS');
    await page.fill('#merchantCity', 'Seattle');
    await page.fill('#merchantZip', '98101');

    await page.getByRole('button', { name: /Post Transaction \(Enter\)/i }).click();
    await expect(page).toHaveURL(/\/transactions\/[A-Za-z0-9-]+$/);
    await expect(page.getByText('Playwright E2E Coffee')).toBeVisible();
  });
});
