import '@testing-library/jest-dom/vitest'
import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, describe, expect, it } from 'vitest'
import { IndexBodyMarkdown } from './IndexBodyMarkdown'

describe('IndexBody Markdown', () => {
  afterEach(cleanup)

  it('renders headings, lists, links and tables as React elements', () => {
    render(
      <IndexBodyMarkdown>
        {'# Heading\n\n- one\n- two\n\n| A | B |\n|---|---|\n| 1 | 2 |\n\n[Site](https://example.com)'}
      </IndexBodyMarkdown>,
    )

    expect(screen.getByRole('heading', { name: 'Heading' })).toBeInTheDocument()
    expect(screen.getAllByRole('listitem')).toHaveLength(2)
    expect(screen.getByRole('table')).toBeInTheDocument()
    expect(screen.getAllByRole('columnheader')).toHaveLength(2)
    expect(screen.getAllByRole('cell')).toHaveLength(2)
    expect(screen.getByRole('link', { name: 'Site' })).toHaveAttribute(
      'href',
      'https://example.com',
    )
  })

  it('sanitizes raw HTML and blocks remote images', () => {
    const { container } = render(
      <IndexBodyMarkdown>
        {'<script>alert(1)</script><b>Bold HTML</b>\n\n![remote](https://example.com/pixel.png)\n\n[javascript](javascript:alert(1))'}
      </IndexBodyMarkdown>,
    )

    expect(container.querySelector('script')).toBeNull()
    expect(container.querySelector('img')).toBeNull()
    expect(container.querySelector('b')).not.toBeNull()
    expect(container.querySelector('a[href^="javascript"]')).toBeNull()
  })

  it('renders fenced code', () => {
    render(<IndexBodyMarkdown>{'```ts\nconst value = 1\n```'}</IndexBodyMarkdown>)
    expect(screen.getByText('const value = 1')).toBeInTheDocument()
  })
})
