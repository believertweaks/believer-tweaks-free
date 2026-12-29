// The app next to the clock. Closing the window while Game Mode is on would turn Game Mode off, so the app asks once whether
// it should stay in the tray instead. Also here: "Start with Windows" (a scheduled task, because Windows does not start
// programs that need administrator rights from the Run key) and one copy at a time (a second start shows the open window).
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

// Tasks that start the app when the user signs in to Windows.
static class SignInTask {
    public static string Xml(string exe, string args, string user, string about, string delay, string limit, int priority) {
        string u = SecurityElement.Escape(user), x = SecurityElement.Escape(exe);
        return "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
            "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
            "  <RegistrationInfo><Author>Believer Tweaks</Author><Description>" + SecurityElement.Escape(about) + "</Description></RegistrationInfo>\r\n" +
            "  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + u + "</UserId><Delay>" + delay + "</Delay></LogonTrigger></Triggers>\r\n" +
            "  <Principals><Principal id=\"Author\"><UserId>" + u + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n" +
            "  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries><StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>" +
            "<AllowHardTerminate>true</AllowHardTerminate><ExecutionTimeLimit>" + limit + "</ExecutionTimeLimit><Enabled>true</Enabled><Hidden>false</Hidden><Priority>" + priority + "</Priority></Settings>\r\n" +
            "  <Actions Context=\"Author\"><Exec><Command>" + x + "</Command><Arguments>" + SecurityElement.Escape(args) + "</Arguments></Exec></Actions>\r\n" +
            "</Task>\r\n";
    }
    public static string User { get { return Environment.UserDomainName + "\\" + Environment.UserName; } }
    static int Schtasks(string args, out string output) {
        ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), args);
        psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
        using (Process p = Process.Start(psi)) { output = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd(); p.WaitForExit(); return p.ExitCode; }
    }
    public static bool Exists(string name) { string o; try { return Schtasks("/query /tn \"" + name + "\"", out o) == 0; } catch { return false; } }
    // Creates or updates the task, or deletes it when xml is null. Returns null on success, otherwise the reason.
    // The program a task starts, or null.
    public static string ExeOf(string name) {
        string o; try { if (Schtasks("/query /tn \"" + name + "\" /xml", out o) != 0) return null; } catch { return null; }
        System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(o, "<Command>(.*?)</Command>"); return m.Success ? System.Net.WebUtility.HtmlDecode(m.Groups[1].Value).Trim() : null;
    }
    // A second copy of the app (a test build, another folder) never takes the sign-in start away from the installed one:
    // only its own entry is refreshed, or one whose program is gone.
    public static bool MayTake(string at) { return string.IsNullOrEmpty(at) || at.Equals(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) || !File.Exists(at); }
    public static bool DevRun;  // set by Main for --shots, --selftest and the other test switches: those never change this PC
    public static string Set(string name, string xml) {
        string o; if (DevRun) return "not changed in a test run";
        try {
            if (xml == null) { if (Exists(name)) return Schtasks("/delete /tn \"" + name + "\" /f", out o) == 0 ? null : o.Trim(); return null; }
            string dir = AdminFolder.Make("bt_task_"), f = Path.Combine(dir, "task.xml");  // the task runs as administrator: nobody else may change this file
            try { File.WriteAllText(f, xml, Encoding.Unicode); return Schtasks("/create /tn \"" + name + "\" /xml \"" + f + "\" /f", out o) == 0 ? null : "Windows did not create the sign-in task: " + o.Trim(); }
            finally { try { File.Delete(f); Directory.Delete(dir); } catch { } }
        } catch (Exception ex) { return ex.Message; }
    }
}

// "Start with Windows": the app starts in the tray after the user signs in.
static class AutoStart {
    public static string TaskName { get { return Edition.Name; } }  // the uninstaller removes the task with this name
    const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static readonly string RunValue = Edition.IsFree ? "BelieverTweaksFree" : "BelieverTweaksPro";  // used before 3.1; the installers know it too
    public static string TaskXml(string exe, string user) { return SignInTask.Xml(exe, "--tray", user, Edition.Shown + ": starts in the tray when you sign in. Turn it off in the app (Settings).", "PT20S", "PT0S", 5); }
    public static bool On { get { return SignInTask.Exists(TaskName); } }
    public static string Set(bool on) {
        string err = SignInTask.Set(TaskName, on ? TaskXml(Application.ExecutablePath, SignInTask.User) : null);
        if (err == null) { DropRunKey(); Settings.Set("autostart_exe", on ? Application.ExecutablePath : ""); }
        return err;
    }
    static void DropRunKey() { if (SignInTask.DevRun) return; try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunPath, true)) if (k != null) k.DeleteValue(RunValue, false); } catch { } }
    // Once per start: an old Run entry becomes a task, and the task follows the app to a new folder.
    public static void Refresh() {
        if (SignInTask.DevRun) return; string run = null; try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunPath)) if (k != null) run = k.GetValue(RunValue) as string; } catch { }
        string was = Settings.Get("autostart_exe", "");
        bool old = run != null && SignInTask.MayTake(StartItem.ExeOf(run)), moved = was.Length > 0 && !was.Equals(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) && SignInTask.MayTake(was);
        if (old || moved) Set(true);
    }
}

// One copy of the app at a time. A second start asks the first one to show its window; the installer asks it to close.
static class OneCopy {
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] static extern bool ChangeWindowMessageFilterEx(IntPtr h, int msg, int action, IntPtr info);
    static readonly string Id = "BelieverTweaks." + Edition.Id;
    public static readonly int ShowMsg = RegisterWindowMessage(Id + ".Show"), QuitMsg = RegisterWindowMessage(Id + ".Quit");
    static Mutex held;
    // True when another copy is already open (it was asked to show itself).
    public static bool Taken() {
        bool mine = false;
        try { held = new Mutex(false, "Local\\" + Id, out mine); } catch (UnauthorizedAccessException) { }  // made by a copy that runs as administrator
        if (mine) return false;
        AllowSetForegroundWindow(-1); PostMessage((IntPtr)0xffff, ShowMsg, IntPtr.Zero, IntPtr.Zero);
        return true;
    }
    // Is a copy open? Unlike Taken this neither claims the place nor brings the window up.
    public static bool IsOpen() { try { Mutex m; if (!Mutex.TryOpenExisting("Local\\" + Id, out m)) return false; m.Dispose(); return true; } catch (UnauthorizedAccessException) { return true; } catch { return false; } }
    public static void Release() { if (held != null) { held.Dispose(); held = null; } }
    // The window runs as administrator: let the messages of a normal program through (only these two).
    public static void Listen(IntPtr h) { try { ChangeWindowMessageFilterEx(h, ShowMsg, 1, IntPtr.Zero); ChangeWindowMessageFilterEx(h, QuitMsg, 1, IntPtr.Zero); } catch { } }
}

// Dark menu of the tray icon.
class TrayColors : ProfessionalColorTable {
    public override Color ToolStripDropDownBackground { get { return Theme.CardHi; } }
    public override Color MenuBorder { get { return Theme.Border; } }
    public override Color MenuItemSelected { get { return Anim.Mix(Theme.CardHi, Theme.Text, 0.10f); } }
    public override Color MenuItemBorder { get { return Anim.Mix(Theme.CardHi, Theme.Text, 0.10f); } }
    public override Color ImageMarginGradientBegin { get { return Theme.CardHi; } }
    public override Color ImageMarginGradientMiddle { get { return Theme.CardHi; } }
    public override Color ImageMarginGradientEnd { get { return Theme.CardHi; } }
    public override Color SeparatorDark { get { return Theme.Border; } }
    public override Color SeparatorLight { get { return Theme.Border; } }
}
class TrayRenderer : ToolStripProfessionalRenderer {
    public TrayRenderer() : base(new TrayColors()) { RoundedEdges = false; }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Dim; base.OnRenderItemText(e); }
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; Rectangle r = e.ImageRectangle;
        using (Pen p = new Pen(Theme.On, 2f)) e.Graphics.DrawLines(p, new[] { new PointF(r.X + 3, r.Y + r.Height / 2f), new PointF(r.X + r.Width / 2f - 1, r.Bottom - 5), new PointF(r.Right - 3, r.Y + 4) });
    }
}

partial class MainForm {
    NotifyIcon tray; Icon trayPlain, trayLive; bool quitting, startHidden; ToolStripMenuItem trayGm;
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    bool InTray { get { return tray != null && tray.Visible; } }

    // What stops working when the app is closed (null: nothing).
    string NeedsApp() {
        if (Settings.Get("gm_on", "0") == "1") return "Game Mode";
        return null;
    }

    protected override void OnFormClosing(FormClosingEventArgs e) {
        if (!quitting && !Quiet && e.CloseReason == CloseReason.UserClosing) {
            string to = Settings.Get("close_to", ""), what = NeedsApp();
            if (to.Length == 0 && what != null && !OverlayUp) {
                bool many = what.EndsWith("s");
                to = Msg.Show(this, "Keep Believer Tweaks running in the tray?\r\n\r\n" + what + (many ? " work" : " works") + " only while the app is running. In the tray it uses almost no CPU time. You can change this in Settings.", "Believer Tweaks", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes ? "tray" : "quit";
                Settings.Set("close_to", to); SettingsCloseShow();
            }
            if (to == "tray") { e.Cancel = true; base.OnFormClosing(e); ToTray(); return; }
        }
        base.OnFormClosing(e);
        if (!e.Cancel && tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
    }
    internal void Quit() { quitting = true; Close(); }

    // "--tray": the app starts next to the clock, without a window.
    protected override void SetVisibleCore(bool value) {
        if (startHidden && value && !IsHandleCreated) { CreateHandle(); startHidden = false; base.SetVisibleCore(false); ToTray(); return; }
        base.SetVisibleCore(value);
    }
    internal void StartInTray() { startHidden = true; }

    void ToTray() {
        if (tray == null) BuildTray();
        TrayShow(); tray.Visible = true; Hide();
        LiveParts(false);
    }
    void FromTray() {
        if (InTray) tray.Visible = false;
        if (!Visible) { Opacity = 1; Show(); }
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate(); SetForegroundWindow(Handle); LiveParts(true);
    }
    // The live meters of the open page stop while there is no window.
    void LiveParts(bool on) {
    }

    void BuildTray() {
        trayPlain = Icon ?? SystemIcons.Application; tray = new NotifyIcon(); tray.Icon = trayPlain; tray.Text = "Believer Tweaks";
        ContextMenuStrip m = new ContextMenuStrip(); m.Renderer = new TrayRenderer(); m.Font = Theme.Body; m.BackColor = Theme.CardHi; m.ForeColor = Theme.Text; m.ShowImageMargin = true;
        ToolStripItem open = m.Items.Add("Open Believer Tweaks", null, delegate { FromTray(); }); open.Font = Theme.Bold;
        m.Items.Add(new ToolStripSeparator());
        trayGm = new ToolStripMenuItem("Game Mode", null, delegate { GmSwitch(!gmToggle.On); }); m.Items.Add(trayGm);
        m.Items.Add("Optimize now", null, delegate { FromTray(); OptimizeNow(); });
        m.Items.Add(new ToolStripSeparator());
        m.Items.Add("Quit", null, delegate { Quit(); });
        foreach (ToolStripItem i in m.Items) i.Padding = new Padding(4, 5, 12, 5);
        m.Opening += delegate { TrayShow(); };
        tray.ContextMenuStrip = m; tray.DoubleClick += delegate { FromTray(); };
        tray.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) FromTray(); };
    }

    // The tip and a green dot on the icon while Game Mode works.
    void TrayShow() {
        if (tray == null) return;
        if (trayGm != null) trayGm.Checked = gmToggle.On;
        if (gmActive && trayLive == null) trayLive = WithDot(trayPlain);
        tray.Icon = gmActive && trayLive != null ? trayLive : trayPlain;
        tray.Text = gmActive ? "Believer Tweaks: Game Mode is working" : gmToggle.On ? "Believer Tweaks: Game Mode is ready" : "Believer Tweaks";
    }
    static Icon WithDot(Icon from) {
        try {
            using (Bitmap b = new Bitmap(32, 32)) {
                using (Graphics g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.DrawIcon(from, new Rectangle(0, 0, 32, 32)); using (SolidBrush k = new SolidBrush(Color.FromArgb(12, 12, 14))) g.FillEllipse(k, 17, 17, 15, 15); using (SolidBrush k = new SolidBrush(Theme.On)) g.FillEllipse(k, 19, 19, 11, 11); }
                IntPtr h = b.GetHicon(); try { using (Icon i = Icon.FromHandle(h)) return (Icon)i.Clone(); } finally { DestroyIcon(h); }
            }
        } catch { return null; }
    }
}
