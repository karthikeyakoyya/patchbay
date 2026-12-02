export type Category =
  | 'Microphone'
  | 'Mixer'
  | 'Cable'
  | 'Headphones'
  | 'TransmitterAccessory'
  | 'Other'

export interface Member {
  id: number
  name: string
  role: string
  maxConcurrentCheckouts: number
}

export interface EquipmentAvailability {
  id: number
  name: string
  category: Category
  isFragile: boolean
  conditionNotes: string | null
  isAvailable: boolean
  busyUntilUtc: string | null
}

export type CheckoutStatus = 'Active' | 'Returned' | 'Overdue'

export interface Checkout {
  id: number
  equipmentId: number
  equipmentName: string
  memberId: number
  memberName: string
  checkedOutAtUtc: string
  dueAtUtc: string
  returnedAtUtc: string | null
  status: CheckoutStatus
}
