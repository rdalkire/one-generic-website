import { describe, expect, it } from 'vitest'
import { siteIconDataUrl, validateSiteIcon } from './siteIcon'

describe('Site icon', () => {
  it('accepts a minimal namespaced SVG and creates a data URL', () => {
    const svg = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10"><path d="M0 0h10v10z"/></svg>'
    expect(validateSiteIcon(svg)).toBe(true)
    expect(siteIconDataUrl(svg)).toMatch(/^data:image\/svg\+xml(?:;[^,]+)?,/)
  })

  it('rejects malformed and non-SVG markup', () => {
    expect(validateSiteIcon('<svg')).toBe(false)
    expect(validateSiteIcon('<div>icon</div>')).toBe(false)
  })

  it('rejects unsafe SVG elements, handlers and external resources', () => {
    expect(validateSiteIcon('<svg xmlns="http://www.w3.org/2000/svg"><script /></svg>')).toBe(false)
    expect(validateSiteIcon('<svg xmlns="http://www.w3.org/2000/svg" onload="alert(1)"/>')).toBe(false)
    expect(validateSiteIcon('<svg xmlns="http://www.w3.org/2000/svg"><foreignObject/></svg>')).toBe(false)
    expect(validateSiteIcon('<svg xmlns="http://www.w3.org/2000/svg"><image href="https://example.test/icon.png"/></svg>')).toBe(false)
  })

  it('returns no data URL for null or whitespace', () => {
    expect(siteIconDataUrl(null)).toBeNull()
    expect(siteIconDataUrl('  ')).toBeNull()
  })
})
