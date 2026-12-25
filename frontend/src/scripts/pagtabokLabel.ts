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

// For input for-id pairs
export const pagtabokLabelsId = pagtabokLabels.map((label) => convertToKebabCase(label))
export const pagtabokLabelsIdIm = pagtabokLabelsId.map((label) => label + '-im')
