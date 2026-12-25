export type TabId = 'zc' | 'coeff' | 'exponent' | 'bailout' | 'view'

export interface TabItem {
  id: TabId
  label: string
}

export const tabs: TabItem[] = [
  { id: 'zc', label: 'Z&C' },
  { id: 'coeff', label: 'COEFF' },
  { id: 'exponent', label: 'EXPON' },
  { id: 'bailout', label: 'BAIL' },
  { id: 'view', label: 'VIEWP' },
]
