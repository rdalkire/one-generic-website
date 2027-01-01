export function pageTitle(siteName: string | null, pathname: string): string {
  const name = siteName?.trim() || 'Site'
  if (pathname === '/account/sign-in')
    return `${name} - Sign in`
  if (pathname === '/account')
    return `${name} - Account`
  if (pathname === '/privacy')
    return `${name} - Privacy`
  if (pathname === '/hometext')
    return `${name} - Home Text`
  if (pathname === '/redpage')
    return `${name} - Red Page`
  return `${name} - Home`
}
