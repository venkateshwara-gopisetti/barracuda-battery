// IconArt.cs - draws the tray icon: a headset inside a ring that shows the battery level.
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

static class IconArt
{
    public static Bitmap Draw(Reading r, int size, bool lightTaskbar = false)
    {
        bool ok = r.State == LinkState.Ok;
        // Solid colours: see-through ones turn muddy at tray size.
        Color ink = lightTaskbar ? Color.FromArgb(32, 32, 32) : Color.White;
        Color faded = lightTaskbar ? Color.FromArgb(170, 170, 170) : Color.FromArgb(115, 115, 115);
        Color level = lightTaskbar ? Color.FromArgb(24, 150, 40) : Color.FromArgb(68, 214, 44);
        if (r.Charging) level = Color.FromArgb(50, 160, 255);
        else if (r.Percent <= LowBatteryAlert.Threshold) level = Color.FromArgb(255, 70, 70);

        Bitmap b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(b))
        using (Pen track = new Pen(faded, 2f))
        using (Pen arc = new Pen(level, 2f))
        using (Pen band = new Pen(ok ? ink : faded, 2f))
        using (Brush cups = new SolidBrush(ok ? ink : faded))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half; // whole numbers fall on pixel edges
            g.ScaleTransform(size / 16f, size / 16f); // 16 x 16 grid: the tray size at 100% scaling
            g.DrawEllipse(track, 1, 1, 14, 14);
            if (ok) g.DrawArc(arc, 1, 1, 14, 14, -90, 360f * r.Percent / 100);
            g.DrawArc(band, 5, 5, 6, 6, 180, 180);
            g.FillRectangle(cups, 4, 8, 2, 4);
            g.FillRectangle(cups, 10, 8, 2, 4);
        }
        return b;
    }

    // Bitmap.GetHicon mangles soft edges, so build a 32-bit .ico in memory instead.
    public static Icon ToIcon(Bitmap b)
    {
        int w = b.Width, h = b.Height;
        int maskStride = (w + 31) / 32 * 4;
        int imageLength = 40 + w * h * 4 + maskStride * h;
        using (MemoryStream stream = new MemoryStream())
        using (BinaryWriter o = new BinaryWriter(stream))
        {
            // directory: reserved, type 1 = icon, one image
            o.Write((short)0); o.Write((short)1); o.Write((short)1);
            o.Write((byte)w); o.Write((byte)h); o.Write((byte)0); o.Write((byte)0);
            o.Write((short)1); o.Write((short)32); o.Write(imageLength); o.Write(22);
            // BITMAPINFOHEADER; height counts the colour rows and the mask rows
            o.Write(40); o.Write(w); o.Write(h * 2); o.Write((short)1); o.Write((short)32);
            for (int i = 0; i < 6; i++) o.Write(0);

            BitmapData data = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            byte[] row = new byte[w * 4];
            for (int y = h - 1; y >= 0; y--) // bottom row first
            {
                Marshal.Copy(new System.IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), row, 0, row.Length);
                o.Write(row);
            }
            b.UnlockBits(data);
            o.Write(new byte[maskStride * h]); // empty mask: the alpha channel does the work

            o.Flush();
            stream.Position = 0;
            return new Icon(stream, w, h);
        }
    }
}
