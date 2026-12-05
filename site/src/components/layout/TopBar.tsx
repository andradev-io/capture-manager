import DarkModeIcon from '@mui/icons-material/DarkMode'
import GitHubIcon from '@mui/icons-material/GitHub'
import LightModeIcon from '@mui/icons-material/LightMode'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import IconButton from '@mui/material/IconButton'
import Stack from '@mui/material/Stack'
import ToggleButton from '@mui/material/ToggleButton'
import ToggleButtonGroup from '@mui/material/ToggleButtonGroup'
import Typography from '@mui/material/Typography'
import { useColorScheme } from '@mui/material/styles'
import { LANGUAGES, REPO } from '../../content'
import type { Language } from '../../content'
import { useActiveSection } from '../../hooks/useActiveSection'
import { useLanguage } from '../../i18n'

const LOGO = `${import.meta.env.BASE_URL}favicon.svg`
const SECTION_IDS = ['how', 'features', 'viewer', 'invite', 'privacy', 'install']

/** Sticky header: brand, section anchors, language, GitHub and theme toggle. */
export function TopBar() {
  const { content, language, setLanguage } = useLanguage()
  const { mode, systemMode, setMode } = useColorScheme()
  const dark = (mode === 'system' ? systemMode : mode) === 'dark'
  const nav = content.nav
  const active = useActiveSection(SECTION_IDS)
  const links = [
    { id: 'how', label: nav.how },
    { id: 'features', label: nav.features },
    { id: 'viewer', label: nav.viewer },
    { id: 'invite', label: nav.invite },
    { id: 'privacy', label: nav.privacy },
    { id: 'install', label: nav.install },
  ]
  return (
    <Box component="header" sx={{ borderBottom: 1, borderColor: 'divider', bgcolor: 'background.default', position: 'sticky', top: 0, zIndex: 20 }}>
      <Stack direction="row" sx={{ maxWidth: 1100, mx: 'auto', px: { xs: 2, sm: 3 }, py: 1, gap: { xs: 1, sm: 2 }, alignItems: 'center' }}>
        <Stack component="a" href="#top" direction="row" sx={{ alignItems: 'center', gap: 1, color: 'text.primary', textDecoration: 'none', whiteSpace: 'nowrap' }}>
          {/* The app's own icon; the wordmark beside it carries the name, so the picture is decorative. */}
          <Box component="img" src={LOGO} alt="" width={26} height={26} sx={{ display: 'block', flexShrink: 0 }} />
          <Typography component="span" sx={{ fontWeight: 800, letterSpacing: '-0.01em' }}>
            capture<Typography component="span" color="primary" sx={{ fontWeight: 800 }}>.manager</Typography>
          </Typography>
        </Stack>
        <Stack component="nav" aria-label={nav.sections} direction="row" sx={{ gap: 0.5, flex: 1, display: { xs: 'none', md: 'flex' } }}>
          {links.map((link) => (
            <Button
              key={link.id}
              href={`#${link.id}`}
              size="small"
              variant={active === link.id ? 'outlined' : 'text'}
              color={active === link.id ? 'primary' : 'inherit'}
              aria-current={active === link.id ? 'location' : undefined}
              // Tighter padding between 900 and 1200 px so six links and the controls fit on one row.
              sx={{ whiteSpace: 'nowrap', opacity: active === link.id ? 1 : 0.8, py: 0.25, paddingInline: { md: '10px', lg: '18px' } }}
            >
              {link.label}
            </Button>
          ))}
        </Stack>
        <Box sx={{ flex: 1, display: { md: 'none' } }} />
        <ToggleButtonGroup exclusive size="small" value={language} aria-label={nav.language} onChange={(_, next: Language | null) => next && setLanguage(next)}>
          {LANGUAGES.map((code) => (
            <ToggleButton key={code} value={code} sx={{ py: 0.25, px: 1, fontSize: 12.5 }} lang={code}>
              {code.toUpperCase()}
            </ToggleButton>
          ))}
        </ToggleButtonGroup>
        <IconButton component="a" href={REPO} target="_blank" rel="noopener noreferrer" aria-label={nav.github}>
          <GitHubIcon fontSize="small" />
        </IconButton>
        <IconButton aria-label={dark ? nav.toLight : nav.toDark} onClick={() => setMode(dark ? 'light' : 'dark')}>
          {dark ? <LightModeIcon fontSize="small" /> : <DarkModeIcon fontSize="small" />}
        </IconButton>
      </Stack>
    </Box>
  )
}
