import DownloadIcon from '@mui/icons-material/Download'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Link from '@mui/material/Link'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { LINKS, RELEASE, REPO, SUPPORT_BUTTON_IMAGE, SUPPORT_URL } from '../../content'
import { useLanguage } from '../../i18n'
import { Simulator } from './Simulator'

/** Height of the Buy Me a Coffee image: modest, close to the 36.5px of the buttons above. */
const SUPPORT_HEIGHT = 36

/** Headline and the two calls to action, then the working demonstration across the full width. */
export function Hero() {
  const { content } = useLanguage()
  const text = content.hero
  return (
    <Box id="top" sx={{ pt: { xs: 3, md: 6 } }}>
      <Box sx={{ display: 'grid', gap: { xs: 2.5, md: 7 }, alignItems: 'end', gridTemplateColumns: { xs: '1fr', md: '1.25fr 1fr' } }}>
        <Typography variant="h1" sx={{ fontSize: { xs: 34, sm: 46, md: 56 }, textWrap: 'balance' }}>
          {text.titleA}{' '}
          <Typography component="span" variant="inherit" color="primary">{text.titleB}</Typography>
        </Typography>
        <Stack sx={{ gap: { xs: 1.75, md: 2.25 } }}>
          <Typography color="text.secondary" sx={{ fontSize: { xs: 15, md: 16 }, maxWidth: '46ch' }}>{text.lede}</Typography>
          <Stack direction="row" sx={{ gap: { xs: 1, md: 1.5 }, flexWrap: 'wrap' }}>
            <Button variant="contained" href={LINKS.installer} startIcon={<DownloadIcon />}>{text.download}</Button>
            <Button variant="outlined" color="inherit" href={REPO} target="_blank" rel="noopener noreferrer">{text.github}</Button>
          </Stack>
          <Typography variant="caption" color="text.secondary">
            <Link href={LINKS.release} target="_blank" rel="noopener noreferrer" color="inherit" underline="hover">v{RELEASE}</Link>
            {' · '}{text.note}
          </Typography>
          <Stack sx={{ flexDirection: { xs: 'column', sm: 'row' }, alignItems: { xs: 'flex-start', sm: 'center' }, gap: { xs: 1, sm: 1.5 } }}>
            <Typography variant="caption" color="text.secondary">{text.supportNote}</Typography>
            <Box
              component="a"
              href={SUPPORT_URL}
              target="_blank"
              rel="noopener noreferrer"
              sx={{ display: 'inline-flex', borderRadius: '8px', transition: 'opacity 160ms', '&:hover': { opacity: 0.85 } }}
            >
              {/* Official image from Buy Me a Coffee's button generator; width/height give its 545 x 153 ratio, so the space is reserved before it arrives. */}
              <Box component="img" src={SUPPORT_BUTTON_IMAGE} alt={text.support} width={545} height={153} loading="eager" sx={{ display: 'block', height: SUPPORT_HEIGHT, width: 'auto' }} />
            </Box>
          </Stack>
        </Stack>
      </Box>
      <Box sx={{ mt: { xs: 3, md: 5 } }}>
        <Simulator />
      </Box>
    </Box>
  )
}
