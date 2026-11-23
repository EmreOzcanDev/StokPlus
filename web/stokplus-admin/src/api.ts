export interface AuthResult { accessToken: string; refreshToken: string; accessExpiry: string; role: string }
export interface UserDto { id: number; username: string; fullName: string; role: string }
export interface CategoryDto { id: number; name: string; description?: string | null }
export interface ProductDto { id: number; name: string; sku: string; description?: string | null; unitPrice: number; categoryId: number; categoryName?: string | null; isActive: boolean }
export interface WarehouseDto { id: number; name: string; address?: string | null }
export interface StockItemDto { id: number; productId: number; productName: string; warehouseId: number; warehouseName: string; quantity: number }
export interface StockMovementDto { id: number; productId: number; warehouseId: number; type: string; quantity: number; reason?: string | null; createdBy?: string | null; createdAt: string }
export interface OrderItemDetailDto { productId: number; productName: string; quantity: number; unitPrice: number; lineTotal: number }
export interface OrderDto { id: number; customerId: number; customerName: string; status: string; orderDate: string; totalAmount: number }
export interface OrderDetailDto extends OrderDto { shippedAt?: string | null; items: OrderItemDetailDto[] }
export interface CustomerDto { id: number; name: string; email?: string | null; phone?: string | null }
export interface UserListItem { id: number; username: string; fullName: string; role: string; isActive: boolean }
export interface Paged<T> { items: T[]; page: number; pageSize: number; total: number }
export interface ProductSales { productName: string; unitsSold: number; revenue: number }
export interface SalesReport {
  byProduct: ProductSales[]
  totalRevenue: number
  orderCount: number
  productCount: number
}

const tokenKey = 'stokplus.token'

// Empty in dev (Vite proxies /api); set at build time when the API lives on another origin.
const apiBase = ((import.meta.env.VITE_API_URL as string | undefined) ?? '').replace(/\/$/, '')

export function getToken(): string | null {
  return localStorage.getItem(tokenKey)
}

export function setToken(token: string | null) {
  if (token) localStorage.setItem(tokenKey, token)
  else localStorage.removeItem(tokenKey)
}

export class ApiError extends Error {
  status: number
  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

export async function api<T>(path: string, opts: { method?: string; body?: unknown } = {}): Promise<T> {
  const headers: Record<string, string> = { 'Content-Type': 'application/json' }
  const token = getToken()
  if (token) headers.Authorization = `Bearer ${token}`
  const res = await fetch(`${apiBase}/api${path}`, {
    method: opts.method ?? 'GET',
    headers,
    body: opts.body !== undefined ? JSON.stringify(opts.body) : undefined,
  })
  if (!res.ok) {
    let detail = `${res.status} ${res.statusText}`
    try {
      const j = (await res.json()) as { detail?: string; message?: string; title?: string }
      detail = j.detail ?? j.message ?? j.title ?? detail
    } catch {
      /* no body */
    }
    throw new ApiError(res.status, detail)
  }
  return (await res.json()) as T
}
