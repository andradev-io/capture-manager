// Made-up windows used by the hero demonstration. The same three appear in the recordings in docs/images.
// Their text is sample data, identical in every language, like the window titles of real programs would be.

export type DemoWindowId = 'roadmap' | 'budget' | 'chat'

export interface DemoWindow {
  id: DemoWindowId
  title: string
  picked: boolean
}

export const DEMO_WINDOWS: DemoWindow[] = [
  { id: 'roadmap', title: 'Roadmap - Slides', picked: true },
  { id: 'budget', title: 'Budget 2027 - Sheets', picked: true },
  { id: 'chat', title: 'Team chat (private)', picked: false },
]

export const ROADMAP = {
  heading: 'Product roadmap',
  quarters: [
    { name: 'Q1', label: 'Discovery', tint: '#dbeafe' },
    { name: 'Q2', label: 'Private beta', tint: '#dcfce7' },
    { name: 'Q3', label: 'Launch', tint: '#fef3c7' },
  ],
}

export const BUDGET = {
  heading: 'Budget 2027',
  rows: [
    { name: 'Design', amount: '12,400' },
    { name: 'Engineering', amount: '58,900' },
    { name: 'Marketing', amount: '21,750' },
    { name: 'Support', amount: '9,300' },
  ],
  total: { name: 'Total', amount: '102,350' },
}
