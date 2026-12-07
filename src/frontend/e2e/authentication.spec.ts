import { expect, test } from '@playwright/test';
import { readFileSync } from 'node:fs';

test('register, verify SMTP email, activate, sign in, refresh and sign out', async ({
  page,
  browser,
  request,
  baseURL,
}) => {
  test.setTimeout(90000);
  const operator = JSON.parse(readFileSync('../../.cache/e2e/current.json', 'utf8')) as {
    email: string;
    password: string;
  };
  const id = crypto.randomUUID().replaceAll('-', '');
  const email = `browser-${id}@browser-fixture.example`;
  const password = 'Browser!FixturePassword2026';
  const company = `Browser Company ${id.slice(0, 8)}`;
  await page.goto('/auth/register');
  await page.getByLabel('Company name', { exact: true }).fill(company);
  await page.getByLabel('Company identifier').fill(`browser-${id}`);
  await page.getByLabel('Administrator email').fill(email);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByLabel('Functional currency').fill('INR');
  await page.getByLabel('Company timezone').fill('Asia/Kolkata');
  await page.getByRole('button', { name: 'Create company account' }).click();
  await expect(page.getByRole('status')).toContainText('Check your email');
  let link = '';
  await expect
    .poll(
      async () => {
        const list = await (await request.get('http://127.0.0.1:18025/api/v1/messages')).json();
        const message = list.messages.find((message: { To: { Address: string }[] }) =>
          message.To.some((recipient) => recipient.Address === email),
        );
        if (!message) return false;
        const body = await (
          await request.get(`http://127.0.0.1:18025/api/v1/message/${message.ID}`)
        ).json();
        link =
          body.Text.split('\n')
            .find((line: string) => line.startsWith('https://'))
            ?.trim() ?? '';
        return !!link;
      },
      { timeout: 30000 },
    )
    .toBe(true);
  await page.goto(link);
  await page.getByRole('button', { name: 'Verify email', exact: true }).click();
  await expect(page.getByRole('status')).toContainText('Email verified');
  const admin = await browser.newPage({ baseURL, ignoreHTTPSErrors: true });
  await admin.goto('/auth/login');
  await admin.getByLabel('Email', { exact: true }).fill(operator.email);
  await admin.getByLabel('Password', { exact: true }).fill(operator.password);
  await admin.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(admin.getByRole('heading', { name: 'Company activation' })).toBeVisible();
  await admin.getByLabel('Reason for the change').fill('Browser workflow verification');
  await admin
    .locator('.account-list > div')
    .filter({ hasText: company })
    .getByRole('button', { name: 'Activate', exact: true })
    .click();
  await expect(admin.locator('.account-list > div').filter({ hasText: company })).toContainText(
    'Active',
  );
  await admin.close();
  await page.goto('/auth/login');
  await page.getByLabel('Email', { exact: true }).fill(email);
  await page.getByLabel('Password', { exact: true }).fill(password);
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Your secure workspace' })).toBeVisible();
  await expect(page.getByRole('heading', { name: 'Company roles & invitations' })).toBeVisible();
  const cookies = await page.context().cookies();
  const refresh = cookies.find((cookie) => cookie.name === '__Host-bebin-refresh');
  expect(refresh?.httpOnly).toBe(true);
  expect(refresh?.secure).toBe(true);
  expect(refresh?.sameSite).toBe('Strict');
  expect(await page.evaluate(() => Object.keys(localStorage))).toEqual([]);
  expect(await page.evaluate(() => Object.keys(sessionStorage))).toEqual([]);
  await page.getByLabel('Role name').fill('Browser stock reader');
  await page
    .getByRole('combobox', { name: 'Permission', exact: true })
    .selectOption('inventory.stock.read');
  await page.getByRole('button', { name: 'Create role', exact: true }).click();
  await expect(page.getByRole('status')).toContainText('Role created');
  await page.reload();
  await expect(page.getByRole('heading', { name: 'Your secure workspace' })).toBeVisible();
  await expect(page.getByRole('list',{name:'Custom roles'}).getByText('Browser stock reader', { exact: true })).toBeVisible();
  const secondTab = await page.context().newPage();
  await Promise.all([page.reload(), secondTab.goto('/account')]);
  await expect(page.getByRole('heading', { name: 'Your secure workspace' })).toBeVisible();
  await expect(secondTab.getByRole('heading', { name: 'Your secure workspace' })).toBeVisible();
  await page.getByRole('button', { name: 'Sign out', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Welcome back' })).toBeVisible();
  await expect(secondTab.getByRole('heading', { name: 'Welcome back' })).toBeVisible();
  await secondTab.close();
  expect(
    (await page.context().cookies()).some((cookie) => cookie.name === '__Host-bebin-refresh'),
  ).toBe(false);
});

test('mobile sign-in has client validation and no horizontal overflow', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto('/auth/login');
  await page.getByLabel('Email', { exact: true }).fill('invalid-address');
  await page.getByLabel('Password', { exact: true }).fill('irrelevant');
  await page.getByRole('button', { name: 'Sign in', exact: true }).click();
  await expect(page.getByRole('heading', { name: 'Welcome back' })).toBeVisible();
  await expect(page.locator('body')).toHaveJSProperty('scrollWidth', 390);
});
