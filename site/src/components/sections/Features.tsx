import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'
import type { FeatureRowContent } from '../../content/types'
import { useLanguage } from '../../i18n'
import { Section } from '../common/Section'
import { Shot } from '../common/Shot'

/** The two recorded behaviours, each with its recording, then the rest as a plain two-column list. */
export function Features() {
  const { content } = useLanguage()
  const text = content.features
  return (
    <Section id="features" title={text.title} lede={text.lede}>
      {text.rows.map((row) => (
        <FeatureRow key={row.id} row={row} enlargeLabel={content.copy.enlarge} />
      ))}
      <Typography variant="h3" sx={{ fontSize: 19, mt: { xs: 2, md: 3 } }}>{text.moreTitle}</Typography>
      <Box component="dl" sx={{ m: 0, mt: 2, display: 'grid', columnGap: 5, gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' } }}>
        {text.more.map((item) => (
          <Box key={item.title} sx={{ borderTop: 1, borderColor: 'divider', py: 2 }}>
            <Typography component="dt" sx={{ fontWeight: 700, fontSize: 15.5 }}>{item.title}</Typography>
            <Typography component="dd" color="text.secondary" sx={{ m: 0, mt: 0.5, fontSize: 14.5 }}>{item.body}</Typography>
          </Box>
        ))}
      </Box>
    </Section>
  )
}

/**
 * One behaviour: copy and its bullet points side by side, then the recording at full width. The recordings pair a
 * small desktop with the app window, so they need the whole column to stay readable.
 */
function FeatureRow({ row, enlargeLabel }: { row: FeatureRowContent; enlargeLabel: string }) {
  return (
    <Box sx={{ pt: { xs: 1, md: 2 }, pb: { xs: 4, md: 6 } }}>
      <Box sx={{ display: 'grid', columnGap: 6, rowGap: 1.5, alignItems: 'start', gridTemplateColumns: { xs: '1fr', md: '1.2fr 1fr' } }}>
        <Box>
          <Typography variant="h3" sx={{ fontSize: 22 }}>{row.title}</Typography>
          <Typography color="text.secondary" sx={{ fontSize: 14.5, mt: 1.25 }}>{row.body}</Typography>
        </Box>
        <Box component="ul" sx={{ m: 0, mt: { md: 5 }, pl: 2.5, color: 'text.secondary', fontSize: 14, '& li + li': { mt: 0.75 }, '& li::marker': { color: 'primary.main' } }}>
          {row.bullets.map((bullet) => (
            <li key={bullet}>{bullet}</li>
          ))}
        </Box>
      </Box>
      <Shot file={row.media} alt={row.alt} enlargeLabel={enlargeLabel} sx={{ mt: 3 }} />
    </Box>
  )
}
