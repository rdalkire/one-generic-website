import { expect, test } from '@playwright/test'

test.use({ ignoreHTTPSErrors: true })

test('Markdown table is readable at desktop and mobile widths', async ({ page }, testInfo) => {
  await page.route('**/api/account/status', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ signedIn: false }),
    })
  })
  await page.route('**/api/content', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        siteName: 'Browser Test',
        indexBody: '# Table preview\n\n| Animal | Description |\n|---|---|\n| bear | big & dangerous |\n| great white shark | also big and dangerous |\n| average fish | wet |',
        privacyBody: 'Privacy',
      }),
    })
  })
  await page.route('**/api/hometext', async (route) => {
    await route.fulfill({
      status: 401,
      contentType: 'application/json',
      body: JSON.stringify({ error: 'Sign in to manage content' }),
    })
  })
  await page.goto('/')
  await expect(page.getByRole('table')).toBeVisible()

  const table = page.getByRole('table')
  await expect(table.locator('thead th')).toHaveCount(2)
  await expect(table.locator('tbody td')).toHaveCount(6)

  const overflow = await table.evaluate((element) =>
    element.parentElement!.scrollWidth > element.parentElement!.clientWidth)
  expect(overflow).toBe(false)

  await page.screenshot({
    path: testInfo.outputPath(`markdown-table-${testInfo.project.name}.png`),
    fullPage: true,
  })
})
