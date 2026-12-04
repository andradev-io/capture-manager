import CheckIcon from '@mui/icons-material/Check'
import ContentCopyIcon from '@mui/icons-material/ContentCopy'
import Box from '@mui/material/Box'
import IconButton from '@mui/material/IconButton'
import Tooltip from '@mui/material/Tooltip'
import { useClipboard } from '../../hooks/useClipboard'
import { useLanguage } from '../../i18n'

interface Props {
  children: string
  /** Text put on the clipboard; defaults to `children` without comment lines. */
  copyText?: string
}

const withoutComments = (s: string) =>
  s
    .split('\n')
    .filter((l) => !l.startsWith('#'))
    .join('\n')
    .trim()

/** Monospace block for commands, with a copy button. */
export function CodeBlock({ children, copyText }: Props) {
  const { copied, copy } = useClipboard()
  const { content } = useLanguage()
  return (
    <Box sx={{ border: 1, borderColor: 'divider', borderRadius: '10px', bgcolor: 'background.paper', overflow: 'hidden' }}>
      <Box sx={{ display: 'flex', justifyContent: 'flex-end', px: 0.75, pt: 0.5 }}>
        <Tooltip title={copied ? content.copy.copied : content.copy.copy}>
          <IconButton size="small" aria-label={content.copy.copy} onClick={() => void copy(copyText ?? withoutComments(children))}>
            {copied ? <CheckIcon fontSize="small" /> : <ContentCopyIcon fontSize="small" />}
          </IconButton>
        </Tooltip>
      </Box>
      <Box
        component="pre"
        sx={{
          m: 0,
          px: 2,
          pb: 2,
          fontFamily: 'inherit',
          fontSize: 13.5,
          lineHeight: 1.7,
          overflowX: 'auto',
        }}
      >
        {children}
      </Box>
    </Box>
  )
}
