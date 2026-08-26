// OMEN 45L case lighting without Gaming Hub.
// HID 103C:84FD — unofficial, 45L / Articuno lighting board only.
using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32.SafeHandles;

static class LightingBoard {
    public const byte ZoneLogo = 0x01;
    public const byte ZoneBar  = 0x02;
    public const byte ZoneCpu  = 0x04;
    public const byte ZoneFanBot = 0x05;
    public const byte ZoneFanMid = 0x06;
    public const byte ZoneFanTop = 0x07;

    const int DigcfPresent = 0x2, DigcfDeviceInterface = 0x10;
    const uint GenericRead = 0x80000000, GenericWrite = 0x40000000;
    const uint ShareRead = 1, ShareWrite = 2, OpenExisting = 3;

    [StructLayout(LayoutKind.Sequential)]
    struct SpDeviceInterfaceData {
        public int cbSize;
        public Guid InterfaceClassGuid;
        public int Flags;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    struct SpDeviceInterfaceDetailData {
        public int cbSize;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 1024)]
        public string DevicePath;
    }

    [DllImport("setupapi.dll", SetLastError = true)]
    static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr h, int f);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiEnumDeviceInterfaces(IntPtr s, IntPtr d, ref Guid g, int i, ref SpDeviceInterfaceData id);
    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
    static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr s, ref SpDeviceInterfaceData id, ref SpDeviceInterfaceDetailData dd, int sz, out int req, IntPtr info);
    [DllImport("setupapi.dll", SetLastError = true)]
    static extern bool SetupDiDestroyDeviceInfoList(IntPtr s);
    [DllImport("hid.dll")]
    static extern void HidD_GetHidGuid(out Guid g);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    static extern SafeFileHandle CreateFile(string n, uint a, uint s, IntPtr p, uint c, uint f, IntPtr t);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool WriteFile(SafeFileHandle h, byte[] b, int n, out int w, IntPtr o);

    static byte[] OffPacket(byte zone) {
        var p = new byte[59];
        p[1] = 0x3a; p[2] = 0x12; p[3] = 0x05; p[4] = 0x01;
        p[54] = zone; p[55] = 0x01;
        return p;
    }

    static byte[] ColorPacket(byte zone, ZoneSet z) {
        int brightnessPct = z.Brightness;
        if (brightnessPct < 1) brightnessPct = 1;
        if (brightnessPct > 100) brightnessPct = 100;
        int r = Clamp(z.Red, 0, 255), g = Clamp(z.Green, 0, 255), b = Clamp(z.Blue, 0, 255);
        var p = new byte[59];
        p[1] = 0x3a; p[2] = 0x12; p[3] = 0x01; p[4] = 0x01; p[5] = 0x01;
        for (int i = 8; i <= 28; i += 3) {
            p[i] = (byte)r;
            if (i + 1 <= 28) p[i + 1] = (byte)g;
            if (i + 2 <= 28) p[i + 2] = (byte)b;
        }
        p[48] = (byte)brightnessPct;
        p[49] = 0x02;
        p[54] = zone; p[55] = 0x01;
        return p;
    }

    static int Clamp(int n, int lo, int hi) {
        if (n < lo) return lo;
        if (n > hi) return hi;
        return n;
    }

    public static string Apply(Settings s) {
        Guid hid; HidD_GetHidGuid(out hid);
        IntPtr set = SetupDiGetClassDevs(ref hid, IntPtr.Zero, IntPtr.Zero, DigcfPresent | DigcfDeviceInterface);
        if (set == (IntPtr)(-1)) return "Could not list HID devices.";
        int sent = 0, fail = 0;
        try {
            for (int i = 0; i < 256; i++) {
                var id = new SpDeviceInterfaceData();
                id.cbSize = Marshal.SizeOf(id);
                if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hid, i, ref id)) break;
                var dd = new SpDeviceInterfaceDetailData();
                dd.cbSize = IntPtr.Size == 8 ? 8 : 6;
                int req;
                if (!SetupDiGetDeviceInterfaceDetail(set, ref id, ref dd, Marshal.SizeOf(dd), out req, IntPtr.Zero)) continue;
                if (dd.DevicePath == null) continue;
                string path = dd.DevicePath.ToLowerInvariant();
                if (path.IndexOf("vid_103c") < 0 || path.IndexOf("pid_84fd") < 0) continue;

                using (SafeFileHandle h = CreateFile(dd.DevicePath, GenericRead | GenericWrite, ShareRead | ShareWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero)) {
                    if (h.IsInvalid) return "Lighting board found but could not open it (" + Marshal.GetLastWin32Error() + ").";
                    Action<byte, ZoneSet> send = delegate(byte zone, ZoneSet z) {
                        byte[] pkt = z.On ? ColorPacket(zone, z) : OffPacket(zone);
                        int w;
                        if (WriteFile(h, pkt, pkt.Length, out w, IntPtr.Zero)) sent++;
                        else fail++;
                        System.Threading.Thread.Sleep(40);
                    };
                    send(ZoneFanBot, s.Fans);
                    send(ZoneFanMid, s.Fans);
                    send(ZoneFanTop, s.Fans);
                    send(ZoneLogo, s.Logo);
                    send(ZoneBar, s.Bar);
                    send(ZoneCpu, s.Cpu);
                }
                break;
            }
        } finally {
            SetupDiDestroyDeviceInfoList(set);
        }
        if (sent == 0 && fail == 0) return "No OMEN lighting board found (HID 103C:84FD).";
        if (fail > 0) return "Sent " + sent + " commands, " + fail + " failed.";
        return "Applied.";
    }
}

class ZoneSet {
    public bool On;
    public int Brightness = 40;
    public int Red = 230, Green = 175, Blue = 255;
}

class Settings {
    public ZoneSet Fans = new ZoneSet();
    public ZoneSet Logo = new ZoneSet();
    public ZoneSet Bar = new ZoneSet();
    public ZoneSet Cpu = new ZoneSet();
    public bool ApplyAtLogon = true;

    public static string PathName {
        get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.txt"); }
    }

    static int ParseInt(string v, int dflt) {
        int n; return int.TryParse(v, out n) ? n : dflt;
    }

    public static Settings Load() {
        var s = new Settings();
        if (!File.Exists(PathName)) return s;
        int legacyB = 40, legacyR = 230, legacyG = 175, legacyBl = 255;
        foreach (string line in File.ReadAllLines(PathName)) {
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string k = line.Substring(0, eq).Trim();
            string v = line.Substring(eq + 1).Trim();
            if (k == "Brightness") legacyB = ParseInt(v, legacyB);
            else if (k == "Red") legacyR = ParseInt(v, legacyR);
            else if (k == "Green") legacyG = ParseInt(v, legacyG);
            else if (k == "Blue") legacyBl = ParseInt(v, legacyBl);
        }
        s.Fans.Brightness = s.Logo.Brightness = s.Bar.Brightness = s.Cpu.Brightness = legacyB;
        s.Fans.Red = s.Logo.Red = s.Bar.Red = s.Cpu.Red = legacyR;
        s.Fans.Green = s.Logo.Green = s.Bar.Green = s.Cpu.Green = legacyG;
        s.Fans.Blue = s.Logo.Blue = s.Bar.Blue = s.Cpu.Blue = legacyBl;

        foreach (string line in File.ReadAllLines(PathName)) {
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            string k = line.Substring(0, eq).Trim();
            string v = line.Substring(eq + 1).Trim();
            if (k == "FansOn") s.Fans.On = v == "1";
            else if (k == "LogoOn") s.Logo.On = v == "1";
            else if (k == "BarOn") s.Bar.On = v == "1";
            else if (k == "CpuOn") s.Cpu.On = v == "1";
            else if (k == "ApplyAtLogon") s.ApplyAtLogon = v == "1";
            else {
                ApplyKey(s.Fans, "Fans", k, v);
                ApplyKey(s.Logo, "Logo", k, v);
                ApplyKey(s.Bar, "Bar", k, v);
                ApplyKey(s.Cpu, "Cpu", k, v);
            }
        }
        return s;
    }

    static void ApplyKey(ZoneSet z, string prefix, string k, string v) {
        if (!k.StartsWith(prefix)) return;
        string rest = k.Substring(prefix.Length);
        if (rest == "Brightness") z.Brightness = ParseInt(v, z.Brightness);
        else if (rest == "Red") z.Red = ParseInt(v, z.Red);
        else if (rest == "Green") z.Green = ParseInt(v, z.Green);
        else if (rest == "Blue") z.Blue = ParseInt(v, z.Blue);
        else if (rest == "On") z.On = v == "1";
    }

    public void Save() {
        File.WriteAllText(PathName,
            Dump("Fans", Fans) + Dump("Logo", Logo) + Dump("Bar", Bar) + Dump("Cpu", Cpu) +
            "ApplyAtLogon=" + (ApplyAtLogon ? "1" : "0") + "\r\n",
            Encoding.UTF8);
    }

    static string Dump(string name, ZoneSet z) {
        return name + "On=" + (z.On ? "1" : "0") + "\r\n" +
            name + "Brightness=" + z.Brightness + "\r\n" +
            name + "Red=" + z.Red + "\r\n" +
            name + "Green=" + z.Green + "\r\n" +
            name + "Blue=" + z.Blue + "\r\n";
    }
}

class ZonePanel : GroupBox {
    public CheckBox OnBox;
    public TrackBar Bright, R, G, B;
    Label lbB, lbR, lbG, lbB2;
    Panel preview;
    public event EventHandler Changed;

    public ZonePanel(string title) {
        Text = title;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(8, 6, 8, 8);

        var grid = new TableLayoutPanel();
        grid.AutoSize = true;
        grid.ColumnCount = 3;
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        grid.Dock = DockStyle.Fill;
        Controls.Add(grid);

        OnBox = new CheckBox();
        OnBox.Text = "On";
        OnBox.AutoSize = true;
        OnBox.CheckedChanged += Fire;
        grid.Controls.Add(OnBox, 0, 0);
        grid.SetColumnSpan(OnBox, 2);

        preview = new Panel();
        preview.Size = new Size(44, 22);
        preview.BorderStyle = BorderStyle.FixedSingle;
        preview.Margin = new Padding(4, 4, 0, 4);
        grid.Controls.Add(preview, 2, 0);

        Bright = AddSlider(grid, 1, "Bright", 10, 100, 40, out lbB);
        R = AddSlider(grid, 2, "Red", 0, 255, 230, out lbR);
        G = AddSlider(grid, 3, "Green", 0, 255, 175, out lbG);
        B = AddSlider(grid, 4, "Blue", 0, 255, 255, out lbB2);
        RefreshLabels();
    }

    TrackBar AddSlider(TableLayoutPanel grid, int row, string name, int min, int max, int val, out Label lab) {
        lab = new Label();
        lab.Text = name;
        lab.AutoSize = true;
        lab.Anchor = AnchorStyles.Left;
        lab.Margin = new Padding(0, 6, 4, 0);
        var bar = new TrackBar();
        bar.Minimum = min; bar.Maximum = max; bar.Value = val;
        bar.TickStyle = TickStyle.None;
        bar.Width = 210;
        bar.Height = 28;
        bar.Margin = new Padding(0, 0, 0, 0);
        bar.ValueChanged += Fire;
        var num = new Label();
        num.AutoSize = true;
        num.Anchor = AnchorStyles.Left;
        num.Margin = new Padding(4, 6, 0, 0);
        num.Tag = bar;
        grid.Controls.Add(lab, 0, row);
        grid.Controls.Add(bar, 1, row);
        grid.Controls.Add(num, 2, row);
        bar.Tag = num;
        return bar;
    }

    void Fire(object sender, EventArgs e) {
        RefreshLabels();
        if (Changed != null) Changed(this, EventArgs.Empty);
    }

    void RefreshLabels() {
        SetNum(Bright);
        SetNum(R); SetNum(G); SetNum(B);
        preview.BackColor = Color.FromArgb(R.Value, G.Value, B.Value);
    }

    static void SetNum(TrackBar bar) {
        Label n = bar.Tag as Label;
        if (n != null) n.Text = bar.Value.ToString();
    }

    public void LoadFrom(ZoneSet z) {
        OnBox.Checked = z.On;
        Bright.Value = Clamp(z.Brightness, Bright.Minimum, Bright.Maximum);
        R.Value = Clamp(z.Red, 0, 255);
        G.Value = Clamp(z.Green, 0, 255);
        B.Value = Clamp(z.Blue, 0, 255);
        RefreshLabels();
    }

    public ZoneSet ToSet() {
        var z = new ZoneSet();
        z.On = OnBox.Checked;
        z.Brightness = Bright.Value;
        z.Red = R.Value; z.Green = G.Value; z.Blue = B.Value;
        return z;
    }

    static int Clamp(int n, int lo, int hi) {
        if (n < lo) return lo;
        if (n > hi) return hi;
        return n;
    }
}

class MainForm : Form {
    ZonePanel fans, logo, bar, cpu;
    CheckBox ckLogon;
    Label status;
    Button apply, allOff;
    Timer live;

    public MainForm() {
        Text = "OMEN Lights";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScroll = true;
        ClientSize = new Size(400, 640);
        Font = new Font("Segoe UI", 9f);

        var root = new TableLayoutPanel();
        root.Dock = DockStyle.Top;
        root.AutoSize = true;
        root.Padding = new Padding(12, 12, 12, 16);
        root.ColumnCount = 1;
        Controls.Add(root);

        Label title = new Label();
        title.Text = "Each zone has its own brightness and color.";
        title.AutoSize = true;
        title.MaximumSize = new Size(360, 0);
        title.Padding = new Padding(0, 0, 0, 6);
        root.Controls.Add(title);

        fans = new ZonePanel("Front fans");
        logo = new ZonePanel("Front logo");
        bar  = new ZonePanel("Interior light bar");
        cpu  = new ZonePanel("CPU / cooler");
        root.Controls.Add(fans);
        root.Controls.Add(logo);
        root.Controls.Add(bar);
        root.Controls.Add(cpu);

        var btns = new FlowLayoutPanel();
        btns.AutoSize = true;
        apply = new Button(); apply.Text = "Apply"; apply.Width = 110; apply.Height = 30;
        apply.Click += delegate { DoApply(false); };
        allOff = new Button(); allOff.Text = "All off"; allOff.Width = 110; allOff.Height = 30;
        allOff.Click += delegate {
            fans.OnBox.Checked = logo.OnBox.Checked = bar.OnBox.Checked = cpu.OnBox.Checked = false;
            DoApply(false);
        };
        AcceptButton = apply;
        btns.Controls.Add(apply);
        btns.Controls.Add(allOff);
        root.Controls.Add(btns);

        ckLogon = new CheckBox();
        ckLogon.Text = "Apply these settings when I sign in";
        ckLogon.AutoSize = true;
        ckLogon.MaximumSize = new Size(360, 0);
        ckLogon.Padding = new Padding(0, 8, 0, 4);
        ckLogon.CheckedChanged += delegate { UpdateLogonTask(ckLogon.Checked); };
        root.Controls.Add(ckLogon);

        status = new Label();
        status.AutoSize = true;
        status.MaximumSize = new Size(360, 0);
        status.ForeColor = Color.DimGray;
        status.Text = "RAM is not controlled here (Kingston Fury).";
        root.Controls.Add(status);

        live = new Timer();
        live.Interval = 280;
        live.Tick += delegate { live.Stop(); DoApply(true); };

        EventHandler nudge = delegate { live.Stop(); live.Start(); };
        fans.Changed += nudge; logo.Changed += nudge; bar.Changed += nudge; cpu.Changed += nudge;

        Settings s = Settings.Load();
        fans.LoadFrom(s.Fans);
        logo.LoadFrom(s.Logo);
        bar.LoadFrom(s.Bar);
        cpu.LoadFrom(s.Cpu);
        ckLogon.Checked = s.ApplyAtLogon;
    }

    void DoApply(bool fromSlider) {
        var s = Current();
        s.Save();
        if (!fromSlider) {
            status.Text = "Sending…";
            status.Refresh();
        }
        string msg = LightingBoard.Apply(s);
        status.Text = fromSlider ? msg + "  (live)" : msg;
        if (s.ApplyAtLogon) UpdateLogonTask(true);
    }

    Settings Current() {
        var s = new Settings();
        s.Fans = fans.ToSet();
        s.Logo = logo.ToSet();
        s.Bar = bar.ToSet();
        s.Cpu = cpu.ToSet();
        s.ApplyAtLogon = ckLogon.Checked;
        return s;
    }

    static void UpdateLogonTask(bool enable) {
        string exe = Application.ExecutablePath;
        if (enable) {
            try {
                var psi = new System.Diagnostics.ProcessStartInfo();
                psi.FileName = "powershell.exe";
                psi.Arguments = "-NoProfile -Command \"" +
                    "Unregister-ScheduledTask -TaskName 'OmenFansOffAtLogon' -Confirm:\\$false -ErrorAction SilentlyContinue; " +
                    "$a=New-ScheduledTaskAction -Execute '" + exe.Replace("'", "''") + "' -Argument '--apply'; " +
                    "$t=New-ScheduledTaskTrigger -AtLogOn -User $env:USERNAME; " +
                    "Register-ScheduledTask -TaskName 'OmenFansOffAtLogon' -Action $a -Trigger $t | Out-Null\"";
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                System.Diagnostics.Process.Start(psi);
            } catch { }
        } else {
            try {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo {
                    FileName = "schtasks.exe",
                    Arguments = "/Change /TN OmenFansOffAtLogon /DISABLE",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            } catch { }
        }
    }
}

static class Program {
    [STAThread]
    static void Main(string[] args) {
        bool applyOnly = args != null && args.Length > 0 && string.Equals(args[0], "--apply", StringComparison.OrdinalIgnoreCase);
        Settings s = Settings.Load();
        if (applyOnly) {
            LightingBoard.Apply(s);
            return;
        }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}
