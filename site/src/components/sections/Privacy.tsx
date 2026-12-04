import Box from '@mui/material/Box'
import Paper from '@mui/material/Paper'
import Typography from '@mui/material/Typography'
import { useLanguage } from '../../i18n'
import { Section } from '../common/Section'

/** The guarantees, stated as what the product never does. */
export function Privacy() {
  const { content } = useLanguage()
  const text = content.privacy
  return (
    <Section id="privacy" title={text.title} lede={text.lede}>
      <Box component="ul" sx={{ listStyle: 'none', m: 0, p: 0, display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' } }}>
        {text.items.map((item) => (
          <Paper component="li" key={item.title} sx={{ p: { xs: 2.5, md: 3 } }}>
            <Typography sx={{ fontWeight: 800, fontSize: { xs: 18, md: 20 }, lineHeight: 1.25, textWrap: 'balance' }}>
              <Typography component="span" variant="inherit" color="primary">{text.never}</Typography> {item.title}
            </Typography>
            <Typography color="text.secondary" sx={{ fontSize: 14.5, mt: 1.25 }}>{item.body}</Typography>
          </Paper>
        ))}
      </Box>
    </Section>
  )
}
