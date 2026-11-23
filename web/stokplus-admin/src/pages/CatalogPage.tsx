import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { api, type CategoryDto, type Paged, type ProductDto } from '../api'
import { canWrite, useAuth } from '../auth'

export default function CatalogPage() {
  const { user } = useAuth()
  const writable = canWrite(user?.role)
  const qc = useQueryClient()

  const categories = useQuery<CategoryDto[]>({ queryKey: ['categories'], queryFn: () => api<CategoryDto[]>('/categories') })
  const products = useQuery<Paged<ProductDto>>({ queryKey: ['products'], queryFn: () => api<Paged<ProductDto>>('/products?pageSize=100') })

  const [name, setName] = useState('')
  const [sku, setSku] = useState('')
  const [price, setPrice] = useState('')
  const [categoryId, setCategoryId] = useState('')
  const [formError, setFormError] = useState<string | null>(null)

  const create = useMutation({
    mutationFn: (body: unknown) => api<ProductDto>('/products', { method: 'POST', body }),
    onSuccess: () => {
      void qc.invalidateQueries({ queryKey: ['products'] })
      setName(''); setSku(''); setPrice(''); setCategoryId(''); setFormError(null)
    },
    onError: (e) => setFormError(e instanceof Error ? e.message : 'Failed'),
  })

  const catName = (id: number) => categories.data?.find((c) => c.id === id)?.name ?? `#${id}`

  return (
    <section>
      <h2>Catalog</h2>
      <h3>Categories</h3>
      <ul>{(categories.data ?? []).map((c) => <li key={c.id}>{c.name}</li>)}</ul>
      <h3>Products</h3>
      <table className="data-table">
        <thead>
          <tr><th>Name</th><th>SKU</th><th>Price</th><th>Category</th><th>Active</th></tr>
        </thead>
        <tbody>
          {(products.data?.items ?? []).map((p) => (
            <tr key={p.id}>
              <td>{p.name}</td>
              <td>{p.sku}</td>
              <td>{p.unitPrice.toFixed(2)}</td>
              <td>{catName(p.categoryId)}</td>
              <td>{p.isActive ? 'yes' : 'no'}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {writable && (
        <form
          className="inline-form"
          onSubmit={(e) => {
            e.preventDefault()
            create.mutate({
              name,
              sku,
              unitPrice: Number(price),
              categoryId: Number(categoryId),
            })
          }}
        >
          <input placeholder="Name" value={name} onChange={(e) => setName(e.target.value)} required />
          <input placeholder="SKU" value={sku} onChange={(e) => setSku(e.target.value)} required />
          <input placeholder="Price" type="number" min="0" step="0.01" value={price} onChange={(e) => setPrice(e.target.value)} required />
          <select value={categoryId} onChange={(e) => setCategoryId(e.target.value)} required>
            <option value="">Category…</option>
            {(categories.data ?? []).map((c) => (
              <option key={c.id} value={c.id}>{c.name}</option>
            ))}
          </select>
          <button type="submit" disabled={create.isPending}>Add product</button>
          {formError && <span className="field-error">{formError}</span>}
        </form>
      )}
    </section>
  )
}
