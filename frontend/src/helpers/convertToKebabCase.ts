export function convertToKebabCase(text: string): string {
  return text.trim().toLowerCase().replace(/\s+/g, '-');
}
