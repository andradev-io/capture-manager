import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'
import { useLanguage } from '../../i18n'
import { Section } from '../common/Section'
import { Shot } from '../common/Shot'

const DOT = { live: '#8dc63f', standby: '#e5a530', paused: '#ff4d4d' } as const

/** The app itself in the three states a presenter meets: real captures of the installed program. */
export function States() {
  const { content } = useLanguage()
  const text = content.states
  return (
    <Section id="states" title={text.title} lede={text.lede}>
      <Box component="ul" sx={{ listStyle: 'none', m: 0, p: 0, display: 'grid', gap: { xs: 4, md: 3 }, gridTemplateColumns: { xs: '1fr', md: 'repeat(3, 1fr)' } }}>
        {text.items.map((item) => (
          <Box component="li" key={item.id}>
            <Shot file={`app-${item.id}.png`} alt={item.alt} enlargeLabel={content.copy.enlargeStill} width={900} height={600} />
            <Typography sx={{ fontWeight: 800, fontSize: 18, mt: 1.75, display: 'flex', alignItems: 'center', gap: 1 }}>
              <Box component="span" aria-hidden sx={{ width: 9, height: 9, borderRadius: '50%', bgcolor: DOT[item.id] }} />
              {item.name}
            </Typography>
            <Typography color="text.secondary" sx={{ fontSize: 14.5, mt: 0.5 }}>{item.body}</Typography>
          </Box>
        ))}
      </Box>
    </Section>
  )
}
