import Box from '@mui/material/Box'
import Link from '@mui/material/Link'
import Paper from '@mui/material/Paper'
import Typography from '@mui/material/Typography'
import { LINKS } from '../../content'
import { useLanguage } from '../../i18n'
import { Section } from '../common/Section'

/** Invite is a preview that is not in a stable release yet (only in a release candidate): the facts, a clear note, the licence notice. */
export function Invite() {
  const { content } = useLanguage()
  const text = content.invite
  return (
    <Section id="invite" title={text.title} lede={text.lede}>
      <Box sx={{ display: 'grid', gap: { xs: 3, md: 6 }, gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' }, alignItems: 'start' }}>
        <Box component="ul" sx={{ m: 0, pl: 2.5, fontSize: 14.5, color: 'text.secondary', '& li + li': { mt: 0.75 }, '& li::marker': { color: 'primary.main' } }}>
          {text.bullets.map((bullet) => (
            <li key={bullet}>{bullet}</li>
          ))}
        </Box>
        <Box sx={{ display: 'grid', gap: 2 }}>
          <Paper sx={{ p: { xs: 2.5, md: 3 }, borderColor: 'warning.main' }}>
            <Typography sx={{ fontWeight: 700, fontSize: 12.5, letterSpacing: '0.1em', textTransform: 'uppercase', color: 'warning.main' }}>
              {text.previewLabel}
            </Typography>
            <Typography component="h3" sx={{ fontWeight: 800, fontSize: 18, mt: 0.5 }}>{text.previewTitle}</Typography>
            <Typography color="text.secondary" sx={{ fontSize: 14.5, mt: 1 }}>{text.previewBody}</Typography>
          </Paper>
          <Paper sx={{ p: { xs: 2.5, md: 3 } }}>
            <Typography component="h3" sx={{ fontWeight: 800, fontSize: 18 }}>{text.licenceTitle}</Typography>
            <Typography color="text.secondary" sx={{ fontSize: 14.5, mt: 1 }}>{text.licenceBody}</Typography>
            <Typography sx={{ fontSize: 14.5, mt: 1.5 }}>
              <Link href={LINKS.thirdPartyNotices} target="_blank" rel="noopener noreferrer" color="primary" underline="hover">
                {text.licenceLink}
              </Link>
            </Typography>
          </Paper>
        </Box>
      </Box>
    </Section>
  )
}
