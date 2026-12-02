import { useCallback, useEffect, useMemo, useState } from 'react'
import { ApiError, createCheckout, getAvailability, getCheckouts, getMembers, returnCheckout } from './api'
import type { Checkout, EquipmentAvailability, Member } from './types'

type Banner = { kind: 'error' | 'ok'; text: string } | null

const pad = (n: number) => String(n).padStart(2, '0')

// <input type="datetime-local"> wants local "YYYY-MM-DDTHH:mm" with no zone.
const toLocalInput = (d: Date) =>
  `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`

const defaultWindow = () => {
  const start = new Date()
  start.setMinutes(0, 0, 0)
  start.setHours(start.getHours() + 1)
  const end = new Date(start)
  end.setHours(end.getHours() + 2)
  return { from: toLocalInput(start), to: toLocalInput(end) }
}

const DAY_START_HOUR = 7
const DAY_END_HOUR = 23
const TICK_HOURS = [7, 9, 11, 13, 15, 17, 19, 21, 23]

const toIso = (local: string) => new Date(local).toISOString()
const show = (iso: string) => new Date(iso).toLocaleString([], { dateStyle: 'medium', timeStyle: 'short' })

export default function App() {
  const initial = useMemo(defaultWindow, [])
  const [from, setFrom] = useState(initial.from)
  const [to, setTo] = useState(initial.to)
  const [members, setMembers] = useState<Member[]>([])
  const [memberId, setMemberId] = useState<number | null>(null)
  const [equipment, setEquipment] = useState<EquipmentAvailability[]>([])
  const [checkouts, setCheckouts] = useState<Checkout[]>([])
  const [banner, setBanner] = useState<Banner>(null)

  const windowValid = from !== '' && to !== '' && new Date(to).getTime() > new Date(from).getTime()

  const refresh = useCallback(async () => {
    try {
      const [items, active] = await Promise.all([
        windowValid ? getAvailability(toIso(from), toIso(to)) : Promise.resolve<EquipmentAvailability[]>([]),
        getCheckouts(),
      ])
      setEquipment(items)
      setCheckouts(active)
    } catch (e) {
      setBanner({ kind: 'error', text: e instanceof Error ? e.message : 'Could not load data.' })
    }
  }, [from, to, windowValid])

  useEffect(() => {
    getMembers()
      .then((list) => {
        setMembers(list)
        setMemberId((current) => current ?? list[0]?.id ?? null)
      })
      .catch((e) => setBanner({ kind: 'error', text: e instanceof Error ? e.message : 'Could not load members.' }))
  }, [])

  useEffect(() => {
    void refresh()
  }, [refresh])

  const member = members.find((m) => m.id === memberId) ?? null
  const open = useMemo(
    () => checkouts.filter((c) => c.status !== 'Returned').sort((a, b) => a.dueAtUtc.localeCompare(b.dueAtUtc)),
    [checkouts],
  )
  const memberOpen = open.filter((c) => c.memberId === memberId).length

  async function book(item: EquipmentAvailability) {
    if (memberId === null) return
    try {
      const made = await createCheckout(item.id, memberId, toIso(from), toIso(to))
      setBanner({ kind: 'ok', text: `${made.equipmentName} booked for ${made.memberName} until ${show(made.dueAtUtc)}.` })
    } catch (e) {
      setBanner({ kind: 'error', text: e instanceof ApiError ? e.message : 'Booking failed.' })
    }
    await refresh()
  }

  async function giveBack(id: number) {
    try {
      const done = await returnCheckout(id)
      setBanner({ kind: 'ok', text: `${done.equipmentName} returned.` })
    } catch (e) {
      setBanner({ kind: 'error', text: e instanceof ApiError ? e.message : 'Return failed.' })
    }
    await refresh()
  }

  // The board shows the day of the chosen start time, 07:00 to 23:00 local.
  const dayStart = windowValid || from !== '' ? new Date(`${from.slice(0, 10)}T${pad(DAY_START_HOUR)}:00`) : new Date()
  const spanMs = (DAY_END_HOUR - DAY_START_HOUR) * 3600_000
  const pct = (ms: number) => Math.min(100, Math.max(0, ((ms - dayStart.getTime()) / spanMs) * 100))
  const place = (startIso: string, endIso: string) => {
    const left = pct(new Date(startIso).getTime())
    const right = pct(new Date(endIso).getTime())
    return { left: `${left}%`, width: `${Math.max(right - left, 0.8)}%`, visible: right > left }
  }
  const band = windowValid ? place(toIso(from), toIso(to)) : null
  const dayLabel = Number.isNaN(dayStart.getTime())
    ? ''
    : dayStart.toLocaleDateString([], { weekday: 'long', day: 'numeric', month: 'long' })

  return (
    <div className="page">
      <header className="masthead">
        <h1>Patchbay</h1>
        <p>Radio NITRoz studio gear: who has what, and until when</p>
      </header>

      {banner && (
        <div className={`note ${banner.kind}`} role={banner.kind === 'error' ? 'alert' : 'status'}>
          <span>{banner.text}</span>
          <button className="plain" onClick={() => setBanner(null)}>
            Dismiss
          </button>
        </div>
      )}

      <section className="request" aria-label="Booking window">
        <label>
          Borrower
          <select value={memberId ?? ''} onChange={(e) => setMemberId(Number(e.target.value))}>
            {members.map((m) => (
              <option key={m.id} value={m.id}>
                {m.name} ({m.role})
              </option>
            ))}
          </select>
        </label>
        <label>
          From
          <input type="datetime-local" value={from} onChange={(e) => setFrom(e.target.value)} />
        </label>
        <label>
          Until
          <input type="datetime-local" value={to} onChange={(e) => setTo(e.target.value)} />
        </label>
        <p className="count">
          {member ? `${member.name} has ${memberOpen} of ${member.maxConcurrentCheckouts} items out.` : ''}
          {!windowValid && <span className="problem"> The end must be after the start.</span>}
        </p>
      </section>

      <section aria-label="Equipment board">
        <div className="board-head">
          <h2>{dayLabel}</h2>
          <p>Red stripe: the slot you are asking for</p>
        </div>
        <div className="scale" aria-hidden="true">
          <span />
          <div className="ticks">
            {TICK_HOURS.map((h) => (
              <span key={h} style={{ left: `${((h - DAY_START_HOUR) / (DAY_END_HOUR - DAY_START_HOUR)) * 100}%` }}>
                {pad(h)}
              </span>
            ))}
          </div>
          <span />
        </div>
        <ul className="board">
          {equipment.map((item) => {
            const blocks = open.filter((c) => c.equipmentId === item.id)
            return (
              <li key={item.id} className="line">
                <div className="what">
                  <strong>{item.name}</strong>
                  <span>
                    {item.category}
                    {item.isFragile ? ', fragile' : ''}
                  </span>
                </div>
                <div className="track">
                  {band && band.visible && <div className="want" style={{ left: band.left, width: band.width }} />}
                  {blocks.map((c) => {
                    const p = place(c.checkedOutAtUtc, c.dueAtUtc)
                    if (!p.visible) return null
                    return (
                      <div
                        key={c.id}
                        className={c.status === 'Overdue' ? 'out late' : 'out'}
                        style={{ left: p.left, width: p.width }}
                        aria-label={`${c.equipmentName} out to ${c.memberName}`}
                        title={`${c.memberName}, ${show(c.checkedOutAtUtc)} to ${show(c.dueAtUtc)}`}
                      >
                        {c.memberName}
                      </div>
                    )
                  })}
                </div>
                <div className="act">
                  <span className={item.isAvailable ? 'state free' : 'state busy'}>
                    {item.isAvailable ? 'Free' : `Booked until ${show(item.busyUntilUtc!)}`}
                  </span>
                  <button disabled={!item.isAvailable || memberId === null || !windowValid} aria-label={`Book ${item.name}`} onClick={() => book(item)}>
                    Book
                  </button>
                </div>
              </li>
            )
          })}
        </ul>
      </section>

      <section aria-label="Items out">
        <h2 className="ledger-title">Out of the studio</h2>
        {open.length === 0 ? (
          <p className="quiet">Nothing is checked out.</p>
        ) : (
          <table className="ledger">
            <thead>
              <tr>
                <th>Item</th>
                <th>Borrower</th>
                <th>Due back</th>
                <th>Status</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {open.map((c) => (
                <tr key={c.id}>
                  <td>{c.equipmentName}</td>
                  <td>{c.memberName}</td>
                  <td>{show(c.dueAtUtc)}</td>
                  <td className={c.status === 'Overdue' ? 'late-text' : ''}>{c.status}</td>
                  <td>
                    <button className="plain" aria-label={`Return ${c.equipmentName}`} onClick={() => giveBack(c.id)}>
                      Return
                    </button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
      </section>
    </div>
  )
}
