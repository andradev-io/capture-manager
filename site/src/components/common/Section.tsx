import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'
import type { ReactNode } from 'react'

interface Props {
  id: string
  title: string
  lede?: string
  children: ReactNode
}

/** A page section: anchor target, heading, optional lede. More space above the heading than below it. */
export function Section({ id, title, lede, children }: Props) {
  return (
    <Box component="section" id={id} aria-labelledby={`${id}-title`} sx={{ pt: { xs: 7, md: 10 }, scrollMarginTop: 56 }}>
      <Typography id={`${id}-title`} variant="h2" sx={{ fontSize: { xs: 26, md: 32 }, textWrap: 'balance' }}>
        {title}
      </Typography>
      {lede && (
        <Typography color="text.secondary" sx={{ fontSize: 15, mt: 1.25, maxWidth: '68ch' }}>
          {lede}
        </Typography>
      )}
      <Box sx={{ mt: { xs: 3, md: 4 } }}>{children}</Box>
    </Box>
  )
}
