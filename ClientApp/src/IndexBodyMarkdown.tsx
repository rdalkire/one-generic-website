import {
  Link as MuiLink,
  Table as MuiTable,
  TableBody as MuiTableBody,
  TableCell as MuiTableCell,
  TableContainer as MuiTableContainer,
  TableHead as MuiTableHead,
  TableRow as MuiTableRow,
  Typography,
} from '@mui/material'
import ReactMarkdown from 'react-markdown'
import remarkGfm from 'remark-gfm'
import rehypeRaw from 'rehype-raw'
import rehypeSanitize, { defaultSchema } from 'rehype-sanitize'

type IndexBodyMarkdownProps = {
  children: string
}

const safeSchema = {
  ...defaultSchema,
  tagNames: [
    ...(defaultSchema.tagNames ?? []),
    'table',
    'thead',
    'tbody',
    'tfoot',
    'tr',
    'th',
    'td',
    'b',
    'strong',
    'i',
    'em',
  ],
  attributes: {
    ...defaultSchema.attributes,
    a: [...(defaultSchema.attributes?.a ?? []), ['href', 'http', 'https', 'mailto']],
  },
}

export function IndexBodyMarkdown({ children }: IndexBodyMarkdownProps) {
  return (
    <ReactMarkdown
      remarkPlugins={[remarkGfm]}
      rehypePlugins={[rehypeRaw, [rehypeSanitize, safeSchema]]}
      skipHtml={false}
      components={{
        a: ({ href, children: linkText, ...props }) => {
          if (!href)
            return <>{linkText}</>
          let url: URL
          try {
            url = new URL(href, 'https://site.invalid')
          } catch {
            return <>{linkText}</>
          }
          if (url.protocol !== 'http:' && url.protocol !== 'https:' &&
              url.protocol !== 'mailto:')
            return <>{linkText}</>
          return (
            <MuiLink
              href={href}
              rel="noopener noreferrer"
              target={href.startsWith('http') ? '_blank' : undefined}
              {...props}
            >
              {linkText}
            </MuiLink>
          )
        },
        img: () => null,
        table: ({ children }) => (
          <MuiTableContainer
            component="div"
            sx={{
              my: 2,
              width: '100%',
              overflowX: 'auto',
              border: 1,
              borderColor: 'divider',
              borderRadius: 1,
            }}
          >
            <MuiTable size="small" sx={{ minWidth: 320 }}>
              {children}
            </MuiTable>
          </MuiTableContainer>
        ),
        thead: ({ children }) => <MuiTableHead>{children}</MuiTableHead>,
        tbody: ({ children }) => <MuiTableBody>{children}</MuiTableBody>,
        tr: ({ children }) => (
          <MuiTableRow
            sx={{
              '&:nth-of-type(even)': {
                backgroundColor: 'action.hover',
              },
              '&:last-child td': { borderBottom: 0 },
            }}
          >
            {children}
          </MuiTableRow>
        ),
        th: ({ children }) => (
          <MuiTableCell
            component="th"
            scope="col"
            sx={{
              fontWeight: 700,
              backgroundColor: 'action.selected',
              borderBottomWidth: 2,
              borderRight: 1,
              borderColor: 'divider',
              py: 1,
              px: 1.5,
              whiteSpace: 'nowrap',
              '&:last-child': { borderRight: 0 },
            }}
          >
            {children}
          </MuiTableCell>
        ),
        td: ({ children }) => (
          <MuiTableCell
            sx={{
              borderRight: 1,
              borderColor: 'divider',
              py: 1,
              px: 1.5,
              verticalAlign: 'top',
              '&:last-child': { borderRight: 0 },
            }}
          >
            {children}
          </MuiTableCell>
        ),
        h1: ({ children }) => (
          <Typography component="h1" variant="h4" gutterBottom>
            {children}
          </Typography>
        ),
        h2: ({ children }) => (
          <Typography component="h2" variant="h5" gutterBottom>
            {children}
          </Typography>
        ),
        h3: ({ children }) => (
          <Typography component="h3" variant="h6" gutterBottom>
            {children}
          </Typography>
        ),
        pre: ({ children: code }) => (
          <pre style={{ overflowX: 'auto', maxWidth: '100%' }}>{code}</pre>
        ),
      }}
    >
      {children}
    </ReactMarkdown>
  )
}
