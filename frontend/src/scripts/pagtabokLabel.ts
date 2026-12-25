import { convertToKebabCase } from '../helpers/convertToKebabCase.ts'

export const pagtabokLabels = [
  'Z',
  'C',
  'Alpha',
  'Beta',
  'Gamma',
  'Z Exponent',
  'C Exponent',
] as const

// For the record typing (union const)
export type PagtabokParam = (typeof pagtabokLabels)[number]

// For input for-id pairs
export const pagtabokLabelsId = pagtabokLabels.map((label) => convertToKebabCase(label))
export const pagtabokLabelsIdIm = pagtabokLabelsId.map((label) => label + '-im')

// For recordkeeping
interface PagtabokLerpVal {
  re: number
  im: number
}

export type PagtabokContext = Record<PagtabokParam, PagtabokLerpVal>
