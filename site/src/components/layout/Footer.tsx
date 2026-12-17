import Box from '@mui/material/Box'
import Link from '@mui/material/Link'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import { LINKS, OWNER_URL, REPO, SUPPORT_URL } from '../../content'
import { useLanguage } from '../../i18n'

const OPEN = { target: '_blank', rel: 'noopener noreferrer' } as const

/** Page footer: who makes it, where the code, releases and docs live, and how to support the project. */
export function Footer() {
  const { content, language } = useLanguage()
  const text = content.footer
  const links = [
    { label: text.source, href: REPO },
    { label: text.releases, href: LINKS.releases },
    { label: text.docs, href: LINKS.docs[language] },
    { label: text.issues, href: LINKS.issues },
    { label: text.license, href: LINKS.license },
    { label: text.signing, href: LINKS.codeSigning },
    { label: text.privacy, href: LINKS.privacy },
  ]
  return (
    <Box component="footer" sx={{ borderTop: 1, borderColor: 'divider', mt: { xs: 8, md: 12 } }}>
      <Box sx={{ maxWidth: 1100, mx: 'auto', px: { xs: 2, sm: 3 }, py: 3 }}>
        <Stack direction="row" sx={{ flexWrap: 'wrap', columnGap: 2.5, rowGap: 1, alignItems: 'center' }}>
          <Link href={OWNER_URL} {...OPEN} variant="body2" color="text.primary" underline="hover" sx={{ fontWeight: 700, mr: 'auto' }}>
            {text.by}
          </Link>
          {links.map((link) => (
            <Link key={link.href} href={link.href} {...OPEN} variant="body2" color="text.secondary" underline="hover">
              {link.label}
            </Link>
          ))}
        </Stack>
        <Typography variant="body2" color="text.secondary" sx={{ mt: 1.5 }}>
          {text.supportNote}{' '}
          <Link href={SUPPORT_URL} {...OPEN} color="text.primary" underline="hover">
            {text.support}
          </Link>
        </Typography>
      </Box>
    </Box>
  )
}
