// TrayApp.cs - tray icon showing the Barracuda headset battery over the 2.4 GHz dongle.
using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Barracuda Battery (unofficial)")]
[assembly: AssemblyProduct("Barracuda Battery")]
[assembly: AssemblyDescription("Headset battery in the tray over the 2.4 GHz dongle. Not affiliated with Razer.")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

// A hidden top-level window: Windows tells these when any device is plugged in or removed.
class DeviceWatcher : NativeWindow
{
    const int WM_DEVICECHANGE = 0x0219;
    const int DBT_DEVNODES_CHANGED = 0x0007;

    public event Action Changed;

    public DeviceWatcher()
    {
        CreateHandle(new CreateParams());
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_DEVICECHANGE && m.WParam.ToInt64() == DBT_DEVNODES_CHANGED && Changed != null) Changed();
        base.WndProc(ref m);
    }
}

class TrayApp : ApplicationContext
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "BarracudaBattery";
    const int NormalWait = 5 * 60 * 1000;
    const int RetryWait = 30 * 1000;

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr handle);

    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();

    readonly NotifyIcon tray = new NotifyIcon();
    readonly Control ui = new Control();
    readonly AutoResetEvent wake = new AutoResetEvent(false);
    readonly Headset headset = new Headset();
    readonly LowBatteryAlert alert = new LowBatteryAlert();
    volatile bool changed;
    readonly DeviceWatcher devices = new DeviceWatcher();
    IntPtr iconHandle;

    TrayApp()
    {
        ui.CreateControl();
        IntPtr unused = ui.Handle; // create the window now so the worker can post to it

        ContextMenuStrip menu = new ContextMenuStrip();
        menu.Items.Add("Refresh now", null, delegate { wake.Set(); });
        ToolStripMenuItem startup = new ToolStripMenuItem("Show automatically when dongle is plugged in");
        startup.Checked = StartsWithWindows();
        startup.Click += delegate
        {
            SetStartsWithWindows(!startup.Checked);
            startup.Checked = StartsWithWindows();
        };
        menu.Items.Add(startup);
        menu.Items.Add("Exit", null, delegate { tray.Visible = false; ExitThread(); });

        tray.ContextMenuStrip = menu;
        // The icon stays hidden until the first reading finds the dongle.
        headset.LinkChanged += delegate { changed = true; wake.Set(); };
        devices.Changed += delegate { changed = true; wake.Set(); };
        Thread worker = new Thread(Poll);
        worker.IsBackground = true;
        worker.Start();
    }

    void Poll()
    {
        while (true)
        {
            Reading r;
            try { r = headset.Read(); }
            catch (Exception) { r = new Reading(LinkState.NoReply, 0, false); }

            Reading result = r;
            ui.BeginInvoke((MethodInvoker)delegate { Show(result); });

            wake.WaitOne(r.State == LinkState.Ok ? NormalWait : RetryWait);
            if (changed)
            {
                Thread.Sleep(3000); // let a new dongle or headset settle, and absorb bursts of events
                changed = false;
                wake.Reset();
            }
        }
    }

    void Show(Reading r)
    {
        using (Bitmap b = IconArt.Draw(r, SystemInformation.SmallIconSize.Width, LightTaskbar()))
        {
            IntPtr handle = b.GetHicon();
            tray.Icon = Icon.FromHandle(handle);
            if (iconHandle != IntPtr.Zero) DestroyIcon(iconHandle);
            iconHandle = handle;
        }
        tray.Text = r.Describe();
        tray.Visible = r.State != LinkState.NoDongle;
        if (alert.ShouldNotify(r))
            tray.ShowBalloonTip(10000, "Headset battery low", r.Percent + "% remaining", ToolTipIcon.Warning);
    }

    static bool LightTaskbar()
    {
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            return key != null && object.Equals(key.GetValue("SystemUsesLightTheme"), 1);
    }

    static bool StartsWithWindows()
    {
        using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
            return key != null && key.GetValue(RunName) != null;
    }

    static void SetStartsWithWindows(bool enabled)
    {
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (enabled) key.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
            else key.DeleteValue(RunName, false);
        }
    }

    [STAThread]
    static void Main()
    {
        bool first;
        using (Mutex single = new Mutex(true, "BarracudaBatteryTray", out first))
        {
            if (!first) return;
            SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.Run(new TrayApp());
        }
    }
}
