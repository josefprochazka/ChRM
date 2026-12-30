import { useEffect, useLayoutEffect, useRef, useState, type RefObject } from 'react'

const key = 'chrm.scheduleZoom'
const min = 0.4
const max = 1.6

const clamp = (value: number) => Math.min(max, Math.max(min, value))

/** Na mobilu začíná rozpis zmenšený, ať je vidět víc sloupců. */
const initialZoom = () => (window.matchMedia('(min-width: 640px)').matches ? 1 : 0.75)

/** Velikost tabulky rozpisu; pamatuje si ji zařízení. */
export function useStoredZoom() {
  const [zoom, setZoom] = useState(() => {
    const stored = Number(localStorage.getItem(key))
    return stored ? clamp(stored) : initialZoom()
  })
  const change = (value: number) => {
    const next = Math.round(clamp(value) * 100) / 100
    setZoom(next)
    localStorage.setItem(key, String(next))
  }
  return {
    zoom,
    change,
    step: (direction: 1 | -1) => change(Math.round(zoom * 10 + direction) / 10),
    reset: () => change(initialZoom()),
    canZoomIn: zoom < max,
    canZoomOut: zoom > min,
  }
}

/**
 * Zvětší tabulku uvnitř posuvného okna a místo, na které se člověk dívá, nechá na místě.
 * Dva prsty mění velikost rovnou v DOM (plynulé i na slabším mobilu), do stavu se uloží až po zvednutí prstů.
 */
export function useTableZoom(ref: RefObject<HTMLDivElement | null>, zoom: number, onZoom: (zoom: number) => void) {
  const applied = useRef(1)
  const save = useRef(onZoom)
  useEffect(() => {
    save.current = onZoom
  })

  useLayoutEffect(() => {
    const el = ref.current
    if (!el || applied.current === zoom) return
    // Datum a záhlaví jsou přilepené, proto se drží levý horní roh.
    const ratio = zoom / applied.current
    const { scrollLeft, scrollTop } = el
    ;(el.firstElementChild as HTMLElement).style.zoom = String(zoom)
    applied.current = zoom
    el.scrollTo(scrollLeft * ratio, scrollTop * ratio)
  }, [ref, zoom])

  useEffect(() => {
    const el = ref.current
    if (!el) return
    let pinch: { distance: number; zoom: number; x: number; y: number } | null = null

    const measure = (touches: TouchList) => {
      const box = el.getBoundingClientRect()
      const [a, b] = [touches[0], touches[1]]
      return {
        distance: Math.max(1, Math.hypot(a.clientX - b.clientX, a.clientY - b.clientY)),
        x: (a.clientX + b.clientX) / 2 - box.left,
        y: (a.clientY + b.clientY) / 2 - box.top,
      }
    }
    const start = (event: TouchEvent) => {
      if (event.touches.length !== 2) return
      event.preventDefault()
      const now = measure(event.touches)
      pinch = { distance: now.distance, zoom: applied.current, x: el.scrollLeft + now.x, y: el.scrollTop + now.y }
    }
    const move = (event: TouchEvent) => {
      if (!pinch || event.touches.length !== 2) return
      if (event.cancelable) event.preventDefault()
      const now = measure(event.touches)
      const next = clamp((pinch.zoom * now.distance) / pinch.distance)
      const ratio = next / pinch.zoom
      ;(el.firstElementChild as HTMLElement).style.zoom = String(next)
      applied.current = next
      el.scrollTo(pinch.x * ratio - now.x, pinch.y * ratio - now.y)
    }
    const end = (event: TouchEvent) => {
      if (!pinch || event.touches.length >= 2) return
      pinch = null
      save.current(applied.current)
    }

    // React by posluchače přidal jako pasivní a zvětšení celé stránky by nešlo zastavit.
    el.addEventListener('touchstart', start, { passive: false })
    el.addEventListener('touchmove', move, { passive: false })
    el.addEventListener('touchend', end)
    el.addEventListener('touchcancel', end)
    return () => {
      el.removeEventListener('touchstart', start)
      el.removeEventListener('touchmove', move)
      el.removeEventListener('touchend', end)
      el.removeEventListener('touchcancel', end)
    }
  }, [ref])
}
