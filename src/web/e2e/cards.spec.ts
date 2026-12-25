import { expect, test } from '@playwright/test';
import { loginAs } from './helpers';

test.describe('Cards (COCRDLI / COCRDSL / COCRDUP)', () => {
  test('list, filter, pagination controls, detail, and edit round-trip', async ({ page }) => {
    await loginAs(page, 'USER0001');

    await page.goto('/cards');
    await expect(page.locator('.screen-id')).toContainText('COCRDLI');
    await expect(page.getByText('4000123400000001')).toBeVisible();
    await expect(page.getByRole('button', { name: /Prev \(PF7\)/i })).toBeVisible();
    await expect(page.getByRole('button', { name: /Next \(PF8\)/i })).toBeVisible();

    // Filter by account ID
    await page.fill('#acctId', '10000000001');
    await page.getByRole('button', { name: /Filter \(Enter\)/i }).click();
    await expect(page.getByText('4000123400000001')).toBeVisible();
    await expect(page.getByText('4000123400000002')).toBeVisible();

    // Navigate to detail
    const row = page.locator('tr', { hasText: '4000123400000001' });
    await row.getByRole('link', { name: 'View' }).click();
    await expect(page).toHaveURL(/\/cards\/4000123400000001$/);
    await expect(page.getByText('4000123400000001')).toBeVisible();

    // Navigate to edit
    await page.getByRole('link', { name: /Edit Card/i }).click();
    await expect(page).toHaveURL(/\/cards\/4000123400000001\/edit$/);

    const nameInput = page.locator('#embossedName');
    const originalName = await nameInput.inputValue();
    const updatedName = originalName === 'ALICE M MORGAN' ? 'ALICE MORGAN UPDATED' : 'ALICE M MORGAN';

    await nameInput.fill(updatedName);
    await page.getByRole('button', { name: /Save Changes \(PF5\)/i }).click();

    await expect(page).toHaveURL(/\/cards\/4000123400000001$/);
    await expect(page.getByText(updatedName)).toBeVisible();

    // Restore original embossed name
    await page.getByRole('link', { name: /Edit Card/i }).click();
    await expect(page).toHaveURL(/\/cards\/4000123400000001\/edit$/);
    await page.locator('#embossedName').fill(originalName);
    await page.getByRole('button', { name: /Save Changes \(PF5\)/i }).click();
    await expect(page).toHaveURL(/\/cards\/4000123400000001$/);
  });
});
