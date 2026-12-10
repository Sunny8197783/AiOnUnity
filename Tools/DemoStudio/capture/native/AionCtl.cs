// aionctl.exe - window / input driver for the AiOn game build (demo capture).
// C# 5 only (built with the .NET Framework 4 csc). See build-aionctl.cmd.
//
// Usage: aionctl.exe [--exe AiOn] [--dry]
// Reads one JSON object per line on stdin, writes exactly one JSON line per command on stdout.
// All x/y in commands are CLIENT-AREA physical pixels of the game window.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace AionCtl
{
    // ------------------------------------------------------------------ JSON
    class JObj : List<KeyValuePair<string, object>>
    {
        public void Add(string k, object v) { base.Add(new KeyValuePair<string, object>(k, v)); }
    }

    static class Json
    {
        public static object Parse(string s)
        {
            int i = 0;
            object v = Val(s, ref i);
            Ws(s, ref i);
            if (i != s.Length) throw new FormatException("trailing characters at " + i);
            return v;
        }

        static void Ws(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n' || s[i] == (char)0xFEFF)) i++;
        }

        static object Val(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) throw new FormatException("unexpected end of input");
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>();
                i++; Ws(s, ref i);
                if (i < s.Length && s[i] == '}') { i++; return d; }
                while (true)
                {
                    Ws(s, ref i);
                    if (i >= s.Length || s[i] != '"') throw new FormatException("expected key at " + i);
                    string k = Str(s, ref i);
                    Ws(s, ref i);
                    if (i >= s.Length || s[i] != ':') throw new FormatException("expected ':' at " + i);
                    i++;
                    d[k] = Val(s, ref i);
                    Ws(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == '}') { i++; return d; }
                    throw new FormatException("expected ',' or '}' at " + i);
                }
            }
            if (c == '[')
            {
                var l = new List<object>();
                i++; Ws(s, ref i);
                if (i < s.Length && s[i] == ']') { i++; return l; }
                while (true)
                {
                    l.Add(Val(s, ref i));
                    Ws(s, ref i);
                    if (i < s.Length && s[i] == ',') { i++; continue; }
                    if (i < s.Length && s[i] == ']') { i++; return l; }
                    throw new FormatException("expected ',' or ']' at " + i);
                }
            }
            if (c == '"') return Str(s, ref i);
            if (Lit(s, ref i, "true")) return true;
            if (Lit(s, ref i, "false")) return false;
            if (Lit(s, ref i, "null")) return null;
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            if (i == st) throw new FormatException("unexpected '" + c + "' at " + i);
            return double.Parse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        static bool Lit(string s, ref int i, string lit)
        {
            if (string.CompareOrdinal(s, i, lit, 0, lit.Length) == 0) { i += lit.Length; return true; }
            return false;
        }

        static string Str(string s, ref int i)
        {
            i++; // opening quote
            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) break;
                char e = s[i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u':
                        if (i + 4 > s.Length) throw new FormatException("bad \\u escape");
                        sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                        i += 4; break;
                    default: throw new FormatException("bad escape \\" + e);
                }
            }
            throw new FormatException("unterminated string");
        }

        public static string Ser(object v)
        {
            var sb = new StringBuilder();
            W(sb, v);
            return sb.ToString();
        }

        static void W(StringBuilder sb, object v)
        {
            if (v == null) { sb.Append("null"); return; }
            if (v is string) { Q(sb, (string)v); return; }
            if (v is bool) { sb.Append((bool)v ? "true" : "false"); return; }
            if (v is double || v is float)
            {
                double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                if (double.IsNaN(d) || double.IsInfinity(d)) sb.Append("null");
                else sb.Append(d.ToString("0.###", CultureInfo.InvariantCulture));
                return;
            }
            if (v is int || v is long || v is uint || v is short || v is ushort || v is ulong || v is byte)
            {
                sb.Append(Convert.ToString(v, CultureInfo.InvariantCulture)); return;
            }
            if (v is JObj)
            {
                sb.Append('{'); bool first = true;
                foreach (var kv in (JObj)v)
                {
                    if (!first) sb.Append(','); first = false;
                    Q(sb, kv.Key); sb.Append(':'); W(sb, kv.Value);
                }
                sb.Append('}'); return;
            }
            if (v is IDictionary)
            {
                sb.Append('{'); bool first = true;
                foreach (DictionaryEntry kv in (IDictionary)v)
                {
                    if (!first) sb.Append(','); first = false;
                    Q(sb, Convert.ToString(kv.Key, CultureInfo.InvariantCulture)); sb.Append(':'); W(sb, kv.Value);
                }
                sb.Append('}'); return;
            }
            if (v is IEnumerable)
            {
                sb.Append('['); bool first = true;
                foreach (object o in (IEnumerable)v)
                {
                    if (!first) sb.Append(','); first = false;
                    W(sb, o);
                }
                sb.Append(']'); return;
            }
            Q(sb, v.ToString());
        }

        static void Q(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20 || c == (char)0x2028 || c == (char)0x2029) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }

    // ---------------------------------------------------------------- native
    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    struct MOUSEINPUT { public int dx; public int dy; public uint mouseData; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }

    [StructLayout(LayoutKind.Sequential)]
    struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }

    [StructLayout(LayoutKind.Explicit)]
    struct INPUTUNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }

    [StructLayout(LayoutKind.Sequential)]
    struct INPUT { public uint type; public INPUTUNION u; }

    static class N
    {
        public delegate bool EnumWindowsProc(IntPtr h, IntPtr l);

        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr l);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextLengthW(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool attach);
        [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", SetLastError = true)] public static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, uint rop);
        [DllImport("gdi32.dll")] public static extern uint GetPixel(IntPtr dc, int x, int y);
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int val, int size);

        [StructLayout(LayoutKind.Sequential)]
        public struct PROCESS_POWER_THROTTLING_STATE { public uint Version; public uint ControlMask; public uint StateMask; }
        [DllImport("kernel32.dll")] public static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] public static extern bool SetProcessInformation(IntPtr proc, int cls, ref PROCESS_POWER_THROTTLING_STATE info, int size);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr CreateWaitableTimerExW(IntPtr attrs, string name, uint flags, uint access);
        [DllImport("kernel32.dll")] public static extern bool SetWaitableTimer(IntPtr h, ref long due, int period, IntPtr cb, IntPtr arg, bool resume);
        [DllImport("kernel32.dll")] public static extern uint WaitForSingleObject(IntPtr h, uint ms);
    }

    class CmdError : Exception
    {
        public string Detail;
        public CmdError(string code, string detail) : base(code) { Detail = detail; }
    }

    // ------------------------------------------------------------------ main
    static class Program
    {
        const uint INPUT_MOUSE = 0, INPUT_KEYBOARD = 1;
        const uint MOUSEEVENTF_MOVE = 0x0001, MOUSEEVENTF_LEFTDOWN = 0x0002, MOUSEEVENTF_LEFTUP = 0x0004,
            MOUSEEVENTF_RIGHTDOWN = 0x0008, MOUSEEVENTF_RIGHTUP = 0x0010, MOUSEEVENTF_MIDDLEDOWN = 0x0020,
            MOUSEEVENTF_MIDDLEUP = 0x0040, MOUSEEVENTF_WHEEL = 0x0800, MOUSEEVENTF_VIRTUALDESK = 0x4000,
            MOUSEEVENTF_ABSOLUTE = 0x8000;
        const uint KEYEVENTF_EXTENDEDKEY = 0x0001, KEYEVENTF_KEYUP = 0x0002, KEYEVENTF_SCANCODE = 0x0008;

        static string exeName = "AiOn";
        static bool dry = false;
        static IntPtr hwnd = IntPtr.Zero;
        static uint hwndPid = 0;
        static readonly object inputLock = new object();
        static readonly List<int> heldKeys = new List<int>();        // scancode | 0x100 for extended
        static readonly List<string> heldButtons = new List<string>();
        static readonly Dictionary<string, int> keyMap = BuildKeyMap();
        static TextWriter outw;
        static readonly Stopwatch clock = Stopwatch.StartNew();

        static int Main(string[] args)
        {
            for (int a = 0; a < args.Length; a++)
            {
                string s = args[a];
                if (s == "--exe" && a + 1 < args.Length) exeName = args[++a];
                else if (s == "--dry") dry = true;
                else if (s == "-h" || s == "--help")
                {
                    Console.WriteLine("usage: aionctl.exe [--exe AiOn] [--dry]   (JSON lines on stdin/stdout)");
                    return 0;
                }
            }
            if (exeName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exeName = exeName.Substring(0, exeName.Length - 4);

            bool dpiOk = false;
            try { dpiOk = N.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch (Exception) { }
            if (!dpiOk) { try { N.SetProcessDPIAware(); } catch (Exception) { } }
            InitTiming();

            Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs e) { ReleaseAll(); };
            AppDomain.CurrentDomain.ProcessExit += delegate(object sender, EventArgs e) { ReleaseAll(); };

            var inr = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
            var sw = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
            sw.AutoFlush = true;
            sw.NewLine = "\n";
            outw = sw;

            try
            {
                string line;
                while ((line = inr.ReadLine()) != null)
                {
                    line = line.Trim().TrimStart((char)0xFEFF);
                    if (line.Length == 0) continue;
                    JObj reply;
                    bool quit = false;
                    object id = null;
                    string cmdName = null;
                    try
                    {
                        var cmd = Json.Parse(line) as Dictionary<string, object>;
                        if (cmd == null) reply = Err("bad-json", "expected a JSON object");
                        else
                        {
                            if (cmd.ContainsKey("id")) id = cmd["id"];
                            cmdName = Str(cmd, "cmd", "");
                            reply = Handle(cmdName, cmd, ref quit);
                        }
                    }
                    catch (CmdError ce) { reply = Err(ce.Message, ce.Detail); }
                    catch (FormatException fe) { reply = Err("bad-json", fe.Message); }
                    catch (Exception ex) { reply = Err("exception", ex.GetType().Name + ": " + ex.Message); }
                    if (cmdName != null) reply.Add("cmd", cmdName);
                    if (id != null) reply.Add("id", id);
                    outw.WriteLine(Json.Ser(reply));
                    outw.Flush();
                    if (quit) break;
                }
            }
            finally
            {
                ReleaseAll();
                N.timeEndPeriod(1);
            }
            return 0;
        }

        // ------------------------------------------------------- helpers
        static JObj Ok() { var r = new JObj(); r.Add("ok", true); if (dry) r.Add("dry", true); return r; }

        static JObj Err(string code, string detail)
        {
            var r = new JObj(); r.Add("ok", false); r.Add("error", code);
            if (!string.IsNullOrEmpty(detail)) r.Add("detail", detail);
            return r;
        }

        static string Str(Dictionary<string, object> c, string k, string def)
        {
            object v;
            if (c.TryGetValue(k, out v) && v != null) return Convert.ToString(v, CultureInfo.InvariantCulture);
            return def;
        }

        static bool Has(Dictionary<string, object> c, string k) { object v; return c.TryGetValue(k, out v) && v != null; }

        static int Int(Dictionary<string, object> c, string k, int def)
        {
            object v;
            if (!c.TryGetValue(k, out v) || v == null) return def;
            if (v is double) return (int)Math.Round((double)v);
            if (v is string) { double d; if (double.TryParse((string)v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return (int)Math.Round(d); }
            if (v is bool) return (bool)v ? 1 : 0;
            throw new CmdError("bad-arg", "'" + k + "' must be a number");
        }

        static int ReqInt(Dictionary<string, object> c, string k)
        {
            if (!Has(c, k)) throw new CmdError("bad-arg", "missing '" + k + "'");
            return Int(c, k, 0);
        }

        static double Ms() { return clock.Elapsed.TotalMilliseconds; }

        static IntPtr hiresTimer = IntPtr.Zero;

        static void InitTiming()
        {
            N.timeBeginPeriod(1);
            // Opt out of Windows 11 power throttling (it ignores timer resolution requests otherwise).
            try
            {
                var st = new N.PROCESS_POWER_THROTTLING_STATE();
                st.Version = 1; st.ControlMask = 0x1 | 0x4; st.StateMask = 0;
                N.SetProcessInformation(N.GetCurrentProcess(), 4 /*ProcessPowerThrottling*/, ref st, Marshal.SizeOf(typeof(N.PROCESS_POWER_THROTTLING_STATE)));
            }
            catch (Exception) { }
            try { hiresTimer = N.CreateWaitableTimerExW(IntPtr.Zero, null, 0x2 /*HIGH_RESOLUTION*/, 0x1F0003); } catch (Exception) { hiresTimer = IntPtr.Zero; }
        }

        // Coarse wait on a high-resolution waitable timer (or Sleep), then spin the last ~1.5 ms.
        static void SleepUntil(double targetMs)
        {
            double spinMargin = hiresTimer != IntPtr.Zero ? 1.5 : 16.0;
            while (true)
            {
                double rem = targetMs - Ms();
                if (rem <= 0) return;
                if (rem > spinMargin + 0.5)
                {
                    double waitMs = Math.Min(rem - spinMargin, 100);
                    if (hiresTimer != IntPtr.Zero)
                    {
                        long due = -(long)(waitMs * 10000.0); // relative, 100 ns units
                        if (N.SetWaitableTimer(hiresTimer, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
                            N.WaitForSingleObject(hiresTimer, 0xFFFFFFFF);
                        else Thread.Sleep((int)waitMs);
                    }
                    else Thread.Sleep((int)waitMs);
                }
                else Thread.SpinWait(50);
            }
        }

        static Dictionary<string, int> BuildKeyMap()
        {
            var m = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            int[] ls = { 0x1E, 0x30, 0x2E, 0x20, 0x12, 0x21, 0x22, 0x23, 0x17, 0x24, 0x25, 0x26, 0x32,
                         0x31, 0x18, 0x19, 0x10, 0x13, 0x1F, 0x14, 0x16, 0x2F, 0x11, 0x2D, 0x15, 0x2C };
            for (int i = 0; i < 26; i++) m[letters[i].ToString()] = ls[i];
            for (int i = 1; i <= 9; i++) m[i.ToString(CultureInfo.InvariantCulture)] = 0x01 + i; // 1=0x02 .. 9=0x0A
            m["0"] = 0x0B;
            m["SPACE"] = 0x39; m["ENTER"] = 0x1C; m["RETURN"] = 0x1C; m["ESC"] = 0x01; m["ESCAPE"] = 0x01;
            m["TAB"] = 0x0F; m["BACKSPACE"] = 0x0E;
            for (int i = 1; i <= 10; i++) m["F" + i] = 0x3A + i; // F1=0x3B .. F10=0x44
            m["F11"] = 0x57; m["F12"] = 0x58;
            m["UP"] = 0x148; m["DOWN"] = 0x150; m["LEFT"] = 0x14B; m["RIGHT"] = 0x14D;
            m["SHIFT"] = 0x2A; m["LSHIFT"] = 0x2A; m["RSHIFT"] = 0x36;
            m["CTRL"] = 0x1D; m["CONTROL"] = 0x1D; m["LCTRL"] = 0x1D;
            m["ALT"] = 0x38; m["LALT"] = 0x38;
            m["MINUS"] = 0x0C; m["EQUALS"] = 0x0D; m["COMMA"] = 0x33; m["PERIOD"] = 0x34; m["SLASH"] = 0x35;
            return m;
        }

        static int KeyCode(string name)
        {
            int sc;
            if (name == null || !keyMap.TryGetValue(name.Trim(), out sc)) throw new CmdError("bad-key", "unknown key '" + name + "'");
            return sc;
        }

        // ------------------------------------------------------- window
        class Cand { public IntPtr h; public uint pid; public long score; }

        static HashSet<uint> TargetPids()
        {
            var set = new HashSet<uint>();
            Process[] ps = Process.GetProcessesByName(exeName);
            foreach (var p in ps) { set.Add((uint)p.Id); p.Dispose(); }
            return set;
        }

        static bool IsCloaked(IntPtr h)
        {
            int v = 0;
            try { if (N.DwmGetWindowAttribute(h, 14 /*DWMWA_CLOAKED*/, out v, 4) == 0) return v != 0; } catch (Exception) { }
            return false;
        }

        static void FindWindowFresh()
        {
            var pids = TargetPids();
            if (pids.Count == 0) throw new CmdError("window-not-found", "no running process named " + exeName);
            Cand best = null;
            N.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint pid;
                N.GetWindowThreadProcessId(h, out pid);
                if (!pids.Contains(pid)) return true;
                if (!N.IsWindowVisible(h)) return true;
                if (N.GetWindow(h, 4 /*GW_OWNER*/) != IntPtr.Zero) return true;
                if (IsCloaked(h)) return true;
                RECT wr; N.GetWindowRect(h, out wr);
                long area = (long)Math.Max(0, wr.Right - wr.Left) * Math.Max(0, wr.Bottom - wr.Top);
                bool iconic = N.IsIconic(h);
                if (area <= 0 && !iconic) return true;
                long score = Math.Min(area, 100000000L);
                if (N.GetWindowTextLengthW(h) > 0) score += 1000000000L;
                if (!iconic) score += 2000000000L;
                if (ClassOf(h) == "UnityWndClass") score += 4000000000L;
                if (best == null || score > best.score) { best = new Cand(); best.h = h; best.pid = pid; best.score = score; }
                return true;
            }, IntPtr.Zero);
            if (best == null) throw new CmdError("window-not-found", "process " + exeName + " has no visible top-level window");
            hwnd = best.h;
            hwndPid = best.pid;
        }

        static void EnsureWindow()
        {
            if (hwnd != IntPtr.Zero && N.IsWindow(hwnd) && N.IsWindowVisible(hwnd))
            {
                uint pid; N.GetWindowThreadProcessId(hwnd, out pid);
                if (pid == hwndPid) return;
            }
            hwnd = IntPtr.Zero;
            FindWindowFresh();
        }

        static string ClassOf(IntPtr h)
        {
            var sb = new StringBuilder(256); N.GetClassNameW(h, sb, sb.Capacity); return sb.ToString();
        }

        static string TitleOf(IntPtr h)
        {
            int n = N.GetWindowTextLengthW(h);
            var sb = new StringBuilder(Math.Max(1, n + 1)); N.GetWindowTextW(h, sb, sb.Capacity); return sb.ToString();
        }

        static void ClientRect(out int x, out int y, out int w, out int h)
        {
            RECT cr; N.GetClientRect(hwnd, out cr);
            POINT p = new POINT(); N.ClientToScreen(hwnd, ref p);
            x = p.X; y = p.Y; w = cr.Right - cr.Left; h = cr.Bottom - cr.Top;
        }

        static bool IsFg()
        {
            IntPtr fg = N.GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;
            if (fg == hwnd) return true;
            return N.GetAncestor(fg, 3 /*GA_ROOTOWNER*/) == hwnd;
        }

        static JObj RectReply()
        {
            int x, y, w, h; ClientRect(out x, out y, out w, out h);
            var r = Ok();
            r.Add("hwnd", hwnd.ToInt64());
            r.Add("pid", (long)hwndPid);
            r.Add("title", TitleOf(hwnd));
            r.Add("x", x); r.Add("y", y); r.Add("w", w); r.Add("h", h);
            r.Add("foreground", IsFg());
            r.Add("iconic", N.IsIconic(hwnd));
            r.Add("class", ClassOf(hwnd));
            return r;
        }

        static void DoFocus()
        {
            if (N.IsIconic(hwnd)) { N.ShowWindow(hwnd, 9 /*SW_RESTORE*/); Thread.Sleep(50); }
            N.AllowSetForegroundWindow(-1);
            if (N.SetForegroundWindow(hwnd)) { Thread.Sleep(30); if (IsFg()) return; }

            uint dummy;
            uint me = N.GetCurrentThreadId();
            IntPtr fg = N.GetForegroundWindow();
            uint fgThread = fg == IntPtr.Zero ? 0 : N.GetWindowThreadProcessId(fg, out dummy);
            uint tgtThread = N.GetWindowThreadProcessId(hwnd, out dummy);
            bool a1 = fgThread != 0 && fgThread != me && N.AttachThreadInput(me, fgThread, true);
            bool a2 = tgtThread != me && tgtThread != fgThread && N.AttachThreadInput(me, tgtThread, true);
            N.BringWindowToTop(hwnd);
            N.SetForegroundWindow(hwnd);
            if (a2) N.AttachThreadInput(me, tgtThread, false);
            if (a1) N.AttachThreadInput(me, fgThread, false);
            Thread.Sleep(30);
            if (IsFg()) return;

            // ALT tap: makes this process the "last input" owner so SetForegroundWindow is allowed.
            var ins = new INPUT[2];
            ins[0].type = INPUT_KEYBOARD; ins[0].u.ki.wVk = 0x12;
            ins[1].type = INPUT_KEYBOARD; ins[1].u.ki.wVk = 0x12; ins[1].u.ki.dwFlags = KEYEVENTF_KEYUP;
            N.SendInput(2, ins, Marshal.SizeOf(typeof(INPUT)));
            N.SetForegroundWindow(hwnd);
            N.BringWindowToTop(hwnd);
            Thread.Sleep(50);
        }

        // Safety guard: returns null when input may be sent; otherwise an error reply.
        static JObj Guard(JObj info)
        {
            EnsureWindow();
            bool fg = IsFg();
            if (dry)
            {
                info.Add("foreground", fg);
                if (!fg) info.Add("wouldFocus", true);
                return null;
            }
            if (!fg)
            {
                DoFocus();
                if (!IsFg()) return Err("not-foreground", "game window is not in the foreground; nothing was sent");
            }
            return null;
        }

        static bool StillFg() { return dry || IsFg(); }

        static void ToScreen(int cx, int cy, out int sx, out int sy)
        {
            int x, y, w, h; ClientRect(out x, out y, out w, out h);
            if (cx < 0 || cy < 0 || cx >= w || cy >= h)
                throw new CmdError("out-of-client", "point (" + cx + "," + cy + ") is outside the client area " + w + "x" + h);
            sx = x + cx; sy = y + cy;
        }

        // ------------------------------------------------------- input primitives
        static void Send(INPUT[] ins)
        {
            if (dry) return;
            uint n = N.SendInput((uint)ins.Length, ins, Marshal.SizeOf(typeof(INPUT)));
            if (n != ins.Length)
                throw new CmdError("sendinput-failed", "SendInput sent " + n + "/" + ins.Length + " (win32 error " + Marshal.GetLastWin32Error() + "; UIPI blocks input to elevated windows)");
        }

        static void AbsOf(int sx, int sy, out int ax, out int ay)
        {
            int vx = N.GetSystemMetrics(76), vy = N.GetSystemMetrics(77);
            int vw = N.GetSystemMetrics(78), vh = N.GetSystemMetrics(79);
            ax = (int)Math.Round((sx - vx) * 65535.0 / Math.Max(1, vw - 1));
            ay = (int)Math.Round((sy - vy) * 65535.0 / Math.Max(1, vh - 1));
        }

        static void MoveScreen(int sx, int sy)
        {
            int ax, ay; AbsOf(sx, sy, out ax, out ay);
            var ins = new INPUT[1];
            ins[0].type = INPUT_MOUSE;
            ins[0].u.mi.dx = ax; ins[0].u.mi.dy = ay;
            ins[0].u.mi.dwFlags = MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK;
            Send(ins);
        }

        static string NormButton(string b)
        {
            b = (b ?? "left").Trim().ToLowerInvariant();
            if (b != "left" && b != "right" && b != "middle") throw new CmdError("bad-arg", "button must be left|right|middle");
            return b;
        }

        static void Button(string b, bool down)
        {
            uint f;
            if (b == "left") f = down ? MOUSEEVENTF_LEFTDOWN : MOUSEEVENTF_LEFTUP;
            else if (b == "right") f = down ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_RIGHTUP;
            else f = down ? MOUSEEVENTF_MIDDLEDOWN : MOUSEEVENTF_MIDDLEUP;
            var ins = new INPUT[1];
            ins[0].type = INPUT_MOUSE; ins[0].u.mi.dwFlags = f;
            lock (inputLock)
            {
                Send(ins);
                if (!dry) { if (down) { if (!heldButtons.Contains(b)) heldButtons.Add(b); } else heldButtons.Remove(b); }
            }
        }

        static void Key(int code, bool down)
        {
            var ins = new INPUT[1];
            ins[0].type = INPUT_KEYBOARD;
            ins[0].u.ki.wScan = (ushort)(code & 0xFF);
            uint f = KEYEVENTF_SCANCODE;
            if ((code & 0x100) != 0) f |= KEYEVENTF_EXTENDEDKEY;
            if (!down) f |= KEYEVENTF_KEYUP;
            ins[0].u.ki.dwFlags = f;
            lock (inputLock)
            {
                Send(ins);
                if (!dry) { if (down) { if (!heldKeys.Contains(code)) heldKeys.Add(code); } else heldKeys.Remove(code); }
            }
        }

        static void ReleaseAll()
        {
            lock (inputLock)
            {
                if (dry) return;
                try
                {
                    foreach (int k in heldKeys.ToArray()) Key(k, false);
                    foreach (string b in heldButtons.ToArray()) Button(b, false);
                }
                catch (Exception) { }
                heldKeys.Clear(); heldButtons.Clear();
            }
        }

        static double Smooth(double t) { return t * t * (3 - 2 * t); }

        // ------------------------------------------------------- dispatcher
        static JObj Handle(string cmd, Dictionary<string, object> c, ref bool quit)
        {
            switch (cmd)
            {
                case "quit":
                    quit = true; ReleaseAll(); return Ok();
                case "find":
                    hwnd = IntPtr.Zero; FindWindowFresh(); return RectReply();
                case "place": return CmdPlace(c);
                case "focus": return CmdFocus();
                case "move": return CmdMove(c);
                case "rel": return CmdRel(c);
                case "idle":
                    {
                        // ms since the last keyboard/mouse input on this desk (ours included), via GetLastInputInfo
                        var li = new LASTINPUTINFO(); li.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
                        if (!GetLastInputInfo(ref li)) throw new CmdError("idle-failed", "GetLastInputInfo failed");
                        var r = Ok(); r.Add("idleMs", (long)unchecked((uint)Environment.TickCount - li.dwTime)); return r;
                    }
                case "click": return CmdClick(c);
                case "down": return CmdButton(c, true);
                case "up": return CmdButton(c, false);
                case "drag": return CmdDrag(c);
                case "wheel": return CmdWheel(c);
                case "key": return CmdKey(c);
                case "keydown": return CmdKeyUpDown(c, true);
                case "keyup": return CmdKeyUpDown(c, false);
                case "hold": return CmdHold(c);
                case "rhythm": return CmdRhythm(c);
                case "wait":
                    {
                        int ms = Math.Max(0, Int(c, "ms", 0));
                        double t0 = Ms(); SleepUntil(t0 + ms);
                        var r = Ok(); r.Add("ms", Math.Round(Ms() - t0, 2)); return r;
                    }
                case "snap": return CmdSnap(c);
                case "pixel": return CmdPixel(c);
                case "":
                    throw new CmdError("bad-arg", "missing 'cmd'");
                default:
                    throw new CmdError("unknown-cmd", cmd);
            }
        }

        static JObj CmdPlace(Dictionary<string, object> c)
        {
            EnsureWindow();
            int tx = Int(c, "x", 0), ty = Int(c, "y", 0);
            int x, y, w, h; ClientRect(out x, out y, out w, out h);
            RECT wr; N.GetWindowRect(hwnd, out wr);
            int dx = x - wr.Left, dy = y - wr.Top;
            if (dry)
            {
                var d = RectReply();
                d.Add("would", "SetWindowPos window to (" + (tx - dx) + "," + (ty - dy) + ") so client top-left is at (" + tx + "," + ty + ")");
                return d;
            }
            if (N.IsIconic(hwnd)) { N.ShowWindow(hwnd, 4 /*SW_SHOWNOACTIVATE*/); Thread.Sleep(80); N.GetWindowRect(hwnd, out wr); ClientRect(out x, out y, out w, out h); dx = x - wr.Left; dy = y - wr.Top; }
            N.SetWindowPos(hwnd, IntPtr.Zero, tx - dx, ty - dy, 0, 0, 0x0001 | 0x0004 | 0x0010 /*NOSIZE|NOZORDER|NOACTIVATE*/);
            Thread.Sleep(30);
            return RectReply();
        }

        static JObj CmdFocus()
        {
            EnsureWindow();
            if (dry)
            {
                var d = Ok(); d.Add("foreground", IsFg()); d.Add("would", "focus game window"); return d;
            }
            if (!IsFg()) DoFocus();
            var r = Ok(); r.Add("foreground", IsFg()); return r;
        }

        static JObj CmdMove(Dictionary<string, object> c)
        {
            int cx = ReqInt(c, "x"), cy = ReqInt(c, "y"), ms = Math.Max(0, Int(c, "ms", 0));
            var r = Ok();
            var g = Guard(r); if (g != null) return g;
            int sx, sy; ToScreen(cx, cy, out sx, out sy);
            if (ms > 0)
            {
                POINT p; N.GetCursorPos(out p);
                int n = Math.Max(2, ms * 60 / 1000);
                double t0 = Ms();
                for (int i = 1; i <= n; i++)
                {
                    SleepUntil(t0 + ms * (double)i / n);
                    if (!StillFg()) return Err("focus-lost", "focus lost during move");
                    double t = Smooth((double)i / n);
                    MoveScreen((int)Math.Round(p.X + (sx - p.X) * t), (int)Math.Round(p.Y + (sy - p.Y) * t));
                }
            }
            else MoveScreen(sx, sy);
            r.Add("sx", sx); r.Add("sy", sy);
            if (dry) r.Add("would", "move cursor to client(" + cx + "," + cy + ") = screen(" + sx + "," + sy + ")" + (ms > 0 ? " over " + ms + "ms" : ""));
            return r;
        }

        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        // Relative mouse motion (no MOUSEEVENTF_ABSOLUTE): what first-person look reads. dx/dy are mickeys, spread
        // evenly over ms (default 0 = one event). Used to aim and to sweep the extinguisher nozzle.
        static JObj CmdRel(Dictionary<string, object> c)
        {
            int dx = Int(c, "dx", 0), dy = Int(c, "dy", 0), ms = Math.Max(0, Int(c, "ms", 0));
            var r = Ok();
            var g = Guard(r); if (g != null) return g;
            int n = ms > 0 ? Math.Max(1, ms * 120 / 1000) : 1;
            double t0 = Ms(); int sentX = 0, sentY = 0;
            for (int i = 1; i <= n; i++)
            {
                if (ms > 0) SleepUntil(t0 + ms * (double)i / n);
                if (!StillFg()) return Err("focus-lost", "focus lost during rel");
                int tx = (int)Math.Round(dx * (double)i / n), ty = (int)Math.Round(dy * (double)i / n);
                var ins = new INPUT[1];
                ins[0].type = INPUT_MOUSE;
                ins[0].u.mi.dx = tx - sentX; ins[0].u.mi.dy = ty - sentY;
                ins[0].u.mi.dwFlags = MOUSEEVENTF_MOVE;
                Send(ins);
                sentX = tx; sentY = ty;
            }
            r.Add("dx", sentX); r.Add("dy", sentY); r.Add("events", n);
            if (dry) r.Add("would", "relative mouse " + dx + "," + dy + " over " + ms + "ms");
            return r;
        }

        static JObj CmdClick(Dictionary<string, object> c)
        {
            int cx = ReqInt(c, "x"), cy = ReqInt(c, "y");
            string b = NormButton(Str(c, "button", "left"));
            int hold = Math.Max(0, Int(c, "hold", 60));
            var r = Ok();
            var g = Guard(r); if (g != null) return g;
            int sx, sy; ToScreen(cx, cy, out sx, out sy);
            int ax, ay; AbsOf(sx, sy, out ax, out ay);
            MoveScreen(sx, sy);
            Thread.Sleep(15);
            if (!StillFg()) return Err("focus-lost", "focus lost before click");
            Button(b, true);
            SleepUntil(Ms() + hold);
            Button(b, false);
            r.Add("sx", sx); r.Add("sy", sy); r.Add("absX", ax); r.Add("absY", ay);
            if (dry) r.Add("would", b + " click at client(" + cx + "," + cy + ") = screen(" + sx + "," + sy + ") abs(" + ax + "," + ay + ") hold " + hold + "ms");
            return r;
        }

        static JObj CmdButton(Dictionary<string, object> c, bool down)
        {
            string b = NormButton(Str(c, "button", "left"));
            var r = Ok();
            // Releasing a button we hold is always allowed (never leave a button stuck down system-wide).
            bool forcedRelease = !down && heldButtons.Contains(b);
            if (forcedRelease) { EnsureWindowSoft(); Button(b, false); r.Add("released", b); return r; }
            var g = Guard(r); if (g != null) return g;
            if (Has(c, "x") && Has(c, "y")) { int sx, sy; ToScreen(ReqInt(c, "x"), ReqInt(c, "y"), out sx, out sy); MoveScreen(sx, sy); Thread.Sleep(15); }
            Button(b, down);
            if (dry) r.Add("would", b + (down ? " down" : " up"));
            return r;
        }

        static void EnsureWindowSoft() { try { EnsureWindow(); } catch (CmdError) { } }

        static JObj CmdDrag(Dictionary<string, object> c)
        {
            int x1 = ReqInt(c, "x1"), y1 = ReqInt(c, "y1"), x2 = ReqInt(c, "x2"), y2 = ReqInt(c, "y2");
            int ms = Math.Max(1, Int(c, "ms", 600));
            string b = NormButton(Str(c, "button", "left"));
            var r = Ok();
            var g = Guard(r); if (g != null) return g;
            int sx1, sy1, sx2, sy2; ToScreen(x1, y1, out sx1, out sy1); ToScreen(x2, y2, out sx2, out sy2);
            int n = Math.Max(2, (int)Math.Round(ms * 60 / 1000.0));
            var prio = Thread.CurrentThread.Priority;
            Thread.CurrentThread.Priority = ThreadPriority.Highest;
            try
            {
                MoveScreen(sx1, sy1);
                Thread.Sleep(30);
                if (!StillFg()) return Err("focus-lost", "focus lost before drag");
                Button(b, true);
                Thread.Sleep(30);
                double t0 = Ms();
                for (int i = 1; i <= n; i++)
                {
                    SleepUntil(t0 + ms * (double)i / n);
                    if (!StillFg()) { Button(b, false); var e = Err("focus-lost", "focus lost during drag; button released"); e.Add("step", i); return e; }
                    double t = Smooth((double)i / n);
                    MoveScreen((int)Math.Round(sx1 + (sx2 - sx1) * t), (int)Math.Round(sy1 + (sy2 - sy1) * t));
                }
                double took = Ms() - t0;
                Thread.Sleep(20);
                Button(b, false);
                r.Add("steps", n); r.Add("actualMs", Math.Round(took, 1));
                if (dry) r.Add("would", b + " drag screen(" + sx1 + "," + sy1 + ")->(" + sx2 + "," + sy2 + ") in " + n + " steps over " + ms + "ms");
                return r;
            }
            finally { Thread.CurrentThread.Priority = prio; }
        }

        static JObj CmdWheel(Dictionary<string, object> c)
        {
            int delta = Int(c, "delta", -120);
            var r = Ok();
            var g = Guard(r); if (g != null) return g;
            if (Has(c, "x") && Has(c, "y")) { int sx, sy; ToScreen(ReqInt(c, "x"), ReqInt(c, "y"), out sx, out sy); MoveScreen(sx, sy); Thread.Sleep(15); }
            var ins = new INPUT[1];
            ins[0].type = INPUT_MOUSE; ins[0].u.mi.dwFlags = MOUSEEVENTF_WHEEL; ins[0].u.mi.mouseData = unchecked((uint)delta);
            lock (inputLock) Send(ins);
            r.Add("delta", delta);
            if (dry) r.Add("would", "wheel " + delta);
            return r;
        }

        static JObj CmdKey(Dictionary<string, object> c)
        {
            string name = Str(c, "key", null);
            int code = KeyCode(name);
            int hold = Math.Max(0, Int(c, "hold", 70));
            var r = Ok();
            var g = Guard(r); if (g != null) return g;
            Key(code, true);
            SleepUntil(Ms() + hold);
            Key(code, false);
            r.Add("scan", code & 0xFF); r.Add("extended", (code & 0x100) != 0);
            if (dry) r.Add("would", "key " + name.ToUpperInvariant() + " scan 0x" + (code & 0xFF).ToString("X2") + ((code & 0x100) != 0 ? " (E0)" : "") + " hold " + hold + "ms");
            return r;
        }

        static JObj CmdKeyUpDown(Dictionary<string, object> c, bool down)
        {
            string name = Str(c, "key", null);
            int code = KeyCode(name);
            var r = Ok();
            bool forcedRelease = !down && heldKeys.Contains(code);
            if (forcedRelease) { Key(code, false); r.Add("released", name.ToUpperInvariant()); return r; }
            var g = Guard(r); if (g != null) return g;
            Key(code, down);
            r.Add("scan", code & 0xFF); r.Add("extended", (code & 0x100) != 0);
            if (dry) r.Add("would", "key " + name.ToUpperInvariant() + (down ? " down" : " up"));
            return r;
        }

        static JObj CmdHold(Dictionary<string, object> c)
        {
            object kv; c.TryGetValue("keys", out kv);
            var list = kv as List<object>;
            if (list == null && kv is string) { list = new List<object>(); list.Add(kv); }
            if (list == null || list.Count == 0) throw new CmdError("bad-arg", "'keys' must be a non-empty array");
            var codes = new List<int>(); var names = new List<string>();
            foreach (object o in list) { string nm = Convert.ToString(o, CultureInfo.InvariantCulture); codes.Add(KeyCode(nm)); names.Add(nm.ToUpperInvariant()); }
            int ms = Math.Max(0, Int(c, "ms", 1000));
            var r = Ok();
            var g = Guard(r); if (g != null) return g;
            var pressed = new List<int>();
            try
            {
                foreach (int k in codes) { if (!StillFg()) return Err("focus-lost", "focus lost while pressing keys; released"); Key(k, true); pressed.Add(k); Thread.Sleep(5); }
                double t0 = Ms(), end = t0 + ms;
                while (Ms() < end)
                {
                    SleepUntil(Math.Min(end, Ms() + 10));
                    if (!StillFg()) { var e = Err("focus-lost", "focus lost during hold; keys released"); e.Add("heldMs", Math.Round(Ms() - t0)); return e; }
                }
                r.Add("heldMs", Math.Round(Ms() - t0, 1));
                r.Add("keys", names);
                if (dry) r.Add("would", "hold " + string.Join("+", names.ToArray()) + " for " + ms + "ms");
                return r;
            }
            finally
            {
                for (int i = pressed.Count - 1; i >= 0; i--) { try { Key(pressed[i], false); } catch (Exception) { } }
            }
        }

        static JObj CmdRhythm(Dictionary<string, object> c)
        {
            string name = Str(c, "key", "SPACE");
            int code = KeyCode(name);
            double bpm = Has(c, "bpm") ? Convert.ToDouble(c["bpm"], CultureInfo.InvariantCulture) : 110;
            if (bpm <= 0 || bpm > 1200) throw new CmdError("bad-arg", "bpm must be in (0,1200]");
            int count = Math.Max(0, Int(c, "count", 1));
            double interval = 60000.0 / bpm;
            double hold = Math.Max(1, Int(c, "hold", 80));
            if (hold > interval - 5) hold = Math.Max(1, interval - 5);
            var r = Ok();
            var g = Guard(r); if (g != null) return g;

            var prio = Thread.CurrentThread.Priority;
            Thread.CurrentThread.Priority = ThreadPriority.Highest;
            int presses = 0;
            double maxJ = 0, sumJ = 0, maxIntErr = 0, prevActual = -1;
            double t0 = Ms() + 5;
            bool lost = false;
            try
            {
                for (int i = 0; i < count; i++)
                {
                    double sched = t0 + i * interval;
                    SleepUntil(sched);
                    if (!StillFg()) { lost = true; break; }
                    double actual = Ms();
                    Key(code, true);
                    double j = actual - sched;
                    if (Math.Abs(j) > maxJ) maxJ = Math.Abs(j);
                    sumJ += Math.Abs(j);
                    if (prevActual >= 0) { double ie = Math.Abs((actual - prevActual) - interval); if (ie > maxIntErr) maxIntErr = ie; }
                    prevActual = actual;
                    SleepUntil(actual + hold);
                    Key(code, false);
                    presses++;
                }
            }
            finally
            {
                Thread.CurrentThread.Priority = prio;
                try { if (heldKeys.Contains(code)) Key(code, false); } catch (Exception) { }
            }
            JObj res = lost ? Err("focus-lost", "focus lost during rhythm; key released") : r;
            res.Add("presses", presses);
            res.Add("maxJitterMs", Math.Round(maxJ, 3));
            res.Add("meanJitterMs", presses > 0 ? Math.Round(sumJ / presses, 3) : 0.0);
            res.Add("maxIntervalErrMs", Math.Round(maxIntErr, 3));
            res.Add("intervalMs", Math.Round(interval, 3));
            res.Add("holdMs", Math.Round(hold, 1));
            res.Add("totalMs", Math.Round(Ms() - t0, 1));
            if (dry && !lost) res.Add("would", count + " x " + name.ToUpperInvariant() + " at " + bpm + " bpm");
            return res;
        }

        // ------------------------------------------------------- capture
        static Bitmap CaptureClient(string method, out string used, out bool black)
        {
            int x, y, w, h; ClientRect(out x, out y, out w, out h);
            if (w <= 0 || h <= 0) throw new CmdError("empty-client", "client area is " + w + "x" + h + (N.IsIconic(hwnd) ? " (window minimized)" : ""));
            Bitmap bmp = null;
            black = true; used = null;
            if (method != "screen")
            {
                bmp = new Bitmap(w, h, PixelFormat.Format32bppRgb);
                using (var gr = Graphics.FromImage(bmp))
                {
                    IntPtr dc = gr.GetHdc();
                    bool ok;
                    try { ok = N.PrintWindow(hwnd, dc, 1 | 2 /*PW_CLIENTONLY|PW_RENDERFULLCONTENT*/); }
                    finally { gr.ReleaseHdc(dc); }
                    if (!ok) { bmp.Dispose(); bmp = null; }
                }
                if (bmp != null)
                {
                    black = IsBlack(bmp);
                    used = "printwindow";
                    if (!black || method == "printwindow") return bmp;
                    bmp.Dispose(); bmp = null;
                }
                else if (method == "printwindow") throw new CmdError("printwindow-failed", "PrintWindow returned false");
            }
            bmp = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            using (var gr = Graphics.FromImage(bmp))
            {
                IntPtr dst = gr.GetHdc();
                IntPtr src = N.GetDC(IntPtr.Zero);
                bool ok;
                try { ok = N.BitBlt(dst, 0, 0, w, h, src, x, y, 0x00CC0020 | 0x40000000 /*SRCCOPY|CAPTUREBLT*/); }
                finally { N.ReleaseDC(IntPtr.Zero, src); gr.ReleaseHdc(dst); }
                if (!ok) { bmp.Dispose(); throw new CmdError("bitblt-failed", "BitBlt from the screen DC failed"); }
            }
            used = "screen";
            black = IsBlack(bmp);
            return bmp;
        }

        static bool IsBlack(Bitmap bmp)
        {
            var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                int stride = data.Stride;
                var row = new byte[Math.Abs(stride)];
                int ystep = Math.Max(1, bmp.Height / 120), xstep = Math.Max(1, bmp.Width / 160);
                for (int yy = 0; yy < bmp.Height; yy += ystep)
                {
                    Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)yy * stride), row, 0, row.Length);
                    for (int xx = 0; xx < bmp.Width; xx += xstep)
                    {
                        int o = xx * 4;
                        if (row[o] + row[o + 1] + row[o + 2] > 24) return false;
                    }
                }
                return true;
            }
            finally { bmp.UnlockBits(data); }
        }

        static bool Occluded(int sx, int sy)
        {
            POINT p; p.X = sx; p.Y = sy;
            IntPtr at = N.WindowFromPoint(p);
            if (at == IntPtr.Zero) return true;
            IntPtr root = N.GetAncestor(at, 2 /*GA_ROOT*/);
            return root != hwnd && N.GetAncestor(at, 3) != hwnd;
        }

        static JObj CmdSnap(Dictionary<string, object> c)
        {
            string path = Str(c, "path", null);
            if (string.IsNullOrEmpty(path)) throw new CmdError("bad-arg", "missing 'path'");
            string method = Str(c, "method", "auto").ToLowerInvariant();
            EnsureWindow();
            path = Path.GetFullPath(path);
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string used; bool black;
            double t0 = Ms();
            using (Bitmap bmp = CaptureClient(method, out used, out black))
            {
                using (Bitmap rgb = bmp.Clone(new Rectangle(0, 0, bmp.Width, bmp.Height), PixelFormat.Format24bppRgb))
                    rgb.Save(path, ImageFormat.Png);
                var r = Ok();
                r.Add("path", path.Replace('\\', '/'));
                r.Add("w", bmp.Width); r.Add("h", bmp.Height);
                r.Add("method", used);
                r.Add("black", black);
                r.Add("ms", Math.Round(Ms() - t0, 1));
                if (used == "screen")
                {
                    int x, y, w, h; ClientRect(out x, out y, out w, out h);
                    if (Occluded(x + w / 2, y + h / 2)) r.Add("warning", "screen capture: game window may be covered by another window");
                }
                return r;
            }
        }

        static JObj CmdPixel(Dictionary<string, object> c)
        {
            int cx = ReqInt(c, "x"), cy = ReqInt(c, "y");
            EnsureWindow();
            int sx, sy; ToScreen(cx, cy, out sx, out sy);
            var r = Ok();
            if (!N.IsIconic(hwnd) && !Occluded(sx, sy))
            {
                IntPtr dc = N.GetDC(IntPtr.Zero);
                uint col;
                try { col = N.GetPixel(dc, sx, sy); } finally { N.ReleaseDC(IntPtr.Zero, dc); }
                if (col != 0xFFFFFFFF)
                {
                    r.Add("r", (int)(col & 0xFF)); r.Add("g", (int)((col >> 8) & 0xFF)); r.Add("b", (int)((col >> 16) & 0xFF));
                    r.Add("method", "screen");
                    return r;
                }
            }
            string used; bool black;
            using (Bitmap bmp = CaptureClient("printwindow", out used, out black))
            {
                Color px = bmp.GetPixel(cx, cy);
                r.Add("r", (int)px.R); r.Add("g", (int)px.G); r.Add("b", (int)px.B);
                r.Add("method", used);
                return r;
            }
        }
    }
}
