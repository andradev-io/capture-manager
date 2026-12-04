import Box from '@mui/material/Box'
import Typography from '@mui/material/Typography'
import { useLanguage } from '../../i18n'
import { Section } from '../common/Section'
import { Shot } from '../common/Shot'

const SIZES: Record<string, [number, number]> = {
  'picker.png': [946, 633],
  'profile-save.png': [746, 513],
  'app-clean-view.png': [900, 600],
  'settings-general.png': [746, 513],
  'settings-focus.png': [746, 513],
}

/** The app's own windows, one per row: copy on one side, a real capture on the other, alternating. */
export function Tour() {
  const { content } = useLanguage()
  const text = content.tour
  return (
    <Section id="tour" title={text.title} lede={text.lede}>
      {text.rows.map((row, index) => (
        <Box
          key={row.id}
          sx={{ display: 'grid', gap: { xs: 2, md: 6 }, alignItems: 'center', py: { xs: 3, md: 4 }, gridTemplateColumns: { xs: '1fr', md: index % 2 === 1 ? '1.35fr 1fr' : '1fr 1.35fr' } }}
        >
          <Box sx={{ order: { xs: 0, md: index % 2 === 1 ? 2 : 0 } }}>
            <Typography variant="h3" sx={{ fontSize: 22 }}>{row.title}</Typography>
            <Typography color="text.secondary" sx={{ fontSize: 14.5, mt: 1.25 }}>{row.body}</Typography>
          </Box>
          <Box sx={{ display: 'grid', gap: 2 }}>
            {row.media.map((file, position) => (
              <Shot key={file} file={file} alt={row.alt[position]} enlargeLabel={content.copy.enlargeStill} width={SIZES[file][0]} height={SIZES[file][1]} />
            ))}
          </Box>
        </Box>
      ))}
    </Section>
  )
}
