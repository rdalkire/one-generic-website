import { lazy, Suspense, useEffect, useState } from 'react'
import {
  AppBar,
  Box,
  Button,
  Container,
  CssBaseline,
  Link,
  MenuItem,
  Paper,
  Select,
  Table,
  TableBody,
  TableCell,
  TableHead,
  TableRow,
  TextField,
  Toolbar,
  Typography,
} from '@mui/material'
import { createTheme, ThemeProvider, useMediaQuery } from '@mui/material'
import {
  loadThemePreference,
  resolveThemeMode,
  saveThemePreference,
  type ThemePreference,
} from './themePreference'
import { pageTitle } from './pageTitle'
import { siteIconDataUrl, validateSiteIcon } from './siteIcon'
const IndexBodyMarkdown = lazy(async () => {
  const module = await import('./IndexBodyMarkdown')
  return { default: module.IndexBodyMarkdown }
})

type PublicContent = {
  siteName: string | null
  siteIcon: string | null
  indexBody: string | null
  privacyBody: string | null
}

type HomeTextRecord = {
  id: number
  name: string
  value: string
}

function AccountSignIn({ onSignedIn }: { onSignedIn: () => Promise<void> }) {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)

  const submit = async () => {
    setError(null)
    try {
      const tokenResponse = await fetch('/api/antiforgery')
      if (!tokenResponse.ok)
        throw new Error('Unable to prepare sign-in')
      const { token } = await tokenResponse.json() as { token: string }
      const response = await fetch('/api/account/login', {
        method: 'POST',
        headers: {
          'Content-Type': 'application/json',
          'X-XSRF-TOKEN': token,
        },
        body: JSON.stringify({ email, password }),
      })
      if (response.status === 202) {
        setError('Two-factor verification is required.')
        return
      }
      if (!response.ok)
        throw new Error('Invalid email or password')
      await onSignedIn()
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : 'Unable to sign in')
    }
  }

  return (
    <Container component="main" maxWidth="sm" sx={{ py: 6 }}>
      <Paper sx={{ p: 3 }}>
        <Typography component="h1" variant="h5" gutterBottom>
          Sign in
        </Typography>
        <TextField
          fullWidth
          label="Email"
          type="email"
          value={email}
          onChange={(event) => setEmail(event.target.value)}
          sx={{ mb: 2 }}
        />
        <TextField
          fullWidth
          label="Password"
          type="password"
          value={password}
          onChange={(event) => setPassword(event.target.value)}
          sx={{ mb: 2 }}
        />
        {error && <Typography color="error" role="alert" sx={{ mb: 2 }}>{error}</Typography>}
        <Button variant="contained" onClick={() => void submit()}>
          Sign in
        </Button>
      </Paper>
    </Container>
  )
}

function App() {
  const prefersDark = useMediaQuery('(prefers-color-scheme: dark)')
  const accountView = window.location.pathname === '/account/sign-in'
  const privacyView = window.location.pathname === '/privacy'
  const managementView = window.location.pathname === '/hometext'
  const [themePreference, setThemePreference] = useState<ThemePreference>(() =>
    loadThemePreference())
  const resolvedTheme = resolveThemeMode(themePreference, prefersDark)
  const theme = createTheme({
    palette: {
      mode: resolvedTheme,
      primary: { main: resolvedTheme === 'dark' ? '#90caf9' : '#1976d2' },
    },
  })
  const [content, setContent] = useState<PublicContent | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [records, setRecords] = useState<HomeTextRecord[]>([])
  const [editing, setEditing] = useState<Record<number, string>>({})
  const [managementError, setManagementError] = useState<string | null>(null)
  const [managementLoading, setManagementLoading] = useState(false)
  const [isSignedIn, setIsSignedIn] = useState(false)
  const [userName, setUserName] = useState<string | null>(null)
  useEffect(() => {
    document.title = pageTitle(content?.siteName ?? null, window.location.pathname)
  }, [content?.siteName, accountView])

  useEffect(() => {
    const dataUrl = siteIconDataUrl(content?.siteIcon)
    const existing = document.querySelector<HTMLLinkElement>('link[rel="icon"]')
    if (!dataUrl) {
      existing?.remove()
      return
    }

    const link = existing ?? document.createElement('link')
    link.rel = 'icon'
    link.type = 'image/svg+xml'
    link.href = dataUrl
    if (!existing)
      document.head.appendChild(link)

    return () => {
      link.remove()
    }
  }, [content?.siteIcon])

  const loadPublicUi = async () => {
    const response = await fetch('/api/public-ui')
    if (!response.ok)
      return
    const options = await response.json() as { showSignInLink: boolean }
    setShowSignInLink(options.showSignInLink)
  }
  const [showSignInLink, setShowSignInLink] = useState(false)
  const toolbarIconUrl = siteIconDataUrl(content?.siteIcon)

  const loadAccountStatus = async () => {
    const response = await fetch('/api/account/status')
    if (!response.ok)
      return
    const status = await response.json() as {
      signedIn: boolean
      userName?: string | null
    }
    setIsSignedIn(status.signedIn)
    setUserName(status.userName ?? null)
  }

  const signOut = async () => {
    const tokenResponse = await fetch('/api/antiforgery')
    if (!tokenResponse.ok)
      throw new Error('Unable to prepare sign-out')
    const { token } = await tokenResponse.json() as { token: string }
    const response = await fetch('/api/account/logout', {
      method: 'POST',
      headers: { 'X-XSRF-TOKEN': token },
    })
    if (!response.ok)
      throw new Error('Unable to sign out')
    setIsSignedIn(false)
    setUserName(null)
    setRecords([])
    window.location.assign('/')
  }

  const completeSignIn = async () => {
    await loadAccountStatus()
    window.location.assign('/')
  }

  const getAntiforgeryToken = async () => {
    const response = await fetch('/api/antiforgery')
    if (!response.ok)
      throw new Error('Sign in before editing content')
    const result = await response.json() as { token?: string }
    if (!result.token)
      throw new Error('Unable to prepare the content edit')
    return result.token
  }

  const loadManagement = async () => {
    setManagementLoading(true)
    const response = await fetch('/api/hometext')
    if (response.status === 401) {
      setManagementLoading(false)
      return
    }
    if (response.status === 403) {
      setIsSignedIn(true)
      setManagementLoading(false)
      throw new Error('This account is not configured to edit content')
    }
    if (!response.ok) {
      setManagementLoading(false)
      throw new Error(`Unable to load content (${response.status})`)
    }
    setIsSignedIn(true)
    const values = await response.json() as HomeTextRecord[]
    setRecords(values)
    setEditing(Object.fromEntries(values.map((record) => [record.id, record.value])))
    setManagementLoading(false)
  }

  const replaceRecord = async (record: HomeTextRecord) => {
    setManagementError(null)
    try {
      if (record.name === 'SiteIcon') {
        const value = editing[record.id] ?? record.value
        if (value.trim() && !validateSiteIcon(value))
          throw new Error('SiteIcon must be a valid, safe SVG.')
      }
      const token = await getAntiforgeryToken()
      const response = await fetch(`/api/hometext/${record.name}`, {
        method: 'PUT',
        headers: {
          'Content-Type': 'application/json',
          'X-XSRF-TOKEN': token,
        },
        body: JSON.stringify({ value: editing[record.id] ?? record.value }),
      })
      if (!response.ok) {
        const payload = await response.json().catch(() => null) as
          | { error?: string }
          | null
        throw new Error(payload?.error
          ? `Unable to save content: ${payload.error}`
          : `Unable to save content (${response.status})`)
      }
      await loadManagement()
      const contentResponse = await fetch('/api/content')
      if (contentResponse.ok)
        setContent(await contentResponse.json() as PublicContent)
    } catch (reason) {
      setManagementError(reason instanceof Error ? reason.message : 'Unable to save content')
    }
  }

  useEffect(() => {
    void (async () => {
      await loadPublicUi()
      try {
        const response = await fetch('/api/content')
        if (!response.ok)
          throw new Error(`Unable to load content (${response.status})`)
        setContent(await response.json() as PublicContent)
      } catch (reason) {
        setError(reason instanceof Error ? reason.message : 'Unable to load content')
      }

      try {
        await loadAccountStatus()
      } catch (reason) {
        setManagementError(reason instanceof Error ? reason.message : 'Unable to load account status')
      }
    })()
  }, [])

  useEffect(() => {
    if (!managementView)
      return
    void loadManagement().catch((reason) =>
      setManagementError(reason instanceof Error
        ? reason.message
        : 'Unable to load management'))
  }, [managementView])

  return (
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <Box sx={{ minHeight: '100vh', display: 'flex', flexDirection: 'column' }}>
        <AppBar position="static" color="default" elevation={1}>
          <Toolbar sx={{ px: { xs: 1, sm: 2 }, flexWrap: 'wrap', rowGap: 1 }}>
            <Box sx={{ display: 'flex', alignItems: 'center', flexGrow: 1, minWidth: 0 }}>
              {toolbarIconUrl && (
                <Box
                  component="img"
                  src={toolbarIconUrl}
                  alt="Site icon"
                  sx={{
                    width: { xs: 48, sm: 56 },
                    height: { xs: 48, sm: 56 },
                    mr: 1,
                    flexShrink: 0,
                  }}
                />
              )}
              <Typography component="h1" variant="h6">
                <Link href="/" color="inherit" underline="hover">
                  {content?.siteName ?? '(site name)'}
                </Link>
              </Typography>
            </Box>
            <Link href="/privacy" color="inherit" underline="hover" sx={{ mr: 2 }}>
              Privacy
            </Link>
            {isSignedIn && (
              <Link
                href="/hometext"
                color="inherit"
                underline="hover"
                sx={{ ml: 2 }}
              >
                Home Text
              </Link>
            )}
            {!isSignedIn && showSignInLink && (
              <Link
                href="/account/sign-in"
                color="inherit"
                underline="hover"
                sx={{ ml: 2 }}
              >
                Sign in
              </Link>
            )}
            {isSignedIn && (
              <Typography sx={{ ml: 2 }}>
                Hello {userName ?? 'user'}!
              </Typography>
            )}
            {isSignedIn && (
              <Link
                component="button"
                color="inherit"
                underline="hover"
                onClick={() => void signOut().catch((reason) =>
                  setManagementError(reason instanceof Error
                    ? reason.message
                    : 'Unable to sign out'))}
                sx={{ ml: 2 }}
              >
                Logout
              </Link>
            )}
            <Select
              size="small"
              value={themePreference}
              inputProps={{ 'aria-label': 'Theme preference' }}
              onChange={(event) => {
                const preference = event.target.value as ThemePreference
                saveThemePreference(preference)
                setThemePreference(preference)
              }}
              sx={{ ml: 1, minWidth: 105 }}
            >
              <MenuItem value="system">System</MenuItem>
              <MenuItem value="light">Light</MenuItem>
              <MenuItem value="dark">Dark</MenuItem>
            </Select>
          </Toolbar>
        </AppBar>

        <Container
          component="main"
          maxWidth="md"
          sx={{ flexGrow: 1, py: { xs: 3, sm: 5, md: 6 }, px: { xs: 2, sm: 3 } }}
        >
          {accountView ? (
            <AccountSignIn onSignedIn={completeSignIn} />
          ) : managementView ? (
            <Box sx={{ '& > :first-of-type': { mt: 0 } }}>
              <Typography id="home-text" component="h1" variant="h5" sx={{ mb: 2 }}>
                Home Text
              </Typography>
              {managementLoading && (
                <Typography color="text.secondary" role="status">
                  Loading content…
                </Typography>
              )}
              {records.length > 0 && (
                <Paper sx={{ p: { xs: 1.5, sm: 2 }, overflowX: 'auto' }} variant="outlined">
                  <Table size="small">
                    <TableHead>
                      <TableRow>
                        <TableCell>Name</TableCell>
                        <TableCell>Value</TableCell>
                        <TableCell align="right">Action</TableCell>
                      </TableRow>
                    </TableHead>
                    <TableBody>
                      {records.map((record) => (
                        <TableRow key={record.id}>
                          <TableCell sx={{ verticalAlign: 'top', width: '20%' }}>
                            {record.name}
                          </TableCell>
                          <TableCell>
                            {record.name === 'SiteIcon' &&
                              (editing[record.id] ?? record.value).trim() &&
                              !validateSiteIcon(editing[record.id] ?? record.value) && (
                                <Typography color="error" role="alert" sx={{ mb: 1 }}>
                                  Enter valid, safe SVG.
                                </Typography>
                              )}
                            <TextField
                              fullWidth
                              multiline
                              minRows={2}
                              value={editing[record.id] ?? record.value}
                              onChange={(event) =>
                                setEditing((current) => ({
                                  ...current,
                                  [record.id]: event.target.value,
                                }))
                              }
                            />
                          </TableCell>
                          <TableCell align="right" sx={{ verticalAlign: 'top' }}>
                            <Button
                              variant="contained"
                              disabled={record.name === 'SiteIcon' &&
                                Boolean((editing[record.id] ?? record.value).trim()) &&
                                !validateSiteIcon(editing[record.id] ?? record.value)}
                              onClick={() => void replaceRecord(record)}
                            >
                              Save
                            </Button>
                          </TableCell>
                        </TableRow>
                      ))}
                    </TableBody>
                  </Table>
                </Paper>
              )}
              {!managementLoading && records.length === 0 && !managementError && (
                <Typography color="text.secondary">
                  No editable content.
                </Typography>
              )}
            </Box>
          ) : privacyView ? (
            <Box sx={{ '& > :first-of-type': { mt: 0 } }}>
              <Suspense fallback={<Typography>Loading content…</Typography>}>
                <IndexBodyMarkdown>
                  {content?.privacyBody ?? '(privacy body)'}
                </IndexBodyMarkdown>
              </Suspense>
            </Box>
          ) : error ? (
            <Typography color="error" role="alert">
              {error}
            </Typography>
          ) : (
            <Box sx={{ '& > :first-of-type': { mt: 0 } }}>
              <Suspense fallback={<Typography>Loading content…</Typography>}>
                <IndexBodyMarkdown>
                  {content?.indexBody ?? '(home index body)'}
                </IndexBodyMarkdown>
              </Suspense>
            </Box>
          )}

          {managementError && (
            <Typography color="text.secondary" role="status" sx={{ mt: 2 }}>
              {managementError}
            </Typography>
          )}
        </Container>
      </Box>
    </ThemeProvider>
  )
}

export default App
