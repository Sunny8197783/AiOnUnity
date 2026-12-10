// loopback.exe - WASAPI shared-mode loopback recorder for the default render endpoint.
//
// Usage: loopback.exe <out.wav> [--max-seconds N]
//
// Records what the speakers play (eRender / eConsole default endpoint) to a WAV in the device mix
// format (usually 48000 Hz, 2 ch, IEEE float 32, written as WAVE_FORMAT_EXTENSIBLE).
// The timeline is continuous: loopback delivers no packets while nothing plays, so gaps are filled
// with zeros using the packets' QPC timestamps, and the tail is padded up to the stop time. Frame N
// of the file therefore corresponds to epochMs + N * 1000 / rate.
//
// stdout (one JSON object per line, UTF-8, non-ASCII escaped as \uXXXX):
//   {"event":"started","epochMs":..,"rate":48000,"channels":2,"bits":32,"float":true,"qpcMs":..,...}
//     epochMs = Unix ms of sample 0 from GetSystemTimePreciseAsFileTime (precise wall clock).
//     qpcMs   = the same instant on QueryPerformanceCounter in ms == Node process.hrtime.bigint()/1e6.
//   {"event":"stopped","frames":N,"seconds":S,"paddedFrames":P,"path":"..",...}
//   {"event":"error","error":".."}            (exit code 1)
// Stops on a "stop" line on stdin, stdin EOF, Ctrl+C, or --max-seconds.
//
// C# 5 only (built with the .NET Framework 4 csc). See build-loopback.cmd.

using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace AionCapture
{
    // ---------------------------------------------------------------- COM interop (vtable order matters)

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    class MMDeviceEnumeratorCoClass { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams,
            [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        [PreserveSig] int OpenPropertyStore(int stgmAccess, out IntPtr properties);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioClient
    {
        [PreserveSig] int Initialize(int shareMode, int streamFlags, long hnsBufferDuration, long hnsPeriodicity,
            IntPtr pFormat, IntPtr audioSessionGuid);
        [PreserveSig] int GetBufferSize(out uint numBufferFrames);
        [PreserveSig] int GetStreamLatency(out long hnsLatency);
        [PreserveSig] int GetCurrentPadding(out uint numPaddingFrames);
        [PreserveSig] int IsFormatSupported(int shareMode, IntPtr pFormat, out IntPtr closestMatch);
        [PreserveSig] int GetMixFormat(out IntPtr deviceFormat);
        [PreserveSig] int GetDevicePeriod(out long defaultDevicePeriod, out long minimumDevicePeriod);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr eventHandle);
        [PreserveSig] int GetService(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
    }

    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out uint numFramesToRead, out uint flags,
            out ulong devicePosition, out ulong qpcPosition);
        [PreserveSig] int ReleaseBuffer(uint numFramesRead);
        [PreserveSig] int GetNextPacketSize(out uint numFramesInNextPacket);
    }

    static class Native
    {
        [DllImport("kernel32.dll")]
        public static extern void GetSystemTimePreciseAsFileTime(out long fileTime);

        [DllImport("kernel32.dll")]
        public static extern bool QueryPerformanceCounter(out long count);

        [DllImport("kernel32.dll")]
        public static extern bool QueryPerformanceFrequency(out long freq);

        [DllImport("winmm.dll")]
        public static extern uint timeBeginPeriod(uint ms);

        [DllImport("winmm.dll")]
        public static extern uint timeEndPeriod(uint ms);
    }

    // ---------------------------------------------------------------- one opened loopback stream

    sealed class LoopStream : IDisposable
    {
        public IAudioClient Client;
        public IAudioCaptureClient Capture;
        public byte[] FormatBytes;     // raw WAVEFORMATEX(+extension) bytes of the mix format
        public int Rate, Channels, Bits, BlockAlign;
        public bool IsFloat;
        public string DeviceId;

        const int CLSCTX_ALL = 0x17;
        const int AUDCLNT_SHAREMODE_SHARED = 0;
        const int AUDCLNT_STREAMFLAGS_LOOPBACK = 0x00020000;
        static readonly Guid IID_IAudioClient = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
        static readonly Guid IID_IAudioCaptureClient = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
        static readonly Guid SUBTYPE_FLOAT = new Guid("00000003-0000-0010-8000-00aa00389b71");

        public static LoopStream Open()
        {
            var ls = new LoopStream();
            IMMDeviceEnumerator en = (IMMDeviceEnumerator)new MMDeviceEnumeratorCoClass();
            IMMDevice dev;
            Check(en.GetDefaultAudioEndpoint(0 /*eRender*/, 0 /*eConsole*/, out dev), "GetDefaultAudioEndpoint");
            string id;
            if (dev.GetId(out id) == 0) ls.DeviceId = id;

            Guid iid = IID_IAudioClient;
            object o;
            Check(dev.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out o), "IMMDevice.Activate(IAudioClient)");
            ls.Client = (IAudioClient)o;

            IntPtr pFmt;
            Check(ls.Client.GetMixFormat(out pFmt), "GetMixFormat");
            try
            {
                short tag = Marshal.ReadInt16(pFmt, 0);
                ls.Channels = Marshal.ReadInt16(pFmt, 2);
                ls.Rate = Marshal.ReadInt32(pFmt, 4);
                ls.BlockAlign = Marshal.ReadInt16(pFmt, 12);
                ls.Bits = Marshal.ReadInt16(pFmt, 14);
                int cb = (tag == 1 || tag == 3) ? 0 : (ushort)Marshal.ReadInt16(pFmt, 16);
                if (tag == unchecked((short)0xFFFE) && cb < 22) cb = 22;
                int total = 18 + cb;
                ls.FormatBytes = new byte[total];
                Marshal.Copy(pFmt, ls.FormatBytes, 0, total);
                if (tag == 1 || tag == 3) { ls.FormatBytes[16] = 0; ls.FormatBytes[17] = 0; }
                if (tag == 3) ls.IsFloat = true;
                else if (tag == unchecked((short)0xFFFE))
                {
                    byte[] g = new byte[16];
                    Array.Copy(ls.FormatBytes, 24, g, 0, 16);
                    ls.IsFloat = new Guid(g) == SUBTYPE_FLOAT;
                }

                // 1 s buffer: generous so a slow poll (tight RAM, paging) never overruns.
                Check(ls.Client.Initialize(AUDCLNT_SHAREMODE_SHARED, AUDCLNT_STREAMFLAGS_LOOPBACK,
                    10000000L, 0, pFmt, IntPtr.Zero), "IAudioClient.Initialize(loopback)");
            }
            finally
            {
                Marshal.FreeCoTaskMem(pFmt);
            }

            Guid iidCap = IID_IAudioCaptureClient;
            object oc;
            Check(ls.Client.GetService(ref iidCap, out oc), "GetService(IAudioCaptureClient)");
            ls.Capture = (IAudioCaptureClient)oc;
            Marshal.ReleaseComObject(dev);
            Marshal.ReleaseComObject(en);
            return ls;
        }

        public bool SameFormat(LoopStream other)
        {
            if (other.FormatBytes.Length != FormatBytes.Length) return false;
            for (int i = 0; i < FormatBytes.Length; i++)
                if (other.FormatBytes[i] != FormatBytes[i]) return false;
            return true;
        }

        public void Dispose()
        {
            try { if (Client != null) Client.Stop(); } catch { }
            try { if (Capture != null) Marshal.ReleaseComObject(Capture); } catch { }
            try { if (Client != null) Marshal.ReleaseComObject(Client); } catch { }
            Capture = null; Client = null;
        }

        public static void Check(int hr, string what)
        {
            if (hr < 0) throw new Exception(what + " failed: 0x" + hr.ToString("X8"));
        }
    }

    // ---------------------------------------------------------------- WAV writer with periodic header patching

    sealed class WavWriter : IDisposable
    {
        FileStream fs;
        long riffSizePos, factPos, dataSizePos, dataStart;
        int blockAlign;
        public long Frames;

        public WavWriter(string path, byte[] fmt, int blockAlign, bool isFloat)
        {
            this.blockAlign = blockAlign;
            fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 16);
            WriteAscii("RIFF"); riffSizePos = fs.Position; WriteU32(0); WriteAscii("WAVE");
            WriteAscii("fmt "); WriteU32((uint)fmt.Length); fs.Write(fmt, 0, fmt.Length);
            if ((fmt.Length & 1) == 1) fs.WriteByte(0);
            // 'fact' is required for non-PCM formats; harmless for readers that ignore it.
            WriteAscii("fact"); WriteU32(4); factPos = fs.Position; WriteU32(0);
            WriteAscii("data"); dataSizePos = fs.Position; WriteU32(0);
            dataStart = fs.Position;
        }

        void WriteAscii(string s) { byte[] b = Encoding.ASCII.GetBytes(s); fs.Write(b, 0, b.Length); }
        void WriteU32(uint v) { fs.Write(BitConverter.GetBytes(v), 0, 4); }

        public void Write(byte[] buf, int frames)
        {
            fs.Write(buf, 0, frames * blockAlign);
            Frames += frames;
        }

        static byte[] zero = new byte[1 << 16];
        public void WriteZeros(long frames)
        {
            long bytes = frames * blockAlign;
            while (bytes > 0)
            {
                int n = (int)Math.Min(bytes, zero.Length);
                fs.Write(zero, 0, n);
                bytes -= n;
            }
            Frames += frames;
        }

        public void PatchHeader()
        {
            long end = fs.Position;
            long dataBytes = end - dataStart;
            uint dataSize = (uint)Math.Min(dataBytes, uint.MaxValue - 64);
            fs.Position = riffSizePos; WriteU32((uint)Math.Min(end - 8, uint.MaxValue));
            fs.Position = factPos; WriteU32((uint)Math.Min(Frames, uint.MaxValue));
            fs.Position = dataSizePos; WriteU32(dataSize);
            fs.Position = end;
            fs.Flush();
        }

        public void Dispose()
        {
            if (fs == null) return;
            try { PatchHeader(); } catch { }
            fs.Dispose();
            fs = null;
        }
    }

    // ---------------------------------------------------------------- program

    static class Program
    {
        static volatile bool stopRequested;
        static volatile string stopReason = "";
        static StreamWriter stdout;
        static readonly object outLock = new object();

        const uint AUDCLNT_BUFFERFLAGS_DATA_DISCONTINUITY = 0x1;
        const uint AUDCLNT_BUFFERFLAGS_SILENT = 0x2;
        const uint AUDCLNT_BUFFERFLAGS_TIMESTAMP_ERROR = 0x4;
        const int AUDCLNT_E_DEVICE_INVALIDATED = unchecked((int)0x88890004);
        const int AUDCLNT_S_BUFFER_EMPTY = 0x08890001;

        static long qpcFreq;
        static readonly bool debug = Environment.GetEnvironmentVariable("LOOPBACK_DEBUG") == "1";
        static int debugLines;
        static long Qpc100ns()
        {
            long c; Native.QueryPerformanceCounter(out c);
            // split to avoid overflow: c * 1e7 / f
            return (c / qpcFreq) * 10000000L + (c % qpcFreq) * 10000000L / qpcFreq;
        }

        [MTAThread]
        static int Main(string[] args)
        {
            stdout = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false));
            stdout.AutoFlush = true;

            string outPath = null;
            double maxSeconds = 0;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--max-seconds" && i + 1 < args.Length)
                {
                    if (!double.TryParse(args[++i], NumberStyles.Float, CultureInfo.InvariantCulture, out maxSeconds) || maxSeconds <= 0)
                        return Fail("bad --max-seconds value");
                }
                else if (a == "-h" || a == "--help" || a == "/?")
                {
                    Console.Error.WriteLine("usage: loopback.exe <out.wav> [--max-seconds N]   (stop: 'stop' line on stdin, stdin EOF, Ctrl+C)");
                    return 2;
                }
                else if (a.StartsWith("--")) return Fail("unknown option " + a);
                else if (outPath == null) outPath = a;
                else return Fail("unexpected argument " + a);
            }
            if (outPath == null) return Fail("usage: loopback.exe <out.wav> [--max-seconds N]");

            Native.QueryPerformanceFrequency(out qpcFreq);
            Native.timeBeginPeriod(1);
            try { return Run(Path.GetFullPath(outPath), maxSeconds); }
            catch (Exception ex) { return Fail(ex.Message); }
            finally { Native.timeEndPeriod(1); }
        }

        static int Run(string path, double maxSeconds)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            Console.CancelKeyPress += delegate(object s, ConsoleCancelEventArgs e)
            {
                e.Cancel = true; stopReason = "ctrl-c"; stopRequested = true;
            };
            var stdinThread = new Thread(StdinLoop);
            stdinThread.IsBackground = true;
            stdinThread.Start();

            LoopStream ls = LoopStream.Open();
            WavWriter wav = null;
            long padded = 0, trimmed = 0, silentFlag = 0;
            int discontinuities = 0, reopens = 0, tsErrors = 0;
            string error = null;
            try
            {
                wav = new WavWriter(path, ls.FormatBytes, ls.BlockAlign, ls.IsFloat);
                int rate = ls.Rate;
                long tol = rate / 500;            // 2 ms: pad/trim only beyond this (qpcPos jitter is well below 1 ms)
                byte[] buf = new byte[rate * ls.BlockAlign]; // 1 s of audio, grown if needed

                // Wall-clock anchor: pair a precise UTC time with QPC, taking the tightest of a few samples.
                long anchorQpc = 0, anchorFt = 0, best = long.MaxValue;
                for (int i = 0; i < 8; i++)
                {
                    long q0 = Qpc100ns(); long ft; Native.GetSystemTimePreciseAsFileTime(out ft); long q1 = Qpc100ns();
                    if (q1 - q0 < best) { best = q1 - q0; anchorQpc = (q0 + q1) / 2; anchorFt = ft; }
                }
                const long FT_UNIX_EPOCH = 116444736000000000L;

                LoopStream.Check(ls.Client.Start(), "IAudioClient.Start");
                long t0 = Qpc100ns();               // timeline origin: sample 0 == t0
                double epochMs = (anchorFt - FT_UNIX_EPOCH) / 10000.0 + (t0 - anchorQpc) / 10000.0;
                long maxFrames = maxSeconds > 0 ? (long)Math.Round(maxSeconds * rate) : long.MaxValue;

                Emit("{\"event\":\"started\",\"epochMs\":" + Num(Math.Round(epochMs, 3)) +
                     ",\"rate\":" + rate + ",\"channels\":" + ls.Channels + ",\"bits\":" + ls.Bits +
                     ",\"float\":" + (ls.IsFloat ? "true" : "false") +
                     ",\"blockAlign\":" + ls.BlockAlign +
                     // Same instant on the QPC clock, in ms. Node's process.hrtime.bigint()/1e6 is QPC-based
                     // too, so this is the drift-free way to align with other recorders (Date.now() on Windows
                     // lags the precise system time by 0..16 ms).
                     ",\"qpcMs\":" + Num(t0 / 10000.0) +
                     ",\"device\":" + Str(ls.DeviceId ?? "") + ",\"path\":" + Str(path) + "}");

                long lastPatch = t0;
                while (true)
                {
                    long now = Qpc100ns();
                    if (!stopRequested && maxSeconds > 0 && (now - t0) >= (long)(maxSeconds * 10000000.0))
                    {
                        stopReason = "max-seconds"; stopRequested = true;
                    }
                    bool finalDrain = stopRequested;

                    // drain all available packets
                    int hr = 0;
                    while (true)
                    {
                        uint next;
                        hr = ls.Capture.GetNextPacketSize(out next);
                        if (hr < 0 || next == 0) break;

                        IntPtr data; uint frames, flags; ulong devPos, qpcPos;
                        hr = ls.Capture.GetBuffer(out data, out frames, out flags, out devPos, out qpcPos);
                        if (hr < 0) break;
                        if (hr == AUDCLNT_S_BUFFER_EMPTY || frames == 0) { ls.Capture.ReleaseBuffer(0); break; }

                        if ((flags & AUDCLNT_BUFFERFLAGS_DATA_DISCONTINUITY) != 0) discontinuities++;
                        if (debug && debugLines < 400)
                        {
                            debugLines++;
                            long arr = Qpc100ns();
                            Console.Error.WriteLine("pkt frames=" + frames + " flags=" + flags +
                                " qpcPos@" + Num(((long)qpcPos - t0) / 10000.0) + "ms arrived@" + Num((arr - t0) / 10000.0) +
                                "ms written@" + Num(wav.Frames * 1000.0 / rate) + "ms");
                        }
                        long skip = 0;
                        if ((flags & AUDCLNT_BUFFERFLAGS_TIMESTAMP_ERROR) != 0 || qpcPos == 0) tsErrors++;
                        else
                        {
                            long expected = (long)Math.Round(((long)qpcPos - t0) * (double)rate / 10000000.0);
                            long diff = expected - wav.Frames;
                            if (diff > tol)
                            {
                                long pad = Math.Min(diff, maxFrames - wav.Frames);
                                if (pad > 0) { wav.WriteZeros(pad); padded += pad; }
                            }
                            else if (diff < -tol)
                            {
                                skip = Math.Min((long)frames, -diff);   // packet overlaps what we wrote: drop its head
                                trimmed += skip;
                            }
                        }

                        long keep = (long)frames - skip;
                        if (wav.Frames + keep > maxFrames) keep = Math.Max(0, maxFrames - wav.Frames);
                        if (keep > 0)
                        {
                            if ((flags & AUDCLNT_BUFFERFLAGS_SILENT) != 0)
                            {
                                wav.WriteZeros(keep); silentFlag += keep;
                            }
                            else
                            {
                                int bytes = (int)keep * ls.BlockAlign;
                                if (buf.Length < bytes) buf = new byte[bytes];
                                Marshal.Copy(new IntPtr(data.ToInt64() + skip * ls.BlockAlign), buf, 0, bytes);
                                wav.Write(buf, (int)keep);
                            }
                        }
                        ls.Capture.ReleaseBuffer(frames);
                    }

                    if (hr == AUDCLNT_E_DEVICE_INVALIDATED && !finalDrain)
                    {
                        // Default output changed (headphones etc.). Reopen; continue only if the format is identical.
                        LoopStream nls = null;
                        for (int attempt = 0; attempt < 20 && nls == null && !stopRequested; attempt++)
                        {
                            Thread.Sleep(100);
                            try { nls = LoopStream.Open(); } catch { nls = null; }
                        }
                        if (nls == null) { error = "audio device invalidated and could not be reopened"; break; }
                        if (!ls.SameFormat(nls))
                        {
                            nls.Dispose();
                            error = "default audio device changed to a different mix format; recording stopped";
                            break;
                        }
                        ls.Dispose();
                        ls = nls;
                        LoopStream.Check(ls.Client.Start(), "IAudioClient.Start (reopen)");
                        reopens++;
                        continue;   // gap is padded from the next packet's timestamp
                    }
                    else if (hr < 0 && hr != AUDCLNT_E_DEVICE_INVALIDATED)
                    {
                        error = "capture failed: 0x" + hr.ToString("X8");
                        break;
                    }

                    if (finalDrain) break;

                    // While nothing plays, keep the file growing with silence up to (now - 300 ms). Packets reach
                    // us within a few ms of their qpcPosition, so the margin never cuts into real audio; it keeps
                    // the WAV usable (header patched every second) even if the process is killed.
                    long safeFrames = (long)((now - t0 - 3000000L) * (double)rate / 10000000.0);
                    if (safeFrames > maxFrames) safeFrames = maxFrames;
                    if (safeFrames - wav.Frames > rate / 10)
                    {
                        long p = safeFrames - wav.Frames; wav.WriteZeros(p); padded += p;
                    }

                    if (now - lastPatch > 10000000L) { wav.PatchHeader(); lastPatch = now; }
                    Thread.Sleep(5);
                }

                // Pad the tail so the file length equals the elapsed time up to the stop moment.
                long endFrames = (long)Math.Round((Qpc100ns() - t0) * (double)rate / 10000000.0);
                if (endFrames > maxFrames) endFrames = maxFrames;
                if (endFrames > wav.Frames) { long p = endFrames - wav.Frames; wav.WriteZeros(p); padded += p; }

                long total = wav.Frames;
                wav.Dispose();
                wav = null;

                if (error != null)
                {
                    Emit("{\"event\":\"error\",\"error\":" + Str(error) + ",\"frames\":" + total + ",\"path\":" + Str(path) + "}");
                    return 1;
                }
                Emit("{\"event\":\"stopped\",\"frames\":" + total +
                     ",\"seconds\":" + Num(Math.Round(total / (double)rate, 4)) +
                     ",\"paddedFrames\":" + padded +
                     ",\"path\":" + Str(path) +
                     ",\"reason\":" + Str(stopReason) +
                     ",\"silentFlagFrames\":" + silentFlag +
                     ",\"trimmedFrames\":" + trimmed +
                     ",\"discontinuities\":" + discontinuities +
                     ",\"timestampErrors\":" + tsErrors +
                     ",\"reopens\":" + reopens + "}");
                return 0;
            }
            finally
            {
                if (wav != null) wav.Dispose();
                ls.Dispose();
            }
        }

        static void StdinLoop()
        {
            try
            {
                var r = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
                string line;
                while ((line = r.ReadLine()) != null)
                {
                    string t = line.Trim().Trim('"').ToLowerInvariant();
                    if (t == "stop" || t == "q" || t == "quit" || t.Contains("\"stop\""))
                    {
                        stopReason = "stdin-stop"; stopRequested = true; return;
                    }
                }
                if (!stopRequested) stopReason = "stdin-eof";
                stopRequested = true;
            }
            catch
            {
                if (!stopRequested) stopReason = "stdin-error";
                stopRequested = true;
            }
        }

        static int Fail(string msg)
        {
            Emit("{\"event\":\"error\",\"error\":" + Str(msg) + "}");
            return 1;
        }

        static void Emit(string json)
        {
            lock (outLock) { stdout.WriteLine(json); stdout.Flush(); }
        }

        static string Num(double d) { return d.ToString("0.####", CultureInfo.InvariantCulture); }

        static string Str(string s)
        {
            var sb = new StringBuilder(s.Length + 2);
            sb.Append('"');
            foreach (char c in s)
            {
                if (c == '"') sb.Append("\\\"");
                else if (c == '\\') sb.Append("\\\\");
                else if (c < 0x20 || c > 0x7E) sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            sb.Append('"');
            return sb.ToString();
        }
    }
}
