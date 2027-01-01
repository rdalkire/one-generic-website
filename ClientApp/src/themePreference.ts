export type ThemePreference = 'system' | 'light' | 'dark'
export type ResolvedTheme = 'light' | 'dark'

const storageKey = 'theme-preference'

export function loadThemePreference(
  getItem: (key: string) => string | null = (key) => localStorage.getItem(key),
): ThemePreference {
  const value = getItem(storageKey)
  return value === 'light' || value === 'dark' || value === 'system'
    ? value
    : 'system'
}

export function saveThemePreference(
  preference: ThemePreference,
  setItem: (key: string, value: string) => void =
    (key, value) => localStorage.setItem(key, value),
) {
  setItem(storageKey, preference)
}

export function resolveThemeMode(
  preference: ThemePreference,
  prefersDark: boolean,
): ResolvedTheme {
  if (preference === 'light')
    return 'light'
  if (preference === 'dark')
    return 'dark'
  return prefersDark ? 'dark' : 'light'
}
