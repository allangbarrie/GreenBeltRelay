/**
 * Race numbers as compact ranges, e.g. [1, 2, 3, 7, 9, 10] -> "1–3, 7, 9–10". A team's numbers are usually one
 * block, but a spare borrowed from another team can sit apart from it.
 */
export function numberRanges(numbers: number[]) {
  const sorted = [...numbers].sort((a, b) => a - b)
  const ranges: string[] = []
  for (let i = 0; i < sorted.length; i++) {
    const start = sorted[i]
    while (i + 1 < sorted.length && sorted[i + 1] === sorted[i] + 1) i++
    ranges.push(start === sorted[i] ? `${start}` : `${start}–${sorted[i]}`)
  }
  return ranges.join(', ')
}
