// Protocol.cs - frame building and parsing. No device access.
using System.Collections.Generic;

enum LinkState { NoDongle, NoReply, HeadsetOff, Ok }

class Reading
{
    public readonly LinkState State;
    public readonly int Percent;
    public readonly bool Charging;

    public Reading(LinkState state, int percent, bool charging)
    {
        State = state;
        Percent = percent;
        Charging = charging;
    }

    public string Describe()
    {
        switch (State)
        {
            case LinkState.NoDongle: return "Barracuda: dongle not found";
            case LinkState.NoReply: return "Barracuda: no reply";
            case LinkState.HeadsetOff: return "Barracuda: headset off";
            default: return "Barracuda: " + Percent + "%" + (Charging ? ", charging" : "");
        }
    }
}

struct Record
{
    public byte Param, Status, Value;
}

static class Protocol
{
    public const byte Link = 0x20, Battery = 0x21, Charging = 0x2a;
    public const byte Reply = 1, Push = 2;

    static byte[] Frame(int size, byte len, byte cls, byte type, byte param, byte value)
    {
        byte[] f = new byte[size];
        f[0] = 0x02; f[1] = 0x80; f[2] = len; f[5] = 0x50; f[6] = 0x41; f[7] = cls;
        f[9] = type; f[10] = param; f[11] = value;
        return f;
    }

    public static byte[] Query(int size, byte param)
    {
        return Frame(size, 0x08, 0x08, 0x03, param, 0);
    }

    // "Remote mode" wakes the radio link so the headset answers queries.
    public static byte[] Remote(int size, bool on)
    {
        return Frame(size, 0x07, 0x0e, 0x02, 0xe1, (byte)(on ? 1 : 0));
    }

    // Value records look like: 50 49 08 <4 bytes> 00 04 00 <param> <status> <len> <value>
    public static List<Record> Parse(byte[] d, int count)
    {
        List<Record> found = new List<Record>();
        if (count < 2 || d[0] != 0x02) return found;
        for (int o = 2; o + 14 <= count; o++)
        {
            if (d[o] != 0x50 || d[o + 1] != 0x49 || d[o + 2] != 0x08) continue;
            if (d[o + 8] != 0x04 || d[o + 12] < 1) continue;
            Record r = new Record();
            r.Param = d[o + 10];
            r.Status = d[o + 11];
            r.Value = d[o + 13];
            found.Add(r);
            o += 13;
        }
        return found;
    }
}

// Notify once when the battery reaches 20%; re-arm after charging or recovering.
class LowBatteryAlert
{
    public const int Threshold = 20;
    bool notified;

    public bool ShouldNotify(Reading r)
    {
        if (r.State != LinkState.Ok) return false;
        if (r.Charging || r.Percent > Threshold + 5) { notified = false; return false; }
        if (notified || r.Percent > Threshold) return false;
        notified = true;
        return true;
    }
}
