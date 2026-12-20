import { expect, test } from '@playwright/test';

test('end-to-end user flow: register -> today -> week calendar -> tasks -> stats -> trash -> profile cleanup', async ({
  page,
}) => {
  const email = `e2e-${Date.now()}@test.local`;
  const password = 'StrongPassword123!';

  await page.goto('/auth');
  await page.getByRole('button', { name: /Нет аккаунта\?|No account\?|Pas encore de compte \?/i }).click();

  await page.locator('input[required]').nth(0).fill('E2E User');
  await page.locator('input[type="email"]').fill(email);
  await page.locator('input[type="password"]').fill(password);
  await page.getByRole('button', { name: /Создать аккаунт|Create account|Créer un compte/i }).click();

  // Arrives on Today
  await expect(page).toHaveURL(/\/today/);

  // Navigate to Calendar (Week timeline renders 24-hour axis)
  await page.getByRole('link', { name: /Календарь|Calendar|Calendrier/i }).first().click();
  await expect(page).toHaveURL(/\/calendar/);
  await expect(page.getByText('09:00')).toBeVisible();
  await expect(page.getByText('18:00')).toBeVisible();

  // Navigate to All Tasks page
  await page.getByRole('link', { name: /Задачи|Tasks|Tâches/i }).first().click();
  await expect(page).toHaveURL(/\/tasks/);

  // Navigate to Stats page
  await page.getByRole('link', { name: /Статистика|Stats/i }).first().click();
  await expect(page).toHaveURL(/\/stats/);
  await expect(page.getByText(/%|Completion|Выполнение|Accomplissement/i).first()).toBeVisible();

  // Navigate to Trash page
  await page.getByRole('link', { name: /Корзина|Trash|Corbeille/i }).first().click();
  await expect(page).toHaveURL(/\/trash/);

  // Navigate to Profile & clean up test account via ConfirmDialog
  await page.getByRole('link', { name: /Профиль|Profile|Profil/i }).first().click();
  await expect(page).toHaveURL(/\/profile/);
  await expect(page.getByText(email)).toBeVisible();

  await page.getByRole('button', { name: /Удалить аккаунт|Delete account|Supprimer le compte/i }).click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible();
  await dialog.getByRole('button', { name: /Удалить аккаунт|Delete account|Supprimer le compte/i }).click();

  await expect(page).toHaveURL(/\/auth/);
});
