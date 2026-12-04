import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'
import { useLanguage } from '../../i18n'
import { Section } from '../common/Section'

/** The questions a first-time visitor asks, answered in a sentence or two. */
export function Faq() {
  const { content } = useLanguage()
  const text = content.faq
  return (
    <Section id="questions" title={text.title}>
      <Box component="dl" sx={{ m: 0, maxWidth: 820 }}>
        {text.items.map((item) => (
          <Box key={item.question} sx={{ borderTop: 1, borderColor: 'divider', py: 2.25 }}>
            <Typography component="dt" sx={{ fontWeight: 700, fontSize: 16 }}>{item.question}</Typography>
            <Typography component="dd" color="text.secondary" sx={{ m: 0, mt: 0.75, fontSize: 14.5, maxWidth: '70ch' }}>{item.answer}</Typography>
          </Box>
        ))}
      </Box>
    </Section>
  )
}
