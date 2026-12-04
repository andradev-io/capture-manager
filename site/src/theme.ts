import { createTheme } from '@mui/material/styles'

// Visual language of the andradev.io tool sites (arcade.nvim, envmgr): JetBrains Mono everywhere, flat surfaces
// with thin borders and no shadows, uppercase bold headlines, pill buttons and chips. Same theme file as those
// sites except for the accent: Capture Manager's green replaces their olive.

// Served from the site itself (@fontsource-variable): no request to a font host.
export const monoFont = '"JetBrains Mono Variable", "JetBrains Mono", Consolas, monospace'
export const ACCENT = '#8dc63f'

/** Frames that show the app or a recording stay dark in both colour schemes. */
export const FRAME = { bg: '#101010', bar: '#181818', border: '#2a2a2a', text: '#f5f5f5', muted: '#9a9a9a' } as const

export const theme = createTheme({
  cssVariables: { colorSchemeSelector: 'class' },
  colorSchemes: {
    light: {
      palette: {
        // #8dc63f is too pale on white for text and outlines; a deeper green keeps the look and passes contrast.
        primary: { main: '#47700f', light: ACCENT, dark: '#35540b', contrastText: '#ffffff' },
        secondary: { main: '#222222', contrastText: '#ffffff' },
        info: { main: '#3f8aa1' },
        success: { main: '#47700f' },
        warning: { main: '#a86500' },
        error: { main: '#d23030' },
        background: { default: '#ffffff', paper: '#ffffff' },
        text: { primary: '#222222', secondary: '#5f6368' },
        divider: 'rgba(34,34,34,0.14)',
      },
    },
    dark: {
      palette: {
        primary: { main: ACCENT, dark: '#6fa82e', contrastText: '#121212' },
        secondary: { main: '#f5f5f5', contrastText: '#121212' },
        info: { main: '#4b9bb3' },
        success: { main: ACCENT },
        warning: { main: '#e5a530' },
        error: { main: '#ff4d4d' },
        background: { default: '#121212', paper: '#222222' },
        text: { primary: '#f5f5f5', secondary: '#a7a9a3' },
        divider: 'rgba(245,245,245,0.12)',
      },
    },
  },
  typography: {
    fontFamily: monoFont,
    h1: { fontWeight: 800, textTransform: 'uppercase', letterSpacing: '-0.01em', lineHeight: 1.05 },
    h2: { fontWeight: 800, textTransform: 'uppercase', letterSpacing: '-0.01em', lineHeight: 1.1 },
    h3: { fontWeight: 700, textTransform: 'uppercase', lineHeight: 1.15 },
    h4: { fontWeight: 700, textTransform: 'uppercase' },
    h5: { fontWeight: 700 },
    h6: { fontWeight: 700 },
    button: { textTransform: 'none', fontWeight: 600 },
  },
  shape: { borderRadius: 10 },
  components: {
    MuiPaper: {
      defaultProps: { elevation: 0 },
      styleOverrides: { root: ({ theme: t }) => ({ backgroundImage: 'none', border: `1px solid ${t.palette.divider}` }) },
    },
    MuiButton: {
      defaultProps: { disableElevation: true },
      styleOverrides: { root: { borderRadius: 999, paddingInline: 18 } },
    },
    MuiChip: { styleOverrides: { root: { borderRadius: 999, fontWeight: 600 } } },
    MuiToggleButton: { styleOverrides: { root: { textTransform: 'none', fontWeight: 600 } } },
  },
})
