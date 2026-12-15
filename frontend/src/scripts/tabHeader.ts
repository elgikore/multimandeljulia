export type TabId = 'zc' | 'coeff' | 'exponent' | 'bailout' | 'view'

export interface TabItem {
  id: TabId
  label: string
}

export const tabs: TabItem[] = [
  { id: 'zc', label: 'Z&C' },
  { id: 'coeff', label: 'COEFFICIENT' },
  { id: 'exponent', label: 'EXPONENT' },
  { id: 'bailout', label: 'BAILOUT' },
  { id: 'view', label: 'VIEWPORT' },
]
