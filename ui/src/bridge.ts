// The page talks to the native app (BraveOpacity.exe) through WebView2 messages:
//   page -> app : window.chrome.webview.postMessage({ cmd: '...', ... })
//   app -> page : a { type: 'state', ... } message after every change
// Outside the app (npm run dev in a browser) a tiny mock stands in for the host, so the screen can be previewed.

export type Shortcut = { label: string; name: string; ok: boolean }

export type HostState = {
  type: 'state'
  percent: number
  hidden: boolean
  pin: boolean
  click: boolean
  frame: boolean
  auto: boolean
  shortcutsEnabled: boolean
  paused: boolean
  startup: boolean
  editIndex: number
  hook: boolean
  status: string
  shortcuts: Shortcut[]
}

export type Command = { cmd: string; [key: string]: unknown }

type WebView = {
  postMessage(message: unknown): void
  addEventListener(type: 'message', listener: (event: MessageEvent) => void): void
}

const webview: WebView | undefined = (window as unknown as { chrome?: { webview?: WebView } }).chrome?.webview

let state: HostState = {
  type: 'state',
  percent: 100,
  hidden: false,
  pin: true,
  click: false,
  frame: true,
  auto: true,
  shortcutsEnabled: true,
  paused: false,
  startup: false,
  editIndex: -1,
  hook: true,
  status: webview ? 'Starting...' : 'Preview (not inside the app)',
  shortcuts: [
    { label: 'Hide / show Brave', name: 'Ctrl+Alt+X', ok: true },
    { label: 'Opacity  -', name: 'Ctrl+Alt+1', ok: true },
    { label: 'Opacity  +', name: 'Ctrl+Alt+2', ok: true },
    { label: 'Screenshot to Gemini', name: 'Ctrl+Alt+S', ok: true },
    { label: 'Send to Gemini', name: 'Ctrl+Alt+Enter', ok: true },
    { label: 'Scroll Gemini up', name: 'Ctrl+Alt+Up', ok: true },
    { label: 'Scroll Gemini down', name: 'Ctrl+Alt+Down', ok: true },
    { label: 'Instant answer', name: 'Ctrl+Alt+A', ok: true },
    { label: 'Pause / resume the tool', name: 'Ctrl+Alt+K', ok: true },
    { label: 'Show / hide this window', name: 'Ctrl+Alt+W', ok: true },
    { label: 'Quit (asks to confirm)', name: 'Ctrl+Alt+Q', ok: true },
    { label: 'Focus Gemini', name: 'Ctrl+Alt+G', ok: true },
  ],
}

const listeners = new Set<(next: HostState) => void>()

function publish(next: HostState) {
  state = next
  listeners.forEach((listener) => listener(next))
}

if (webview) {
  webview.addEventListener('message', (event) => {
    const data = typeof event.data === 'string' ? JSON.parse(event.data) : event.data
    if (data && data.type === 'state') publish(data as HostState)
  })
}

// ---- browser preview only ----
function mock(command: Command) {
  const next: HostState = { ...state, shortcuts: state.shortcuts.map((s) => ({ ...s })) }
  switch (command.cmd) {
    case 'opacity':
      next.percent = Number(command.value)
      break
    case 'toggle': {
      const key = ({ shortcuts: 'shortcutsEnabled' } as Record<string, string>)[String(command.name)] ?? String(command.name)
      ;(next as unknown as Record<string, unknown>)[key] = Boolean(command.value)
      break
    }
    case 'reset':
      next.percent = 100
      next.hidden = false
      break
    case 'hide':
      next.hidden = !next.hidden
      break
    case 'pause':
      next.paused = !next.paused
      break
    case 'editShortcut':
      next.editIndex = Number(command.index)
      break
    case 'cancelEdit':
      next.editIndex = -1
      break
    default:
      break
  }
  publish(next)
}

export const bridge = {
  current: () => state,
  send(command: Command) {
    if (webview) webview.postMessage(command)
    else mock(command)
  },
  subscribe(listener: (next: HostState) => void) {
    listeners.add(listener)
    bridge.send({ cmd: 'ready' })
    return () => {
      listeners.delete(listener)
    }
  },
}
