import type { Content } from './types'

export const en: Content = {
  meta: {
    title: 'Capture Manager: share one window, keep switching apps',
    description:
      'Capture Manager for Windows: pick the windows you are willing to show and share one window that follows your focus. Everything else stays off the call.',
  },
  nav: {
    sections: 'Sections',
    how: 'How it works',
    features: 'Features',
    viewer: 'Web viewer',
    invite: 'Invite',
    privacy: 'Privacy',
    install: 'Install',
    github: 'Capture Manager on GitHub',
    toLight: 'Switch to light mode',
    toDark: 'Switch to dark mode',
    language: 'Language',
  },
  hero: {
    titleA: 'Share one window.',
    titleB: 'Keep switching apps.',
    lede: 'Pick the windows you are willing to show. Your audience sees only the one you are working in. Everything else stays off the call.',
    download: 'Download for Windows',
    github: 'View on GitHub',
    supportNote: 'Liked it and want to support this project?',
    support: 'Buy me a coffee',
    note: 'free · MIT license · Windows 10 and 11',
  },
  sim: {
    desktop: 'Your desktop · click a window',
    audience: 'What your audience sees',
    picked: 'picked',
    notPicked: 'not picked',
    focused: 'focused',
    live: 'Live',
    standby: 'Standby',
    paused: 'Paused',
    pause: 'Pause sharing (Ctrl+Alt+P in the app)',
    resume: 'Resume sharing',
    standbyTitle: 'No selected window is focused',
    standbyText: 'Nothing is being shared right now. Focus one of the picked windows and it appears here.',
    pausedTitle: 'Paused',
    pausedText: 'Nothing is being shared, whatever window you focus. Resume to share again.',
    showing: 'Showing',
    nothing: 'Nothing is shown',
  },
  how: {
    title: 'How it works',
    lede: 'Set it up before the call. During the call there is nothing to operate.',
    steps: [
      {
        title: 'Pick windows',
        body: 'Choose from a list with live thumbnails, or apply a saved profile. Only these windows can ever be shown.',
      },
      {
        title: 'Share one window',
        body: 'In Teams, Meet, Zoom or OBS, share the Capture Manager window (listed as "Captured Window") instead of your screen.',
      },
      {
        title: 'Work as usual',
        body: 'Switch between your programs. The shared window shows the picked one you are in, and nothing when you are somewhere else.',
      },
    ],
  },
  states: {
    title: 'Three states you can read at a glance',
    lede: 'The app always says which one it is in. These are captures of the real app.',
    items: [
      { id: 'live', name: 'Live', body: 'A picked window has focus. Your audience sees it.', alt: 'Capture Manager in the Live state, showing a slide window' },
      { id: 'standby', name: 'Standby', body: 'Windows are picked, none is focused. Your audience sees a message, or whatever fallback you chose.', alt: 'Capture Manager in the Standby state: no selected window is focused' },
      { id: 'paused', name: 'Paused', body: 'You pressed Ctrl+Alt+P. Nothing is shown, whatever you focus.', alt: 'Capture Manager in the Paused state' },
    ],
  },
  features: {
    title: 'What it does',
    lede: 'The recordings below are the real app, driven with demo windows that hold made-up content.',
    rows: [
      {
        id: 'focus',
        title: 'It follows your focus',
        body: 'The shared view switches as you switch programs. Focus something you did not pick and the view goes blank, or keeps the last picked window, or shows one fixed window: you choose.',
        bullets: [
          'Change the selection at any time, even during the call',
          'A window whose title stops matching a rule is released',
        ],
        media: 'focus.en.gif',
        alt: 'Two picked windows follow the focus; a window that was not picked shows nothing',
      },
      {
        id: 'pause',
        title: 'One key hides everything',
        body: 'Ctrl+Alt+P works from any program. While paused nothing is shown, whatever has focus, and it overrides every "keep showing" option. Press it again to resume.',
        bullets: ['Also a button in the app and an item in the tray menu', 'The hotkey can be changed or removed in Settings'],
        media: 'pause.en.gif',
        alt: 'Ctrl+Alt+P pauses sharing and resumes it',
      },
    ],
    moreTitle: 'Also in the box',
    more: [
      {
        title: 'Runs in the tray',
        body: 'Closing the window keeps capture and the web viewer going. It can start with Windows, hidden.',
      },
      {
        title: 'Your title in the share picker',
        body: 'Name the window the way you want it listed in Teams or OBS, or move it to its own virtual desktop.',
      },
      {
        title: 'Updates itself',
        body: 'Installed with the setup program, it downloads a new version and applies it after you quit. It never restarts on its own.',
      },
      {
        title: 'A log you can read',
        body: 'Errors go to a local file that names programs and window handles, never window titles.',
      },
    ],
  },
  tour: {
    title: 'Inside the app',
    lede: 'Captures of the real app. The windows in them are demo windows with made-up content.',
    rows: [
      {
        id: 'picker',
        title: 'Pick from a live list',
        body: 'Every open window with a live thumbnail. Search by title or program, tick the ones you are willing to show and apply. You can change the selection at any time.',
        media: ['picker.png'],
        alt: ['The window picker with two of three demo windows selected'],
      },
      {
        id: 'profiles',
        title: 'Save the set as a profile',
        body: 'A profile stores rules, not windows: a program and part of its title. Restart the program and it is picked up again; with auto-attach, new windows that match join by themselves.',
        media: ['profile-save.png'],
        alt: ['The save-profile dialog with one rule per picked window'],
      },
      {
        id: 'clean-view',
        title: 'Give the picture the whole window',
        body: 'Ctrl+H hides the app\'s own bars, so the shared window shows only the picked window. Maximize it, or move it to its own virtual desktop to keep it out of your way.',
        media: ['app-clean-view.png'],
        alt: ['Capture Manager in clean view: only the captured window is visible'],
      },
      {
        id: 'settings',
        title: 'Settings in one place',
        body: 'The title your meeting tool lists, tray behaviour, start with Windows, the pause hotkey, and what your audience sees while you are in a window you did not pick. Changes apply at once.',
        media: ['settings-general.png', 'settings-focus.png'],
        alt: ['Settings, General section', 'Settings, section for when nothing picked is focused'],
      },
    ],
  },
  viewer: {
    title: 'Or share a browser tab',
    body: 'The window being shown is also streamed to a page on your own computer, normally at http://127.0.0.1:47800/ (the app shows the address, and picks another port when that one is taken). Open it in Chrome or Edge and share that tab instead of the app window.',
    bullets: [
      'Hardware H.264 encoding, with a software fallback',
      '"Output only" leaves nothing but the picture in the tab',
      'Pausing blanks the page too',
    ],
    media: 'web.en.gif',
    alt: 'The web viewer page follows the focused picked window',
    measuredTitle: 'Measured delay',
    measuredNote:
      'From the window painting to the decoded frame in the browser. One machine (RTX 5060 Ti, 164 Hz display) and a flat test picture: not a promise for yours. Method and limits are in the repository.',
    columns: ['Source', 'Median'],
    rows: [
      { label: '720p window', value: '12 ms' },
      { label: '1080p window', value: '14 to 16 ms' },
      { label: '4K window', value: '19 ms' },
      { label: 'Frame rate', value: '82 to 84 fps' },
    ],
  },
  invite: {
    title: 'Invite: share by link',
    lede: 'Press Invite to get a link. Each person who opens it types a name, and you allow or deny them in the app. Approved viewers see in their browser what the app shows, blank while it is paused.',
    previewLabel: 'Preview',
    previewTitle: 'Still a preview',
    previewBody:
      'Invite ships since v1.0.0, the first stable release. It is still being built and tested, so expect rough edges.',
    bullets: [
      'The picture goes directly from your computer to the viewer\u2019s, encrypted (WebRTC).',
      'Nothing listens or connects until you press Invite.',
      'Stop sharing ends every viewer and the link.',
      'No audio, chat, accounts or recording.',
      'With a direct connection, you and each approved viewer see each other\u2019s public IP address.',
    ],
    licenceTitle: 'Licence notice',
    licenceBody:
      'Invite uses the SIPSorcery library. Its licence is BSD-3-Clause plus an additional restriction on use, modification and distribution in a named region, which the rest of Capture Manager does not have. It applies to anyone who uses or redistributes a build that contains Invite.',
    licenceLink: 'Read the full text in THIRD-PARTY-NOTICES.md',
  },
  privacy: {
    title: 'What it never does',
    lede: 'The whole point is that nothing leaks. These rules hold everywhere in the product.',
    never: 'Never',
    items: [
      {
        title: 'captures a window you did not pick',
        body: 'Unpicked windows are not hidden after capture: they are not captured at all.',
      },
      {
        title: 'sends the picture to another machine',
        body: 'The web viewer listens on the loopback address only. Your meeting tool is what shares the window.',
      },
      {
        title: 'writes window titles to the log',
        body: 'The log identifies a window by program name and handle.',
      },
      {
        title: 'reports more than you see',
        body: 'The pre-filled issue report carries the app version and your Windows version (your browser, when sent from the web viewer), nothing else.',
      },
      {
        title: 'hides its update check',
        body: 'After it starts, the installed app asks GitHub whether a newer version exists, and GitHub sees your IP address. From v1.0.0, a switch in Settings turns that off.',
      },
    ],
  },
  install: {
    title: 'Install',
    lede: 'Installs for the current user, without administrator rights. Nothing else to install: the app ships with its own .NET runtime.',
    download: 'Download the installer',
    portable: 'Portable zip',
    signingNote: 'The installer is code-signed. The certificate is new, so Windows or your browser may still ask you to confirm for a while.',
    packagesTitle: 'With a package manager',
    packagesLede: 'The same installer, fetched by a command.',
    packages: {
      chocolatey: {
        note: 'Approved in the Chocolatey community repository on 2026-12-15.',
      },
      winget: {
        status: 'Not available yet',
        note: 'Submitted to the winget repository and waiting for review. The command works once the package is accepted.',
      },
    },
    signing: 'Downloads are signed since v1.0.0.',
    signingLink: 'Code signing policy',
    requirementsTitle: 'Requirements',
    requirements: [
      'Windows 10 version 2004 or later, 64-bit',
      'Windows 11 24H2 or later captures at the display\'s full refresh rate',
      'Web viewer: a recent Chrome or Edge',
    ],
    shareTitle: 'First call',
    shareSteps: [
      'Open Capture Manager and choose Windows to pick what you want to expose.',
      'In your meeting tool, share the Capture Manager window, listed as "Captured Window".',
      'Present. Press Ctrl+Alt+P whenever you need everything hidden.',
    ],
    obsTitle: 'OBS',
    obsBody:
      'Add a Window Capture source, select the Capture Manager window (listed as "Captured Window") and set Capture Method to Windows Graphics Capture. With the other methods OBS shows an empty window.',
    sourceTitle: 'From source',
    sourceNote: 'Needs the .NET 10 SDK and Node 22.',
  },
  faq: {
    title: 'Questions',
    items: [
      {
        question: 'Why not just share a single window in Teams?',
        answer:
          'That locks your audience to one window. Capture Manager gives you one shared window whose content follows you across the programs you picked.',
      },
      {
        question: 'What does the audience see when I open something private?',
        answer:
          'By default, a message that no selected window is focused. You can instead keep the last picked window on screen, or always fall back to one window you choose.',
      },
      {
        question: 'Does it record or upload anything?',
        answer: 'No. It shows a live picture in its own window and, if you use it, in a page on your own computer.',
      },
      {
        question: 'Does it work on macOS or Linux?',
        answer: 'No. It depends on Windows Graphics Capture.',
      },
    ],
  },
  footer: {
    by: 'Capture Manager by andradev.io',
    source: 'Source',
    releases: 'Releases',
    issues: 'Report an issue',
    license: 'MIT license',
    docs: 'Documentation',
    signing: 'Code signing policy',
    privacy: 'Privacy',
    supportNote: 'Capture Manager is free and open source. A coffee helps keep it going.',
    support: 'Buy me a coffee',
  },
  copy: { copy: 'Copy', copied: 'Copied', enlarge: 'Open at full size', enlargeStill: 'Open at full size' },
}
