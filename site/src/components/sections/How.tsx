import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'
import { useLanguage } from '../../i18n'
import { Section } from '../common/Section'

/** The three things a presenter does, in the order they happen. */
export function How() {
  const { content } = useLanguage()
  const text = content.how
  return (
    <Section id="how" title={text.title} lede={text.lede}>
      <Box component="ol" sx={{ listStyle: 'none', m: 0, p: 0, display: 'grid', gap: { xs: 3, md: 4 }, gridTemplateColumns: { xs: '1fr', md: 'repeat(3, 1fr)' } }}>
        {text.steps.map((step, index) => (
          <Box component="li" key={step.title} sx={{ borderTop: 1, borderColor: 'divider', pt: 2 }}>
            <Typography aria-hidden sx={{ fontSize: 40, fontWeight: 800, lineHeight: 1, color: 'primary.main', fontVariantNumeric: 'tabular-nums' }}>
              {index + 1}
            </Typography>
            <Typography variant="h3" sx={{ fontSize: 19, mt: 1.5 }}>{step.title}</Typography>
            <Typography color="text.secondary" sx={{ fontSize: 14.5, mt: 0.75 }}>{step.body}</Typography>
          </Box>
        ))}
      </Box>
    </Section>
  )
}
