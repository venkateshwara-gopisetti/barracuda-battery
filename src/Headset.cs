// Headset.cs - talks to the dongle's vendor channel. Only sends the GET requests
// in Protocol.cs, wrapped in remote mode on/off.
using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.Win32.SafeHandles;

class Headset : IDisposable
{
    const ushort DonglePid = 0x0550;

    // Raised when the headset connects or disconnects on its own.
    public event Action LinkChanged;

    readonly object gate = new object();
    readonly Dictionary<byte, byte> replies = new Dictionary<byte, byte>();
    SafeFileHandle reader, writer;
    Thread readThread;
    int reportLength;

    public Reading Read()
    {
        if (!Open()) return Result(LinkState.NoDongle);
        try
        {
            SetRemote(true);
            byte? link = Ask(Protocol.Link);
            if (link == null) return Result(LinkState.NoReply);
            if (link == 0) return Result(LinkState.HeadsetOff);
            byte? percent = Ask(Protocol.Battery);
            if (percent == null) return Result(LinkState.NoReply);
            byte? charging = Ask(Protocol.Charging);
            return new Reading(LinkState.Ok, Math.Min((int)percent.Value, 100), charging.GetValueOrDefault() != 0);
        }
        finally
        {
            SetRemote(false);
        }
    }

    static Reading Result(LinkState state)
    {
        return new Reading(state, 0, false);
    }

    bool Open()
    {
        if (readThread != null && readThread.IsAlive) return true;
        Dispose();

        HidInfo d = Hid.Enumerate().Find(delegate(HidInfo x)
        {
            return x.Pid == DonglePid && x.UsagePage == 0xff00 && x.OutLen > 0;
        });
        if (d == null) return false;

        // Windows runs one operation at a time per synchronous handle, so read and write get their own.
        reader = Hid.OpenHandle(d.Path, Native.GENERIC_READ);
        writer = Hid.OpenHandle(d.Path, Native.GENERIC_WRITE);
        if (reader.IsInvalid || writer.IsInvalid) { Dispose(); return false; }

        reportLength = d.OutLen;
        SafeFileHandle handle = reader;
        int inLength = d.InLen;
        readThread = new Thread(delegate() { ReadLoop(handle, inLength); });
        readThread.IsBackground = true;
        readThread.Start();
        return true;
    }

    void ReadLoop(SafeFileHandle handle, int length)
    {
        byte[] buffer = new byte[length];
        uint read;
        try
        {
            while (Native.ReadFile(handle, buffer, (uint)buffer.Length, out read, IntPtr.Zero))
            {
                foreach (Record r in Protocol.Parse(buffer, (int)read))
                {
                    if (r.Status == Protocol.Reply)
                    {
                        lock (gate) { replies[r.Param] = r.Value; System.Threading.Monitor.PulseAll(gate); }
                    }
                    else if (r.Status == Protocol.Push && r.Param == Protocol.Link)
                    {
                        Action changed = LinkChanged;
                        if (changed != null) changed();
                    }
                }
            }
        }
        catch (ObjectDisposedException) { }
    }

    byte? Ask(byte param)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            lock (gate) replies.Remove(param);
            SetRemote(true);
            Send(Protocol.Query(reportLength, param));
            lock (gate)
            {
                if (!replies.ContainsKey(param)) System.Threading.Monitor.Wait(gate, 400);
                byte value;
                if (replies.TryGetValue(param, out value)) return value;
            }
        }
        return null;
    }

    void SetRemote(bool on)
    {
        Send(Protocol.Remote(reportLength, on));
        Thread.Sleep(35);
    }

    // A failed write (dongle unplugged) just leads to "no reply"; the next Read reopens.
    void Send(byte[] frame)
    {
        uint written;
        if (writer != null && !writer.IsClosed)
            Native.WriteFile(writer, frame, (uint)frame.Length, out written, IntPtr.Zero);
    }

    public void Dispose()
    {
        if (reader != null) reader.Dispose();
        if (writer != null) writer.Dispose();
        reader = writer = null;
        readThread = null;
    }
}
