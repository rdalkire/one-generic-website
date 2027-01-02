export const MAX_SITE_ICON_LENGTH = 64 * 1024

export function validateSiteIcon(value: string): boolean {
  const svg = value.trim()
  if (!svg || svg.length > MAX_SITE_ICON_LENGTH)
    return false

  try {
    const document = new DOMParser().parseFromString(svg, 'image/svg+xml')
    if (document.querySelector('parsererror'))
      return false

    const root = document.documentElement
    if (root.localName !== 'svg' ||
        root.namespaceURI !== 'http://www.w3.org/2000/svg')
      return false

    for (const element of Array.from(document.querySelectorAll('*'))) {
      if (element.namespaceURI !== 'http://www.w3.org/2000/svg')
        return false
      if (element.localName === 'script' ||
          element.localName === 'foreignObject')
        return false

      for (const attribute of Array.from(element.attributes)) {
        const name = attribute.localName.toLowerCase()
        const attributeValue = attribute.value.trim()
        if (name.startsWith('on'))
          return false
        if (name === 'href' || name === 'src' || name === 'data') {
          if (attributeValue &&
              !attributeValue.startsWith('#') &&
              (attributeValue.includes(':') || attributeValue.startsWith('//')))
            return false
        }
        if (/url\s*\(|javascript:/i.test(attributeValue))
          return false
      }
    }

    return true
  } catch {
    return false
  }
}

export function siteIconDataUrl(value: string | null | undefined): string | null {
  if (!value?.trim() || !validateSiteIcon(value))
    return null
  return `data:image/svg+xml;charset=utf-8,${encodeURIComponent(value.trim())}`
}
