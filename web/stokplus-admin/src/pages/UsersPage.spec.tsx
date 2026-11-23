import { render, screen } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import UsersPage from './UsersPage'

const mockUser = { id: 1, username: 'tester', fullName: 'Tester', role: 'Staff' }
vi.mock(import('../auth'), async (importOriginal) => {
  const actual = await importOriginal()
  return { ...actual, useAuth: () => ({ user: mockUser, loading: false, login: async () => {}, logout: () => {} }) }
})

function renderPage() {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  return render(
    <QueryClientProvider client={qc}>
      <UsersPage />
    </QueryClientProvider>,
  )
}

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('UsersPage', () => {
  it('denies non-admin roles', async () => {
    mockUser.role = 'Staff'
    renderPage()
    expect(await screen.findByText('Admin role required.')).toBeInTheDocument()
  })

  it('lists users for admins', async () => {
    mockUser.role = 'Admin'
    vi.stubGlobal('fetch', vi.fn(async () => new Response(JSON.stringify([
      { id: 1, username: 'admin', fullName: 'A. Min', role: 'Admin', isActive: true },
    ]), { status: 200, headers: { 'Content-Type': 'application/json' } })) as unknown as typeof fetch)
    renderPage()
    expect(await screen.findByText('admin')).toBeInTheDocument()
    expect(screen.getByText('A. Min')).toBeInTheDocument()
  })
})
