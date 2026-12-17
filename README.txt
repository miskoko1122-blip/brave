Brave Opacity  -  by H2O
========================

A floating glass control window for Brave: window opacity, pin on top, click-through,
a clean Gemini window, screenshot -> Gemini, and global shortcuts (any key).

The interface is a React page built with Liquid Glass UI (https://liquidglass.onemorethink.dev),
shown in a WebView2 window by the native app.

Build it (once)
---------------
1. Install Node.js (LTS): https://nodejs.org
2. Double-click Setup.bat. It will:
     - npm install                                  (ui\)
     - npx shadcn@4.24.1 add https://liquidglass.onemorethink.dev/r/liquid-glass.json
       (installs Liquid Glass UI into ui\src\components\liquid-glass\ - never edited by hand)
     - npm run build                                 (ui\dist)
     - app\Build-Exe.bat                             (downloads the WebView2 SDK, compiles the exe)
3. Run release\BraveOpacity.exe   (needs the Microsoft Edge WebView2 Runtime: built in to Windows 11,
   and on most Windows 10 PCs)

Layout
------
  ui\src\App.tsx       the screen (uses GlassButton, GlassActionButton, GlassTabs, RangeSlider, Switch)
  ui\src\bridge.ts     messages between the page and the app
  app\BraveOpacity.cs  the native host (Brave windows, keyboard hook, screenshot, shortcuts)
  release\             the finished app (BraveOpacity.exe + ui\ + WebView2 DLLs)

Shortcuts (all can be changed on the Shortcuts tab; defaults use Ctrl+Alt)
---------
  X           hide / show Brave
  1 / 2       opacity down / up
  S           screenshot to Gemini
  Enter       send to Gemini
  Up / Down   scroll the Gemini page up / down (works while Gemini is hidden)
  K           pause / resume the whole tool (Brave goes back to normal while paused)
  W           show / hide this window
  Q           fully quit the tool (always asks to confirm first)
  G           bring the Gemini window to the front (unhides it if needed) so you can type in it yourself
  A           instant answer: shows Gemini's latest reply in a bubble that follows the mouse.
              It asks nothing and takes no screenshot: first send the screen with S, then press A.
              Press A again to close the bubble.

Instant answer needs the Gemini window of this app: it runs in its own Brave profile
(app data: %LOCALAPPDATA%\BraveOpacity\GeminiProfile). Sign in to Gemini in that window once.
To use your normal Brave profile instead set UseDedicatedProfile=false (instant answer is then unavailable).

Running in the background
-------------------------
The tool does not need its window: the close button (and Alt+F4) only hides the window and the tool keeps
running as a background process (Task Manager -> Background processes). There is no tray icon unless you set
ShowTrayIcon=true in the settings file.
Bring the window back: press W (Ctrl+Alt+W by default), or start BraveOpacity.exe again (it does not open a second
copy, it shows the running one).
The power button in the window (and the Q shortcut) ask to confirm, then quit and put Brave back to normal.
This is the only way to close the tool on purpose - accidental clicks and the X button only hide the window.

Administrator only
-------------------
BraveOpacity.exe now requires an administrator to run it (Windows shows the UAC "Yes/No" prompt every time
it starts). Because of that it runs at an elevated level, and so does the Gemini window it opens - a Task
Manager that is NOT running as administrator then cannot end either process ("Access denied"). Only someone
who can approve a UAC prompt - an elevated Task Manager, elevated taskkill, or the app's own Quit - can close
them. On a PC where the Windows account itself is an administrator, that account can always approve the
prompt, so this raises the bar rather than removing it.
If no administrator account is available, the app will not start at all (the UAC prompt has nothing to approve).
If you do manage to end the task anyway, Brave keeps its last opacity / pin state: start the tool again and
press Reset.
Start with Windows: use the switch in the window. Since the app is elevated, this creates a Scheduled Task
("BraveOpacity.H2O.Startup", highest privileges, run at logon) instead of a registry entry, so it still starts
without a prompt at logon. Turning the switch off removes that task.
Start hidden by hand: BraveOpacity.exe --background   (still shows the UAC prompt once)

Settings: release\BraveOpacity.config.txt (created on first run).  Log: %TEMP%\BraveOpacity.log

Open source
-----------
Licensed under the MIT License (see LICENSE). Liquid Glass UI (ui/src/components/liquid-glass/) is a separate
project with its own license - check https://liquidglass.onemorethink.dev before redistributing it.

Publishing to GitHub (from this folder):
  git init
  git add .
  git commit -m "Brave Opacity"
  git branch -M main
  git remote add origin https://github.com/<your-username>/<your-repo>.git
  git push -u origin main
.gitignore already excludes release/, ui/node_modules/, ui/dist/, app/lib/, the config file and the log,
so only the source is published - anyone who clones it runs Setup.bat to build their own copy.
Scroll speed: ScrollNotches in the settings file (mouse-wheel notches per press).
SendMethod (settings file): auto = the screenshot / Enter reach Gemini through the debug port while Gemini is hidden or faded,
  keyboard = always simulate keys, cdp = always the debug port.
