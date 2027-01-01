import '@testing-library/jest-dom/vitest'
import { cleanup, render, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App'
import { pageTitle } from './pageTitle'
import { fireEvent } from '@testing-library/react'
import {
  loadThemePreference,
  resolveThemeMode,
  saveThemePreference,
} from './themePreference'

describe('Page title', () => {
  it('uses the site name and page name', () => {
    expect(pageTitle('Example Site', '/')).toBe('Example Site - Home')
    expect(pageTitle('Example Site', '/account/sign-in')).toBe(
      'Example Site - Sign in')
    expect(pageTitle('Example Site', '/account')).toBe(
      'Example Site - Account')
    expect(pageTitle('Example Site', '/privacy')).toBe(
      'Example Site - Privacy')
    expect(pageTitle('Example Site', '/hometext')).toBe(
      'Example Site - Home Text')
  })
})

describe('Theme preference', () => {
  it('defaults to system and follows the OS preference', () => {
    const storage = new Map<string, string>()
    expect(loadThemePreference((key) => storage.get(key) ?? null)).toBe('system')
    expect(resolveThemeMode('system', true)).toBe('dark')
    expect(resolveThemeMode('system', false)).toBe('light')
  })

  it('persists explicit light and dark choices', () => {
    const storage = new Map<string, string>()
    saveThemePreference('light', (key, value) => storage.set(key, value))
    expect(loadThemePreference((key) => storage.get(key) ?? null)).toBe('light')
    saveThemePreference('dark', (key, value) => storage.set(key, value))
    expect(loadThemePreference((key) => storage.get(key) ?? null)).toBe('dark')
  })

  it('can return to system and ignore OS choice for explicit modes', () => {
    const storage = new Map<string, string>()
    saveThemePreference('system', (key, value) => storage.set(key, value))
    expect(loadThemePreference((key) => storage.get(key) ?? null)).toBe('system')
    expect(resolveThemeMode('light', true)).toBe('light')
    expect(resolveThemeMode('dark', false)).toBe('dark')
  })
})

describe('React public page', () => {
  beforeEach(() => {
    window.history.replaceState({}, '', '/')
    vi.stubGlobal('fetch', vi.fn(async (input: string | URL | Request) => {
      const url = typeof input === 'string'
        ? input
        : input instanceof URL
          ? input.toString()
          : input.url
      if (url === '/api/content') {
        return new Response(JSON.stringify({
          siteName: 'Test Site',
          indexBody: 'Test raw index body',
          privacyBody: 'Test privacy',
        }), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        })
      }
      if (url === '/api/hometext') {
        return new Response(JSON.stringify([]), {
          status: 401,
          headers: { 'Content-Type': 'application/json' },
        })
      }
      if (url === '/api/public-ui') {
        return new Response(JSON.stringify({ showSignInLink: false }), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        })
      }
      if (url === '/api/account/status') {
        return new Response(JSON.stringify({ signedIn: false }), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        })
      }
      if (url === '/api/account/status') {
        return new Response(JSON.stringify({ signedIn: false }), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        })
      }
      throw new Error(`Unexpected fetch: ${url}`)
    }))
  })

  afterEach(() => {
    cleanup()
    vi.unstubAllGlobals()
  })

  it('renders public content with accessible heading and navigation', async () => {
    render(<App />)

    await waitFor(() =>
      expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent('Test Site'))
    expect(screen.getByRole('link', { name: 'Test Site' })).toHaveAttribute('href', '/')
    expect(screen.getByRole('link', { name: 'Privacy' })).toHaveAttribute('href', '/privacy')
    expect(screen.getByRole('link', { name: 'Red Page' })).toHaveAttribute('href', '/redpage.html')
    expect(screen.queryByRole('link', { name: 'Sign in' })).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Sign out' })).not.toBeInTheDocument()
    expect(screen.queryByText('Sign in to manage content')).not.toBeInTheDocument()
  })

  it('renders the privacy body at the privacy route', async () => {
    window.history.replaceState({}, '', '/privacy')
    render(<App />)

    await waitFor(() =>
      expect(screen.getByText('Test privacy')).toBeInTheDocument())
    expect(screen.queryByText('Test raw index body')).not.toBeInTheDocument()
  })

  it('renders editable site elements at the Home Text route', async () => {
    vi.stubGlobal('fetch', vi.fn(async (input: string | URL | Request) => {
      const url = typeof input === 'string'
        ? input
        : input instanceof URL
          ? input.toString()
          : input.url
      if (url === '/api/content') {
        return new Response(JSON.stringify({
          siteName: 'Test Site',
          indexBody: 'Reader-visible home text',
          privacyBody: 'Test privacy',
        }), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        })
      }
      if (url === '/api/account/status') {
        return new Response(JSON.stringify({
          signedIn: true,
          userName: 'owner@example.test',
        }), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        })
      }
      if (url === '/api/hometext') {
        return new Response(JSON.stringify([
          { id: 1, name: 'SiteName', value: 'Test Site' },
          { id: 2, name: 'IndexBody', value: 'Reader-visible home text' },
          { id: 3, name: 'PrivacyBody', value: 'Test privacy' },
        ]), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        })
      }
      if (url === '/api/public-ui') {
        return new Response(JSON.stringify({ showSignInLink: false }), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        })
      }
      throw new Error(`Unexpected fetch: ${url}`)
    }))

    window.history.replaceState({}, '', '/hometext')
    render(<App />)

    await waitFor(() =>
      expect(screen.getByRole('heading', { name: 'Home Text' })).toBeInTheDocument())
    await waitFor(() =>
      expect(screen.getByDisplayValue('Test Site')).toBeInTheDocument())
    expect(screen.getByDisplayValue('Reader-visible home text')).toBeInTheDocument()
    expect(screen.getByDisplayValue('Test privacy')).toBeInTheDocument()
  })

  it('keeps home text out of the public signed-in view', async () => {
    vi.stubGlobal('fetch', vi.fn(async (input: string | URL | Request) => {
      const url = typeof input === 'string'
        ? input
        : input instanceof URL
          ? input.toString()
          : input.url
      if (url === '/api/content') {
        return new Response(JSON.stringify({
          siteName: 'Test Site',
          indexBody: 'Reader-visible home text',
          privacyBody: 'Test privacy',
        }), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        })
      }
      if (url === '/api/account/status') {
        return new Response(JSON.stringify({
          signedIn: true,
          userName: 'owner@example.test',
        }), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        })
      }
      if (url === '/api/hometext') {
        throw new Error('Home Text should only load on the management route')
      }
      if (url === '/api/public-ui') {
        return new Response(JSON.stringify({ showSignInLink: false }), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        })
      }
      throw new Error(`Unexpected fetch: ${url}`)
    }))

    render(<App />)

    await waitFor(() =>
      expect(screen.getByText('Reader-visible home text')).toBeInTheDocument())
    expect(screen.getByRole('link', { name: 'Home Text' })).toHaveAttribute(
      'href',
      '/hometext')
    expect(screen.queryByRole('heading', { name: 'Home Text' })).not.toBeInTheDocument()
  })

  it('shows Sign in when PublicUi config enables it', async () => {
    vi.stubGlobal('fetch', vi.fn(async (input: string | URL | Request) => {
      const url = typeof input === 'string'
        ? input
        : input instanceof URL
          ? input.toString()
          : input.url
      if (url === '/api/public-ui') {
        return new Response(JSON.stringify({ showSignInLink: true }), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        })
      }
      if (url === '/api/account/status') {
        return new Response(JSON.stringify({ signedIn: false }), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        })
      }
      if (url === '/api/content') {
        return new Response(JSON.stringify({
          siteName: 'Test Site',
          indexBody: 'Test raw index body',
          privacyBody: 'Test privacy',
        }), {
          status: 200,
          headers: { 'Content-Type': 'application/json' },
        })
      }
      if (url === '/api/hometext') {
        return new Response(JSON.stringify([]), {
          status: 401,
          headers: { 'Content-Type': 'application/json' },
        })
      }
      throw new Error(`Unexpected fetch: ${url}`)
    }))

    render(<App />)
    await waitFor(() =>
      expect(screen.getByRole('link', { name: 'Sign in' })).toBeInTheDocument())
  })

  it('exposes a keyboard-addressable theme selector and persists Dark', async () => {
    localStorage.clear()
    render(<App />)

    await waitFor(() =>
      expect(screen.getByText('Test raw index body')).toBeInTheDocument())

    const selector = screen.getByRole('combobox', { name: 'Theme preference' })
    expect(selector).toBeInTheDocument()
    fireEvent.mouseDown(selector)
    fireEvent.click(await screen.findByRole('option', { name: 'Dark' }))
    expect(localStorage.getItem('theme-preference')).toBe('dark')

    cleanup()
    render(<App />)
    await waitFor(() =>
      expect(screen.getByRole('combobox', { name: 'Theme preference' })
        .textContent).toContain('Dark'))
  })
})
