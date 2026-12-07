import PauseIcon from '@mui/icons-material/Pause'
import PlayArrowIcon from '@mui/icons-material/PlayArrow'
import VisibilityOffOutlinedIcon from '@mui/icons-material/VisibilityOffOutlined'
import Box from '@mui/material/Box'
import ButtonBase from '@mui/material/ButtonBase'
import IconButton from '@mui/material/IconButton'
import Stack from '@mui/material/Stack'
import Tooltip from '@mui/material/Tooltip'
import Typography from '@mui/material/Typography'
import useMediaQuery from '@mui/material/useMediaQuery'
import { useEffect, useState } from 'react'
import type { ReactNode } from 'react'
import { DEMO_WINDOWS } from '../../content/demo'
import type { DemoWindow, DemoWindowId } from '../../content/demo'
import { useLanguage } from '../../i18n'
import { FRAME } from '../../theme'
import { DemoScreen, DemoThumb } from './DemoScreens'

const AUTOPLAY_MS = 2800
const STATUS_COLOR = { live: '#8dc63f', standby: '#e5a530', paused: '#ff4d4d' } as const

type Status = keyof typeof STATUS_COLOR

/**
 * The product in miniature: three windows, two of them picked. Focusing one changes what the "audience" frame
 * shows, exactly as the app does. It plays by itself until the visitor touches it.
 */
export function Simulator() {
  const { content } = useLanguage()
  const text = content.sim
  const reducedMotion = useMediaQuery('(prefers-reduced-motion: reduce)')
  const [focusedId, setFocusedId] = useState<DemoWindowId>('roadmap')
  const [paused, setPaused] = useState(false)
  const [autoplay, setAutoplay] = useState(true)

  useEffect(() => {
    if (!autoplay || reducedMotion) return
    const timer = window.setInterval(() => setFocusedId(nextWindow), AUTOPLAY_MS)
    return () => window.clearInterval(timer)
  }, [autoplay, reducedMotion])

  const focused = DEMO_WINDOWS.find((window) => window.id === focusedId) ?? DEMO_WINDOWS[0]
  const status: Status = paused ? 'paused' : focused.picked ? 'live' : 'standby'

  const focus = (id: DemoWindowId) => {
    setAutoplay(false)
    setFocusedId(id)
  }
  const togglePause = () => {
    setAutoplay(false)
    setPaused((current) => !current)
  }

  return (
    <Box sx={{ display: 'grid', gap: 2.25, gridTemplateColumns: { xs: '1fr', md: '330px 1fr' }, width: '100%', textAlign: 'left' }}>
      <Box>
        <PanelLabel>{text.desktop}</PanelLabel>
        <Box component="ul" sx={{ listStyle: 'none', m: 0, p: 0, display: 'grid', gap: { xs: 1, md: 1.25 }, gridTemplateColumns: { xs: 'repeat(3, minmax(0, 1fr))', md: '1fr' } }}>
          {DEMO_WINDOWS.map((window) => (
            <li key={window.id}>
              <WindowRow window={window} focused={window.id === focusedId} onFocus={() => focus(window.id)} />
            </li>
          ))}
        </Box>
      </Box>
      <Stack>
        <PanelLabel>{text.audience}</PanelLabel>
        <Box sx={{ flex: 1, display: 'flex', flexDirection: 'column', bgcolor: FRAME.bg, color: FRAME.text, border: `1px solid ${FRAME.border}`, borderRadius: '10px', overflow: 'hidden' }}>
          <Stack direction="row" sx={{ alignItems: 'center', gap: 1.5, px: 1.75, minHeight: 42, borderBottom: `1px solid ${FRAME.border}`, bgcolor: FRAME.bar }}>
            <Typography sx={{ fontSize: 13.5, fontWeight: 600 }}>Capture Manager</Typography>
            <StatusPill status={status} label={text[status]} />
            <Box sx={{ flex: 1 }} />
            <Tooltip title={paused ? text.resume : text.pause}>
              <IconButton size="small" onClick={togglePause} aria-label={paused ? text.resume : text.pause} aria-pressed={paused} sx={{ color: FRAME.text }}>
                {paused ? <PlayArrowIcon fontSize="small" /> : <PauseIcon fontSize="small" />}
              </IconButton>
            </Tooltip>
          </Stack>
          {/* Every possible content sits in the same grid cell, so the stage is always as tall as the tallest one
              and switching windows never moves the page below it. Only the current one is visible. */}
          <Box sx={{ flex: 1, display: 'grid', placeItems: 'center', p: { xs: 2, md: 3 }, minHeight: { xs: 232, md: 380 } }}>
            {SCREENS.map((window) => (
              <Layer key={window.id} shown={status === 'live' && focused.id === window.id} animate={!reducedMotion}>
                <DemoScreen id={window.id} title={window.title} />
              </Layer>
            ))}
            <Layer shown={status === 'standby'} animate={!reducedMotion}>
              <Blank icon="hidden" title={text.standbyTitle} body={text.standbyText} />
            </Layer>
            <Layer shown={status === 'paused'} animate={!reducedMotion}>
              <Blank icon="paused" title={text.pausedTitle} body={text.pausedText} />
            </Layer>
          </Box>
          <Typography aria-live="polite" sx={{ px: 1.75, py: 1, fontSize: 12.5, color: FRAME.muted, borderTop: `1px solid ${FRAME.border}` }}>
            {status === 'live' ? `${text.showing} ${focused.title}` : text.nothing}
          </Typography>
        </Box>
      </Stack>
    </Box>
  )
}

type ScreenWindow = DemoWindow & { id: Exclude<DemoWindowId, 'chat'> }
const SCREENS = DEMO_WINDOWS.filter((window): window is ScreenWindow => window.picked && window.id !== 'chat')

function Layer({ shown, animate, children }: { shown: boolean; animate: boolean; children: ReactNode }) {
  return (
    <Box
      aria-hidden={!shown}
      sx={{ gridArea: '1 / 1', width: '100%', maxWidth: 560, visibility: shown ? 'visible' : 'hidden', ...(shown && animate ? ENTER : {}) }}
    >
      {children}
    </Box>
  )
}

function nextWindow(current: DemoWindowId): DemoWindowId {
  const index = DEMO_WINDOWS.findIndex((window) => window.id === current)
  return DEMO_WINDOWS[(index + 1) % DEMO_WINDOWS.length].id
}

const ENTER = {
  animation: 'cm-enter 260ms cubic-bezier(0.16, 1, 0.3, 1)',
  '@keyframes cm-enter': { from: { opacity: 0, transform: 'translateY(8px) scale(0.985)' }, to: { opacity: 1, transform: 'none' } },
} as const

function PanelLabel({ children }: { children: string }) {
  return (
    <Typography sx={{ fontSize: 12, fontWeight: 700, letterSpacing: '0.1em', textTransform: 'uppercase', color: 'text.secondary', mb: 1.25 }}>
      {children}
    </Typography>
  )
}

function WindowRow({ window, focused, onFocus }: { window: DemoWindow; focused: boolean; onFocus: () => void }) {
  const { content } = useLanguage()
  const text = content.sim
  return (
    <ButtonBase
      onClick={onFocus}
      aria-pressed={focused}
      sx={{
        width: '100%',
        justifyContent: 'flex-start',
        alignItems: 'stretch',
        textAlign: 'left',
        fontFamily: 'inherit',
        height: '100%',
        borderRadius: '10px',
        overflow: 'hidden',
        bgcolor: 'background.paper',
        border: 1,
        borderColor: focused ? 'primary.main' : 'divider',
        outline: focused ? '2px solid' : 'none',
        outlineColor: 'primary.main',
        outlineOffset: -1,
        transition: 'border-color 160ms ease-out',
        '&:hover': { borderColor: 'primary.main' },
        '&.Mui-focusVisible': { outline: '2px solid', outlineColor: 'text.primary', outlineOffset: 2 },
      }}
    >
      <Box sx={{ display: { xs: 'none', md: 'block' } }}>
        <DemoThumb id={window.id} />
      </Box>
      <Stack sx={{ p: { xs: 1, md: 1.5 }, gap: 0.75, alignItems: 'flex-start', minWidth: 0 }}>
        <Typography sx={{ fontSize: { xs: 12, md: 13.5 }, fontWeight: 700, lineHeight: 1.3 }}>{window.title}</Typography>
        <Box
          component="span"
          sx={{
            border: 1,
            borderColor: window.picked ? 'primary.main' : 'text.secondary',
            color: window.picked ? 'primary.main' : 'text.secondary',
            borderRadius: 999,
            px: { xs: 0.75, md: 1.25 },
            fontSize: { xs: 10.5, md: 11.5 },
            fontWeight: 600,
            lineHeight: 1.7,
          }}
        >
          {window.picked ? text.picked : text.notPicked}
        </Box>
        <Typography component="span" sx={{ fontSize: { xs: 10.5, md: 12 }, fontWeight: 700, color: 'primary.main', visibility: focused ? 'visible' : 'hidden' }}>
          <Box component="span" aria-hidden sx={{ display: 'inline-block', width: 7, height: 7, borderRadius: '50%', bgcolor: 'primary.main', mr: 0.75 }} />
          {text.focused}
        </Typography>
      </Stack>
    </ButtonBase>
  )
}

function StatusPill({ status, label }: { status: Status; label: string }) {
  return (
    <Box sx={{ display: 'inline-flex', alignItems: 'center', gap: 0.9, border: `1px solid ${FRAME.border}`, borderRadius: 999, px: 1.25, fontSize: 12, lineHeight: 1.8 }}>
      <Box aria-hidden sx={{ width: 7, height: 7, borderRadius: '50%', bgcolor: STATUS_COLOR[status] }} />
      {label}
    </Box>
  )
}

function Blank({ icon, title, body }: { icon: 'hidden' | 'paused'; title: string; body: string }) {
  const Icon = icon === 'paused' ? PauseIcon : VisibilityOffOutlinedIcon
  return (
    <Stack sx={{ alignItems: 'center', textAlign: 'center', gap: 1, py: 4, mx: 'auto', maxWidth: 420 }}>
      <Box sx={{ width: 52, height: 52, borderRadius: '50%', display: 'grid', placeItems: 'center', border: `1px solid ${FRAME.border}`, bgcolor: FRAME.bar, color: FRAME.muted }}>
        <Icon fontSize="small" />
      </Box>
      <Typography sx={{ fontWeight: 700, fontSize: 17, mt: 0.5 }}>{title}</Typography>
      <Typography sx={{ fontSize: 13.5, color: FRAME.muted }}>{body}</Typography>
    </Stack>
  )
}
