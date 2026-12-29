// A small window in the middle of the main screen when a new version is out, also while the app is closed. A sign-in task ("--news")
// asks the server one minute after Windows started, shows the window or nothing, and ends. An app in the tray shows it by itself.
// Nothing is downloaded here: "Update" opens the app on its page Update. Never over a full-screen program, never with the focus.
// The task runs with administrator rights like the app itself, so by itself it is only made when nobody but an administrator can
// change the program file, or when the person already lets the app start with Windows. Else it is off until switched on in Settings.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;

static class UpdWatch {
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
    public static string TaskName { get { return Edition.Name + " update notice"; } }  // the uninstaller knows this name too
    public static string TaskXml(string exe, string user) { return SignInTask.Xml(exe, "--news", user, Edition.Shown + ": tells you when a new version is out, then ends. Turn it off in the app (Settings).", "PT1M", "PT1H", 7); }

    public static bool On { get { string s = Settings.Get("upd_note", ""); return s == "1" || s.Length == 0 && (Settings.Get("autostart_exe", "").Length > 0 || Safe(Application.ExecutablePath)); } }  // who starts the app with Windows has such a task already
    // Returns null on success, otherwise the reason.
    public static string Set(bool on) {
        string err = SignInTask.Set(TaskName, on ? TaskXml(Application.ExecutablePath, SignInTask.User) : null);
        if (err == null) { Settings.Set("upd_note", on ? "1" : "0"); Settings.Set("upd_note_exe", on ? Application.ExecutablePath : ""); }
        return err;
    }
    // Once per folder of the app. A task that the person deleted in Windows stays deleted.
    public static void Refresh() {
        if (SignInTask.DevRun || Settings.ReadOnly || !On) return;
        string was = Settings.Get("upd_note_exe", ""); if (was.Equals(Application.ExecutablePath, StringComparison.OrdinalIgnoreCase) || !SignInTask.MayTake(was)) return;
        if (SignInTask.Set(TaskName, TaskXml(Application.ExecutablePath, SignInTask.User)) == null) Settings.Set("upd_note_exe", Application.ExecutablePath);
    }

    // Can only administrators and Windows itself change this file and its folder?
    public static bool Safe(string exe) {
        try { return Closed(File.GetAccessControl(exe)) && Closed(Directory.GetAccessControl(Path.GetDirectoryName(exe))); } catch { return false; }
    }
    static readonly string[] Trusted = { "S-1-5-18", "S-1-5-32-544", "S-1-3-0", "S-1-3-4", "S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464" };  // Windows, administrators, the owner entries, TrustedInstaller
    internal static bool Closed(FileSystemSecurity s) {
        const FileSystemRights write = FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.Delete | FileSystemRights.DeleteSubdirectoriesAndFiles | FileSystemRights.ChangePermissions | FileSystemRights.TakeOwnership;
        foreach (FileSystemAccessRule r in s.GetAccessRules(true, true, typeof(SecurityIdentifier))) {
            if (r.AccessControlType != AccessControlType.Allow || (r.PropagationFlags & PropagationFlags.InheritOnly) != 0) continue;
            bool generic = ((int)r.FileSystemRights & 0x50000000) != 0;  // GENERIC_WRITE or GENERIC_ALL
            if ((generic || (r.FileSystemRights & write) != 0) && Array.IndexOf(Trusted, r.IdentityReference.Value) < 0) return false;
        }
        IdentityReference o = s.GetOwner(typeof(SecurityIdentifier)); return o != null && Array.IndexOf(Trusted, o.Value) >= 0;
    }

    // A full-screen program, a presentation or a locked screen (Windows' own answer), or Fortnite.
    public static bool Busy() {
        try { int s; if (SHQueryUserNotificationState(out s) == 0 && s >= 1 && s <= 4) return true; } catch { }
        try { return FnConfig.Running(); } catch { return false; }
    }
    public static bool Due(string latest, string have, string seen, DateTime today) { return Upd.Newer(latest, have) && UpdNews.Offer(latest, seen, today); }
    // Quiet about this version for three days.
    public static void Heard(string latest) { Settings.ClearCache(); Settings.Set("upd_note_seen", UpdNews.Seen(latest, DateTime.Now)); }

    // "--news", run by the sign-in task. Three tries, because the network can be late; waits up to half an hour for a free screen.
    public static int Headless() {
        try {
            if (!On || !Api.Configured || OneCopy.IsOpen()) return 0;  // an open app tells it by itself
            string latest = "";
            for (int i = 0; i < 3 && latest.Length == 0; i++) {
                if (i > 0) Thread.Sleep(60000);
                ApiResult r = Api.Call("GET", "/api/version?app=" + Edition.Id, null, false); if (r.Ok) latest = Api.S(r.Json, "latest"); else if (r.Status != 0) return 0;
            }
            if (!Due(latest, AppInfo.Version, Settings.Get("upd_note_seen", ""), DateTime.Now)) return 0;
            for (int i = 0; Busy(); i++) { if (i == 60) return 0; Thread.Sleep(30000); }
            if (OneCopy.IsOpen()) return 0;
            Theme.Init(Settings.Dark); Prefs.Load(); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            using (UpdateNote n = new UpdateNote(latest)) {
                n.Go = delegate { try { ProcessStartInfo p = new ProcessStartInfo(Application.ExecutablePath, "--update"); p.UseShellExecute = false; Process.Start(p); } catch { } };
                Application.Run(n);
            }
            return 0;
        } catch { return 1; }
    }
}

class UpdateNote : Form {
    public const int W = 400, H = 164;
    readonly string latest; readonly System.Windows.Forms.Timer life = new System.Windows.Forms.Timer(); int left = 60;
    public Action Go; public Action<string> Off;  // Off: gets the reason when the task could not be removed, or null
    internal Button Update_, Later_; internal Label Stop_;
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ExStyle |= 0x08000000 | 0x80 | 0x8; return c; } }  // never takes the focus, not in Alt+Tab, on top

    public UpdateNote(string latest) {
        this.latest = latest; Text = "Believer Tweaks " + latest; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; ClientSize = new Size(W, H); BackColor = Theme.Card; DoubleBuffered = true;
        Rectangle a = Screen.PrimaryScreen.WorkingArea; Location = new Point(a.Left + (a.Width - W) / 2, a.Top + (a.Height - H) / 2);
        RoundPanel lg = new RoundPanel(); lg.SetBounds(20, 20, 40, 40); lg.BackColor = Theme.Accent; lg.Lit = Theme.Accent; Controls.Add(lg);
        Label bt = Put(lg, "BT", Theme.Head, Theme.OnAccent, 2, 9, 37, 22); bt.TextAlign = ContentAlignment.MiddleCenter; bt.BackColor = Theme.Accent;
        Put(this, "Believer Tweaks " + latest + " is here", Theme.Head, Theme.Text, 74, 18, 290, 24);
        Put(this, "You have " + AppInfo.Version + ". It takes about a minute.", Theme.Small, Theme.Dim, 75, 44, 300, 20);
        Label x = Put(this, "\u2715", Theme.Small, Theme.Dim, W - 34, 12, 24, 22); x.TextAlign = ContentAlignment.MiddleCenter; x.Cursor = Cursors.Hand; x.AccessibleName = "Close"; x.Click += delegate { Done(); };
        Update_ = MainForm.MkBtn("Update", true); Update_.SetBounds(74, 84, 120, 38); Update_.Click += delegate { Done(); if (Go != null) Go(); }; Controls.Add(Update_);
        Later_ = MainForm.MkBtn("Later", false); Later_.SetBounds(204, 84, 100, 38); Later_.Click += delegate { Done(); }; Controls.Add(Later_);
        Stop_ = Put(this, "Don't tell me about new versions", Theme.Small, Theme.Dim, 75, 134, 300, 20); Stop_.Cursor = Cursors.Hand;
        Stop_.MouseEnter += delegate { Stop_.ForeColor = Theme.Text; }; Stop_.MouseLeave += delegate { Stop_.ForeColor = Theme.Dim; };
        Stop_.Click += delegate { Settings.ClearCache(); string err = UpdWatch.Set(false); if (Off != null) Off(err); Done(); };
        life.Interval = 1000; life.Tick += delegate { Tick(Bounds.Contains(Cursor.Position)); }; life.Start();
    }
    static Label Put(Control parent, string text, Font f, Color c, int x, int y, int w, int h) { Label l = new Label(); l.AutoSize = false; l.UseMnemonic = false; l.Text = text; l.Font = f; l.ForeColor = c; l.BackColor = parent.BackColor; l.SetBounds(x, y, w, h); parent.Controls.Add(l); return l; }

    // Goes away after a minute without an answer, and comes back at the next start of Windows. The mouse on it stops the clock.
    internal void Tick(bool mouse) { if (mouse) { left = Math.Max(left, 15); return; } if (--left <= 0) Close(); }
    void Done() { UpdWatch.Heard(latest); Close(); }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); MainForm.RoundCorners(this); }
    protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); using (Pen p = new Pen(Theme.Border)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1); }
    protected override void Dispose(bool disposing) { if (disposing) life.Dispose(); base.Dispose(disposing); }
}

partial class MainForm {
    UpdateNote updNote; bool updNoted, upWanted; Toggle setNews; bool setNewsBusy;

    // "--update": opened from the small window. The check runs at once and the page Update opens.
    internal void OpenUpdate() { upWanted = true; if (updTimer != null) updTimer.Interval = 1200; }

    // The app sits in the tray and nobody sees its menu: the small window says it, once per start.
    void UpdTrayNote() {
        if (!upThere || updNoted || !InTray || SignInTask.DevRun || !UpdWatch.On || !UpdWatch.Due(updLatest, AppInfo.Version, Settings.Get("upd_note_seen", ""), DateTime.Now)) return;
        if (UpdWatch.Busy()) { if (updTimer != null) updTimer.Interval = 10 * 60 * 1000; return; }  // a game: later
        updNoted = true; updNote = new UpdateNote(updLatest); updNote.Go = delegate { FromTray(); ShowUpdate(); }; updNote.Off = delegate(string err) { if (setNews != null) setNews.On = err != null; };
        updNote.FormClosed += delegate { updNote.Dispose(); updNote = null; }; updNote.Show();
    }

    void SetNews(bool on) {
        if (setNewsBusy) return;
        if (on && Settings.ReadOnly) { setNews.On = false; SetStatus("Read-only mode is on: turn it off first."); return; }
        setNewsBusy = true;
        Bg(delegate { return UpdWatch.Set(on); }, delegate(string err) {
            setNewsBusy = false;
            if (err != null) { setNews.On = !on; SetStatus("Error: " + err); return; }
            SetStatus(on ? "Settings: a small window tells you about new versions after Windows starts." : "Settings: new versions are only shown inside the app.");
        });
    }
}
