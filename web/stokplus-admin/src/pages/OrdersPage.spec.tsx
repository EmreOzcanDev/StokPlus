import { render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import OrdersPage from './OrdersPage'

const mockUser = { id: 1, username: 'tester', fullName: 'Tester', role: 'Manager' }
vi.mock(import('../auth'), async (importOriginal) => {
  const actual = await importOriginal()
  return { ...actual, useAuth: () => ({ user: mockUser, loading: false, login: async () => {}, logout: () => {} }) }
})

const json = (body: unknown) => new Response(JSON.stringify(body), { status: 200, headers: { 'Content-Type': 'application/json' } })

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('OrdersPage', () => {
  it('lists paged orders and offers the next transition for their status', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) =>
      url.includes('/orders')
        ? json({
            items: [{ id: 42, customerId: 1, customerName: 'Ada Customer', status: 'Pending', orderDate: '2026-11-20T10:00:00Z', totalAmount: 50 }],
            page: 1, pageSize: 100, total: 1,
          })
        : json([{ id: 1, name: 'Ada Customer' }]),
    ) as unknown as typeof fetch)

    render(
      <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
        <OrdersPage />
      </QueryClientProvider>,
    )

    expect(await screen.findByText('50.00')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Reserve' })).toBeInTheDocument()
  })
})
