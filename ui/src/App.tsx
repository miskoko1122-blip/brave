import { useEffect, useRef, useState } from 'react'

// Liquid Glass UI, installed by the shadcn CLI into src/components/liquid-glass/ and used as it is documented.
// Nothing in that folder is edited.
import { GlassActionButton, GlassButton, GlassTabs } from '@/components/liquid-glass'
import { RangeSlider } from '@/components/liquid-glass/controls/RangeSlider'
import { Switch } from '@/components/liquid-glass/controls/Switch'

import { bridge, type HostState } from './bridge'

type Tab = 'control' | 'shortcuts'

const wait = (ms: number) => new Promise<void>((resolve) => setTimeout(resolve, ms))

/**
 * A value the app owns. A change made here shows at once; the app's echo only wins
 * once the user has been quiet for a moment, so a dragged glass never jumps back.
 */
function useSynced<T>(hostValue: T): [T, (value: T) => void] {
  const [value, setValue] = useState(hostValue)
  const touched = useRef(0)
  useEffect(() => {
    if (Date.now() - touched.current > 350) setValue(hostValue)
  }, [hostValue])
  return [
    value,
    (next: T) => {
      touched.current = Date.now()
      setValue(next)
    },
  ]
}

// Icons are inline SVG (the kit ships none); the glass button sizes them.
const MinusIcon = () => (
  <svg viewBox="0 0 24 24" width="1em" height="1em" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" aria-hidden>
    <path d="M5 12h14" />
  </svg>
)

const CloseIcon = () => (
  <svg viewBox="0 0 24 24" width="1em" height="1em" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" aria-hidden>
    <path d="M6 6l12 12M18 6L6 18" />
  </svg>
)

const PauseIcon = () => (
  <svg viewBox="0 0 24 24" width="1em" height="1em" fill="none" stroke="currentColor" strokeWidth="2.4" strokeLinecap="round" aria-hidden>
    <path d="M9 6v12M15 6v12" />
  </svg>
)

const PlayIcon = () => (
  <svg viewBox="0 0 24 24" width="1em" height="1em" fill="currentColor" aria-hidden>
    <path d="M8 5.5v13l10-6.5z" />
  </svg>
)

const PowerIcon = () => (
  <svg viewBox="0 0 24 24" width="1em" height="1em" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" aria-hidden>
    <path d="M12 3v9M7.2 6.6a8 8 0 1 0 9.6 0" />
  </svg>
)

const panel = 'rounded-2xl border border-white/10 bg-white/5 p-4'
const caption = 'text-xs font-semibold tracking-[0.16em] text-white/60'

function ControlPage({ host }: { host: HostState }) {
  const [percent, setPercent] = useSynced(host.percent)
  const [pin, setPin] = useSynced(host.pin)
  const [click, setClick] = useSynced(host.click)
  const [frame, setFrame] = useSynced(host.frame)
  const [auto, setAuto] = useSynced(host.auto)
  const [startup, setStartup] = useSynced(host.startup)

  const toggle = (name: string, set: (value: boolean) => void) => (value: boolean) => {
    set(value)
    bridge.send({ cmd: 'toggle', name, value })
  }

  // The one async action of this screen. The placeholder work only waits; the app logs the press.
  const deploy = async () => {
    bridge.send({ cmd: 'deploy' })
    await wait(1400)
  }

  return (
    <div className="flex flex-col gap-3">
      <section className={panel}>
        <div className="flex items-baseline justify-between">
          <span className={caption}>OPACITY</span>
          <span className="text-4xl font-light tabular-nums">{percent}%</span>
        </div>
        <div className="mt-3">
          <RangeSlider
            label=""
            showValue={false}
            theme="dark"
            min={1}
            max={100}
            step={1}
            value={percent}
            onChange={(value: number) => {
              setPercent(value)
              bridge.send({ cmd: 'opacity', value })
            }}
          />
        </div>
      </section>

      <section className={`${panel} flex flex-col gap-3`}>
        <Switch label="Pin on top" theme="dark" checked={pin} onChange={toggle('pin', setPin)} />
        <Switch label="Click-through" theme="dark" checked={click} onChange={toggle('click', setClick)} />
        <Switch label="Hide Gemini title bar" theme="dark" checked={frame} onChange={toggle('frame', setFrame)} />
        <Switch label="Auto-send after screenshot" theme="dark" checked={auto} onChange={toggle('auto', setAuto)} />
        <Switch label="Start with Windows" theme="dark" checked={startup} onChange={toggle('startup', setStartup)} />
      </section>

      <div className="flex gap-2">
        <GlassButton className="flex-1" onClick={() => bridge.send({ cmd: 'reset' })}>
          Reset to 100%
        </GlassButton>
        <GlassButton className="flex-1" onClick={() => bridge.send({ cmd: 'hide' })}>
          {host.hidden ? 'Show Brave' : 'Hide Brave'}
        </GlassButton>
      </div>

      <GlassButton material="tinted" className="w-full bg-violet-600 text-white" onClick={() => bridge.send({ cmd: 'screenshot' })}>
        Screenshot to Gemini
      </GlassButton>

      <GlassActionButton
        material="tinted"
        className="w-full bg-[#0a6cff] text-white"
        pendingLabel="Deploying"
        successLabel="Deployed"
        resetAfter={2600}
        onAction={deploy}
      >
        Deploy
      </GlassActionButton>
    </div>
  )
}

function ShortcutsPage({ host }: { host: HostState }) {
  const [enabled, setEnabled] = useSynced(host.shortcutsEnabled)

  // Without the keyboard hook the app cannot see the keys itself, so the page records them.
  useEffect(() => {
    if (host.editIndex < 0 || host.hook) return
    const onKey = (event: KeyboardEvent) => {
      if (['Control', 'Shift', 'Alt', 'Meta'].includes(event.key)) return
      event.preventDefault()
      if (event.key === 'Escape' && !event.ctrlKey && !event.altKey && !event.shiftKey) {
        bridge.send({ cmd: 'cancelEdit' })
        return
      }
      const mod = (event.altKey ? 1 : 0) | (event.ctrlKey ? 2 : 0) | (event.shiftKey ? 4 : 0)
      bridge.send({ cmd: 'recorded', mod, key: event.keyCode })
    }
    window.addEventListener('keydown', onKey, true)
    return () => window.removeEventListener('keydown', onKey, true)
  }, [host.editIndex, host.hook])

  return (
    <div className="flex flex-col gap-3">
      <section className={panel}>
        <div className="flex h-8 items-center justify-between">
          <span className={caption}>SHORTCUTS</span>
          <GlassButton size="sm" onClick={() => bridge.send({ cmd: 'defaults' })}>
            Defaults
          </GlassButton>
        </div>
        <div className="mt-2 flex flex-col gap-1">
          {host.shortcuts.map((shortcut, index) => (
            <div key={shortcut.label} className="flex h-9 items-center justify-between gap-3">
              <span className="text-sm">{shortcut.label}</span>
              <GlassButton
                size="sm"
                tint={0.35}
                className="min-w-[132px]"
                aria-label={`Change the shortcut: ${shortcut.label}`}
                onClick={() => bridge.send({ cmd: 'editShortcut', index: index })}
              >
                {host.editIndex === index ? 'Press keys...' : shortcut.ok ? shortcut.name : `${shortcut.name} !`}
              </GlassButton>
            </div>
          ))}
        </div>
      </section>

      <section className={panel}>
        <Switch
          label="Shortcuts enabled"
          theme="dark"
          checked={enabled}
          onChange={(value: boolean) => {
            setEnabled(value)
            bridge.send({ cmd: 'toggle', name: 'shortcuts', value })
          }}
        />
        <ul className="mt-3 flex flex-col gap-1 text-xs leading-relaxed text-white/70">
          <li>Click a shortcut, then press the new keys.</li>
          <li>Any keys work, even one key alone (like C).</li>
          <li>A lone key will not type in other apps. Esc cancels.</li>
        </ul>
      </section>
    </div>
  )
}

export default function App() {
  const [host, setHost] = useState<HostState>(bridge.current())
  const [tab, setTab] = useState<Tab>('control')

  useEffect(() => bridge.subscribe(setHost), [])

  return (
    <div className="relative isolate h-dvh w-screen overflow-hidden text-white">
      {/* The backdrop the glass bends: the window's own colour and three soft discs of light. */}
      <div aria-hidden className="absolute inset-0 -z-20 bg-[#0b0a24]">
        <span className="absolute -top-24 -left-24 size-80 rounded-full bg-[radial-gradient(circle,#8b5cff_0%,transparent_70%)]" />
        <span className="absolute top-1/3 -right-28 size-96 rounded-full bg-[radial-gradient(circle,#28c8ff_0%,transparent_70%)]" />
        <span className="absolute -bottom-28 -left-16 size-96 rounded-full bg-[radial-gradient(circle,#ff5aaa_0%,transparent_70%)]" />
      </div>

      <div className="flex h-full flex-col gap-3 p-4">
        <header className="flex h-8 items-center gap-2" onPointerDown={(event) => event.button === 0 && bridge.send({ cmd: 'drag' })}>
          <span aria-hidden className={`size-6 rounded-full ${host.paused ? 'bg-amber-400' : 'bg-linear-to-br from-sky-300 to-violet-400'}`} />
          <h1 className="text-[15px] font-semibold">Brave Opacity</h1>
          <div className="ml-auto flex items-center gap-2" onPointerDown={(event) => event.stopPropagation()}>
            <GlassButton size="sm" aria-label={host.paused ? 'Resume the tool' : 'Pause the tool'} className="w-8 !px-0" onClick={() => bridge.send({ cmd: 'pause' })}>
              {host.paused ? <PlayIcon /> : <PauseIcon />}
            </GlassButton>
            <GlassButton size="sm" aria-label="Minimize" className="w-8 !px-0" onClick={() => bridge.send({ cmd: 'minimize' })}>
              <MinusIcon />
            </GlassButton>
            <GlassButton size="sm" aria-label="Hide the window (the tool keeps running)" className="w-8 !px-0" onClick={() => bridge.send({ cmd: 'close' })}>
              <CloseIcon />
            </GlassButton>
            <GlassButton size="sm" aria-label="Exit the tool" className="w-8 !px-0" onClick={() => bridge.send({ cmd: 'exit' })}>
              <PowerIcon />
            </GlassButton>
          </div>
        </header>

        <GlassTabs
          aria-label="Page"
          value={tab}
          onValueChange={(value: string) => setTab(value as Tab)}
          options={[
            { value: 'control', label: 'Control' },
            { value: 'shortcuts', label: 'Shortcuts' },
          ]}
        />

        <main className="min-h-0 flex-1 overflow-x-hidden overflow-y-auto [scrollbar-width:none]">
          {tab === 'control' ? <ControlPage host={host} /> : <ShortcutsPage host={host} />}
        </main>

        <footer className="flex flex-col items-center gap-2">
          <p className="max-w-full truncate text-xs text-white/70">{host.status || '\u00a0'}</p>
          <span className="rounded-full border border-white/15 bg-white/10 px-3 py-1 text-xs font-semibold">by H₂O</span>
        </footer>
      </div>
    </div>
  )
}
