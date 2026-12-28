// IconArt.cs - draws the tray icon: a headset inside a ring that shows the battery level.
using System.Drawing;
using System.Drawing.Drawing2D;

static class IconArt
{
    public static Bitmap Draw(Reading r, int size, bool lightTaskbar = false)
    {
        bool ok = r.State == LinkState.Ok;
        Color ink = lightTaskbar ? Color.FromArgb(32, 32, 32) : Color.White;
        Color track = Color.FromArgb(90, ink);
        Color level = lightTaskbar ? Color.FromArgb(24, 150, 40) : Color.FromArgb(68, 214, 44);
        if (r.Charging) level = Color.FromArgb(50, 160, 255);
        else if (r.Percent <= LowBatteryAlert.Threshold) level = Color.FromArgb(255, 70, 70);

        Bitmap b = new Bitmap(size, size);
        using (Graphics g = Graphics.FromImage(b))
        using (Pen trackPen = new Pen(track, 4f))
        using (Pen levelPen = new Pen(level, 4f))
        using (Pen band = new Pen(ok ? ink : track, 2.5f))
        using (Brush cups = new SolidBrush(ok ? ink : track))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(size / 32f, size / 32f); // drawn on a 32 x 32 grid
            g.DrawEllipse(trackPen, 2, 2, 28, 28);
            if (ok) g.DrawArc(levelPen, 2, 2, 28, 28, -90, 360f * r.Percent / 100);
            g.DrawArc(band, 9, 9, 14, 14, 180, 180);
            g.FillRectangle(cups, 8, 16, 4, 7);
            g.FillRectangle(cups, 20, 16, 4, 7);
        }
        return b;
    }
}
