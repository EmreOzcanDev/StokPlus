import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { api, type CustomerDto, type OrderDto, type Paged } from '../api'
import { canWrite, useAuth } from '../auth'

const actions: { status: string; label: string; path: (id: number) => string; needsUserId?: boolean }[] = [
  { status: 'Pending', label: 'Reserve', path: (id) => `/orders/${id}/reserve`, needsUserId: true },
  { status: 'Reserved', label: 'Ship', path: (id) => `/orders/${id}/ship` },
  { status: 'Shipped', label: 'Complete', path: (id) => `/orders/${id}/complete` },
  { status: 'Reserved', label: 'Cancel', path: (id) => `/orders/${id}/cancel`, needsUserId: true },
]

export default function OrdersPage() {
  const { user } = useAuth()
  const writable = canWrite(user?.role)
  const qc = useQueryClient()

  const orders = useQuery<Paged<OrderDto>>({ queryKey: ['orders'], queryFn: () => api<Paged<OrderDto>>('/orders?pageSize=100') })
  const customers = useQuery<CustomerDto[]>({ queryKey: ['customers'], queryFn: () => api<CustomerDto[]>('/customers') })

  const [customerId, setCustomerId] = useState('')
  const [productLine, setProductLine] = useState('')
  const [error, setError] = useState<string | null>(null)

  const invalidate = () => {
    void qc.invalidateQueries({ queryKey: ['orders'] })
    void qc.invalidateQueries({ queryKey: ['stock'] })
  }

  const create = useMutation({
    mutationFn: (body: unknown) => api<OrderDto>('/orders', { method: 'POST', body }),
    onSuccess: () => { invalidate(); setCustomerId(''); setProductLine(''); setError(null) },
    onError: (e) => setError(e instanceof Error ? e.message : 'Failed'),
  })

  const act = useMutation({
    mutationFn: ({ path, userId }: { path: string; userId?: string }) =>
      api<OrderDto>(path, { method: 'POST', body: userId ? { userId } : {} }),
    onSuccess: invalidate,
    onError: (e) => setError(e instanceof Error ? e.message : 'Failed'),
  })

  const custName = (id: number) => customers.data?.find((c) => c.id === id)?.name ?? `#${id}`

  return (
    <section>
      <h2>Orders</h2>
      <table className="data-table">
        <thead>
          <tr><th>#</th><th>Customer</th><th>Status</th><th>Ordered</th><th>Total</th><th>Actions</th></tr>
        </thead>
        <tbody>
          {(orders.data?.items ?? []).map((o) => (
            <tr key={o.id}>
              <td>{o.id}</td>
              <td>{custName(o.customerId)}</td>
              <td>{o.status}</td>
              <td>{new Date(o.orderDate).toLocaleDateString()}</td>
              <td>{o.totalAmount.toFixed(2)}</td>
              <td>
                {writable &&
                  actions
                    .filter((a) => a.status === o.status)
                    .map((a) => (
                      <button
                        key={a.label}
                        className="mini"
                        disabled={act.isPending}
                        onClick={() => act.mutate({ path: a.path(o.id), userId: a.needsUserId ? user?.username : undefined })}
                      >
                        {a.label}
                      </button>
                    ))}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
      {writable && customers.data && (
        <form
          className="inline-form"
          onSubmit={(e) => {
            e.preventDefault()
            const items = productLine
              .split(',')
              .map((s) => s.trim())
              .filter(Boolean)
              .map((s) => {
                const [pid, qty] = s.split('/').map((x) => Number(x.trim()))
                return { productId: pid, quantity: qty }
              })
            if (items.length === 0) return
            create.mutate({ customerId: Number(customerId), items, userId: user?.username })
          }}
        >
          <select value={customerId} onChange={(e) => setCustomerId(e.target.value)} required>
            <option value="">Customer…</option>
            {customers.data.map((c) => (
              <option key={c.id} value={c.id}>{c.name}</option>
            ))}
          </select>
          <input placeholder="productId/qty, …" value={productLine} onChange={(e) => setProductLine(e.target.value)} required />
          <button type="submit" disabled={create.isPending}>Create order</button>
          {error && <span className="field-error">{error}</span>}
        </form>
      )}
    </section>
  )
}
