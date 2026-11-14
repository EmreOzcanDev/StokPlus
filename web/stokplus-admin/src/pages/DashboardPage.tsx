import { useQuery } from '@tanstack/react-query'
import { Bar, BarChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts'
import { api, type SalesReport } from '../api'
import { canWrite, useAuth } from '../auth'

export default function DashboardPage() {
  const { user } = useAuth()
  const to = new Date()
  const from = new Date(to)
  from.setDate(from.getDate() - 30)

  const { data, error } = useQuery<SalesReport>({
    queryKey: ['sales', from.toISOString(), to.toISOString()],
    queryFn: () => api<SalesReport>(`/reports/sales?from=${from.toISOString()}&to=${to.toISOString()}`),
  })

  return (
    <section>
      <h2>Dashboard</h2>
      {error ? (
        <p className="muted">Sales report requires Manager role — {user?.role} cannot view it.</p>
      ) : !data ? (
        <p className="muted">Loading…</p>
      ) : (
        <>
          <div className="stat-row">
            <div className="stat"><span>{data.totalRevenue.toFixed(2)}</span><label>Revenue</label></div>
            <div className="stat"><span>{data.orderCount}</span><label>Orders</label></div>
            <div className="stat"><span>{data.productCount}</span><label>Products sold</label></div>
          </div>
          <h3>Revenue by product</h3>
          <div style={{ height: 300 }}>
            <ResponsiveContainer>
              <BarChart data={data.byProduct}>
                <CartesianGrid strokeDasharray="3 3" />
                <XAxis dataKey="productName" />
                <YAxis />
                <Tooltip />
                <Bar dataKey="revenue" name="Revenue" />
              </BarChart>
            </ResponsiveContainer>
          </div>
        </>
      )}
      {!canWrite(user?.role) && <p className="muted">You have read-only access (Staff role).</p>}
    </section>
  )
}
