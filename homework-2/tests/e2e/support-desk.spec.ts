import fs from 'node:fs';
import path from 'node:path';
import { expect, test } from '@playwright/test';

const REPO_ROOT = path.resolve(__dirname, '../..');
const FIXTURES_DIR = path.join(REPO_ROOT, 'tests', 'fixtures');
const UI_SCREENSHOT_PATH = path.join(REPO_ROOT, 'docs', 'screenshots', 'ui.png');

test.describe.serial('SupportDesk AI Live Full-Stack E2E Flows', () => {
  test('1. Bulk imports sample_tickets.csv (50 tickets) with auto-classify and captures UI screenshot', async ({
    page,
  }) => {
    await page.goto('/');
    await expect(page.getByText('API Online')).toBeVisible();

    await page.getByRole('button', { name: 'Bulk Import' }).click();
    await page
      .getByTestId('bulk-import-file-input')
      .setInputFiles(path.join(FIXTURES_DIR, 'sample_tickets.csv'));
    await page.getByRole('button', { name: 'Upload & Import' }).click();

    const summary = page.getByTestId('import-summary');
    await expect(summary).toBeVisible({ timeout: 15000 });
    await expect(summary).toContainText('50');

    await page.getByRole('button', { name: 'Close', exact: true }).click();
    await expect(page.getByLabel('Ticket summary metrics')).toContainText('50');

    // Capture live UI screenshot with real imported tickets
    await page.screenshot({ path: UI_SCREENSHOT_PATH, fullPage: false });
  });

  test('2. Filters category, priority, status and search with exact row values', async ({ page, request }) => {
    const ids: string[] = [];
    const marker = 'Filter audit unique';
    try {
      for (const [index, category, priority, status] of [
        [0, 'billing_question', 'high', 'waiting_customer'],
        [1, 'other', 'high', 'waiting_customer'],
        [2, 'billing_question', 'low', 'waiting_customer'],
        [3, 'billing_question', 'high', 'closed'],
      ] as const) {
        const response = await request.post('/tickets', { data: {
          customer_id: `FILTER-${index}`, customer_email: `filter${index}@example.com`, customer_name: 'Filter Tester',
          subject: `${marker} ${index}`, description: 'Filter regression description.', category, priority, status,
        } });
        expect(response.status()).toBe(201);
        ids.push((await response.json()).id);
      }
      await page.goto('/');
      await page.getByLabel('Category').selectOption('billing_question');
      await page.getByLabel('Priority', { exact: true }).selectOption('high');
      await page.getByLabel('Status', { exact: true }).selectOption('waiting_customer');
      await page.getByLabel('Search', { exact: true }).fill(marker);
      const rows = page.locator('tbody tr');
      await expect(rows).toHaveCount(1);
      await expect(rows.first()).toContainText(`${marker} 0`);
      await expect(rows.first().locator('td').nth(2)).toHaveText('Billing');
      await expect(rows.first().locator('td').nth(3)).toHaveText('↑High');
      await expect(rows.first().locator('td').nth(4)).toHaveText('WAITING CUSTOMER');
      await page.getByRole('button', { name: 'Clear', exact: true }).click();
      for (const index of [0, 1, 2, 3]) await expect(page.locator('tbody').getByText(`${marker} ${index}`, { exact: true })).toBeVisible();
    } finally {
      for (const id of ids) expect((await request.delete(`/tickets/${id}`)).status()).toBe(204);
    }
  });

  test('3. Create validation -> Create -> Auto-Classify -> Manual Override -> Delete lifecycle', async ({
    page,
  }) => {
    await page.goto('/');

    // Validation blocks empty form
    await page.getByRole('button', { name: '+ New Ticket' }).click();
    await page.getByRole('button', { name: 'Create Ticket' }).click();
    await expect(page.getByText('Customer ID is required.')).toBeVisible();

    // Fill valid ticket
    await page.getByLabel('Customer ID *').fill('CUST-E2E-1');
    await page.getByLabel('Customer Name *').fill('Playwright Tester');
    await page.getByLabel('Customer Email *').fill('e2e.tester@example.com');
    await page.getByLabel('Subject *').fill('E2E Critical 2FA Login Lockout');
    await page
      .getByLabel('Description * (10–2000 chars)')
      .fill('Cannot access workspace after password reset; security alert locked account.');
    await page.getByRole('button', { name: 'Create Ticket' }).click();

    await expect(page.locator('tbody').getByText('E2E Critical 2FA Login Lockout')).toBeVisible();

    // Open detail drawer and run auto-classify
    await page.locator('tbody').getByText('E2E Critical 2FA Login Lockout').click();
    const drawer = page.getByRole('dialog', { name: 'Ticket Details' });
    await expect(drawer).toBeVisible();
    await drawer.getByRole('button', { name: 'Run Auto-Classify' }).click();
    await expect(drawer.getByText('Confidence Score')).toBeVisible();

    // Manual override via Edit
    await drawer.getByRole('button', { name: 'Edit Ticket' }).click();
    await page.getByLabel('Category').last().selectOption('other');
    await page.getByRole('button', { name: 'Save Changes' }).click();
    await expect(drawer.getByText('Manual Override')).toBeVisible();
    await drawer.getByLabel('Close detail panel').click();

    // Delete the E2E ticket
    const targetRow = page.locator('tbody tr', { hasText: 'E2E Critical 2FA Login Lockout' });
    await targetRow.getByRole('button', { name: 'Delete' }).click();
    await expect(page.locator('tbody').getByText('E2E Critical 2FA Login Lockout')).toHaveCount(0);
  });

  test('4. Handles offline/online and submits preserved form after backend recovery', async ({
    page, context, request,
  }) => {
    await page.goto('/');
    await expect(page.getByText('API Online')).toBeVisible();

    await context.setOffline(true);
    await expect(page.getByTestId('connection-banner')).toContainText('offline');
    await context.setOffline(false);
    await expect(page.getByText('API Online')).toBeVisible();
    await page.route('**/tickets*', (route) => route.abort('connectionrefused'));

    // Trigger a filtered fetch while server is unreachable
    await page.getByLabel('Search').fill('outage');
    await expect(page.getByTestId('connection-banner')).toContainText('Backend server unreachable');

    // Open New Ticket and attempt submit while server is down -> inputs remain intact
    await page.getByRole('button', { name: '+ New Ticket' }).click();
    await page.getByLabel('Customer ID *').fill('CUST-DOWN');
    await page.getByLabel('Customer Name *').fill('Resilient User');
    await page.getByLabel('Customer Email *').fill('resilient@example.com');
    await page.getByLabel('Subject *').fill('Preserved subject while offline');
    await page
      .getByLabel('Description * (10–2000 chars)')
      .fill('Form inputs should remain intact when backend is unreachable.');
    await page.getByRole('button', { name: 'Create Ticket' }).click();

    await expect(page.getByLabel('Customer ID *')).toHaveValue('CUST-DOWN');
    await expect(page.getByLabel('Subject *')).toHaveValue('Preserved subject while offline');
    await page.unroute('**/tickets*');
    const createdResponse = page.waitForResponse(response => new URL(response.url()).pathname === '/tickets' && response.request().method() === 'POST' && response.status() === 201);
    await page.getByRole('button', { name: 'Create Ticket' }).click();
    const created = await (await createdResponse).json();
    await expect(page.getByLabel('Customer ID *')).toHaveCount(0);
    expect(created.subject).toBe('Preserved subject while offline');
    expect(created.customer_id).toBe('CUST-DOWN');
    expect((await request.delete(`/tickets/${created.id}`)).status()).toBe(204);

    // Restore server and recover via Retry Connection button
    await page.unroute('**/tickets*');
    await page.reload();
    await expect(page.getByText('API Online')).toBeVisible();
    await page.getByLabel('Search').fill('');
    await expect(page.getByLabel('Ticket summary metrics')).toContainText('50');
  });

  test('5. Mid-upload response drop recovers cleanly via Idempotency-Key with ZERO duplicate tickets', async ({
    page,
  }) => {
    await page.goto('/');
    await expect(page.getByLabel('Ticket summary metrics')).toContainText('50');

    await page.getByRole('button', { name: 'Bulk Import' }).click();
    await page
      .getByTestId('bulk-import-file-input')
      .setInputFiles(path.join(FIXTURES_DIR, 'sample_tickets.json'));

    // Forward the first upload with the exact browser Idempotency-Key to the live .NET backend
    // so it commits the 20 JSON tickets, then abort the browser response to simulate Wi-Fi drop.
    const jsonFilePath = path.join(FIXTURES_DIR, 'sample_tickets.json');
    let interceptedOnce = false;
    await page.route('**/tickets/import*', async (route) => {
      if (!interceptedOnce) {
        interceptedOnce = true;
        const idemKey = route.request().headers()['idempotency-key'] ?? '';
        const backendResp = await page.request.post(
          'http://127.0.0.1:5055/tickets/import?auto_classify=true',
          {
            headers: { 'Idempotency-Key': idemKey },
            multipart: {
              file: {
                name: 'sample_tickets.json',
                mimeType: 'application/json',
                buffer: fs.readFileSync(jsonFilePath),
              },
            },
          },
        );
        expect(backendResp.status()).toBe(200);
        await route.abort('internetdisconnected');
        return;
      }
      await route.continue();
    });

    await page.getByRole('button', { name: 'Upload & Import' }).click();

    await expect(page.getByText(/Connection interrupted during upload/i)).toBeVisible();
    await page.getByRole('button', { name: 'Retry Upload' }).click();

    const summary = page.getByTestId('import-summary');
    await expect(summary).toBeVisible();
    await expect(summary).toContainText('Recovered Safely (0 Duplicates)');
    await expect(summary).toContainText('20');

    await page.getByRole('button', { name: 'Close', exact: true }).click();
    // 50 CSV + 20 JSON = exactly 70 tickets (zero duplicates!)
    await expect(page.getByLabel('Ticket summary metrics')).toContainText('70');
  });

  test('6. Mobile viewport (390x844) renders responsive cards without horizontal overflow', async ({
    page,
  }) => {
    await page.setViewportSize({ width: 390, height: 844 });
    await page.goto('/');
    await expect(page.getByText('SupportDesk AI')).toBeVisible();
    await expect(page.getByLabel('Ticket summary metrics')).toContainText('70');

    const overflow = await page.evaluate(
      () => document.documentElement.scrollWidth > window.innerWidth + 2,
    );
    expect(overflow).toBe(false);
  });
});
