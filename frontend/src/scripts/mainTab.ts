import type { ComplexNum } from './complexNum.ts'

// Headers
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

// Labels
export const mainSliderNames = [
  'Z RE',
  'Z IM',
  'C RE',
  'C IM',
  'Alpha RE',
  'Alpha IM',
  'Beta RE',
  'Beta IM',
  'Gamma RE',
  'Gamma IM',
  'Z Exponent RE',
  'Z Exponent IM',
  'C Exponent RE',
  'C Exponent IM',
  'Bailout^2',
  'Esc. Criteria Coeff.',
  'Offset X',
  'Offset Y',
  'Zoom',
  'Max Iterations',
  'Gamma Correction',
] as const

// The context
export interface FractalContextTemplate {
  zc: {
    z: ComplexNum
    c: ComplexNum
  }
  coeff: {
    alpha: ComplexNum
    beta: ComplexNum
    gamma: ComplexNum
  }
  exponent: {
    z: ComplexNum
    c: ComplexNum
  }
  bailout: {
    bailoutSqr: number
    escCriteriaCoeff: number
  }
  view: {
    offsetX: number
    offsetY: number
    zoom: number
    maxIterations: number
    gammaCorrection: number
  }
}

// To enforce that the key names are the same as TabId
export type FractalContext = {
  [key in TabId]: FractalContextTemplate[key]
}
