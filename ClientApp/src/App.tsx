import { useEffect, useState } from 'react'
import {
  AppBar,
  Box,
  Container,
  CssBaseline,
  Link,
  Toolbar,
  Typography,
} from '@mui/material'

type PublicContent = {
  siteName: string | null
  indexBody: string | null
  privacyBody: string | null
}

function App() {
  const [content, setContent] = useState<PublicContent | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    fetch('/api/content')
      .then(async (response) => {
        if (!response.ok)
          throw new Error(`Unable to load content (${response.status})`)
        return response.json() as Promise<PublicContent>
      })
      .then(setContent)
      .catch((reason: unknown) =>
        setError(reason instanceof Error ? reason.message : 'Unable to load content'))
  }, [])

  return (
    <>
      <CssBaseline />
      <Box sx={{ minHeight: '100vh', display: 'flex', flexDirection: 'column' }}>
        <AppBar position="static" color="default" elevation={1}>
          <Toolbar>
            <Typography component="h1" variant="h6" sx={{ flexGrow: 1 }}>
              {content?.siteName ?? '(site name)'}
            </Typography>
            <Link href="/Home/Privacy" color="inherit" underline="hover" sx={{ mr: 2 }}>
              Privacy
            </Link>
            <Link href="/redpage.html" color="inherit" underline="hover">
              Red Page
            </Link>
          </Toolbar>
        </AppBar>

        <Container component="main" maxWidth="md" sx={{ flexGrow: 1, py: 6 }}>
          {error ? (
            <Typography color="error" role="alert">
              {error}
            </Typography>
          ) : (
            <Box component="pre" sx={{ whiteSpace: 'pre-wrap', fontFamily: 'inherit' }}>
              {content?.indexBody ?? '(home index body)'}
            </Box>
          )}
        </Container>
      </Box>
    </>
  )
}

export default App
