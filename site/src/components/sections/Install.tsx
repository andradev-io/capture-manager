import DownloadIcon from '@mui/icons-material/Download'
import Box from '@mui/material/Box'
import Button from '@mui/material/Button'
import Link from '@mui/material/Link'
import Stack from '@mui/material/Stack'
import Typography from '@mui/material/Typography'
import type { ReactNode } from 'react'
import { LINKS, RELEASE, SOURCE_SNIPPET } from '../../content'
import { useLanguage } from '../../i18n'
import { CodeBlock } from '../common/CodeBlock'
import { Section } from '../common/Section'

/** Download, what the machine needs, the first call, OBS, and building from source. */
export function Install() {
  const { content } = useLanguage()
  const text = content.install
  return (
    <Section id="install" title={text.title} lede={text.lede}>
      <Stack direction="row" sx={{ gap: 1.5, flexWrap: 'wrap', alignItems: 'center' }}>
        <Button variant="contained" size="large" href={LINKS.installer} startIcon={<DownloadIcon />}>
          {text.download} · v{RELEASE}
        </Button>
        <Button variant="outlined" color="inherit" size="large" href={LINKS.portable}>{text.portable}</Button>
      </Stack>
      <Typography color="text.secondary" sx={{ fontSize: 13, mt: 1.5, maxWidth: '72ch' }}>{text.notPublished}</Typography>
      <Typography color="text.secondary" sx={{ fontSize: 13, mt: 0.75, maxWidth: '72ch' }}>
        <Link href={LINKS.codeSigning} target="_blank" rel="noopener noreferrer" color="inherit" underline="always">{text.signingLink}</Link>
        {': '}{text.signing}
      </Typography>
      <Box sx={{ display: 'grid', columnGap: 6, rowGap: 4, mt: { xs: 4, md: 5 }, gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' } }}>
        <Block title={text.shareTitle}>
          <Box component="ol" sx={LIST}>
            {text.shareSteps.map((step) => (
              <li key={step}>{step}</li>
            ))}
          </Box>
        </Block>
        <Block title={text.requirementsTitle}>
          <Box component="ul" sx={LIST}>
            {text.requirements.map((requirement) => (
              <li key={requirement}>{requirement}</li>
            ))}
          </Box>
        </Block>
        <Block title={text.obsTitle}>
          <Typography color="text.secondary" sx={{ fontSize: 14.5 }}>{text.obsBody}</Typography>
        </Block>
        <Block title={text.sourceTitle}>
          <Typography color="text.secondary" sx={{ fontSize: 14.5, mb: 1.5 }}>{text.sourceNote}</Typography>
          <CodeBlock>{SOURCE_SNIPPET}</CodeBlock>
        </Block>
      </Box>
    </Section>
  )
}

const LIST = { m: 0, pl: 2.75, fontSize: 14.5, color: 'text.secondary', '& li + li': { mt: 0.75 }, '& li::marker': { color: 'primary.main', fontWeight: 700 } } as const

function Block({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Box sx={{ minWidth: 0 }}>
      <Typography variant="h3" sx={{ fontSize: 18, mb: 1.5 }}>{title}</Typography>
      {children}
    </Box>
  )
}
