import type { Checkout, EquipmentAvailability, Member } from './types'

// Relative on purpose: Vite proxies /api in development and nginx proxies it in Docker.
const BASE = '/api'

export class ApiError extends Error {
  status: number
  constructor(message: string, status: number) {
    super(message)
    this.status = status
  }
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const res = await fetch(`${BASE}${path}`, init)
  if (!res.ok) {
    let message = res.statusText || `Request failed (${res.status})`
    try {
      const body = await res.json()
      if (body && typeof body.message === 'string') message = body.message
    } catch {
      // body was not JSON; keep the status text
    }
    throw new ApiError(message, res.status)
  }
  return (await res.json()) as T
}

export const getMembers = () => request<Member[]>('/members')

export const getAvailability = (fromUtc: string, toUtc: string) =>
  request<EquipmentAvailability[]>(
    `/equipment/availability?fromUtc=${encodeURIComponent(fromUtc)}&toUtc=${encodeURIComponent(toUtc)}`,
  )

export const getCheckouts = () => request<Checkout[]>('/checkouts')

export const createCheckout = (equipmentId: number, memberId: number, checkedOutAtUtc: string, dueAtUtc: string) =>
  request<Checkout>('/checkouts', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ equipmentId, memberId, checkedOutAtUtc, dueAtUtc }),
  })

export const returnCheckout = (id: number) => request<Checkout>(`/checkouts/${id}/return`, { method: 'POST' })
