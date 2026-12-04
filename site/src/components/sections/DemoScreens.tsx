import Box from '@mui/material/Box'
import { BUDGET, ROADMAP } from '../../content/demo'
import type { DemoWindowId } from '../../content/demo'

const INK = '#1e293b'
const BLUE = '#2563eb'
const GREEN = '#16a34a'

/** A demo window drawn in HTML at any size: every measure is relative to its own width (container units). */
export function DemoScreen({ id, title }: { id: 'roadmap' | 'budget'; title: string }) {
  return (
    <Box sx={{ containerType: 'inline-size', width: '100%' }}>
      <Box sx={{ bgcolor: '#ffffff', color: INK, borderRadius: '1.4cqw', overflow: 'hidden', border: '1px solid #cbd5e1' }}>
        <Box sx={{ bgcolor: '#eef1f5', color: '#475569', fontSize: '2.2cqw', px: '2.4cqw', py: '1.1cqw' }}>{title}</Box>
        {id === 'roadmap' ? <Roadmap /> : <Budget />}
      </Box>
    </Box>
  )
}

function Roadmap() {
  return (
    <>
      <Box sx={{ bgcolor: BLUE, color: '#ffffff', fontWeight: 800, fontSize: '5cqw', px: '4cqw', py: '2.6cqw' }}>
        {ROADMAP.heading}
      </Box>
      <Box sx={{ display: 'grid', gridTemplateColumns: 'repeat(3, 1fr)', gap: '2.4cqw', p: '4cqw' }}>
        {ROADMAP.quarters.map((quarter) => (
          <Box key={quarter.name} sx={{ bgcolor: quarter.tint, borderRadius: '1.6cqw', p: '2.6cqw', minHeight: '30cqw' }}>
            <Box sx={{ fontWeight: 800, fontSize: '5.4cqw', lineHeight: 1.1 }}>{quarter.name}</Box>
            <Box sx={{ fontSize: '2.7cqw', mt: '1.6cqw' }}>{quarter.label}</Box>
          </Box>
        ))}
      </Box>
    </>
  )
}

function Budget() {
  return (
    <>
      <Box sx={{ bgcolor: GREEN, color: '#ffffff', fontWeight: 800, fontSize: '4.4cqw', px: '4cqw', py: '2.2cqw' }}>
        {BUDGET.heading}
      </Box>
      <Box sx={{ px: '4cqw', py: '2.6cqw', fontSize: '3.2cqw' }}>
        {BUDGET.rows.map((row) => (
          <BudgetRow key={row.name} name={row.name} amount={row.amount} />
        ))}
        <BudgetRow name={BUDGET.total.name} amount={BUDGET.total.amount} total />
      </Box>
    </>
  )
}

function BudgetRow({ name, amount, total = false }: { name: string; amount: string; total?: boolean }) {
  return (
    <Box
      sx={{
        display: 'flex',
        justifyContent: 'space-between',
        py: '1.9cqw',
        px: '1.6cqw',
        borderBottom: total ? 0 : '1px solid #e2e8f0',
        fontWeight: total ? 800 : 400,
        bgcolor: total ? '#f0fdf4' : 'transparent',
        borderRadius: total ? '1cqw' : 0,
        fontVariantNumeric: 'tabular-nums',
      }}
    >
      <span>{name}</span>
      <span>{amount}</span>
    </Box>
  )
}

/** Small picture of a demo window for the "your desktop" list. Decorative: the row's text names the window. */
export function DemoThumb({ id }: { id: DemoWindowId }) {
  if (id === 'chat') {
    return (
      <Box aria-hidden sx={{ ...THUMB, bgcolor: '#1e1b2e', display: 'grid', alignContent: 'center', gap: '7px', px: '10px' }}>
        <Box sx={{ height: 9, width: '58%', borderRadius: 5, bgcolor: '#37304f' }} />
        <Box sx={{ height: 9, width: '70%', borderRadius: 5, bgcolor: '#7c3aed', justifySelf: 'end' }} />
        <Box sx={{ height: 9, width: '50%', borderRadius: 5, bgcolor: '#37304f' }} />
      </Box>
    )
  }
  const roadmap = id === 'roadmap'
  return (
    <Box aria-hidden sx={{ ...THUMB, bgcolor: '#ffffff' }}>
      <Box sx={{ height: 20, bgcolor: roadmap ? BLUE : GREEN }} />
      <Box
        sx={{
          m: '12px 10px',
          height: 44,
          borderRadius: '4px',
          backgroundImage: roadmap
            ? 'repeating-linear-gradient(90deg, #dbeafe 0 28px, #ffffff 28px 34px)'
            : 'repeating-linear-gradient(180deg, #e2e8f0 0 1px, #ffffff 1px 11px)',
        }}
      />
    </Box>
  )
}

const THUMB = { width: 112, height: 96, flexShrink: 0, overflow: 'hidden' } as const
