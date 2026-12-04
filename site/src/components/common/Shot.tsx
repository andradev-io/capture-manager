import Box from '@mui/material/Box'
import Link from '@mui/material/Link'
import type { SxProps, Theme } from '@mui/material/styles'
import { FRAME } from '../../theme'

interface Props {
  /** File in docs/images (copied to public/media by scripts/copy-media.mjs). A GIF has a PNG of the same name as its still frame. */
  file: string
  alt: string
  /** Label of the link that opens the recording at full size. */
  enlargeLabel: string
  /** Intrinsic size, so the page does not shift while the file loads. Defaults to the recordings' 1280 x 660. */
  width?: number
  height?: number
  sx?: SxProps<Theme>
}

/**
 * A recording of the app in a bordered frame, dark in both colour schemes. Visitors who ask for reduced motion
 * get the still frame instead of the loop. The frame links to the file itself, so it can be read at full size
 * on a phone.
 */
export function Shot({ file, alt, enlargeLabel, width = 1280, height = 660, sx }: Props) {
  const frame = { border: `1px solid ${FRAME.border}`, borderRadius: '10px', overflow: 'hidden', bgcolor: '#161616', lineHeight: 0 }
  const animated = file.endsWith('.gif')
  const still = file.replace(/\.gif$/, '.png')
  return (
    <Box component="figure" sx={[{ m: 0 }, ...(Array.isArray(sx) ? sx : sx ? [sx] : [])]}>
      <Box component="a" href={`media/${file}`} target="_blank" rel="noopener noreferrer" aria-label={`${enlargeLabel}: ${alt}`} sx={{ display: 'block', ...frame }}>
        <picture>
          {animated && <source media="(prefers-reduced-motion: reduce)" srcSet={`media/${still}`} />}
          <Box component="img" src={`media/${file}`} alt={alt} loading="lazy" width={width} height={height} sx={{ display: 'block', width: '100%', height: 'auto' }} />
        </picture>
      </Box>
      <Box component="figcaption" sx={{ mt: 0.75, fontSize: 12.5, textAlign: 'right' }}>
        <Link href={`media/${file}`} target="_blank" rel="noopener noreferrer" color="text.secondary" underline="hover">
          {enlargeLabel}
        </Link>
      </Box>
    </Box>
  )
}
