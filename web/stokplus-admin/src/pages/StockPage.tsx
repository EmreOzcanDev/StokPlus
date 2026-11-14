import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { api, type StockItemDto, type StockMovementDto } from '../api'
import { canWrite, useAuth } from '../auth'

export default function StockPage() {
  const { user } = useAuth()
  const writable = canWrite(user?.role)
  const qc = useQueryClient()

  const stock = useQuery<StockItemDto[]>({ queryKey: ['stock'], queryFn: () => api<StockItemDto[]>('/stock') })
  const movements = useQuery<StockMovementDto[]>({
    queryKey: ['movements'],
    queryFn: () => api<StockMovementDto[]>('/stock/movements'),
  })

  const [productId, setProductId] = useState('')
  const [warehouseId, setWarehouseId] = useState('')
  const [delta, setDelta] = useState('')
  const [error, setError] = useState<string | null>(null)

  const adjust = useMutation({
    mutationFn: (body: unknown) => api<StockItemDto[]>('/stock/adjust', { method: 'POST', body }),
    onSuccess: () => {
      void qc.invalidateQueries({ queryKey: ['stock'] })
      void qc.invalidateQueries({ queryKey: ['movements'] })
      setProductId(''); setWarehouseId(''); setDelta(''); setError(null)
    },
    onError: (e) => setError(e instanceof Error ? e.message : 'Failed'),
  })

  return (
    <section>
      <h2>Stock</h2>
      <table className="data-table">
        <thead>
          <tr><th>Product</th><th>Warehouse</th><th>Quantity</th></tr>
        </thead>
        <tbody>
          {(stock.data ?? []).map((s) => (
            <tr key={s.id}>
              <td>{s.productName}</td>
              <td>{s.warehouseName}</td>
              <td>{s.quantity}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {writable && (
        <form
          className="inline-form"
          onSubmit={(e) => {
            e.preventDefault()
            adjust.mutate({ productId: Number(productId), warehouseId: Number(warehouseId), quantityDelta: Number(delta), reason: 'manual', userId: user?.username })
          }}
        >
          <input placeholder="Product id" type="number" min="1" value={productId} onChange={(e) => setProductId(e.target.value)} required />
          <input placeholder="Warehouse id" type="number" min="1" value={warehouseId} onChange={(e) => setWarehouseId(e.target.value)} required />
          <input placeholder="Delta (+/-)" type="number" step="1" value={delta} onChange={(e) => setDelta(e.target.value)} required />
          <button type="submit" disabled={adjust.isPending}>Adjust</button>
          {error && <span className="field-error">{error}</span>}
        </form>
      )}
      <h3>Recent movements</h3>
      <table className="data-table">
        <thead>
          <tr><th>When</th><th>Product</th><th>Type</th><th>Qty</th><th>Reason</th></tr>
        </thead>
        <tbody>
          {(movements.data ?? []).slice(0, 25).map((m) => (
            <tr key={m.id}>
              <td>{new Date(m.createdAt).toLocaleString()}</td>
              <td>#{m.productId}</td>
              <td>{m.type}</td>
              <td>{m.quantity}</td>
              <td>{m.reason ?? '—'}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  )
}
