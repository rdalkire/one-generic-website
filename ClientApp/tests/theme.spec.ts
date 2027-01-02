import { expect, test } from '@playwright/test'

test.beforeEach(async ({ page }) => {
  await page.route('**/api/public-ui', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ showSignInLink: false }),
    })
  })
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
        indexBody: 'Visible browser content',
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
})

test('hides Sign in by default', async ({ page }) => {
  await page.goto('/')
  await expect(page.getByRole('link', { name: 'Sign in' })).toHaveCount(0)
})

test('renders and clears the optional site icon', async ({ page }) => {
  const svg = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"><circle cx="5" cy="5" r="4"/></svg>'
  let siteIcon: string | null = svg

  await page.route('**/api/content', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        siteName: 'Icon Browser',
        siteIcon,
        indexBody: 'Visible browser content',
        privacyBody: 'Privacy',
      }),
    })
  })
  await page.route('**/api/account/status', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ signedIn: true, userName: 'owner@example.test' }),
    })
  })
  await page.route('**/api/hometext', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify([
        { id: 1, name: 'SiteName', value: 'Icon Browser' },
        { id: 2, name: 'IndexBody', value: 'Visible browser content' },
        { id: 3, name: 'PrivacyBody', value: 'Privacy' },
        { id: 4, name: 'SiteIcon', value: siteIcon ?? '' },
      ]),
    })
  })
  await page.route('**/api/antiforgery', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ token: 'test-token' }),
    })
  })
  await page.route('**/api/hometext/SiteIcon', async (route) => {
    if (route.request().method() === 'PUT') {
      const body = route.request().postDataJSON() as { value: string }
      siteIcon = body.value.trim() ? body.value.trim() : null
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({ id: 4, name: 'SiteIcon', value: siteIcon ?? '' }),
      })
      return
    }
    await route.fallback()
  })

  await page.goto('/')
  const toolbarIcon = page.getByRole('img', { name: 'Site icon' })
  await expect(toolbarIcon).toBeVisible()
  const iconBox = await toolbarIcon.boundingBox()
  expect(iconBox).not.toBeNull()
  expect(iconBox!.width).toBeGreaterThanOrEqual(48)
  expect(iconBox!.height).toBeGreaterThanOrEqual(48)
  await expect(page.locator('link[rel="icon"]')).toHaveAttribute(
    'href',
    /^data:image\/svg\+xml/)

  await page.goto('/hometext')
  const row = page.getByText('SiteIcon', { exact: true }).locator('xpath=ancestor::tr')
  const editor = row.locator('textarea:not([readonly])')
  await expect(editor).toBeVisible()
  await editor.fill('<svg')
  await expect(row.getByRole('button', { name: 'Save' })).toBeDisabled()
  await expect(row.getByText('Enter valid, safe SVG.')).toBeVisible()

  await editor.fill('  ')
  await row.getByRole('button', { name: 'Save' }).click()
  await page.goto('/')
  await expect(page.getByRole('img', { name: 'Site icon' })).toHaveCount(0)
  await expect(page.locator('link[rel="icon"]')).toHaveCount(0)
})

test('shows Sign in when PublicUi config enables it', async ({ page }) => {
  await page.route('**/api/public-ui', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ showSignInLink: true }),
    })
  })
  await page.goto('/')
  await expect(page.getByRole('link', { name: 'Sign in' })).toBeVisible()
})

test('shows public content and persists the Dark theme', async ({ page }) => {
  await page.goto('/')
  await page.evaluate(() => window.localStorage.removeItem('theme-preference'))
  await page.reload()
  await page.goto('/')

  await expect(page.getByRole('heading', { name: 'Browser Test' })).toBeVisible()
  await expect(page.getByText('Visible browser content')).toBeVisible()
  await expect(page).toHaveTitle('Browser Test - Home')

  const theme = page.getByRole('combobox', { name: 'Theme preference' })
  await expect(theme).toBeVisible()
  await theme.click()
  await page.getByRole('option', { name: 'Dark' }).click()
  await expect(theme).toContainText('Dark')

  await page.reload()
  await expect(page.getByRole('combobox', { name: 'Theme preference' }))
    .toContainText('Dark')
})

test('renders the React account sign-in route', async ({ page }) => {
  await page.route('**/api/public-ui', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ showSignInLink: false }),
    })
  })
  await page.route('**/api/content', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        siteName: 'Browser Test',
        indexBody: 'Content',
        privacyBody: 'Privacy',
      }),
    })
  })
  await page.route('**/api/account/status', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ signedIn: false }),
    })
  })
  await page.goto('/account/sign-in')
  await expect(page).toHaveTitle(/Sign in/)
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible()
  await expect(page.getByLabel('Email')).toBeVisible()
  await expect(page.getByLabel('Password')).toBeVisible()
})

test('returns signed-in users to the home page', async ({ page }) => {
  let signedIn = false
  await page.route('**/api/antiforgery', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ token: 'test-token' }),
    })
  })
  await page.route('**/api/account/login', async (route) => {
    signedIn = true
    await route.fulfill({ status: 204 })
  })
  await page.route('**/api/account/status', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        signedIn,
        userName: signedIn ? 'owner@example.test' : null,
      }),
    })
  })

  await page.goto('/account/sign-in')
  await page.getByLabel('Email').fill('owner@example.test')
  await page.getByLabel('Password').fill('Test password')
  await page.getByRole('button', { name: 'Sign in' }).click()

  await expect(page).toHaveURL(/\/$/)
  await expect(page.getByText('Hello owner@example.test!')).toBeVisible()
})

test('shows Home Text, username, and Logout for a configured editor', async ({ page }) => {
  await page.route('**/api/account/status', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ signedIn: true, userName: 'owner@example.test' }),
    })
  })
  await page.route('**/api/hometext', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify([
        { id: 1, name: 'IndexBody', value: 'Signed-in content' },
      ]),
    })
  })
  await page.route('**/Identity/Account/Logout', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'text/html',
      body: '<input name="__RequestVerificationToken" value="test-token">',
    })
  })

  await page.goto('/')
  await expect(page.getByRole('link', { name: 'Home Text' })).toBeVisible()
  await expect(page.getByText('Hello owner@example.test!')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Logout' })).toBeVisible()
})

test('supports keyboard focus for theme and account navigation', async ({ page }) => {
  await page.goto('/')

  const theme = page.getByRole('combobox', { name: 'Theme preference' })
  await theme.focus()
  await expect(theme).toBeFocused()
  await page.keyboard.press('Enter')
  await expect(page.getByRole('option', { name: 'System' })).toBeVisible()
  await page.keyboard.press('Escape')

  await expect(page.getByRole('link', { name: 'Sign in' })).toHaveCount(0)
})

test('uses responsive viewport without horizontal overflow', async ({ page }) => {
  await page.goto('/')
  await expect(page.getByRole('heading', { name: 'Browser Test' })).toBeVisible()

  const overflow = await page.evaluate(() =>
    document.documentElement.scrollWidth > document.documentElement.clientWidth)
  expect(overflow).toBe(false)
})

test('keeps raw IndexBody across save, reload and theme changes', async ({ page }) => {
  let rawIndexBody =
    '# Raw heading\n\n| A | B |\n|---|---|\n| one | two |\n\n```ts\nconst roundTrip = true\n```'

  await page.route('**/api/content', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        siteName: 'Browser Test',
        indexBody: rawIndexBody,
        privacyBody: 'Privacy',
      }),
    })
  })
  await page.route('**/api/hometext', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify([
        { id: 1, name: 'IndexBody', value: rawIndexBody },
      ]),
    })
  })
  await page.route('**/api/antiforgery', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ token: 'test-token' }),
    })
  })
  await page.route('**/api/hometext/IndexBody', async (route) => {
    if (route.request().method() === 'PUT') {
      const body = route.request().postDataJSON() as { value: string }
      rawIndexBody = body.value
      await route.fulfill({
        status: 200,
        contentType: 'application/json',
        body: JSON.stringify({ id: 1, name: 'IndexBody', value: rawIndexBody }),
      })
      return
    }
    await route.continue()
  })
  await page.route('**/api/account/status', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({ signedIn: true, userName: 'owner@example.test' }),
    })
  })
  await page.route('**/HomeText/Create', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'text/html',
      body: '<input name="__RequestVerificationToken" value="test-token">',
    })
  })

  await page.goto('/hometext')
  await expect(page.getByRole('heading', { name: 'Home Text' })).toBeVisible()
  const editor = page.getByRole('textbox').filter({ has: undefined }).first()
  await expect(editor).toHaveValue(rawIndexBody)
  await editor.fill('# Saved heading\n\n| A | B |\n|---|---|\n| saved | result |')
  await page.getByRole('button', { name: 'Save' }).first().click()
  await page.reload()
  await expect(page.getByRole('textbox').first()).toHaveValue(
    '# Saved heading\n\n| A | B |\n|---|---|\n| saved | result |')

  await page.goto('/')
  await expect(page.getByRole('heading', { name: 'Saved heading' })).toBeVisible()

  const theme = page.getByRole('combobox', { name: 'Theme preference' })
  await theme.click()
  await page.getByRole('option', { name: 'Dark' }).click()
  await page.reload()
  await expect(page.getByRole('heading', { name: 'Saved heading' })).toBeVisible()
  await expect(page.locator('table').filter({ hasText: 'saved' }).filter({ hasText: 'result' }).first())
    .toBeVisible()
  await expect(page.getByRole('combobox', { name: 'Theme preference' }))
    .toContainText('Dark')

  await theme.click()
  await page.getByRole('option', { name: 'Light' }).click()
  await expect(page.getByRole('heading', { name: 'Saved heading' })).toBeVisible()
})
