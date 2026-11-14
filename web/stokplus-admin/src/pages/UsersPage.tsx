import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { api, type UserListItem } from '../api'
import { isAdmin, useAuth } from '../auth'

const roles = ['Admin', 'Manager', 'Staff']

export default function UsersPage() {
  const { user } = useAuth()
  const qc = useQueryClient()
  const [error, setError] = useState<string | null>(null)

  const users = useQuery<UserListItem[]>({ queryKey: ['users'], queryFn: () => api<UserListItem[]>('/users') })

  const setRole = useMutation({
    mutationFn: ({ id, role }: { id: number; role: string }) =>
      api<UserListItem>(`/users/${id}/role`, { method: 'PATCH', body: { role } }),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['users'] }); setError(null) },
    onError: (e) => setError(e instanceof Error ? e.message : 'Failed'),
  })

  if (!isAdmin(user?.role)) {
    return <section><h2>Users</h2><p className="muted">Admin role required.</p></section>
  }

  return (
    <section>
      <h2>Users</h2>
      <table className="data-table">
        <thead>
          <tr><th>Username</th><th>Full name</th><th>Role</th><th>Active</th></tr>
        </thead>
        <tbody>
          {(users.data ?? []).map((u) => (
            <tr key={u.id}>
              <td>{u.username}</td>
              <td>{u.fullName}</td>
              <td>
                <select value={u.role} disabled={setRole.isPending} onChange={(e) => setRole.mutate({ id: u.id, role: e.target.value })}>
                  {roles.map((r) => (
                    <option key={r} value={r}>{r}</option>
                  ))}
                </select>
              </td>
              <td>{u.isActive ? 'yes' : 'no'}</td>
            </tr>
          ))}
        </tbody>
      </table>
      {error && <span className="field-error">{error}</span>}
    </section>
  )
}
