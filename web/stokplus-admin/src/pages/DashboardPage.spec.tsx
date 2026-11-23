import { render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import DashboardPage from './DashboardPage'

const mockUser = { id: 1, username: 'tester', fullName: 'Tester', role: 'Manager' }
vi.mock(import('../auth'), async (importOriginal) => {
  const actual = await importOriginal()
  return { ...actual, useAuth: () => ({ user: mockUser, loading: false, login: async () => {}, logout: () => {} }) }
})

function renderPage() {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={qc}>
      <DashboardPage />
    </QueryClientProvider>,
  )
}

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('DashboardPage', () => {
  it('shows report totals from a single request to the optimized endpoint', async () => {
    mockUser.role = 'Manager'
    const fetchMock = vi.fn(async () =>
      json({ byProduct: [{ productName: 'Widget', unitsSold: 3, revenue: 30 }], totalRevenue: 30, orderCount: 2, productCount: 1 }),
    )
    vi.stubGlobal('fetch', fetchMock as unknown as typeof fetch)

    renderPage()

    expect(await screen.findByText('30.00')).toBeInTheDocument()
    expect(screen.getByText('Revenue')).toBeInTheDocument()
    expect(fetchMock).toHaveBeenCalledTimes(1)
    expect(String((fetchMock.mock.calls[0] as unknown[])[0])).toContain('/api/reports/sales/optimized?from=')
  })

  it('explains a 403 for roles below Manager', async () => {
    mockUser.role = 'Staff'
    vi.stubGlobal('fetch', vi.fn(async () => json({ message: 'forbidden' }, 403)) as unknown as typeof fetch)

    renderPage()

    expect(await screen.findByText(/requires Manager role — Staff cannot view it/)).toBeInTheDocument()
  })
})
