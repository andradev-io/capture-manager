import Box from '@mui/material/Box'
import Link from '@mui/material/Link'
import Typography from '@mui/material/Typography'
import { LINKS } from '../../content'
import { useLanguage } from '../../i18n'
import { Section } from '../common/Section'
import { Shot } from '../common/Shot'

/** The browser-tab alternative, its recording, and the measurements with their limits stated. */
export function WebViewer() {
  const { content } = useLanguage()
  const text = content.viewer
  return (
    <Section id="viewer" title={text.title} lede={text.body}>
      <Shot file={text.media} alt={text.alt} enlargeLabel={content.copy.enlarge} />
      <Box sx={{ display: 'grid', gap: { xs: 3, md: 6 }, mt: { xs: 3, md: 4 }, gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' } }}>
        <Box component="ul" sx={{ m: 0, pl: 2.5, fontSize: 14.5, color: 'text.secondary', '& li + li': { mt: 0.75 }, '& li::marker': { color: 'primary.main' } }}>
          {text.bullets.map((bullet) => (
            <li key={bullet}>{bullet}</li>
          ))}
        </Box>
        <Box>
          <Box component="table" sx={{ width: '100%', borderCollapse: 'collapse', fontSize: 14.5, fontVariantNumeric: 'tabular-nums' }}>
            <Typography component="caption" sx={{ textAlign: 'left', fontWeight: 700, fontSize: 15.5, pb: 1 }}>{text.measuredTitle}</Typography>
            <thead>
              <tr>
                {text.columns.map((column, index) => (
                  <Box component="th" scope="col" key={column} sx={{ textAlign: index === 0 ? 'left' : 'right', fontWeight: 600, fontSize: 12.5, color: 'text.secondary', py: 0.75 }}>
                    {column}
                  </Box>
                ))}
              </tr>
            </thead>
            <tbody>
              {text.rows.map((row) => (
                <Box component="tr" key={row.label} sx={{ borderTop: 1, borderColor: 'divider' }}>
                  <Box component="th" scope="row" sx={{ textAlign: 'left', fontWeight: 400, py: 1 }}>{row.label}</Box>
                  <Box component="td" sx={{ textAlign: 'right', fontWeight: 700, py: 1 }}>{row.value}</Box>
                </Box>
              ))}
            </tbody>
          </Box>
          <Typography color="text.secondary" sx={{ fontSize: 12.5, mt: 1.5 }}>
            {text.measuredNote}{' '}
            <Link href={LINKS.streamTesting} target="_blank" rel="noopener noreferrer" color="primary" underline="hover">stream-testing.md</Link>
          </Typography>
        </Box>
      </Box>
    </Section>
  )
}
