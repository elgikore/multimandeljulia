import type { ComplexNum } from './complexNum.ts'

// Headers
export type TabId = 'zc' | 'coeff' | 'exponent' | 'bailout' | 'view'

interface TabItem {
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

// Labels and Input Configs
interface TabRowConfig {
  id: string
  key: string
  label: string
  min?: number
  max?: number
  defaultValue?: number
  step?: number
}

export const DEFAULT_ROW_CONFIG_VALS = {
  min: -256,
  max: 256,
  defaultValue: 0,
  step: 0.0000001,
}

export const tabRows: Record<TabId, TabRowConfig[]> = {
  zc: [
    { id: 'z-re', key: 'zRe', label: 'Z RE' },
    { id: 'z-im', key: 'zIm', label: 'Z IM' },
    { id: 'c-re', key: 'cRe', label: 'C RE' },
    { id: 'c-im', key: 'cIm', label: 'C IM' },
  ],

  coeff: [
    { id: 'alpha-re', key: 'alphaRe', label: 'Alpha RE' },
    { id: 'alpha-im', key: 'alphaIm', label: 'Alpha IM' },
    { id: 'beta-re', key: 'betaRe', label: 'Beta RE' },
    { id: 'beta-im', key: 'betaIm', label: 'Beta IM' },
    { id: 'gamma-re', key: 'gammaRe', label: 'Gamma RE' },
    { id: 'gamma-im', key: 'gammaIm', label: 'Gamma IM' },
  ],

  exponent: [
    { id: 'z-exponent-re', key: 'zExponentRe', label: 'Z Exponent RE' },
    { id: 'z-exponent-im', key: 'zExponentIm', label: 'Z Exponent IM' },
    { id: 'c-exponent-re', key: 'cExponentRe', label: 'C Exponent RE' },
    { id: 'c-exponent-im', key: 'cExponentIm', label: 'C Exponent IM' },
  ],

  bailout: [
    {
      id: 'bailout-sqr',
      key: 'bailoutSqr',
      label: 'Bailout^2',
      defaultValue: 256,
      min: -2048,
      max: 2048,
    },
    {
      id: 'esc-criteria-coeff',
      key: 'escCriteriaCoeff',
      label: 'Esc. Criteria Coeff.',
      defaultValue: 1,
    },
  ],

  view: [
    { id: 'offset-x', key: 'offsetX', label: 'Offset X' },
    { id: 'offset-y', key: 'offsetY', label: 'Offset Y' },
    { id: 'zoom', key: 'zoom', label: 'Zoom', min: -7, max: 7, step: 0.01, defaultValue: 0 },
    {
      id: 'max-iterations',
      key: 'maxIterations',
      label: 'Max Iterations',
      min: 1,
      max: 500,
      step: 1,
      defaultValue: 100,
    },
    {
      id: 'gamma-correction',
      key: 'gammaCorrection',
      label: 'Gamma Correction',
      min: 0.15,
      max: 2,
      step: 0.05,
      defaultValue: 1,
    },
  ],
}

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
