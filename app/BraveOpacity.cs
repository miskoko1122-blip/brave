// ---------------------------------------------------------------------------
//  Brave Opacity  -  by H2O
//  Native host: keyboard hook, Brave window control, screenshot -> Gemini.
//  The interface is a React page (Liquid Glass UI) shown in a WebView2 window.
// ---------------------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

[assembly: AssemblyTitle("Brave Opacity")]
[assembly: AssemblyProduct("Brave Opacity")]
[assembly: AssemblyCompany("H2O")]
[assembly: AssemblyCopyright("by H2O")]
[assembly: AssemblyVersion("2.0.0.0")]
[assembly: AssemblyFileVersion("2.0.0.0")]

// ---------------------------------------------------------------------------
//  Log
// ---------------------------------------------------------------------------
static class Log
{
    static readonly string FilePath = Path.Combine(Path.GetTempPath(), "BraveOpacity.log");

    public static void Reset()
    {
        try { File.WriteAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  Brave Opacity started" + Environment.NewLine); }
        catch { }
    }

    public static void Write(string msg)
    {
        try { File.AppendAllText(FilePath, DateTime.Now.ToString("HH:mm:ss") + "  " + msg + Environment.NewLine); }
        catch { }
    }
}

// ---------------------------------------------------------------------------
//  Settings (BraveOpacity.config.txt next to the exe, created on first run)
// ---------------------------------------------------------------------------
public class Settings
{
    public int HideModifiers = 3;
    public int HideKey = 0x58;
    public int DownModifiers = 3;
    public int DownKey = 0x31;
    public int UpModifiers = 3;
    public int UpKey = 0x32;
    public int ShotModifiers = 3;
    public int ShotKey = 0x53;
    public int SendModifiers = 3;
    public int SendKey = 0x0D;
    public int ScrollUpModifiers = 3;
    public int ScrollUpKey = 0x26;        // Up arrow
    public int ScrollDownModifiers = 3;
    public int ScrollDownKey = 0x28;      // Down arrow
    public int ScrollNotches = 3;         // mouse-wheel notches per press

    // instant answer: Gemini's reply shown in a bubble that follows the mouse
    public int InstantModifiers = 3;
    public int InstantKey = 0x41;         // A
    public int PauseModifiers = 3;
    public int PauseKey = 0x4B;           // K: pause / resume the whole tool
    public int WindowModifiers = 3;
    public int WindowKey = 0x57;          // W: show / hide this window
    public int QuitModifiers = 3;
    public int QuitKey = 0x51;            // Q: fully quit the tool (asks to confirm)
    public int FocusModifiers = 3;
    public int FocusKey = 0x47;           // G: bring the Gemini window to the front
    public bool UseDedicatedProfile = true;   // the Gemini window runs in its own Brave profile with a debug port, so the answer can be read
    public int GeminiDebugPort = 9333;
    // how the screenshot / Enter reach Gemini: auto = through the debug port while Gemini is hidden or faded,
    // keyboard otherwise; cdp = always the debug port; keyboard = never
    public string SendMethod = "auto";
    public string PromptSelectors = "rich-textarea div[contenteditable='true'],div.ql-editor[contenteditable='true'],div[contenteditable='true'],textarea";
    public string ReplySelectors = "model-response,message-content,.model-response-text,.markdown";   // where the reply is on the Gemini page
    public int InstantTimeoutSec = 60;
    public int BubbleTimeoutSec = 45;     // 0 = stays until the shortcut is pressed again
    public int BubbleMaxWidth = 420;
    public int HotkeyStep = 5;

    public bool LaunchGeminiOnStart = true;
    public bool ShowTrayIcon = false;     // off: when the window is closed the tool simply keeps running (Task Manager -> Background processes)
    public string GeminiUrl = "https://gemini.google.com/app";
    public string GeminiWindowSize = "";
    public string[] GeminiTitleMatch = new string[] { "Gemini" };
    public bool UseAnyBraveWindowIfNoGemini = true;
    public bool ExcludeBraveFromScreenshot = true;
    public bool AutoSendAfterScreenshot = true;
    public int AutoSendDelayMs = 1000;
    public int PasteDelayMs = 250;
    public int CaptureSettleMs = 120;
    public bool ClickPromptWhenNarrow = true;
    public int NarrowWidthCss = 800;
    public int PromptFromBottomCss = 55;

    const string Template =
        "# Brave Opacity settings - edit, save, then restart the app\r\n" +
        "#\r\n" +
        "# Hotkey modifiers (add them up): Ctrl = 2, Alt = 1, Shift = 4, Win = 8   (Ctrl+Alt = 3)\r\n" +
        "# Keys are virtual-key codes: X = 0x58, S = 0x53, Enter = 0x0D, digit 1 = 0x31, digit 2 = 0x32\r\n" +
        "# Note: using Ctrl alone would block Ctrl+X, Ctrl+Enter, Ctrl+1 / Ctrl+2 in every app.\r\n" +
        "HideModifiers=3\r\n" +
        "HideKey=0x58\r\n" +
        "DownModifiers=3\r\n" +
        "DownKey=0x31\r\n" +
        "UpModifiers=3\r\n" +
        "UpKey=0x32\r\n" +
        "ShotModifiers=3\r\n" +
        "ShotKey=0x53\r\n" +
        "SendModifiers=3\r\n" +
        "SendKey=0x0D\r\n" +
        "ScrollUpModifiers=3\r\n" +
        "ScrollUpKey=0x26\r\n" +
        "ScrollDownModifiers=3\r\n" +
        "ScrollDownKey=0x28\r\n" +
        "# mouse-wheel notches per press of the scroll shortcuts\r\n" +
        "ScrollNotches=3\r\n" +
        "\r\n" +
        "# Instant answer (shortcut A): shows Gemini's latest reply in a bubble that follows the mouse\r\n" +
        "InstantModifiers=3\r\n" +
        "InstantKey=0x41\r\n" +
        "# pause / resume the whole tool (Brave goes back to normal while paused)\r\n" +
        "PauseModifiers=3\r\n" +
        "PauseKey=0x4B\r\n" +
        "# show / hide the window (you can also start BraveOpacity.exe again to bring it up)\r\n" +
        "WindowModifiers=3\r\n" +
        "WindowKey=0x57\r\n" +
        "# fully quits the tool (asks to confirm first). The window's power button does the same.\r\n" +
        "QuitModifiers=3\r\n" +
        "QuitKey=0x51\r\n" +
        "# brings the Gemini window to the front (and unhides it if it is hidden), so you can type in it yourself\r\n" +
        "FocusModifiers=3\r\n" +
        "FocusKey=0x47\r\n" +
        "# the Gemini window runs in its own Brave profile (sign in to Gemini there once) so the reply can be read\r\n" +
        "UseDedicatedProfile=true\r\n" +
        "GeminiDebugPort=9333\r\n" +
        "# how the screenshot / Enter reach Gemini: auto = through the debug port while Gemini is hidden or faded, keyboard otherwise; cdp = always the debug port; keyboard = never\r\n" +
        "SendMethod=auto\r\n" +
        "# CSS selectors (comma separated) of Gemini's prompt box, tried in order\r\n" +
        "PromptSelectors=rich-textarea div[contenteditable='true'],div.ql-editor[contenteditable='true'],div[contenteditable='true'],textarea\r\n" +
        "# CSS selectors (comma separated) of Gemini's reply, tried in order; the last match on the page is shown\r\n" +
        "ReplySelectors=model-response,message-content,.model-response-text,.markdown\r\n" +
        "# how long (seconds) the bubble keeps following the reply while Gemini is still writing it\r\n" +
        "InstantTimeoutSec=60\r\n" +
        "# seconds before the bubble disappears (0 = until the shortcut is pressed again)\r\n" +
        "BubbleTimeoutSec=45\r\n" +
        "BubbleMaxWidth=420\r\n" +
        "# percent change per opacity key press\r\n" +
        "HotkeyStep=5\r\n" +
        "\r\n" +
        "# Gemini\r\n" +
        "LaunchGeminiOnStart=true\r\n" +
        "# true = also show an icon in the tray; false = no icon, the tool just keeps running in the background\r\n" +
        "ShowTrayIcon=false\r\n" +
        "GeminiUrl=https://gemini.google.com/app\r\n" +
        "# e.g. 600,900   (empty = Brave's default / last size)\r\n" +
        "GeminiWindowSize=\r\n" +
        "# words in the window title used to find Gemini (comma separated)\r\n" +
        "GeminiTitleMatch=Gemini\r\n" +
        "UseAnyBraveWindowIfNoGemini=true\r\n" +
        "ExcludeBraveFromScreenshot=true\r\n" +
        "AutoSendAfterScreenshot=true\r\n" +
        "# wait for the image to attach before pressing Enter\r\n" +
        "AutoSendDelayMs=1000\r\n" +
        "PasteDelayMs=250\r\n" +
        "CaptureSettleMs=120\r\n" +
        "# in a narrow Gemini window, click the prompt box before pasting\r\n" +
        "ClickPromptWhenNarrow=true\r\n" +
        "NarrowWidthCss=800\r\n" +
        "PromptFromBottomCss=55\r\n";

    public static string FilePath
    {
        get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BraveOpacity.config.txt"); }
    }

    static int GetInt(Dictionary<string, string> d, string key, int def)
    {
        string v;
        if (!d.TryGetValue(key, out v)) return def;
        v = v.Trim();
        try
        {
            if (v.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                return Convert.ToInt32(v.Substring(2), 16);
            return int.Parse(v);
        }
        catch { return def; }
    }

    static bool GetBool(Dictionary<string, string> d, string key, bool def)
    {
        string v;
        if (!d.TryGetValue(key, out v)) return def;
        v = v.Trim().ToLowerInvariant();
        if (v == "true" || v == "1" || v == "yes" || v == "on") return true;
        if (v == "false" || v == "0" || v == "no" || v == "off") return false;
        return def;
    }

    static string GetString(Dictionary<string, string> d, string key, string def)
    {
        string v;
        if (!d.TryGetValue(key, out v)) return def;
        return v.Trim();
    }

    // Writes the given key=value pairs into the settings file (replacing existing lines, keeping the rest)
    public static void SaveValues(Dictionary<string, string> values)
    {
        try
        {
            string path = FilePath;
            List<string> lines = new List<string>();
            if (File.Exists(path)) lines.AddRange(File.ReadAllLines(path));
            else lines.AddRange(Template.Split(new string[] { "\r\n" }, StringSplitOptions.None));

            foreach (KeyValuePair<string, string> kv in values)
            {
                bool found = false;
                for (int i = 0; i < lines.Count; i++)
                {
                    string l = lines[i].Trim();
                    if (l.StartsWith("#")) continue;
                    int eq = l.IndexOf('=');
                    if (eq > 0 && string.Equals(l.Substring(0, eq).Trim(), kv.Key, StringComparison.OrdinalIgnoreCase))
                    {
                        lines[i] = kv.Key + "=" + kv.Value;
                        found = true;
                        break;
                    }
                }
                if (!found) lines.Add(kv.Key + "=" + kv.Value);
            }
            File.WriteAllLines(path, lines.ToArray());
        }
        catch (Exception ex)
        {
            Log.Write("Could not save settings: " + ex.Message);
        }
    }

    public static Settings Load()
    {
        Settings s = new Settings();
        try
        {
            string path = FilePath;
            if (!File.Exists(path))
            {
                try { File.WriteAllText(path, Template); } catch { }
                return s;
            }

            Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                d[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }

            s.HideModifiers = GetInt(d, "HideModifiers", s.HideModifiers);
            s.HideKey = GetInt(d, "HideKey", s.HideKey);
            s.DownModifiers = GetInt(d, "DownModifiers", s.DownModifiers);
            s.DownKey = GetInt(d, "DownKey", s.DownKey);
            s.UpModifiers = GetInt(d, "UpModifiers", s.UpModifiers);
            s.UpKey = GetInt(d, "UpKey", s.UpKey);
            s.ShotModifiers = GetInt(d, "ShotModifiers", s.ShotModifiers);
            s.ShotKey = GetInt(d, "ShotKey", s.ShotKey);
            s.SendModifiers = GetInt(d, "SendModifiers", s.SendModifiers);
            s.SendKey = GetInt(d, "SendKey", s.SendKey);
            s.ScrollUpModifiers = GetInt(d, "ScrollUpModifiers", s.ScrollUpModifiers);
            s.ScrollUpKey = GetInt(d, "ScrollUpKey", s.ScrollUpKey);
            s.ScrollDownModifiers = GetInt(d, "ScrollDownModifiers", s.ScrollDownModifiers);
            s.ScrollDownKey = GetInt(d, "ScrollDownKey", s.ScrollDownKey);
            s.ScrollNotches = GetInt(d, "ScrollNotches", s.ScrollNotches);
            s.InstantModifiers = GetInt(d, "InstantModifiers", s.InstantModifiers);
            s.InstantKey = GetInt(d, "InstantKey", s.InstantKey);
            s.PauseModifiers = GetInt(d, "PauseModifiers", s.PauseModifiers);
            s.PauseKey = GetInt(d, "PauseKey", s.PauseKey);
            s.WindowModifiers = GetInt(d, "WindowModifiers", s.WindowModifiers);
            s.WindowKey = GetInt(d, "WindowKey", s.WindowKey);
            s.QuitModifiers = GetInt(d, "QuitModifiers", s.QuitModifiers);
            s.QuitKey = GetInt(d, "QuitKey", s.QuitKey);
            s.FocusModifiers = GetInt(d, "FocusModifiers", s.FocusModifiers);
            s.FocusKey = GetInt(d, "FocusKey", s.FocusKey);
            s.UseDedicatedProfile = GetBool(d, "UseDedicatedProfile", s.UseDedicatedProfile);
            s.GeminiDebugPort = GetInt(d, "GeminiDebugPort", s.GeminiDebugPort);
            s.SendMethod = GetString(d, "SendMethod", s.SendMethod).ToLowerInvariant();
            s.PromptSelectors = GetString(d, "PromptSelectors", s.PromptSelectors);
            s.ReplySelectors = GetString(d, "ReplySelectors", s.ReplySelectors);
            s.InstantTimeoutSec = GetInt(d, "InstantTimeoutSec", s.InstantTimeoutSec);
            s.BubbleTimeoutSec = GetInt(d, "BubbleTimeoutSec", s.BubbleTimeoutSec);
            s.BubbleMaxWidth = GetInt(d, "BubbleMaxWidth", s.BubbleMaxWidth);
            s.HotkeyStep = GetInt(d, "HotkeyStep", s.HotkeyStep);

            s.LaunchGeminiOnStart = GetBool(d, "LaunchGeminiOnStart", s.LaunchGeminiOnStart);
            s.ShowTrayIcon = GetBool(d, "ShowTrayIcon", s.ShowTrayIcon);
            s.GeminiUrl = GetString(d, "GeminiUrl", s.GeminiUrl);
            s.GeminiWindowSize = GetString(d, "GeminiWindowSize", s.GeminiWindowSize);

            string titles = GetString(d, "GeminiTitleMatch", "");
            if (titles.Length > 0)
            {
                string[] parts = titles.Split(',');
                List<string> list = new List<string>();
                foreach (string p in parts)
                {
                    string tp = p.Trim();
                    if (tp.Length > 0) list.Add(tp);
                }
                if (list.Count > 0) s.GeminiTitleMatch = list.ToArray();
            }

            s.UseAnyBraveWindowIfNoGemini = GetBool(d, "UseAnyBraveWindowIfNoGemini", s.UseAnyBraveWindowIfNoGemini);
            s.ExcludeBraveFromScreenshot = GetBool(d, "ExcludeBraveFromScreenshot", s.ExcludeBraveFromScreenshot);
            s.AutoSendAfterScreenshot = GetBool(d, "AutoSendAfterScreenshot", s.AutoSendAfterScreenshot);
            s.AutoSendDelayMs = GetInt(d, "AutoSendDelayMs", s.AutoSendDelayMs);
            s.PasteDelayMs = GetInt(d, "PasteDelayMs", s.PasteDelayMs);
            s.CaptureSettleMs = GetInt(d, "CaptureSettleMs", s.CaptureSettleMs);
            s.ClickPromptWhenNarrow = GetBool(d, "ClickPromptWhenNarrow", s.ClickPromptWhenNarrow);
            s.NarrowWidthCss = GetInt(d, "NarrowWidthCss", s.NarrowWidthCss);
            s.PromptFromBottomCss = GetInt(d, "PromptFromBottomCss", s.PromptFromBottomCss);
        }
        catch (Exception ex)
        {
            Log.Write("Could not read settings: " + ex.Message);
        }
        return s;
    }
}


// ---------------------------------------------------------------------------
//  Native helpers (window opacity, focus, keyboard, mouse)
// ---------------------------------------------------------------------------

public static class Native
{
    const int GWL_EXSTYLE = -20;
    const int WS_EX_TOPMOST = 0x8;
    const int WS_EX_TRANSPARENT = 0x20;
    const int WS_EX_LAYERED = 0x80000;
    const uint LWA_ALPHA = 0x2;
    const uint SWP_NOSIZE = 0x1;
    const uint SWP_NOMOVE = 0x2;
    const uint SWP_NOACTIVATE = 0x10;
    const uint KEYEVENTF_KEYUP = 0x2;
    static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);

    public static bool Changed;

    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct POINT { public int X, Y; }

    delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, EnumProc cb, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern void SwitchToThisWindow(IntPtr h, bool altTab);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int idx);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int idx, int val);
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
    [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alpha, out uint flags);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
    [DllImport("user32.dll")] static extern int GetWindowRgnBox(IntPtr h, out RECT r);
    [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int index);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);

    // Keeps the control window above the (possibly pinned) Brave windows.
    public static void Raise(IntPtr h)
    {
        SetWindowPos(h, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    // Waits until Ctrl / Alt / Shift / Win are physically released, so simulated keys are not combined with them.
    public static void WaitModifiersReleased(int timeoutMs)
    {
        int waited = 0;
        while (waited < timeoutMs)
        {
            bool down = GetAsyncKeyState(0x11) < 0 || GetAsyncKeyState(0x12) < 0 ||
                        GetAsyncKeyState(0x10) < 0 || GetAsyncKeyState(0x5B) < 0 ||
                        GetAsyncKeyState(0x5C) < 0;
            if (!down) return;
            System.Threading.Thread.Sleep(15);
            waited += 15;
        }
    }

    static void Key(byte vk, bool up)
    {
        byte scan = (byte)MapVirtualKey(vk, 0);
        keybd_event(vk, scan, up ? KEYEVENTF_KEYUP : 0u, UIntPtr.Zero);
    }

    public static void PressCtrlV()
    {
        Key(0x11, false); System.Threading.Thread.Sleep(25);
        Key(0x56, false); System.Threading.Thread.Sleep(25);
        Key(0x56, true);  System.Threading.Thread.Sleep(25);
        Key(0x11, true);
    }

    public static void PressEnter()
    {
        Key(0x0D, false); System.Threading.Thread.Sleep(25);
        Key(0x0D, true);
    }

    // Brings a window to the foreground and gives it keyboard focus.
    static void Activate(IntPtr h)
    {
        if (IsIconic(h)) ShowWindow(h, 9);   // SW_RESTORE

        uint pid;
        IntPtr fg = GetForegroundWindow();
        uint fgThread = (fg == IntPtr.Zero) ? 0 : GetWindowThreadProcessId(fg, out pid);
        uint cur = GetCurrentThreadId();
        bool attached = false;
        if (fgThread != 0 && fgThread != cur) attached = AttachThreadInput(cur, fgThread, true);

        BringWindowToTop(h);
        SetForegroundWindow(h);

        if (attached) AttachThreadInput(cur, fgThread, false);
    }

    // Activates the window and checks that it really is in front.
    // Returns 2 = that window is in front, 1 = another Brave window is in front, 0 = failed.
    public static int ActivateWindow(long hwnd, uint[] pids)
    {
        IntPtr h = new IntPtr(hwnd);
        if (GetForegroundWindow() == h) return 2;          // already in front: nothing to wait for
        for (int i = 0; i < 4; i++)
        {
            Activate(h);
            for (int w = 0; w < 10; w++)                   // wait up to ~150 ms, checking every 15 ms
            {
                if (GetForegroundWindow() == h) return 2;
                System.Threading.Thread.Sleep(15);
            }
            if (i == 1) SwitchToThisWindow(h, true);
        }

        uint pid;
        IntPtr fg = GetForegroundWindow();
        GetWindowThreadProcessId(fg, out pid);
        if (pids != null && Array.IndexOf(pids, pid) >= 0) return 1;
        return 0;
    }

    public static string GetTitle(long hwnd)
    {
        StringBuilder t = new StringBuilder(512);
        GetWindowText(new IntPtr(hwnd), t, 512);
        return t.ToString();
    }

    // Returns the window opened by this tool if it still exists; otherwise a Brave window whose title
    // contains one of the given words; otherwise (optionally) the first Brave window. 0 = not found.
    public static long FindGemini(uint[] pids, string[] needles, long preferred, bool anyFallback)
    {
        if (preferred != 0 && IsWindow(new IntPtr(preferred))) return preferred;
        if (pids == null || pids.Length == 0) return 0;
        if (needles == null) needles = new string[0];

        long first = 0;
        long found = 0;

        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            if (!IsWindowVisible(h)) return true;

            uint pid;
            GetWindowThreadProcessId(h, out pid);
            if (Array.IndexOf(pids, pid) < 0) return true;

            StringBuilder cls = new StringBuilder(256);
            GetClassName(h, cls, 256);
            if (cls.ToString() != "Chrome_WidgetWin_1") return true;

            if (!IsIconic(h))
            {
                RECT r;
                if (!GetWindowRect(h, out r)) return true;
                if ((r.Right - r.Left) < 60 || (r.Bottom - r.Top) < 60) return true;
            }

            StringBuilder t = new StringBuilder(512);
            GetWindowText(h, t, 512);
            string title = t.ToString();
            if (title.Length == 0) return true;

            if (first == 0) first = h.ToInt64();
            foreach (string n in needles)
            {
                if (n != null && n.Length > 0 && title.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    found = h.ToInt64();
                    return false;
                }
            }
            return true;
        }, IntPtr.Zero);

        if (found != 0) return found;
        return anyFallback ? first : 0;
    }

    // Lists the visible top-level Brave windows (used to detect the window we launch).
    public static long[] GetWindows(uint[] pids)
    {
        List<long> list = new List<long>();
        if (pids == null || pids.Length == 0) return list.ToArray();

        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            if (!IsWindowVisible(h)) return true;

            uint pid;
            GetWindowThreadProcessId(h, out pid);
            if (Array.IndexOf(pids, pid) < 0) return true;

            StringBuilder cls = new StringBuilder(256);
            GetClassName(h, cls, 256);
            if (cls.ToString() != "Chrome_WidgetWin_1") return true;

            RECT r;
            if (!GetWindowRect(h, out r)) return true;
            if ((r.Right - r.Left) < 100 || (r.Bottom - r.Top) < 100) return true;

            list.Add(h.ToInt64());
            return true;
        }, IntPtr.Zero);

        return list.ToArray();
    }

    // The child window that holds the web page (class Chrome_RenderWidgetHostHWND) and its screen rectangle.
    static IntPtr FindPageWindow(IntPtr h, out RECT page)
    {
        RECT best = new RECT();
        IntPtr bestWnd = IntPtr.Zero;
        long bestArea = 0;

        EnumChildWindows(h, delegate(IntPtr c, IntPtr l)
        {
            StringBuilder cls = new StringBuilder(256);
            GetClassName(c, cls, 256);
            if (cls.ToString() == "Chrome_RenderWidgetHostHWND" && IsWindowVisible(c))
            {
                RECT r;
                if (GetWindowRect(c, out r))
                {
                    long area = (long)(r.Right - r.Left) * (r.Bottom - r.Top);
                    if (area > bestArea) { bestArea = area; best = r; bestWnd = c; }
                }
            }
            return true;
        }, IntPtr.Zero);

        page = best;
        return bestWnd;
    }

    // Scrolls the web page of a Brave window WITHOUT activating it (works while it is hidden, click-through
    // or behind other windows): a mouse-wheel message is posted to the page, aimed at its centre.
    // notches > 0 scrolls up, notches < 0 scrolls down. Returns false if the page could not be found.
    public static bool ScrollPage(long hwnd, int notches)
    {
        IntPtr top = new IntPtr(hwnd);
        if (!IsWindow(top) || IsIconic(top)) return false;

        RECT page;
        IntPtr target = FindPageWindow(top, out page);
        if (target == IntPtr.Zero)
        {
            target = top;
            if (!GetWindowRect(top, out page)) return false;
        }

        int w = page.Right - page.Left;
        int hgt = page.Bottom - page.Top;
        if (w < 40 || hgt < 40) return false;

        int x = page.Left + w / 2;
        int y = page.Top + hgt / 2;
        int delta = notches * 120;   // WHEEL_DELTA = 120 per notch, positive = up
        IntPtr wParam = new IntPtr(((long)(delta & 0xFFFF)) << 16);                          // high word = delta, low word = no keys held
        IntPtr lParam = new IntPtr((((long)(y & 0xFFFF)) << 16) | (long)(x & 0xFFFF));       // screen position
        return PostMessage(target, 0x020A, wParam, lParam);                                  // WM_MOUSEWHEEL
    }

    // Crops the window so only the web page area is visible (hides the title bar and its
    // minimize / maximize / close buttons). Returns 1 = ok, 0 = page area not found, -1 = window gone.
    public static int SetCropped(long hwnd, bool crop)
    {
        IntPtr h = new IntPtr(hwnd);
        if (!IsWindow(h)) return -1;

        RECT box;
        int type = GetWindowRgnBox(h, out box);   // 0 = no region set

        if (!crop)
        {
            if (type != 0) SetWindowRgn(h, IntPtr.Zero, true);
            return 1;
        }

        RECT win;
        if (!GetWindowRect(h, out win)) return 0;

        // The web page lives in a child window of class Chrome_RenderWidgetHostHWND
        RECT page = new RECT();
        bool found = false;
        long bestArea = 0;

        EnumChildWindows(h, delegate(IntPtr c, IntPtr l)
        {
            StringBuilder cls = new StringBuilder(256);
            GetClassName(c, cls, 256);
            if (cls.ToString() == "Chrome_RenderWidgetHostHWND" && IsWindowVisible(c))
            {
                RECT r;
                if (GetWindowRect(c, out r))
                {
                    long area = (long)(r.Right - r.Left) * (r.Bottom - r.Top);
                    if (area > bestArea) { bestArea = area; page = r; found = true; }
                }
            }
            return true;
        }, IntPtr.Zero);

        if (!found || bestArea <= 0) return 0;

        int left = 0;
        int top = page.Top - win.Top;
        int right = win.Right - win.Left;
        int bottom = win.Bottom - win.Top;
        if (top < 0) top = 0;
        if (top >= bottom) return 0;

        if (type == 2 && box.Left == left && box.Top == top && box.Right == right && box.Bottom == bottom)
            return 1;

        IntPtr rgn = CreateRectRgn(left, top, right, bottom);
        SetWindowRgn(h, rgn, true);
        return 1;
    }

    static double DpiScale()
    {
        IntPtr dc = GetDC(IntPtr.Zero);
        int dpi = GetDeviceCaps(dc, 88);   // LOGPIXELSX
        ReleaseDC(IntPtr.Zero, dc);
        if (dpi <= 0) dpi = 96;
        return dpi / 96.0;
    }

    // Screen rectangle of the web page area (falls back to the whole window).
    static bool GetPageRect(IntPtr h, out RECT page)
    {
        RECT best = new RECT();
        bool found = false;
        long bestArea = 0;

        EnumChildWindows(h, delegate(IntPtr c, IntPtr l)
        {
            StringBuilder cls = new StringBuilder(256);
            GetClassName(c, cls, 256);
            if (cls.ToString() == "Chrome_RenderWidgetHostHWND" && IsWindowVisible(c))
            {
                RECT r;
                if (GetWindowRect(c, out r))
                {
                    long area = (long)(r.Right - r.Left) * (r.Bottom - r.Top);
                    if (area > bestArea) { bestArea = area; best = r; found = true; }
                }
            }
            return true;
        }, IntPtr.Zero);

        if (!found)
        {
            RECT w;
            if (!GetWindowRect(h, out w)) { page = new RECT(); return false; }
            page = w;
            return true;
        }

        page = best;
        return true;
    }

    // Width of the web page in CSS pixels (0 = unknown).
    public static int PageWidthCss(long hwnd)
    {
        RECT page;
        if (!GetPageRect(new IntPtr(hwnd), out page)) return 0;
        return (int)((page.Right - page.Left) / DpiScale());
    }

    // In a narrow window Gemini does not focus its prompt box by itself, so click it
    // (near the bottom of the page). Avoids the given rectangle (this tool's own window).
    // Returns 1 = clicked, 0 = window is wide (no click needed), -1 = could not click.
    public static int ClickPromptIfNarrow(long hwnd, int narrowCssWidth, int fromBottomCss,
                                          int avL, int avT, int avR, int avB)
    {
        IntPtr h = new IntPtr(hwnd);
        RECT page;
        if (!GetPageRect(h, out page)) return -1;

        double scale = DpiScale();
        int width = page.Right - page.Left;
        int height = page.Bottom - page.Top;
        if (width / scale >= narrowCssWidth) return 0;

        int off = (int)(fromBottomCss * scale);
        if (off > height / 3) off = height / 3;
        int y = page.Bottom - off;

        double[] fractions = new double[] { 0.5, 0.35, 0.65, 0.25, 0.75 };
        foreach (double f in fractions)
        {
            int x = page.Left + (int)(width * f);
            if (x >= avL && x <= avR && y >= avT && y <= avB) continue;   // would hit this tool's window

            POINT old;
            GetCursorPos(out old);
            SetCursorPos(x, y);
            System.Threading.Thread.Sleep(40);
            mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);   // left button down
            System.Threading.Thread.Sleep(30);
            mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);   // left button up
            System.Threading.Thread.Sleep(40);
            SetCursorPos(old.X, old.Y);
            return 1;
        }
        return -1;
    }

    // Makes the Brave windows able to receive a mouse click: removes click-through and, if a window is
    // completely transparent (alpha 0, which lets mouse clicks pass through), sets alpha to 1/255
    // (still invisible). Call Update-Brave afterwards to restore the real state.
    public static void SetClickable(uint[] pids)
    {
        if (pids == null || pids.Length == 0) return;

        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            if (!IsWindowVisible(h)) return true;

            uint pid;
            GetWindowThreadProcessId(h, out pid);
            if (Array.IndexOf(pids, pid) < 0) return true;

            StringBuilder cls = new StringBuilder(256);
            GetClassName(h, cls, 256);
            if (cls.ToString() != "Chrome_WidgetWin_1") return true;

            int ex = GetWindowLong(h, GWL_EXSTYLE);
            if ((ex & WS_EX_LAYERED) == 0) return true;

            int newEx = ex & ~WS_EX_TRANSPARENT;
            if (newEx != ex) SetWindowLong(h, GWL_EXSTYLE, newEx);

            uint key;
            byte alpha;
            uint flags;
            if (GetLayeredWindowAttributes(h, out key, out alpha, out flags) && alpha == 0)
                SetLayeredWindowAttributes(h, 0, 1, LWA_ALPHA);
            return true;
        }, IntPtr.Zero);
    }

    // Turns the click-through style of the Brave windows on/off without touching their opacity.
    public static void SetClickThrough(uint[] pids, bool on)
    {
        if (pids == null || pids.Length == 0) return;

        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            if (!IsWindowVisible(h)) return true;

            uint pid;
            GetWindowThreadProcessId(h, out pid);
            if (Array.IndexOf(pids, pid) < 0) return true;

            StringBuilder cls = new StringBuilder(256);
            GetClassName(h, cls, 256);
            if (cls.ToString() != "Chrome_WidgetWin_1") return true;

            int ex = GetWindowLong(h, GWL_EXSTYLE);
            if ((ex & WS_EX_LAYERED) == 0) return true;

            int newEx = on ? (ex | WS_EX_TRANSPARENT) : (ex & ~WS_EX_TRANSPARENT);
            if (newEx != ex) SetWindowLong(h, GWL_EXSTYLE, newEx);
            return true;
        }, IntPtr.Zero);
    }

    public static long GetForeground()
    {
        return GetForegroundWindow().ToInt64();
    }

    public static bool IsMinimized(long hwnd)
    {
        return IsIconic(new IntPtr(hwnd));
    }

    public static void Minimize(long hwnd)
    {
        ShowWindow(new IntPtr(hwnd), 7);   // SW_SHOWMINNOACTIVE
    }

    // Gives focus back to the window that was in front before (never un-minimizes anything).
    public static void RestoreForeground(long hwnd)
    {
        if (hwnd == 0) return;
        IntPtr h = new IntPtr(hwnd);
        if (!IsWindow(h) || IsIconic(h)) return;
        Activate(h);
    }

    // Makes ONE window invisible and click-through (keeps the Gemini window out of a screenshot).
    // UpdateBrave() puts it back to its real state afterwards.
    public static void HideOne(long hwnd)
    {
        IntPtr h = new IntPtr(hwnd);
        if (!IsWindow(h)) return;
        int ex = GetWindowLong(h, GWL_EXSTYLE);
        int newEx = ex | WS_EX_LAYERED | WS_EX_TRANSPARENT;
        if (newEx != ex) SetWindowLong(h, GWL_EXSTYLE, newEx);
        SetLayeredWindowAttributes(h, 0, 0, LWA_ALPHA);
    }

    public static int Apply(uint[] pids, int percent, bool pin, bool clickThrough, bool hidden)
    {
        Changed = false;
        if (pids == null || pids.Length == 0) return 0;

        bool full = (percent >= 100) && !hidden;
        if (full) { pin = false; clickThrough = false; }
        if (hidden) clickThrough = true;

        byte alpha = hidden ? (byte)0 : (byte)Math.Round(255.0 * percent / 100.0);
        int count = 0;

        EnumWindows(delegate(IntPtr h, IntPtr l)
        {
            if (!IsWindowVisible(h)) return true;

            uint pid;
            GetWindowThreadProcessId(h, out pid);
            if (Array.IndexOf(pids, pid) < 0) return true;

            StringBuilder sb = new StringBuilder(256);
            GetClassName(h, sb, 256);
            if (sb.ToString() != "Chrome_WidgetWin_1") return true;
            if (GetWindowTextLength(h) == 0) return true;

            int ex = GetWindowLong(h, GWL_EXSTYLE);
            bool layered = (ex & WS_EX_LAYERED) != 0;

            if (!(full && !layered))
            {
                int newEx = ex | WS_EX_LAYERED;
                if (clickThrough) newEx |= WS_EX_TRANSPARENT; else newEx &= ~WS_EX_TRANSPARENT;
                if (newEx != ex) SetWindowLong(h, GWL_EXSTYLE, newEx);
                SetLayeredWindowAttributes(h, 0, alpha, LWA_ALPHA);
            }

            bool isTop = (ex & WS_EX_TOPMOST) != 0;
            if (pin != isTop)
            {
                SetWindowPos(h, pin ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0,
                             SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                Changed = true;
            }

            count++;
            return true;
        }, IntPtr.Zero);

        return count;
    }
}

// ---------------------------------------------------------------------------
//  Global hotkeys
// ---------------------------------------------------------------------------

public class HotKeyListener : NativeWindow, IDisposable
{
    const int WM_HOTKEY = 0x0312;

    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);

    public event EventHandler Pressed;
    public int LastId;
    List<int> ids = new List<int>();

    public HotKeyListener()
    {
        CreateHandle(new CreateParams());
    }

    public bool Register(int id, uint mod, uint vk)
    {
        bool ok = RegisterHotKey(this.Handle, id, mod, vk);
        if (ok) ids.Add(id);
        return ok;
    }

    public void Unregister(int id)
    {
        UnregisterHotKey(this.Handle, id);
        ids.Remove(id);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY)
        {
            LastId = m.WParam.ToInt32();
            if (Pressed != null) Pressed(this, EventArgs.Empty);
        }
        base.WndProc(ref m);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public int ptX; public int ptY; }

    [DllImport("user32.dll")] static extern bool PeekMessage(out MSG msg, IntPtr hWnd, uint min, uint max, uint remove);

    // Removes hotkey presses that arrived while a slow action was running (so they do not fire afterwards).
    public int DiscardPending()
    {
        int n = 0;
        MSG msg;
        while (PeekMessage(out msg, IntPtr.Zero, (uint)WM_HOTKEY, (uint)WM_HOTKEY, 1)) n++;   // 1 = PM_REMOVE
        return n;
    }

    public void Dispose()
    {
        foreach (int id in ids) UnregisterHotKey(this.Handle, id);
        ids.Clear();
        DestroyHandle();
    }
}

// ---------------------------------------------------------------------------
//  Low-level keyboard hook (own thread): shortcuts with ANY key combination,
//  even a single key or Windows-reserved combinations. It swallows the matching
//  key so the foreground app (and Windows) never sees it.
// ---------------------------------------------------------------------------
public class KeyHook : IDisposable
{
    const int WH_KEYBOARD_LL = 13;
    const int WM_KEYDOWN = 0x0100;
    const int WM_KEYUP = 0x0101;
    const int WM_SYSKEYDOWN = 0x0104;
    const int WM_SYSKEYUP = 0x0105;
    const uint WM_QUIT = 0x0012;
    const uint LLKHF_INJECTED = 0x10;
    const uint LLKHF_LOWER_IL_INJECTED = 0x02;
    const uint KEYEVENTF_KEYUP = 0x0002;

    delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public UIntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct HMSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string lpModuleName);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] static extern int GetMessage(out HMSG msg, IntPtr hWnd, uint min, uint max);
    [DllImport("user32.dll")] static extern bool TranslateMessage(ref HMSG msg);
    [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref HMSG msg);
    [DllImport("user32.dll")] static extern bool PostThreadMessage(uint threadId, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    public volatile bool Enabled = true;        // master switch
    public volatile bool ActionBusy = false;    // a slow action (screenshot / send) is running
    public volatile int OnlyIndex = -1;         // >= 0: only this shortcut works (the tool is paused)
    public bool Installed = false;
    public Control Target;                      // used to hand work over to the UI thread
    public Action<int> Triggered;               // shortcut index (0..4)
    public Action<int, int, bool> Recorded;     // modifiers, key, cancelled

    volatile int[] mods = new int[0];
    volatile int[] keys = new int[0];
    volatile bool recording = false;
    readonly bool[] swallowed = new bool[256];
    readonly int[] swallowedAs = new int[256];
    IntPtr hook = IntPtr.Zero;
    HookProc proc;
    System.Threading.Thread thread;
    uint threadId = 0;
    readonly System.Threading.ManualResetEvent ready = new System.Threading.ManualResetEvent(false);

    public bool Start()
    {
        thread = new System.Threading.Thread(Run);
        thread.IsBackground = true;
        thread.Start();
        ready.WaitOne(3000);
        return Installed;
    }

    void Run()
    {
        threadId = GetCurrentThreadId();
        proc = new HookProc(Callback);   // keep a reference so it is not garbage collected
        hook = SetWindowsHookEx(WH_KEYBOARD_LL, proc, GetModuleHandle(null), 0);
        Installed = (hook != IntPtr.Zero);
        ready.Set();
        if (!Installed) return;

        HMSG msg;
        while (GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }
        UnhookWindowsHookEx(hook);
        hook = IntPtr.Zero;
    }

    public void Dispose()
    {
        if (threadId != 0) PostThreadMessage(threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
    }

    // shortcut table: modifiers (Alt = 1, Ctrl = 2, Shift = 4, Win = 8) and virtual-key code per shortcut
    public void SetTable(int[] m, int[] k)
    {
        mods = (int[])m.Clone();
        keys = (int[])k.Clone();
    }

    public void BeginRecord() { recording = true; }
    public void CancelRecord() { recording = false; }

    static bool IsModifier(int vk)
    {
        return vk == 0x10 || vk == 0x11 || vk == 0x12 || (vk >= 0xA0 && vk <= 0xA5) || vk == 0x5B || vk == 0x5C;
    }

    static int CurrentMask()
    {
        int m = 0;
        if (GetAsyncKeyState(0x11) < 0) m |= 2;
        if (GetAsyncKeyState(0x12) < 0) m |= 1;
        if (GetAsyncKeyState(0x10) < 0) m |= 4;
        if (GetAsyncKeyState(0x5B) < 0 || GetAsyncKeyState(0x5C) < 0) m |= 8;
        return m;
    }

    // Alt / Win released on their own open a menu (window menu / Start menu). When we swallow the key that
    // followed them, send a harmless key in between so that does not happen.
    static void MaskMenus(int mask)
    {
        if ((mask & 9) == 0) return;
        keybd_event(0xE8, 0, 0, UIntPtr.Zero);
        keybd_event(0xE8, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
    }

    static bool IsRepeatable(int idx)
    {
        return idx == 1 || idx == 2 || idx == 5 || idx == 6;   // the opacity keys may be held down
    }

    IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (nCode >= 0)
            {
                KBDLLHOOKSTRUCT k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
                // keys sent by programs (including this app's own Ctrl+V / Enter) are never touched
                if ((k.flags & (LLKHF_INJECTED | LLKHF_LOWER_IL_INJECTED)) == 0)
                {
                    if (HandleKey(k, (int)wParam)) return (IntPtr)1;
                }
            }
        }
        catch { }
        return CallNextHookEx(hook, nCode, wParam, lParam);
    }

    bool HandleKey(KBDLLHOOKSTRUCT k, int msg)
    {
        int vk = (int)(k.vkCode & 0xFF);
        bool isDown = (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN);
        bool isUp = (msg == WM_KEYUP || msg == WM_SYSKEYUP);

        if (IsModifier(vk)) return false;   // modifier keys are never swallowed

        if (isUp)
        {
            if (swallowed[vk])
            {
                swallowed[vk] = false;
                return true;
            }
            return false;
        }
        if (!isDown) return false;

        // auto-repeat of a key we swallowed on its first press
        if (swallowed[vk])
        {
            int idx = swallowedAs[vk];
            if (idx >= 0 && IsRepeatable(idx) && Enabled && !recording) Fire(idx);
            return true;
        }

        int mask = CurrentMask();

        if (recording)
        {
            recording = false;
            swallowed[vk] = true;
            swallowedAs[vk] = -2;
            MaskMenus(mask);
            if (vk == 0x1B && mask == 0) FireRecorded(0, 0, true);
            else FireRecorded(mask, vk, false);
            return true;
        }

        if (!Enabled) return false;

        int[] m = mods;
        int[] kk = keys;
        for (int i = 0; i < kk.Length; i++)
        {
            if (OnlyIndex >= 0 && i != OnlyIndex) continue;   // paused: only the pause shortcut works
            // exact match: a shortcut "C" does not fire on Ctrl+C
            if (kk[i] == vk && m[i] == mask)
            {
                swallowed[vk] = true;
                swallowedAs[vk] = i;
                MaskMenus(mask);
                if (ActionBusy && (i == 3 || i == 4)) Log.Write("Shortcut ignored: the previous action is still running");
                else Fire(i);
                return true;
            }
        }
        return false;
    }

    void Fire(int idx)
    {
        Control c = Target;
        Action<int> a = Triggered;
        if (c == null || a == null) return;
        try { c.BeginInvoke(a, new object[] { idx }); }
        catch { }
    }

    void FireRecorded(int mod, int key, bool cancelled)
    {
        Control c = Target;
        Action<int, int, bool> a = Recorded;
        if (c == null || a == null) return;
        try { c.BeginInvoke(a, new object[] { mod, key, cancelled }); }
        catch { }
    }
}

// ---------------------------------------------------------------------------
//  Minimal Chrome DevTools Protocol client: reads the text of the Gemini page
// ---------------------------------------------------------------------------
public class CdpClient : IDisposable
{
    static readonly JavaScriptSerializer json = CreateSerializer();
    ClientWebSocket ws;
    int nextId = 1;

    static JavaScriptSerializer CreateSerializer()
    {
        JavaScriptSerializer js = new JavaScriptSerializer();
        js.MaxJsonLength = int.MaxValue;
        return js;
    }

    // Lists the open pages of the browser on the debug port and returns the WebSocket address of the one whose URL contains the text
    public static string FindPageUrl(int port, string urlContains)
    {
        HttpWebRequest req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/json/list");
        req.Timeout = 3000;
        using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
        using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
        {
            object parsed = json.DeserializeObject(sr.ReadToEnd());
            System.Collections.IEnumerable list = parsed as System.Collections.IEnumerable;
            if (list == null) return null;
            foreach (object o in list)
            {
                Dictionary<string, object> d = o as Dictionary<string, object>;
                if (d == null) continue;
                string type = d.ContainsKey("type") ? Convert.ToString(d["type"]) : "";
                string url = d.ContainsKey("url") ? Convert.ToString(d["url"]) : "";
                if (type == "page" && url.IndexOf(urlContains, StringComparison.OrdinalIgnoreCase) >= 0 && d.ContainsKey("webSocketDebuggerUrl"))
                    return Convert.ToString(d["webSocketDebuggerUrl"]);
            }
        }
        return null;
    }

    public CdpClient(string webSocketUrl)
    {
        ws = new ClientWebSocket();
        if (!ws.ConnectAsync(new Uri(webSocketUrl), System.Threading.CancellationToken.None).Wait(5000))
            throw new Exception("Could not connect to the debug port of the Gemini window");
    }

    string Receive(System.Threading.CancellationToken ct)
    {
        byte[] buffer = new byte[16384];
        using (MemoryStream ms = new MemoryStream())
        {
            WebSocketReceiveResult r;
            do
            {
                System.Threading.Tasks.Task<WebSocketReceiveResult> t = ws.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                t.Wait(ct);
                r = t.Result;
                if (r.MessageType == WebSocketMessageType.Close) throw new Exception("The Gemini page closed the connection");
                ms.Write(buffer, 0, r.Count);
            }
            while (!r.EndOfMessage);
            return Encoding.UTF8.GetString(ms.ToArray());
        }
    }

    // Sends any DevTools command and returns its "result" object (null if it has none)
    public Dictionary<string, object> Call(string method, Dictionary<string, object> prms, int timeoutMs)
    {
        int id = nextId++;
        Dictionary<string, object> msg = new Dictionary<string, object>();
        msg["id"] = id;
        msg["method"] = method;
        msg["params"] = prms ?? new Dictionary<string, object>();

        byte[] data = Encoding.UTF8.GetBytes(json.Serialize(msg));
        using (System.Threading.CancellationTokenSource cts = new System.Threading.CancellationTokenSource(timeoutMs))
        {
            ws.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Text, true, cts.Token).Wait(cts.Token);
            while (true)
            {
                string reply = Receive(cts.Token);
                Dictionary<string, object> d = json.DeserializeObject(reply) as Dictionary<string, object>;
                if (d == null || !d.ContainsKey("id") || Convert.ToInt32(d["id"]) != id) continue;   // an event, not our answer
                if (d.ContainsKey("error")) throw new Exception(method + " was refused by the page");
                return d.ContainsKey("result") ? d["result"] as Dictionary<string, object> : null;
            }
        }
    }

    static Dictionary<string, object> KeyEvent(string type, int modifiers, string key, string code, int vk, string text, string[] commands)
    {
        Dictionary<string, object> k = new Dictionary<string, object>();
        k["type"] = type;
        k["modifiers"] = modifiers;
        k["key"] = key;
        k["code"] = code;
        k["windowsVirtualKeyCode"] = vk;
        k["nativeVirtualKeyCode"] = vk;
        if (text != null)
        {
            k["text"] = text;
            k["unmodifiedText"] = text;
        }
        if (commands != null) k["commands"] = commands;
        return k;
    }

    // Makes the page behave as if its window were focused, even though it is hidden / in the background
    public void EnableFocusEmulation()
    {
        Dictionary<string, object> p = new Dictionary<string, object>();
        p["enabled"] = true;
        Call("Emulation.setFocusEmulationEnabled", p, 5000);
    }

    // Ctrl+V inside the page: a real paste of whatever is on the clipboard into the focused box
    public void PressPaste()
    {
        Call("Input.dispatchKeyEvent", KeyEvent("keyDown", 2, "v", "KeyV", 86, null, new string[] { "paste" }), 5000);
        Call("Input.dispatchKeyEvent", KeyEvent("keyUp", 2, "v", "KeyV", 86, null, null), 5000);
    }

    public void PressEnter()
    {
        Call("Input.dispatchKeyEvent", KeyEvent("keyDown", 0, "Enter", "Enter", 13, "\r", null), 5000);
        Call("Input.dispatchKeyEvent", KeyEvent("keyUp", 0, "Enter", "Enter", 13, null, null), 5000);
    }

    // Runs a JavaScript expression in the page and returns its string value
    public string EvalString(string expression, int timeoutMs)
    {
        int id = nextId++;
        Dictionary<string, object> prms = new Dictionary<string, object>();
        prms["expression"] = expression;
        prms["returnByValue"] = true;
        Dictionary<string, object> msg = new Dictionary<string, object>();
        msg["id"] = id;
        msg["method"] = "Runtime.evaluate";
        msg["params"] = prms;

        byte[] data = Encoding.UTF8.GetBytes(json.Serialize(msg));
        using (System.Threading.CancellationTokenSource cts = new System.Threading.CancellationTokenSource(timeoutMs))
        {
            ws.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Text, true, cts.Token).Wait(cts.Token);
            while (true)
            {
                string reply = Receive(cts.Token);
                Dictionary<string, object> d = json.DeserializeObject(reply) as Dictionary<string, object>;
                if (d == null || !d.ContainsKey("id") || Convert.ToInt32(d["id"]) != id) continue;   // an event, not our answer

                if (d.ContainsKey("error")) throw new Exception("DevTools error");
                Dictionary<string, object> res = d.ContainsKey("result") ? d["result"] as Dictionary<string, object> : null;
                if (res == null) return "";
                if (res.ContainsKey("exceptionDetails")) throw new Exception("Script error in the Gemini page");
                Dictionary<string, object> inner = res.ContainsKey("result") ? res["result"] as Dictionary<string, object> : null;
                if (inner == null || !inner.ContainsKey("value") || inner["value"] == null) return "";
                return Convert.ToString(inner["value"]);
            }
        }
    }

    public void Dispose()
    {
        try
        {
            if (ws != null) ws.Dispose();
        }
        catch { }
        ws = null;
    }
}

// ---------------------------------------------------------------------------
//  Answer bubble: a small click-through tooltip that follows the mouse
// ---------------------------------------------------------------------------
public class AnswerBubble : Form
{
    readonly float scale;
    readonly int maxWidth;
    readonly Font font;
    readonly System.Windows.Forms.Timer follow;
    string text = "";
    DateTime hideAt = DateTime.MaxValue;
    int ticks = 0;

    public AnswerBubble(float scale, int maxWidthLogical)
    {
        this.scale = scale;
        this.maxWidth = (int)Math.Round(maxWidthLogical * scale);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        BackColor = Color.FromArgb(54, 54, 98);
        Opacity = 0.999;
        font = new Font("Segoe UI", 15f * scale, FontStyle.Regular, GraphicsUnit.Pixel);
        follow = new System.Windows.Forms.Timer();
        follow.Interval = 16;
        follow.Tick += OnFollow;
    }

    // never takes the focus away from what the user is doing
    protected override bool ShowWithoutActivation
    {
        get { return true; }
    }

    // not activatable, not in Alt+Tab, and the mouse passes straight through it
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x00000080 | 0x00000020 | 0x00080000;   // NOACTIVATE | TOOLWINDOW | TRANSPARENT | LAYERED
            return cp;
        }
    }

    static GraphicsPath RoundRectPath(RectangleF r, float radius)
    {
        float d = radius * 2f;
        if (d > r.Width) d = r.Width;
        if (d > r.Height) d = r.Height;
        GraphicsPath p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180f, 90f);
        p.AddArc(r.Right - d, r.Y, d, d, 270f, 90f);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
        p.AddArc(r.X, r.Bottom - d, d, d, 90f, 90f);
        p.CloseFigure();
        return p;
    }

    void Relayout()
    {
        int pad = (int)Math.Round(14 * scale);
        int w;
        int h;
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
        {
            SizeF sz = g.MeasureString(text, font, maxWidth - pad * 2);
            w = (int)Math.Ceiling(sz.Width) + pad * 2;
            h = (int)Math.Ceiling(sz.Height) + pad * 2;
        }
        int minW = (int)Math.Round(56 * scale);
        int minH = (int)Math.Round(36 * scale);
        ClientSize = new Size(Math.Max(w, minW), Math.Max(h, minH));
        using (GraphicsPath gp = RoundRectPath(new RectangleF(0f, 0f, Width, Height), 14f * scale))
        {
            Region = new Region(gp);
        }
    }

    void MoveToMouse()
    {
        Point p = System.Windows.Forms.Cursor.Position;
        Rectangle wa = Screen.FromPoint(p).WorkingArea;
        int x = p.X + (int)Math.Round(18 * scale);
        int y = p.Y + (int)Math.Round(22 * scale);
        if (x + Width > wa.Right) x = p.X - Width - (int)Math.Round(10 * scale);
        if (y + Height > wa.Bottom) y = p.Y - Height - (int)Math.Round(10 * scale);
        if (x < wa.Left) x = wa.Left;
        if (y < wa.Top) y = wa.Top;
        Location = new Point(x, y);
    }

    // Same opacity as the Brave windows (the slider value). Never exactly 1.0: a layered window whose
    // opacity is 1.0 would stop being drawn, because WinForms then skips setting its alpha.
    public void SetOpacityPercent(int percent)
    {
        double o = percent / 100.0;
        if (o < 0.01) o = 0.01;
        if (o > 0.999) o = 0.999;
        Opacity = o;
    }

    // shows (or updates) the bubble next to the mouse; timeoutSec = 0 keeps it until HideBubble
    public void ShowText(string t, int timeoutSec)
    {
        text = (t == null) ? "" : t;
        Relayout();
        hideAt = (timeoutSec > 0) ? DateTime.UtcNow.AddSeconds(timeoutSec) : DateTime.MaxValue;
        MoveToMouse();
        if (!Visible) Show();
        Native.Raise(Handle);
        follow.Start();
        Invalidate();
    }

    public void HideBubble()
    {
        follow.Stop();
        if (Visible) Hide();
    }

    void OnFollow(object sender, EventArgs e)
    {
        if (DateTime.UtcNow > hideAt)
        {
            HideBubble();
            return;
        }
        MoveToMouse();
        ticks++;
        if (ticks % 40 == 0) Native.Raise(Handle);   // stay above pinned windows
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using (GraphicsPath gp = RoundRectPath(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), 14f * scale))
        {
            using (SolidBrush b = new SolidBrush(Color.FromArgb(54, 54, 98))) g.FillPath(b, gp);
            using (Pen pen = new Pen(Color.FromArgb(90, 255, 255, 255), 1f)) g.DrawPath(pen, gp);
        }
        int pad = (int)Math.Round(14 * scale);
        RectangleF tr = new RectangleF(pad, pad, Width - pad * 2, Height - pad * 2);
        using (SolidBrush tb = new SolidBrush(Color.White))
        {
            g.DrawString(text, font, tb, tr);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            follow.Dispose();
            font.Dispose();
        }
        base.Dispose(disposing);
    }
}

// ---------------------------------------------------------------------------
//  Main window: a floating, always-on-top window that hosts the web interface
// ---------------------------------------------------------------------------
public class MainForm : Form
{
    const int UiW = 372;
    const int UiH = 700;

    // shortcut rows: 0 = hide/show, 1 = opacity -, 2 = opacity +, 3 = screenshot, 4 = send, 5 = scroll up, 6 = scroll down, 7 = instant answer, 8 = pause, 9 = show / hide the window, 10 = quit, 11 = focus Gemini (hotkey id = index + 1)
    static readonly string[] HkLabels = new string[] { "Hide / show Brave", "Opacity  -", "Opacity  +", "Screenshot to Gemini", "Send to Gemini", "Scroll Gemini up", "Scroll Gemini down", "Instant answer", "Pause / resume the tool", "Show / hide this window", "Quit (asks to confirm)", "Focus Gemini" };
    static readonly string[] HkKeys = new string[] { "Hide", "Down", "Up", "Shot", "Send", "ScrollUp", "ScrollDown", "Instant", "Pause", "Window", "Quit", "Focus" };   // names used in the settings file
    static readonly int[] DefMod = new int[] { 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3, 3 };
    static readonly int[] DefKey = new int[] { 0x58, 0x31, 0x32, 0x53, 0x0D, 0x26, 0x28, 0x41, 0x4B, 0x57, 0x51, 0x47 };

    readonly Settings S;

    // ---- state ----
    int percent = 100;
    bool hidden = false;
    bool busy = false;
    long appHwnd = 0;
    long[] before = new long[0];
    int launchTicks = 0;
    bool optPin = true;
    bool optClick = false;
    bool optHideFrame = true;
    bool optAutoSend = true;
    bool optShortcuts = true;   // master switch for all shortcuts
    string status = "";
    uint[] pidsCache = new uint[0];
    DateTime pidsAt = DateTime.MinValue;

    // ---- shortcuts ----
    HotKeyListener hotkeys;
    KeyHook hook;
    bool hookOk = false;
    int[] hkMod;
    int[] hkKey;
    bool[] hkOk;
    string[] hkName;
    int editIndex = -1;   // shortcut row being edited (-1 = none)

    // ---- instant answer ----
    AnswerBubble bubble;
    volatile int answerSeq = 0;   // identifies the reply the bubble is following

    // ---- running in the background ----
    const int PauseIndex = 8;
    bool paused = false;          // the tool is paused: Brave is back to normal and only the pause shortcut works
    volatile bool exiting = false;   // really quitting (the close button only hides the window)
    public const string ShowEventName = "BraveOpacity.H2O.ShowWindow";
    System.Threading.EventWaitHandle showEvent;
    bool startHidden = false;     // started with --background
    bool backgroundDone = false;
    bool centerPending = false;
    bool balloonShown = false;
    bool optStartup = false;      // start with Windows
    bool captureHid = false;
    Icon appIcon;
    NotifyIcon tray;
    ToolStripMenuItem pauseItem;
    System.Windows.Forms.Timer hideTimer;

    // ---- timers ----
    System.Windows.Forms.Timer reapplyTimer;
    System.Windows.Forms.Timer launchTimer;

    // ---- web interface ----
    WebView2 web;
    bool webReady = false;
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    float scale = 1f;

    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int cmd);

    public MainForm(Settings settings, bool background)
    {
        S = settings;
        startHidden = background;
        optStartup = IsStartupEnabled();
        optAutoSend = S.AutoSendAfterScreenshot;

        using (Graphics g0 = Graphics.FromHwnd(IntPtr.Zero))
        {
            scale = g0.DpiX / 96f;
        }
        if (scale < 1f) scale = 1f;

        Text = "Brave Opacity";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        MaximizeBox = false;
        BackColor = Color.FromArgb(11, 10, 36);
        ClientSize = new Size((int)Math.Round(UiW * scale), (int)Math.Round(UiH * scale));
        if (startHidden)
        {
            // background start: the window is shown far off-screen until the page has loaded, then hidden
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-32000, -32000);
        }

        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
        catch { }
        appIcon = Icon;

        web = new WebView2();
        web.Dock = DockStyle.Fill;
        web.DefaultBackgroundColor = Color.FromArgb(11, 10, 36);
        Controls.Add(web);

        // global shortcuts (ids: 1 = hide/show, 2 = lower opacity, 3 = raise opacity, 4 = screenshot, 5 = send)
        hkMod = new int[] { S.HideModifiers, S.DownModifiers, S.UpModifiers, S.ShotModifiers, S.SendModifiers, S.ScrollUpModifiers, S.ScrollDownModifiers, S.InstantModifiers, S.PauseModifiers, S.WindowModifiers, S.QuitModifiers, S.FocusModifiers };
        hkKey = new int[] { S.HideKey, S.DownKey, S.UpKey, S.ShotKey, S.SendKey, S.ScrollUpKey, S.ScrollDownKey, S.InstantKey, S.PauseKey, S.WindowKey, S.QuitKey, S.FocusKey };
        hkOk = new bool[HkLabels.Length];
        hkName = new string[HkLabels.Length];

        hotkeys = new HotKeyListener();
        hotkeys.Pressed += OnHotkey;
        hook = new KeyHook();
        hook.Target = this;
        hook.Triggered = OnTriggered;
        hook.Recorded = OnRecorded;
        hookOk = hook.Start();
        Log.Write("Keyboard hook installed: " + hookOk);
        RegisterAll();
        Log.Write(string.Format("Shortcuts registered: hide={0} down={1} up={2} shot={3} send={4}",
                                hkOk[0], hkOk[1], hkOk[2], hkOk[3], hkOk[4]));

        bubble = new AnswerBubble(scale, S.BubbleMaxWidth);
        bubble.SetOpacityPercent(percent);

        // re-apply every 2 seconds so newly opened Brave windows get the same settings
        reapplyTimer = new System.Windows.Forms.Timer();
        reapplyTimer.Interval = 2000;
        reapplyTimer.Tick += ReapplyTick;
        reapplyTimer.Start();

        launchTimer = new System.Windows.Forms.Timer();
        launchTimer.Interval = 300;
        launchTimer.Tick += LaunchTick;

        if (S.ShowTrayIcon) InitTray();
        StartShowListener();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (reapplyTimer != null) reapplyTimer.Dispose();
            if (launchTimer != null) launchTimer.Dispose();
            if (web != null) web.Dispose();
            if (bubble != null) bubble.Dispose();
        }
        base.Dispose(disposing);
    }

    static string HotkeyName(int mod, int key)
    {
        List<string> parts = new List<string>();
        if ((mod & 2) != 0) parts.Add("Ctrl");
        if ((mod & 1) != 0) parts.Add("Alt");
        if ((mod & 4) != 0) parts.Add("Shift");
        if ((mod & 8) != 0) parts.Add("Win");
        if (key >= 0x30 && key <= 0x39) parts.Add(((char)key).ToString());
        else if (key == 0x0D) parts.Add("Enter");
        else parts.Add(((Keys)key).ToString());
        return string.Join("+", parts.ToArray());
    }

    static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        float d = radius * 2f;
        if (d > r.Width) d = r.Width;
        if (d > r.Height) d = r.Height;
        GraphicsPath p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180f, 90f);
        p.AddArc(r.Right - d, r.Y, d, d, 270f, 90f);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
        p.AddArc(r.X, r.Bottom - d, d, d, 90f, 90f);
        p.CloseFigure();
        return p;
    }

    // -----------------------------------------------------------------------
    //  Window lifecycle
    // -----------------------------------------------------------------------
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyRoundedRegion();
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        ApplyRoundedRegion();
    }

    void ApplyRoundedRegion()
    {
        if (Width <= 0 || Height <= 0) return;
        using (GraphicsPath gp = RoundRect(new RectangleF(0f, 0f, Width, Height), 26f * scale))
        {
            Region = new Region(gp);
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        UpdateBrave();
        InitWebView();
        if (S.LaunchGeminiOnStart) StartGeminiWindow();
        if (startHidden)
        {
            hideTimer = new System.Windows.Forms.Timer();
            hideTimer.Interval = 8000;   // safety net: hide even if the page never reports that it is ready
            hideTimer.Tick += delegate
            {
                hideTimer.Stop();
                if (!backgroundDone)
                {
                    backgroundDone = true;
                    HideToTray(true);
                }
            };
            hideTimer.Start();
        }
    }

    // On close put Brave back to normal (100%, visible, not pinned, not click-through, title bar back)
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!exiting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;      // the close button only hides the window: the tool keeps running in the background
            HideToTray(false);
            return;
        }
        try
        {
            reapplyTimer.Stop();
            if (bubble != null) bubble.HideBubble();
            launchTimer.Stop();
            percent = 100;
            hidden = false;
            if (appHwnd != 0) Native.SetCropped(appHwnd, false);
            UpdateBrave();
            if (hook != null) hook.Dispose();
            hotkeys.Dispose();
            if (showEvent != null) showEvent.Set();   // lets the listener thread end
            if (tray != null)
            {
                tray.Visible = false;
                tray.Dispose();
            }
        }
        catch (Exception ex)
        {
            Log.Write("Error while closing: " + ex.Message);
        }
        base.OnFormClosing(e);
    }

    // The window is hidden (not made transparent) while the screenshot is taken
    void HideForCapture()
    {
        captureHid = Visible;                        // a window the user has hidden stays hidden
        if (captureHid) ShowWindow(Handle, 0);       // SW_HIDE
    }

    void ShowAfterCapture()
    {
        if (captureHid) ShowWindow(Handle, 8);       // SW_SHOWNA: show again without taking the focus
        captureHid = false;
    }

    // -----------------------------------------------------------------------
    //  Brave helpers
    // -----------------------------------------------------------------------
    // The list of Brave process ids is cached for 1 second (enumerating processes is slow with many of them)
    uint[] GetBravePids(bool fresh)
    {
        double age = (DateTime.UtcNow - pidsAt).TotalMilliseconds;
        if (fresh || age > 1000)
        {
            Process[] ps = Process.GetProcessesByName("brave");
            uint[] ids = new uint[ps.Length];
            for (int i = 0; i < ps.Length; i++)
            {
                ids[i] = (uint)ps[i].Id;
                ps[i].Dispose();
            }
            pidsCache = ids;
            pidsAt = DateTime.UtcNow;
        }
        return pidsCache;
    }

    string GetBravePath()
    {
        try
        {
            Process[] ps = Process.GetProcessesByName("brave");
            string found = null;
            foreach (Process p in ps)
            {
                if (found == null)
                {
                    try
                    {
                        string f = p.MainModule.FileName;
                        if (!string.IsNullOrEmpty(f)) found = f;
                    }
                    catch { }
                }
                p.Dispose();
            }
            if (found != null) return found;
        }
        catch { }

        string pf = Environment.GetEnvironmentVariable("ProgramFiles");
        string pf86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
        string local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        string rel = @"BraveSoftware\Brave-Browser\Application\brave.exe";
        string[] cands = new string[]
        {
            string.IsNullOrEmpty(pf) ? "" : Path.Combine(pf, rel),
            string.IsNullOrEmpty(pf86) ? "" : Path.Combine(pf86, rel),
            string.IsNullOrEmpty(local) ? "" : Path.Combine(local, rel)
        };
        foreach (string c in cands)
        {
            if (c.Length > 0 && File.Exists(c)) return c;
        }
        return null;
    }

    void SetBusy(bool b)
    {
        busy = b;
        if (hook != null) hook.ActionBusy = b;
    }

    void SetStatus(string text)
    {
        status = text;
        PushState();
    }

    void UpdateBrave()
    {
        if (paused)
        {
            PushState();   // while paused the tool leaves Brave alone
            return;
        }
        int n = Native.Apply(GetBravePids(false), percent, optPin, optClick, hidden);
        if (Native.Changed) Native.Raise(Handle);
        if (bubble != null) bubble.SetOpacityPercent(percent);   // the bubble follows the opacity slider too
        if (n > 0)
        {
            if (hidden) status = string.Format("Brave is hidden ({0} windows)", n);
            else status = string.Format("Brave windows affected: {0}", n);
        }
        else
        {
            status = "Brave is not running";
        }
        PushState();
    }

    // Hides / shows the title bar (and min / max / close buttons) of the Gemini window
    void UpdateFrame()
    {
        if (appHwnd == 0 || paused) return;
        int r = Native.SetCropped(appHwnd, optHideFrame);
        if (r == -1) appHwnd = 0;   // the window was closed
        else if (r == 0 && optHideFrame) status = "Could not hide the title bar (page area not found)";
    }

    // Opens Gemini in a clean Brave app window (no tabs / address bar / bookmarks)
    void StartGeminiWindow()
    {
        string path = GetBravePath();
        if (path == null)
        {
            SetStatus("brave.exe not found");
            Log.Write("brave.exe not found");
            return;
        }
        before = Native.GetWindows(GetBravePids(true));
        string args = "--app=" + S.GeminiUrl;
        if (S.UseDedicatedProfile)
        {
            // own profile (sign in to Gemini there once) + a debug port so the answer can be read for "Instant answer"
            string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"BraveOpacity\GeminiProfile");
            args += " --user-data-dir=\"" + profile + "\" --remote-debugging-port=" + S.GeminiDebugPort + " --no-first-run --no-default-browser-check";
        }
        if (!string.IsNullOrEmpty(S.GeminiWindowSize)) args += " --window-size=" + S.GeminiWindowSize;
        Log.Write("Launching: " + path + " " + args);
        try
        {
            ProcessStartInfo psi = new ProcessStartInfo(path, args);
            psi.UseShellExecute = false;
            Process.Start(psi);
        }
        catch (Exception ex)
        {
            SetStatus("Could not start Brave");
            Log.Write("Could not start Brave: " + ex.Message);
            return;
        }
        launchTicks = 0;
        SetStatus("Opening Gemini...");
        launchTimer.Start();
    }

    // Waits for the Gemini window we launched to appear, then hides its title bar
    void LaunchTick(object sender, EventArgs e)
    {
        launchTicks++;
        long[] cur = Native.GetWindows(GetBravePids(true));
        foreach (long w in cur)
        {
            if (Array.IndexOf(before, w) < 0)
            {
                appHwnd = w;
                launchTimer.Stop();
                Log.Write(string.Format("Gemini app window detected: {0} title '{1}'", w, Native.GetTitle(w)));
                UpdateBrave();
                UpdateFrame();
                PushState();
                return;
            }
        }
        if (launchTicks > 60)
        {
            launchTimer.Stop();
            Log.Write("Gemini window was not detected after launch");
            SetStatus("Gemini window was not detected");
        }
    }

    void ReapplyTick(object sender, EventArgs e)
    {
        if (busy || paused) return;
        if (percent < 100 || hidden) UpdateBrave();
        UpdateFrame();
    }

    void ToggleHidden()
    {
        hidden = !hidden;
        UpdateBrave();
        PushState();
    }

    void SetPercent(int v)
    {
        if (v < 1) v = 1;
        if (v > 100) v = 100;
        if (v == percent) return;
        percent = v;
        UpdateBrave();
        PushState();
    }

    void MoveOpacity(int delta)
    {
        SetPercent(percent + delta);
    }

    // -----------------------------------------------------------------------
    //  Hotkeys
    // -----------------------------------------------------------------------
    // shortcut index: 0 = hide/show, 1 = opacity -, 2 = opacity +, 3 = screenshot, 4 = send
    void OnTriggered(int idx)
    {
        try
        {
            if (idx == 0 || idx == 3 || idx == 4 || idx == 7 || idx == 8 || idx == 9 || idx == 10 || idx == 11) Log.Write("Shortcut: " + HkLabels[idx]);
            switch (idx)
            {
                case 0: ToggleHidden(); break;
                case 1: MoveOpacity(-S.HotkeyStep); break;
                case 2: MoveOpacity(S.HotkeyStep); break;
                case 3: DoScreenshot(); break;
                case 4: DoSend(); break;
                case 5: DoScroll(true); break;
                case 6: DoScroll(false); break;
                case 7: DoInstant(); break;
                case 8: TogglePause(); break;
                case 9: ToggleWindow(); break;
                case 10: ExitApp(); break;
                case 11: DoFocusGemini(); break;
            }
        }
        catch (Exception ex)
        {
            Log.Write("ERROR in hotkey handler: " + ex.Message);
            SetStatus("Error: " + ex.Message);
        }
    }

    // fallback path (normal Windows hotkeys, used only if the keyboard hook could not be installed)
    void OnHotkey(object sender, EventArgs e)
    {
        int idx = hotkeys.LastId - 1;
        OnTriggered(idx);
        if (idx == 3 || idx == 4) DropQueued();
    }

    // result of recording a new shortcut with the keyboard hook
    void OnRecorded(int mod, int key, bool cancelled)
    {
        if (editIndex < 0) return;
        if (cancelled) CancelEdit();
        else CompleteEdit(mod, key);
    }

    // Shortcut "Instant answer": shows Gemini's latest reply in the bubble next to the mouse.
    // It asks nothing and takes no screenshot (send the screen first with the screenshot shortcut).
    // While Gemini is still writing, the bubble keeps updating. Press it again to close the bubble.
    void DoInstant()
    {
        if (bubble.Visible)
        {
            answerSeq++;   // stop following the reply
            bubble.HideBubble();
            SetStatus("Instant answer closed");
            return;
        }
        if (!S.UseDedicatedProfile)
        {
            bubble.ShowText("Instant answer needs UseDedicatedProfile=true in BraveOpacity.config.txt.", 8);
            return;
        }
        int seq = ++answerSeq;
        bubble.ShowText("...", S.InstantTimeoutSec + 10);
        SetStatus("Instant answer: reading Gemini's reply...");
        StartReplyWatcher(seq);
    }

    void StartReplyWatcher(int seq)
    {
        int port = S.GeminiDebugPort;
        int timeoutMs = S.InstantTimeoutSec * 1000;
        string script = BuildReplyScript(S.ReplySelectors);
        System.Threading.ThreadPool.QueueUserWorkItem(delegate(object state)
        {
            try
            {
                WatchReply(port, script, timeoutMs, seq);
            }
            catch (Exception ex)
            {
                PostReply(seq, null, ex.Message, true);
            }
        });
    }

    void PostReply(int seq, string text, string error, bool final)
    {
        try
        {
            BeginInvoke(new MethodInvoker(delegate() { OnReply(seq, text, error, final); }));
        }
        catch { }
    }

    void OnReply(int seq, string text, string error, bool final)
    {
        if (seq != answerSeq) return;   // closed or replaced in the meantime
        if (error != null)
        {
            Log.Write("Instant answer error: " + error);
            string shown = error;
            if (error.IndexOf("debug port", StringComparison.OrdinalIgnoreCase) >= 0 || error.IndexOf("Gemini page", StringComparison.OrdinalIgnoreCase) >= 0)
                shown = "Instant answer needs the Gemini window opened by this app, signed in to Gemini.";
            bubble.ShowText(shown, 10);
            SetStatus("Instant answer failed");
            return;
        }
        bubble.ShowText(text, S.BubbleTimeoutSec);
        if (final) SetStatus("Instant answer ready");
    }

    // JavaScript that returns the text of Gemini's latest reply: the last element matching the selectors,
    // or, failing that, whatever follows the last "Gemini said" label on the page.
    static string BuildReplyScript(string selectorList)
    {
        List<string> sels = new List<string>();
        foreach (string part in (selectorList ?? "").Split(','))
        {
            string t = part.Trim();
            if (t.Length > 0) sels.Add(t);
        }
        JavaScriptSerializer js = new JavaScriptSerializer();
        string arr = js.Serialize(sels.ToArray());
        return "(function(){var sels=" + arr + ";" +
               "function tx(e){return (e&&e.innerText?e.innerText:'').trim();}" +
               "for(var i=0;i<sels.length;i++){var list;try{list=document.querySelectorAll(sels[i]);}catch(e){continue;}" +
               "for(var j=list.length-1;j>=0;j--){var t=tx(list[j]);if(t)return t;}}" +
               "var all=document.body?document.body.innerText:'';var k=all.lastIndexOf('Gemini said');" +
               "if(k>=0)return all.substring(k+11).trim();return '';})()";
    }

    // Keeps the reply text and drops the buttons / disclaimers that surround it on the page
    static string CleanAnswer(string tail)
    {
        if (tail == null) return "";
        string[] junkContains = new string[] { "Gemini can make mistakes", "double-check", "Show thinking", "Hide thinking", "Gemini said", "Ask Gemini", "Enter a prompt" };
        string[] junkExact = new string[] { "Copy", "Share", "Edit", "Listen", "Good response", "Bad response", "Redo", "More options", "Show drafts", "Modify response", "Sources", "Thinking", "Gemini" };
        List<string> keep = new List<string>();
        foreach (string raw in tail.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;
            bool junk = false;
            foreach (string j in junkContains)
            {
                if (line.IndexOf(j, StringComparison.OrdinalIgnoreCase) >= 0) { junk = true; break; }
            }
            if (!junk)
            {
                foreach (string j in junkExact)
                {
                    if (string.Equals(line, j, StringComparison.OrdinalIgnoreCase)) { junk = true; break; }
                }
            }
            if (!junk) keep.Add(line);
        }
        string result = string.Join("\n", keep.ToArray()).Trim();
        if (result.Length > 1500) result = result.Substring(0, 1500) + "...";
        return result;
    }

    // Reads the reply from the Gemini page (through the debug port) and updates the bubble until it stops changing
    void WatchReply(int port, string script, int timeoutMs, int seq)
    {
        DateTime started = DateTime.UtcNow;
        DateTime end = started.AddMilliseconds(timeoutMs);
        string last = null;
        DateTime stableSince = started;
        CdpClient cdp = null;
        try
        {
            while (DateTime.UtcNow < end && seq == answerSeq)
            {
                if (cdp == null)
                {
                    string wsUrl = CdpClient.FindPageUrl(port, "gemini.google.com");
                    if (wsUrl == null) throw new Exception("The Gemini page was not found on the debug port " + port);
                    cdp = new CdpClient(wsUrl);
                }

                string cleaned = CleanAnswer(cdp.EvalString(script, 8000));
                if (cleaned.Length > 0)
                {
                    if (cleaned != last)
                    {
                        last = cleaned;
                        stableSince = DateTime.UtcNow;
                        PostReply(seq, cleaned, null, false);
                    }
                    else if ((DateTime.UtcNow - stableSince).TotalMilliseconds >= 2500)
                    {
                        PostReply(seq, cleaned, null, true);
                        return;
                    }
                }
                else if ((DateTime.UtcNow - started).TotalSeconds > 15)
                {
                    throw new Exception("No reply was found on the Gemini page. Send something to Gemini first.");
                }
                System.Threading.Thread.Sleep(700);
            }
        }
        finally
        {
            if (cdp != null) cdp.Dispose();
        }
    }

    // -----------------------------------------------------------------------
    //  Background running: tray icon, pause, start with Windows
    // -----------------------------------------------------------------------
    // The app runs elevated (see app.manifest), and an elevated app placed in the Registry Run key does not
    // auto-elevate silently at logon - Windows either blocks it or prompts every time. A Scheduled Task with
    // "Run with highest privileges" starts it elevated at logon without a prompt (the task itself was created
    // with an administrator's consent, which is the one-time approval Task Scheduler then trusts).
    const string TaskName = "BraveOpacity.H2O.Startup";

    static int RunSchtasks(string args, int timeoutMs)
    {
        try
        {
            ProcessStartInfo psi = new ProcessStartInfo("schtasks.exe", args);
            psi.UseShellExecute = false;
            psi.CreateNoWindow = true;
            psi.RedirectStandardOutput = true;
            psi.RedirectStandardError = true;
            using (Process p = Process.Start(psi))
            {
                p.WaitForExit(timeoutMs);
                return p.ExitCode;
            }
        }
        catch (Exception ex)
        {
            Log.Write("schtasks.exe could not be run: " + ex.Message);
            return -1;
        }
    }

    static bool IsStartupEnabled()
    {
        return RunSchtasks("/Query /TN \"" + TaskName + "\"", 4000) == 0;
    }

    static void SetStartup(bool on)
    {
        int code;
        if (on)
        {
            string exe = Application.ExecutablePath;
            string tr = "\"" + exe + "\" --background";
            code = RunSchtasks("/Create /TN \"" + TaskName + "\" /TR \"" + tr + "\" /SC ONLOGON /RL HIGHEST /F", 6000);
        }
        else
        {
            code = RunSchtasks("/Delete /TN \"" + TaskName + "\" /F", 6000);
        }
        if (code != 0) Log.Write("Start-with-Windows setting failed (schtasks exit code " + code + ")");
    }

    void InitTray()
    {
        ContextMenuStrip menu = new ContextMenuStrip();

        ToolStripMenuItem open = new ToolStripMenuItem("Open");
        open.Click += delegate { ShowFromTray(); };
        pauseItem = new ToolStripMenuItem("Pause");
        pauseItem.Click += delegate { TogglePause(); };
        ToolStripMenuItem exit = new ToolStripMenuItem("Exit");
        exit.Click += delegate { ExitApp(); };

        menu.Items.Add(open);
        menu.Items.Add(pauseItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exit);

        tray = new NotifyIcon();
        tray.Icon = (appIcon != null) ? appIcon : SystemIcons.Application;
        tray.Text = "Brave Opacity";
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += delegate { ShowFromTray(); };
        tray.Visible = true;
    }

    void UpdateTray()
    {
        if (tray == null) return;
        tray.Text = paused ? "Brave Opacity (paused)" : "Brave Opacity";
        if (pauseItem != null) pauseItem.Text = paused ? "Resume" : "Pause";
    }

    // The window goes away but the process keeps running (it then shows up under "Background processes" in Task Manager)
    void HideToTray(bool quiet)
    {
        if (hideTimer != null) hideTimer.Stop();
        if (startHidden) centerPending = true;   // after an off-screen start the window must be centred when it is shown
        Hide();
        if (!quiet && !balloonShown)
        {
            balloonShown = true;
            string how = "Start BraveOpacity.exe again or press " + hkName[9] + " to open it.";
            if (tray != null) tray.ShowBalloonTip(2500, "Brave Opacity", "Still running in the background. " + how, ToolTipIcon.Info);
            else if (bubble != null) bubble.ShowText("Brave Opacity is still running in the background. " + how, 5);
        }
    }

    // Brings the Gemini window to the front so the user can type in it themselves (unhides it first if needed)
    void DoFocusGemini()
    {
        long h = Native.FindGemini(GetBravePids(false), S.GeminiTitleMatch, appHwnd, S.UseAnyBraveWindowIfNoGemini);
        if (h == 0)
        {
            SetStatus("Gemini window not found");
            return;
        }
        if (hidden)
        {
            hidden = false;
            UpdateBrave();
        }
        int front = Native.ActivateWindow(h, GetBravePids(false));
        Log.Write("Focus Gemini: activate result " + front);
        SetStatus(front != 0 ? "Gemini focused" : "Could not bring Gemini to the front");
    }

    void ToggleWindow()
    {
        if (Visible) HideToTray(true);
        else ShowFromTray();
    }

    // A second start of BraveOpacity.exe does not open another copy: it signals this one to show its window
    void StartShowListener()
    {
        try
        {
            showEvent = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, ShowEventName);
            System.Threading.Thread listener = new System.Threading.Thread(delegate()
            {
                while (true)
                {
                    showEvent.WaitOne();
                    if (exiting) break;
                    try { BeginInvoke(new MethodInvoker(ShowFromTray)); }
                    catch { }
                }
            });
            listener.IsBackground = true;
            listener.Start();
        }
        catch (Exception ex)
        {
            Log.Write("Show listener failed: " + ex.Message);
        }
    }

    void ShowFromTray()
    {
        if (centerPending)
        {
            centerPending = false;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (wa.Height - Height) / 2);
        }
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        Native.Raise(Handle);
        PushState();
    }

    // A shortcut press is deliberate, but can still be a slip - so Quit always asks to confirm.
    // The window is shown first so the confirmation is not hidden behind other apps.
    bool confirmingExit = false;
    void ExitApp()
    {
        if (confirmingExit) return;
        confirmingExit = true;
        try
        {
            ShowFromTray();
            DialogResult r = MessageBox.Show(this, "Quit Brave Opacity? Brave will go back to normal.",
                "Brave Opacity", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (r == DialogResult.Yes)
            {
                exiting = true;
                Close();
            }
        }
        finally
        {
            confirmingExit = false;
        }
    }

    // Pause: Brave goes back to normal (fully visible, not pinned, not click-through, title bar back) and every
    // shortcut except the pause one stops working. Resume puts everything back the way it was.
    void TogglePause()
    {
        paused = !paused;
        if (paused)
        {
            answerSeq++;
            if (bubble != null) bubble.HideBubble();
            Native.Apply(GetBravePids(true), 100, false, false, false);
            if (appHwnd != 0) Native.SetCropped(appHwnd, false);
            SetStatus("Paused - press " + hkName[PauseIndex] + " to resume");
        }
        else
        {
            UpdateBrave();
            UpdateFrame();
            SetStatus("Resumed");
        }
        RegisterAll();   // while paused only the pause shortcut is active
        UpdateTray();
        PushState();
    }

    // JavaScript that puts the cursor in Gemini's prompt box; returns 'ok' or 'none'
    static string BuildFocusScript(string selectorList)
    {
        List<string> sels = new List<string>();
        foreach (string part in (selectorList ?? "").Split(','))
        {
            string t = part.Trim();
            if (t.Length > 0) sels.Add(t);
        }
        JavaScriptSerializer js = new JavaScriptSerializer();
        string arr = js.Serialize(sels.ToArray());
        return "(function(){var sels=" + arr + ";for(var i=0;i<sels.length;i++){var e;try{e=document.querySelector(sels[i]);}catch(x){continue;}" +
               "if(e){e.focus();if(document.activeElement===e||e.contains(document.activeElement))return 'ok';}}return 'none';})()";
    }

    // Is the debug port the right way to reach Gemini right now?
    bool UseDebugPortSend(bool stealthNow)
    {
        if (!S.UseDedicatedProfile) return false;
        if (S.SendMethod == "keyboard") return false;
        if (S.SendMethod == "cdp") return true;
        return stealthNow || percent < 100;   // auto: when the window is hidden or faded
    }

    // Pastes the clipboard (and / or presses Enter) inside the Gemini page through the debug port:
    // no window activation, no mouse click, nothing depends on the window being visible.
    bool TrySendViaDebugPort(bool paste, bool enter, out string why)
    {
        why = "";
        CdpClient cdp = null;
        try
        {
            string wsUrl = CdpClient.FindPageUrl(S.GeminiDebugPort, "gemini.google.com");
            if (wsUrl == null)
            {
                why = "the Gemini page was not found on the debug port " + S.GeminiDebugPort;
                return false;
            }
            cdp = new CdpClient(wsUrl);
            cdp.EnableFocusEmulation();
            string focused = cdp.EvalString(BuildFocusScript(S.PromptSelectors), 5000);
            if (focused != "ok")
            {
                why = "the prompt box was not found on the Gemini page";
                return false;
            }
            System.Threading.Thread.Sleep(80);
            if (paste)
            {
                cdp.PressPaste();
                if (enter) System.Threading.Thread.Sleep(S.AutoSendDelayMs);   // the image attaches
            }
            if (enter)
            {
                cdp.PressEnter();
                System.Threading.Thread.Sleep(150);
            }
            return true;
        }
        catch (Exception ex)
        {
            why = ex.Message;
            return false;
        }
        finally
        {
            if (cdp != null) cdp.Dispose();
        }
    }

    // Scrolls the Gemini page up or down without bringing the window forward (so it also works while hidden)
    void DoScroll(bool up)
    {
        long h = Native.FindGemini(GetBravePids(false), S.GeminiTitleMatch, appHwnd, S.UseAnyBraveWindowIfNoGemini);
        if (h == 0)
        {
            SetStatus("Gemini window not found");
            return;
        }
        int n = S.ScrollNotches;
        if (n < 1) n = 1;
        if (!Native.ScrollPage(h, up ? n : -n))
        {
            Log.Write("Scroll: the Gemini page could not be found");
            SetStatus("Could not scroll the Gemini window");
        }
    }

    // presses that arrived while a slow action was running are dropped, so they do not fire afterwards
    void DropQueued()
    {
        int n = hotkeys.DiscardPending();
        if (n > 0) Log.Write("Discarded " + n + " queued hotkey presses");
    }

    // -----------------------------------------------------------------------
    //  Screenshot -> Gemini
    // -----------------------------------------------------------------------
    long FindGeminiWindow()
    {
        long h = Native.FindGemini(GetBravePids(false), S.GeminiTitleMatch, appHwnd, S.UseAnyBraveWindowIfNoGemini);
        if (h != 0) Log.Write(string.Format("Gemini window handle {0}, title '{1}'", h, Native.GetTitle(h)));
        else Log.Write("No Brave window found");
        return h;
    }

    // After working with a hidden Gemini window: re-minimize it if needed, restore the hidden state
    // and give focus back to the window the user was working in
    void RestoreAfterStealth(long h, long prevFg, bool wasMinimized, bool tempGhost, bool wasHidden)
    {
        try
        {
            System.Threading.Thread.Sleep(150);
            if (wasMinimized) Native.Minimize(h);
            if (tempGhost)
            {
                string keep = status;
                hidden = wasHidden;
                UpdateBrave();
                status = keep;
            }
            if (prevFg != 0 && prevFg != h) Native.RestoreForeground(prevFg);
            Log.Write("Gemini kept hidden; focus returned to the previous window");
        }
        catch (Exception ex)
        {
            Log.Write("Error while restoring after hidden mode: " + ex.Message);
        }
    }

    // Takes a screenshot, copies it to the clipboard, pastes it into the Gemini window (and sends it if auto-send is on)
    void DoScreenshot()
    {
        if (busy) { Log.Write("Screenshot ignored (busy)"); return; }
        SetBusy(true);
        Log.Write("Screenshot requested");
        Bitmap bmp = null;
        bool wasHidden = hidden;
        long prevFg = Native.GetForeground();   // the window the user was working in
        long h = 0;
        bool stealth = false;                   // Gemini is hidden (invisible or minimized): work in the background
        bool wasMinimized = false;
        bool tempGhost = false;
        try
        {
            Native.WaitModifiersReleased(1000);
            if (bubble != null && bubble.Visible)
            {
                answerSeq++;   // stop following the reply
                bubble.HideBubble();   // the bubble must not be in the screenshot
            }

            // Hide the Gemini window and this window for a moment so they are not part of the screenshot.
            // Other Brave windows stay as they are: what you are looking at is what gets captured.
            long geminiNow = Native.FindGemini(GetBravePids(false), S.GeminiTitleMatch, appHwnd, false);
            bool hideForShot = S.ExcludeBraveFromScreenshot && !wasHidden && geminiNow != 0;
            try
            {
                if (hideForShot) Native.HideOne(geminiNow);
                HideForCapture();
                System.Threading.Thread.Sleep(S.CaptureSettleMs);

                Rectangle b = Screen.FromPoint(System.Windows.Forms.Cursor.Position).Bounds;
                bmp = new Bitmap(b.Width, b.Height);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(b.X, b.Y, 0, 0, b.Size);
                }
                Log.Write(string.Format("Captured screen {0}x{1}", b.Width, b.Height));
            }
            finally
            {
                ShowAfterCapture();
                if (hideForShot) UpdateBrave();   // puts the Gemini window back to its real state
            }

            // Copy to clipboard (retry a few times in case another app holds it)
            bool copied = false;
            for (int i = 0; i < 5 && !copied; i++)
            {
                try
                {
                    Clipboard.SetImage(bmp);
                    copied = true;
                }
                catch (Exception ex)
                {
                    Log.Write("Clipboard attempt " + (i + 1) + " failed: " + ex.Message);
                    System.Threading.Thread.Sleep(100);
                }
            }
            if (!copied)
            {
                SetStatus("Could not copy the screenshot (clipboard busy)");
                return;
            }
            Log.Write("Screenshot copied to clipboard");

            // Find the Gemini window
            h = FindGeminiWindow();
            if (h == 0)
            {
                SetStatus("Screenshot copied - no Brave window found (paste with Ctrl+V)");
                return;
            }

            // If Gemini is hidden (invisible or minimized) do everything in the background
            wasMinimized = Native.IsMinimized(h);
            stealth = hidden || wasMinimized;

            // Through the debug port: no activation, no click, works while Gemini is hidden or faded
            if (UseDebugPortSend(stealth))
            {
                string why;
                if (TrySendViaDebugPort(true, optAutoSend, out why))
                {
                    Log.Write("Screenshot pasted through the debug port (send=" + optAutoSend + ")");
                    SetStatus(optAutoSend ? "Screenshot sent to Gemini" : "Screenshot pasted into Gemini (not sent)");
                    stealth = false;   // nothing was touched, so there is nothing to restore
                    return;
                }
                Log.Write("Debug-port send failed (" + why + "), using the keyboard instead");
            }

            if (wasMinimized && !hidden)
            {
                hidden = true;          // keep it invisible while it is restored for a moment
                tempGhost = true;
                UpdateBrave();
            }
            if (stealth) Log.Write("Gemini is hidden: working in the background (minimized=" + wasMinimized + ")");

            // Bring it to the front
            int front = Native.ActivateWindow(h, GetBravePids(false));
            Log.Write("Activate result: " + front + " (2 = ok, 1 = other Brave window, 0 = failed)");
            if (front == 0)
            {
                SetStatus("Screenshot copied - could not bring Gemini to front (paste with Ctrl+V)");
                return;
            }

            // In a narrow window Gemini does not focus the prompt box by itself: click it first
            bool clicked = false;
            if (S.ClickPromptWhenNarrow)
            {
                int wCss = Native.PageWidthCss(h);
                Native.SetClickable(GetBravePids(false));   // a fully transparent window would let the click pass through
                int res = Native.ClickPromptIfNarrow(h, S.NarrowWidthCss, S.PromptFromBottomCss, Left, Top, Right, Bottom);
                Log.Write("Page width ~" + wCss + " css px, prompt click result: " + res + " (1 = clicked, 0 = wide window, -1 = failed)");
                UpdateBrave();          // restores click-through / hidden state
                if (res == 1)
                {
                    clicked = true;
                    System.Threading.Thread.Sleep(100);
                    // make sure the click did not leave another window in front
                    int front3 = Native.ActivateWindow(h, GetBravePids(false));
                    Log.Write("Activate after prompt click: " + front3);
                    if (front3 == 0)
                    {
                        SetStatus("Screenshot copied - could not return to Gemini (paste with Ctrl+V)");
                        return;
                    }
                }
            }

            // after a prompt click the window is already awake; otherwise give it a moment
            int delay = S.PasteDelayMs;
            if (clicked) delay = 100;
            else if (stealth) delay += 150;
            System.Threading.Thread.Sleep(delay);
            Native.PressCtrlV();
            Log.Write("Ctrl+V sent");

            if (optAutoSend)
            {
                SetStatus("Screenshot pasted - sending...");
                System.Threading.Thread.Sleep(S.AutoSendDelayMs);
                // make sure Gemini is still in front before pressing Enter
                int front2 = Native.ActivateWindow(h, GetBravePids(false));
                Log.Write("Activate before auto-send: " + front2);
                if (front2 == 0)
                {
                    SetStatus("Pasted, but could not bring Gemini to front to send");
                    return;
                }
                Native.PressEnter();
                Log.Write("Enter sent (auto-send)");
                SetStatus("Screenshot sent to Gemini");
            }
            else
            {
                SetStatus("Screenshot pasted into Gemini (not sent)");
            }
        }
        catch (Exception ex)
        {
            Log.Write("ERROR in screenshot: " + ex.Message);
            SetStatus("Error: " + ex.Message);
        }
        finally
        {
            if (bmp != null) bmp.Dispose();
            if (stealth && h != 0) RestoreAfterStealth(h, prevFg, wasMinimized, tempGhost, wasHidden);
            SetBusy(false);
        }
    }

    // Focuses the Gemini window and presses Enter to send
    void DoSend()
    {
        if (busy) return;
        SetBusy(true);
        Log.Write("Send requested");
        bool wasHidden = hidden;
        long prevFg = Native.GetForeground();
        long h = 0;
        bool stealth = false;
        bool wasMinimized = false;
        bool tempGhost = false;
        try
        {
            Native.WaitModifiersReleased(1000);
            h = FindGeminiWindow();
            if (h == 0)
            {
                SetStatus("Gemini window not found");
                return;
            }

            wasMinimized = Native.IsMinimized(h);
            stealth = hidden || wasMinimized;

            if (UseDebugPortSend(stealth))
            {
                string why;
                if (TrySendViaDebugPort(false, true, out why))
                {
                    Log.Write("Enter sent through the debug port");
                    SetStatus("Sent to Gemini");
                    stealth = false;
                    return;
                }
                Log.Write("Debug-port send failed (" + why + "), using the keyboard instead");
            }

            if (wasMinimized && !hidden)
            {
                hidden = true;
                tempGhost = true;
                UpdateBrave();
            }
            if (stealth) Log.Write("Gemini is hidden: working in the background (minimized=" + wasMinimized + ")");

            int front = Native.ActivateWindow(h, GetBravePids(false));
            Log.Write("Activate result: " + front);
            if (front == 0)
            {
                SetStatus("Could not bring Gemini to front");
                return;
            }
            int delay = 150;
            if (stealth) delay += 150;
            System.Threading.Thread.Sleep(delay);
            Native.PressEnter();
            Log.Write("Enter sent");
            SetStatus("Sent to Gemini");
        }
        catch (Exception ex)
        {
            Log.Write("ERROR in send: " + ex.Message);
            SetStatus("Error: " + ex.Message);
        }
        finally
        {
            if (stealth && h != 0) RestoreAfterStealth(h, prevFg, wasMinimized, tempGhost, wasHidden);
            SetBusy(false);
        }
    }

    // -----------------------------------------------------------------------
    //  Editing the shortcuts
    // -----------------------------------------------------------------------
    static uint RegFlags(int idx, int mod)
    {
        // 0x4000 = ignore key auto-repeat (not used for the opacity keys, so they can be held down)
        int flags = mod;
        if (idx != 1 && idx != 2 && idx != 5 && idx != 6) flags |= 0x4000;
        return (uint)flags;
    }

    void RegisterAll()
    {
        if (hookOk)
        {
            // the keyboard hook handles every shortcut (any key combination, even a single key)
            UnregisterAll();
            hook.SetTable(hkMod, hkKey);
            hook.Enabled = optShortcuts;
            hook.OnlyIndex = paused ? PauseIndex : -1;
            for (int i = 0; i < HkLabels.Length; i++)
            {
                hkName[i] = HotkeyName(hkMod[i], hkKey[i]);
                hkOk[i] = true;
            }
            return;
        }

        // fallback: normal Windows hotkeys
        for (int i = 0; i < HkLabels.Length; i++)
        {
            hotkeys.Unregister(i + 1);
            hkName[i] = HotkeyName(hkMod[i], hkKey[i]);
            bool want = optShortcuts && (!paused || i == PauseIndex);
            hkOk[i] = want ? hotkeys.Register(i + 1, RegFlags(i, hkMod[i]), (uint)hkKey[i]) : true;
        }
    }

    void UnregisterAll()
    {
        for (int i = 0; i < HkLabels.Length; i++) hotkeys.Unregister(i + 1);
    }

    void ApplyShortcutsEnabled()
    {
        if (editIndex >= 0) CancelEdit();
        RegisterAll();
        SetStatus(optShortcuts ? "Shortcuts enabled" : "Shortcuts disabled");
    }

    void BeginEdit(int idx)
    {
        editIndex = idx;
        if (hookOk) hook.BeginRecord();   // the hook captures the next key, whatever it is
        else UnregisterAll();             // so pressing the new combination does not trigger an existing shortcut
        Activate();
        SetStatus("Press the new shortcut  (Esc = cancel)");
    }

    void CancelEdit()
    {
        if (editIndex < 0) return;
        editIndex = -1;
        if (hookOk) hook.CancelRecord();
        RegisterAll();
        SetStatus("Cancelled");
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if (editIndex >= 0)
        {
            editIndex = -1;
            if (hookOk) hook.CancelRecord();
            RegisterAll();
        }
    }

    void CompleteEdit(int mod, int key)
    {
        int idx = editIndex;
        editIndex = -1;
        if (idx < 0) { RegisterAll(); return; }

        for (int j = 0; j < HkLabels.Length; j++)
        {
            if (j != idx && hkMod[j] == mod && hkKey[j] == key)
            {
                RegisterAll();
                SetStatus("Already used by: " + HkLabels[j]);
                return;
            }
        }

        int oldMod = hkMod[idx];
        int oldKey = hkKey[idx];
        hkMod[idx] = mod;
        hkKey[idx] = key;
        RegisterAll();
        if (!hkOk[idx])
        {
            // another app owns that combination: go back to the old one
            hkMod[idx] = oldMod;
            hkKey[idx] = oldKey;
            RegisterAll();
            SetStatus(HotkeyName(mod, key) + " is used by another app");
            return;
        }

        Dictionary<string, string> vals = new Dictionary<string, string>();
        vals[HkKeys[idx] + "Modifiers"] = mod.ToString();
        vals[HkKeys[idx] + "Key"] = "0x" + key.ToString("X2");
        Settings.SaveValues(vals);
        Log.Write("Shortcut changed: " + HkLabels[idx] + " = " + hkName[idx]);
        bool lone = (mod == 0 && !(key >= (int)Keys.F1 && key <= (int)Keys.F24));
        SetStatus("Saved: " + hkName[idx] + (lone ? "  (key is now reserved)" : ""));
    }

    void ResetShortcuts()
    {
        editIndex = -1;
        Dictionary<string, string> vals = new Dictionary<string, string>();
        for (int i = 0; i < HkLabels.Length; i++)
        {
            hkMod[i] = DefMod[i];
            hkKey[i] = DefKey[i];
            vals[HkKeys[i] + "Modifiers"] = hkMod[i].ToString();
            vals[HkKeys[i] + "Key"] = "0x" + hkKey[i].ToString("X2");
        }
        RegisterAll();
        Settings.SaveValues(vals);
        SetStatus("Shortcuts reset to defaults");
    }

    // -----------------------------------------------------------------------
    //  Web interface (WebView2 + the Liquid Glass UI React page in the "ui" folder)
    // -----------------------------------------------------------------------
    async void InitWebView()
    {
        try
        {
            string userData = Path.Combine(Path.GetTempPath(), "BraveOpacity.WebView2");
            CoreWebView2Environment env = await CoreWebView2Environment.CreateAsync(null, userData, null);
            await web.EnsureCoreWebView2Async(env);

            CoreWebView2Settings st = web.CoreWebView2.Settings;
            st.AreDefaultContextMenusEnabled = false;
            st.IsStatusBarEnabled = false;
            st.IsZoomControlEnabled = false;

            string uiFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui");
            if (!File.Exists(Path.Combine(uiFolder, "index.html")))
                throw new FileNotFoundException("The interface files were not found: " + uiFolder);

            web.CoreWebView2.SetVirtualHostNameToFolderMapping("brave-opacity.local", uiFolder, CoreWebView2HostResourceAccessKind.Allow);
            web.CoreWebView2.WebMessageReceived += OnWebMessage;
            web.CoreWebView2.Navigate("https://brave-opacity.local/index.html");
            Log.Write("Web interface started");
        }
        catch (Exception ex)
        {
            Log.Write("WebView2 error: " + ex.Message);
            MessageBox.Show(
                "The interface could not be started.\n\n" + ex.Message +
                "\n\nIf the WebView2 Runtime is missing, install it from\nhttps://go.microsoft.com/fwlink/p/?LinkId=2124703\nand start the app again.",
                "Brave Opacity", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }

    // Sends the whole state to the page (called after every change)
    void PushState()
    {
        if (!webReady || web == null || web.CoreWebView2 == null) return;
        try
        {
            List<object> list = new List<object>();
            for (int i = 0; i < HkLabels.Length; i++)
            {
                list.Add(new { label = HkLabels[i], name = hkName[i], ok = hkOk[i] });
            }
            var state = new
            {
                type = "state",
                percent = percent,
                hidden = hidden,
                pin = optPin,
                click = optClick,
                frame = optHideFrame,
                auto = optAutoSend,
                shortcutsEnabled = optShortcuts,
                paused = paused,
                startup = optStartup,
                editIndex = editIndex,
                hook = hookOk,
                status = status,
                shortcuts = list
            };
            web.CoreWebView2.PostWebMessageAsJson(json.Serialize(state));
        }
        catch (Exception ex)
        {
            Log.Write("PushState error: " + ex.Message);
        }
    }

    static int GetInt(Dictionary<string, object> m, string key, int def)
    {
        object v;
        if (!m.TryGetValue(key, out v) || v == null) return def;
        try { return Convert.ToInt32(v); }
        catch { return def; }
    }

    static bool GetBool(Dictionary<string, object> m, string key, bool def)
    {
        object v;
        if (!m.TryGetValue(key, out v) || v == null) return def;
        try { return Convert.ToBoolean(v); }
        catch { return def; }
    }

    void HandleToggle(string name, bool v)
    {
        switch (name)
        {
            case "pin": optPin = v; UpdateBrave(); break;
            case "click": optClick = v; UpdateBrave(); break;
            case "frame": optHideFrame = v; UpdateFrame(); break;
            case "auto": optAutoSend = v; break;
            case "shortcuts": optShortcuts = v; ApplyShortcutsEnabled(); break;
            case "startup": optStartup = v; SetStartup(v); break;
        }
        PushState();
    }

    void OnWebMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        try
        {
            Dictionary<string, object> m = json.DeserializeObject(e.WebMessageAsJson) as Dictionary<string, object>;
            if (m == null || !m.ContainsKey("cmd")) return;
            string cmd = Convert.ToString(m["cmd"]);

            switch (cmd)
            {
                case "ready":
                    webReady = true;
                    PushState();
                    if (startHidden && !backgroundDone)
                    {
                        backgroundDone = true;
                        HideToTray(true);
                    }
                    break;
                case "opacity":
                    SetPercent(GetInt(m, "value", percent));
                    break;
                case "toggle":
                    HandleToggle(Convert.ToString(m["name"]), GetBool(m, "value", false));
                    break;
                case "reset":
                    hidden = false;
                    if (percent == 100) UpdateBrave();
                    else SetPercent(100);
                    PushState();
                    break;
                case "hide":
                    ToggleHidden();
                    break;
                case "screenshot":
                    BeginInvoke(new MethodInvoker(DoScreenshot));   // leave the message handler first
                    break;
                case "editShortcut":
                    {
                        int idx = GetInt(m, "index", -1);
                        if (idx >= 0 && idx < HkLabels.Length) BeginEdit(idx);
                    }
                    break;
                case "cancelEdit":
                    CancelEdit();
                    break;
                case "recorded":
                    OnRecorded(GetInt(m, "mod", 0), GetInt(m, "key", 0), false);
                    break;
                case "defaults":
                    ResetShortcuts();
                    break;
                case "deploy":
                    Log.Write("Deploy pressed");
                    break;
                case "pause":
                    TogglePause();
                    break;
                case "exit":
                    ExitApp();
                    break;
                case "minimize":
                    WindowState = FormWindowState.Minimized;
                    break;
                case "close":
                    HideToTray(false);
                    break;
                case "drag":
                    ReleaseCapture();
                    SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);   // WM_NCLBUTTONDOWN + HTCAPTION: drag the window
                    break;
            }
        }
        catch (Exception ex)
        {
            Log.Write("Web message error: " + ex.Message);
        }
    }
}

// ---------------------------------------------------------------------------
//  Entry point
// ---------------------------------------------------------------------------
static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        bool isBackground = false;
        foreach (string a in args)
        {
            if (string.Equals(a, "--background", StringComparison.OrdinalIgnoreCase)) isBackground = true;
        }

        bool created;
        using (System.Threading.Mutex single = new System.Threading.Mutex(true, "BraveOpacity.H2O.SingleInstance", out created))
        {
            if (!created)
            {
                // already running: ask that copy to show its window (not when this was only the automatic start with Windows)
                if (!isBackground)
                {
                    try
                    {
                        using (System.Threading.EventWaitHandle ev = System.Threading.EventWaitHandle.OpenExisting(MainForm.ShowEventName))
                        {
                            ev.Set();
                        }
                    }
                    catch { }
                }
                return;
            }

            Native.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += OnThreadException;

            Log.Reset();
            Settings settings = Settings.Load();
            Application.Run(new MainForm(settings, isBackground));
        }
    }

    static void OnThreadException(object sender, System.Threading.ThreadExceptionEventArgs e)
    {
        Log.Write("UNHANDLED: " + e.Exception);
    }
}
