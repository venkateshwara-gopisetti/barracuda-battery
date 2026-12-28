// BarracudaProbe.cs - passive, read-only HID listener for Razer dongles.
//
// Step 1: lists every HID interface the Razer dongle exposes.
// Step 2: listens on all of them and prints any reports the dongle sends,
//         so you can see whether battery / charging data arrives on its own.
//
// Listening writes nothing to the device. --battery turns on the dongle's "remote
// mode" (wakes the radio link), sends three GET requests (connection, battery,
// charging), then turns remote mode off. No settings or pairing commands.
//
// Uses only Win32 (hid.dll, setupapi.dll, kernel32.dll) and .NET Framework 4.x,
// both of which ship with Windows. Build with build.bat (no SDK needed).
//
// Usage:
//   BarracudaProbe.exe          list + listen
//   BarracudaProbe.exe --list   list only
//   BarracudaProbe.exe --battery   ask the headset for its battery level
// Ctrl+C to stop. Everything is also appended to probe_log.txt.
//
// Note: written for C# 5 so the compiler bundled with Windows can build it.

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

static class Program
{
    const string LogFile = "probe_log.txt";
    static readonly object LogLock = new object();

    static void Log(string msg)
    {
        string line = DateTime.Now.ToString("HH:mm:ss.fff") + "  " + msg;
        lock (LogLock)
        {
            Console.WriteLine(line);
            try { File.AppendAllText(LogFile, line + Environment.NewLine); } catch (IOException) { }
        }
    }

    static string Hex(byte[] data, int count)
    {
        StringBuilder sb = new StringBuilder(count * 3);
        for (int i = 0; i < count; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(data[i].ToString("x2"));
        }
        return sb.ToString();
    }

    static void Listen(int idx, HidInfo d)
    {
        string tag = string.Format("[{0}] up=0x{1:x4}", idx, d.UsagePage);

        if (d.InLen == 0)
        {
            Log(tag + " has no input reports - skipping");
            return;
        }

        SafeFileHandle h = Native.CreateFile(d.Path, Native.GENERIC_READ,
            Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
        if (h.IsInvalid)
        {
            // Windows blocks reading keyboard/mouse-class interfaces; that's expected.
            Log(string.Format("{0} cannot open (Win32 error {1}) - skipping", tag, Marshal.GetLastWin32Error()));
            return;
        }

        Log(tag + " listening");
        byte[] buf = new byte[d.InLen];
        byte[] last = null;
        using (h)
        {
            while (true)
            {
                uint n;
                if (!Native.ReadFile(h, buf, (uint)buf.Length, out n, IntPtr.Zero))
                {
                    Log(string.Format("{0} read failed (Win32 error {1}) - dongle unplugged?", tag,
                        Marshal.GetLastWin32Error()));
                    return;
                }
                int count = (int)n;
                bool changed = last == null || last.Length != count;
                for (int i = 0; !changed && i < count; i++)
                    if (last[i] != buf[i]) changed = true;

                if (changed)
                {
                    Log(string.Format("{0} len={1,3}  {2}", tag, count, Hex(buf, count)));
                    last = new byte[count];
                    Array.Copy(buf, last, count);
                }
            }
        }
    }

    static void Send(SafeFileHandle w, byte[] frame)
    {
        uint written;
        if (!Native.WriteFile(w, frame, (uint)frame.Length, out written, IntPtr.Zero))
            Log("  send failed, Win32 error " + Marshal.GetLastWin32Error());
    }

    // "Remote mode" on/off: wakes the radio link so the headset answers queries.
    static void SendRemote(SafeFileHandle w, int size, bool on)
    {
        byte[] f = Protocol.Remote(size, on);
        Log(string.Format("send remote {0}: {1}", on ? "on" : "off", Hex(f, 13)));
        Send(w, f);
        Thread.Sleep(35);
    }

    // Frame layout used by Razer "PA" headsets (see github.com/dbeilin/webzer):
    // report id 02, then 80 <len> 00 00 'P' 'A' 08 00 <03 = get> <param>.
    static int QueryBattery(List<HidInfo> devs)
    {
        HidInfo d = devs.Find(delegate(HidInfo x) { return x.UsagePage == 0xff00 && x.OutLen == 64; });
        if (d == null) { Log("No vendor channel found."); return 1; }

        SafeFileHandle h = Native.CreateFile(d.Path, Native.GENERIC_READ | Native.GENERIC_WRITE,
            Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
        if (h.IsInvalid) { Log("Cannot open vendor channel, Win32 error " + Marshal.GetLastWin32Error()); return 1; }

        // Windows runs one operation at a time per synchronous handle, so writes get their own.
        SafeFileHandle w = Native.CreateFile(d.Path, Native.GENERIC_WRITE,
            Native.FILE_SHARE_READ | Native.FILE_SHARE_WRITE, IntPtr.Zero, Native.OPEN_EXISTING, 0, IntPtr.Zero);
        if (w.IsInvalid) { Log("Cannot open for writing, Win32 error " + Marshal.GetLastWin32Error()); return 1; }

        Thread reader = new Thread(delegate()
        {
            byte[] r = new byte[d.InLen];
            uint n;
            while (Native.ReadFile(h, r, (uint)r.Length, out n, IntPtr.Zero))
                Log("  recv " + Hex(r, (int)n));
        });
        reader.IsBackground = true;
        reader.Start();

        byte[] parameters = { 0x20, 0x21, 0x2a };
        string[] names = { "connection", "battery", "charging" };
        try
        {
            SendRemote(w, d.OutLen, true); // the first frame only wakes the radio link
            for (int i = 0; i < parameters.Length; i++)
            {
                SendRemote(w, d.OutLen, true);
                byte[] q = Protocol.Query(d.OutLen, parameters[i]);
                Log(string.Format("send {0} request: {1}", names[i], Hex(q, 13)));
                Send(w, q);
                Thread.Sleep(500);
            }
        }
        finally
        {
            SendRemote(w, d.OutLen, false); // put the dongle back the way it was
        }
        Thread.Sleep(300);
        return 0; // process exit ends the blocked reader and closes the handle
    }

    static int Main(string[] args)
    {
        bool listOnly = Array.IndexOf(args, "--list") >= 0;

        List<HidInfo> devs = Hid.Enumerate();
        if (devs.Count == 0)
        {
            Log("No Razer HID devices found. Is the dongle plugged in?");
            return 1;
        }

        Log(string.Format("Found {0} Razer HID interface(s):", devs.Count));
        for (int i = 0; i < devs.Count; i++)
        {
            HidInfo d = devs[i];
            Log(string.Format(
                "  [{0}] PID=0x{1:x4}  product='{2}'  usage_page=0x{3:x4}  usage=0x{4:x4}  in={5} out={6} feature={7}",
                i, d.Pid, d.Product, d.UsagePage, d.Usage, d.InLen, d.OutLen, d.FeatLen));
            Log("       path=" + d.Path);
        }
        if (listOnly) return 0;
        if (Array.IndexOf(args, "--battery") >= 0) return QueryBattery(devs);

        Log("");
        Log("Listening on all interfaces. Now, one at a time, ~10 s apart:");
        Log("  1) turn headset OFF   2) turn it ON   3) plug in charger");
        Log("  4) unplug charger     5) press mute / volume buttons");
        Log("Only reports that CHANGE are printed. Ctrl+C to stop.");
        Log("");

        Console.CancelKeyPress += delegate { Log("Stopped."); };

        // One listener per interface. If the dongle drops and comes back, start a new one.
        Dictionary<string, Thread> listeners = new Dictionary<string, Thread>();
        while (true)
        {
            for (int i = 0; i < devs.Count; i++)
            {
                int idx = i;
                HidInfo d = devs[i];
                Thread t;
                if (listeners.TryGetValue(d.Path, out t) && t.IsAlive) continue;
                t = new Thread(delegate() { Listen(idx, d); });
                t.IsBackground = true;
                t.Start();
                listeners[d.Path] = t;
            }
            Thread.Sleep(1000);
            devs = Hid.Enumerate();
        }
    }
}
