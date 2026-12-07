const KEY = 'rss_page_size'
const DEFAULT = 15
const ALLOWED = [15, 30, 50, 100]

function read(): number {
  try {
    const v = Number(localStorage.getItem(KEY))
    if (ALLOWED.includes(v)) return v
  } catch {}
  return DEFAULT
}

function write(v: number) {
  try { localStorage.setItem(KEY, String(v)) } catch {}
}

export const PAGE_SIZE_OPTIONS = ALLOWED

export function getStoredPageSize(): number {
  return read()
}

export function setStoredPageSize(v: number) {
  if (ALLOWED.includes(v)) write(v)
}