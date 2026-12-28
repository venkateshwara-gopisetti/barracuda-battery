// Tests.cs - parser and alert tests using replies captured from the headset.
//   Tests.exe           run tests
//   Tests.exe --live    read the real headset once, using the same code as the tray app
//   Tests.exe --icons   write icon_preview.png
using System;
using System.Collections.Generic;
using System.Drawing;

static class Tests
{
    static int failures;

    static void Check(string name, object expected, object actual)
    {
        if (object.Equals(expected, actual)) return;
        failures++;
        Console.WriteLine("FAIL {0}: expected {1}, got {2}", name, expected, actual);
    }

    static byte[] Frame(string hex)
    {
        byte[] b = new byte[64];
        string[] p = hex.Split(' ');
        for (int i = 0; i < p.Length; i++) b[i] = Convert.ToByte(p[i], 16);
        return b;
    }

    static string Parse(string hex)
    {
        byte[] f = Frame(hex);
        List<string> s = new List<string>();
        foreach (Record r in Protocol.Parse(f, f.Length))
            s.Add(string.Format("{0:x2}/{1}/{2}", r.Param, r.Status, r.Value));
        return string.Join(",", s.ToArray());
    }

    static Reading Ok(int percent, bool charging)
    {
        return new Reading(LinkState.Ok, percent, charging);
    }

    static int Main(string[] args)
    {
        if (Array.IndexOf(args, "--live") >= 0)
        {
            using (Headset h = new Headset())
            {
                Reading r = h.Read();
                Console.WriteLine(r.Describe());
                return r.State == LinkState.Ok ? 0 : 1;
            }
        }
        if (Array.IndexOf(args, "--icons") >= 0)
        {
            Reading[] all = { Ok(100, false), Ok(74, false), Ok(15, false), Ok(50, true),
                              new Reading(LinkState.HeadsetOff, 0, false) };
            using (Bitmap sheet = new Bitmap(all.Length * 40, 80))
            using (Graphics g = Graphics.FromImage(sheet))
            {
                g.Clear(Color.FromArgb(32, 32, 32));
                g.FillRectangle(Brushes.WhiteSmoke, 0, 40, sheet.Width, 40);
                for (int i = 0; i < all.Length; i++)
                {
                    using (Bitmap b = IconArt.Draw(all[i], 32)) g.DrawImage(b, i * 40 + 4, 4);
                    using (Bitmap b = IconArt.Draw(all[i], 32, true)) g.DrawImage(b, i * 40 + 4, 44);
                }
                sheet.Save("icon_preview.png");
            }
            return 0;
        }

        Check("battery reply", "21/1/74",
            Parse("02 0e 50 49 08 cd a6 3b 06 00 04 00 21 01 01 4a"));
        Check("charging reply", "2a/1/0",
            Parse("02 0e 50 49 08 ce 68 3d 06 00 04 00 2a 01 01 00"));
        Check("pushed link state, two records", "20/2/1",
            Parse("02 1c 50 49 11 f6 d9 46 bb 00 04 00 04 01 00 32 50 49 08 f7 d9 46 bb 00 04 00 20 02 01 01"));
        Check("remote-mode ack is not a value", "",
            Parse("02 0d 50 49 01 c0 ac 0c 06 00 03 00 0e 80 00 01"));
        Check("unrelated report", "", Parse("01 00 00"));

        byte[] q = Protocol.Query(64, Protocol.Battery);
        Check("query bytes", "02-80-08-00-00-50-41-08-00-03-21-00-00", BitConverter.ToString(q, 0, 13));
        byte[] on = Protocol.Remote(64, true);
        Check("remote bytes", "02-80-07-00-00-50-41-0E-00-02-E1-01-00", BitConverter.ToString(on, 0, 13));

        LowBatteryAlert a = new LowBatteryAlert();
        Check("above threshold", false, a.ShouldNotify(Ok(21, false)));
        Check("first low", true, a.ShouldNotify(Ok(20, false)));
        Check("only once", false, a.ShouldNotify(Ok(18, false)));
        Check("off keeps state", false, a.ShouldNotify(new Reading(LinkState.HeadsetOff, 0, false)));
        Check("still only once", false, a.ShouldNotify(Ok(18, false)));
        Check("charging resets", false, a.ShouldNotify(Ok(18, true)));
        Check("low again", true, a.ShouldNotify(Ok(18, false)));

        Check("text", "Barracuda: 74%", Ok(74, false).Describe());
        Check("text charging", "Barracuda: 74%, charging", Ok(74, true).Describe());

        Console.WriteLine(failures == 0 ? "All tests passed." : failures + " test(s) failed.");
        return failures == 0 ? 0 : 1;
    }
}
