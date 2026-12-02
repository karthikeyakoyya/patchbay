import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App'

const members = [
  { id: 1, name: 'Aditi Rao', role: 'ShowHost', maxConcurrentCheckouts: 4 },
  { id: 2, name: 'Farhan Ali', role: 'Member', maxConcurrentCheckouts: 2 },
]

const equipment = [
  { id: 1, name: 'Shure SM7B #1', category: 'Microphone', isFragile: true, conditionNotes: null, isAvailable: true, busyUntilUtc: null },
  { id: 2, name: 'Rode PodMic #2', category: 'Microphone', isFragile: true, conditionNotes: null, isAvailable: false, busyUntilUtc: '2030-01-01T12:00:00Z' },
]

const openCheckout = {
  id: 7,
  equipmentId: 2,
  equipmentName: 'Rode PodMic #2',
  memberId: 1,
  memberName: 'Aditi Rao',
  checkedOutAtUtc: '2030-01-01T10:00:00Z',
  dueAtUtc: '2030-01-01T12:00:00Z',
  returnedAtUtc: null,
  status: 'Active',
}

const json = (body: unknown, status = 200) =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } })

let postHandler: (body: Record<string, unknown>) => Response
let fetchMock: ReturnType<typeof vi.fn>

beforeEach(() => {
  postHandler = () => json({ ...openCheckout, id: 8, equipmentId: 1, equipmentName: 'Shure SM7B #1' }, 201)
  fetchMock = vi.fn(async (url: string, init?: RequestInit) => {
    const method = init?.method ?? 'GET'
    if (url.startsWith('/api/members')) return json(members)
    if (url.startsWith('/api/equipment/availability')) return json(equipment)
    if (url === '/api/checkouts/7/return' && method === 'POST') return json({ ...openCheckout, status: 'Returned' })
    if (url === '/api/checkouts' && method === 'POST') return postHandler(JSON.parse(String(init?.body)))
    if (url === '/api/checkouts') return json([openCheckout])
    return json({ message: 'not found' }, 404)
  })
  vi.stubGlobal('fetch', fetchMock)
})

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('Patchbay console', () => {
  it('shows each item as free or booked for the chosen window', async () => {
    render(<App />)
    expect(await screen.findByText('Shure SM7B #1')).toBeInTheDocument()
    expect(screen.getByText('Free')).toBeInTheDocument()
    expect(screen.getByText(/Booked until/)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Book Rode PodMic #2' })).toBeDisabled()
  })

  it('posts the selected item, member and window when booking', async () => {
    render(<App />)
    const book = await screen.findByRole('button', { name: 'Book Shure SM7B #1' })
    await waitFor(() => expect(book).toBeEnabled())
    fireEvent.click(book)

    await waitFor(() => expect(screen.getByRole('status')).toHaveTextContent(/Shure SM7B #1 booked/))
    const call = fetchMock.mock.calls.find(([u, i]) => u === '/api/checkouts' && i?.method === 'POST')!
    const body = JSON.parse(String(call[1].body))
    expect(body.equipmentId).toBe(1)
    expect(body.memberId).toBe(1)
    expect(new Date(body.dueAtUtc).getTime()).toBeGreaterThan(new Date(body.checkedOutAtUtc).getTime())
  })

  it('shows the server reason when the API answers 409', async () => {
    postHandler = () => json({ message: 'Aditi Rao already has 4 active checkout(s); the cap for a ShowHost is 4.' }, 409)
    render(<App />)
    const book = await screen.findByRole('button', { name: 'Book Shure SM7B #1' })
    await waitFor(() => expect(book).toBeEnabled())
    fireEvent.click(book)

    expect(await screen.findByRole('alert')).toHaveTextContent(/the cap for a ShowHost is 4/)
  })

  it('returns an item through the return endpoint', async () => {
    render(<App />)
    fireEvent.click(await screen.findByRole('button', { name: 'Return Rode PodMic #2' }))

    await waitFor(() => expect(screen.getByRole('status')).toHaveTextContent(/Rode PodMic #2 returned/))
    expect(fetchMock).toHaveBeenCalledWith('/api/checkouts/7/return', { method: 'POST' })
  })

  it('draws booked time on the day board for the chosen date', async () => {
    render(<App />)
    await screen.findByText('Shure SM7B #1')
    fireEvent.change(screen.getByLabelText(/^From/), { target: { value: '2030-01-01T09:00' } })
    fireEvent.change(screen.getByLabelText(/^Until/), { target: { value: '2030-01-01T10:00' } })

    expect(await screen.findByLabelText('Rode PodMic #2 out to Aditi Rao')).toBeInTheDocument()
  })

  it('blocks booking when the window ends before it starts', async () => {
    render(<App />)
    await screen.findByText('Shure SM7B #1')
    fireEvent.change(screen.getByLabelText(/^Until/), { target: { value: '2000-01-01T00:00' } })

    expect(await screen.findByText(/end must be after the start/i)).toBeInTheDocument()
    await waitFor(() => expect(screen.queryByText('Shure SM7B #1')).not.toBeInTheDocument())
  })
})
