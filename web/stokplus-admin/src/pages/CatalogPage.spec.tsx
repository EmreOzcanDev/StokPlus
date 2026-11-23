import { render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import CatalogPage from './CatalogPage'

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

describe('CatalogPage', () => {
  it('lists products from the paged /products response', async () => {
    vi.stubGlobal('fetch', vi.fn(async (url: string) =>
      url.includes('/products')
        ? json({ items: [{ id: 7, name: 'Mechanical Keyboard', sku: 'KB-001', unitPrice: 89.99, categoryId: 1, isActive: true }], page: 1, pageSize: 100, total: 1 })
        : json([{ id: 1, name: 'Electronics' }]),
    ) as unknown as typeof fetch)

    render(
      <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
        <CatalogPage />
      </QueryClientProvider>,
    )

    expect(await screen.findByText('Mechanical Keyboard')).toBeInTheDocument()
    expect(screen.getByText('89.99')).toBeInTheDocument()
  })
})
