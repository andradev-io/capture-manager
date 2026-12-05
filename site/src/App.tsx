import Box from '@mui/material/Box'
import Container from '@mui/material/Container'
import { Footer } from './components/layout/Footer'
import { TopBar } from './components/layout/TopBar'
import { Faq } from './components/sections/Faq'
import { Features } from './components/sections/Features'
import { Hero } from './components/sections/Hero'
import { How } from './components/sections/How'
import { Install } from './components/sections/Install'
import { Invite } from './components/sections/Invite'
import { Privacy } from './components/sections/Privacy'
import { States } from './components/sections/States'
import { Tour } from './components/sections/Tour'
import { WebViewer } from './components/sections/WebViewer'

/** Single-page product site: working demonstration, how it works, features, web viewer, Invite preview, privacy, install. */
export default function App() {
  return (
    <Box sx={{ minHeight: '100dvh', display: 'flex', flexDirection: 'column' }}>
      <TopBar />
      <Container maxWidth={false} component="main" sx={{ maxWidth: 1100, flex: 1, px: { xs: 2, sm: 3 } }}>
        <Hero />
        <How />
        <States />
        <Features />
        <Tour />
        <WebViewer />
        <Invite />
        <Privacy />
        <Install />
        <Faq />
      </Container>
      <Footer />
    </Box>
  )
}
