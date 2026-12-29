// The bar above the page: some of the changed settings start working after a restart of the PC. It names how many, restarts the
// PC when the user asks for it and goes away by itself after the restart, or when those settings are put back before it.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

static class RestartNote {
    [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
    static readonly object Lock = new object();
    const string Tick = "_tick", Utc = "_utc";
    static string FileName { get { return Path.Combine(Store.Dir, "restart.txt"); } }
    static long UtcMs { get { return DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond; } }
    static int rev = 1; public static int Rev { get { return rev; } }  // goes up with every change: the window looks at it once a second

    // The PC restarted when its uptime went back, or when the clock moved on much more than the uptime did (the same rule as in Smart Lab).
    internal static bool Restarted(long tick0, long utc0, long tick1, long utc1) { return tick1 < tick0 || (utc1 - utc0) - (tick1 - tick0) > 120000; }

    static Dictionary<string, string> Read() {
        Dictionary<string, string> d = Store.Load(FileName); string a, b; long tick, utc;
        if (d.Count == 0) return d;
        if (d.TryGetValue(Tick, out a) && d.TryGetValue(Utc, out b) && long.TryParse(a, out tick) && long.TryParse(b, out utc) && !Restarted(tick, utc, (long)GetTickCount64(), UtcMs)) return d;
        d.Clear(); Store.Save(FileName, d); return d;
    }

    // A setting was switched on or off. Back to what it was when Windows started: nothing is left to restart for.
    public static void Changed(string id, bool on) {
        try {
            lock (Lock) {
                Dictionary<string, string> d = Read(); string was, now = on ? "1" : "0";
                if (d.TryGetValue(id, out was) && was != now) d.Remove(id); else d[id] = now;
                if (d.Keys.All(k => k == Tick || k == Utc)) d.Clear();
                else { d[Tick] = ((long)GetTickCount64()).ToString(); d[Utc] = UtcMs.ToString(); }
                Store.Save(FileName, d);
            }
        } catch (IOException) { } catch (UnauthorizedAccessException) { }  // the change itself is done, only the reminder is missing
        rev++;
    }

    public static List<string> Ids() {
        try { lock (Lock) return Read().Keys.Where(k => k != Tick && k != Utc).ToList(); }
        catch (IOException) { return new List<string>(); } catch (UnauthorizedAccessException) { return new List<string>(); }
    }

    // With Fast Startup a shutdown keeps the core of Windows on the disk and wakes it up again: such settings stay as they were.
    static bool FastStartup { get { return Reg.Read("HKLM", @"SYSTEM\CurrentControlSet\Control\Session Manager\Power", "HiberbootEnabled") != "0"; } }
    public static string Head(int n) { return n == 1 ? "1 change starts working after a restart" : n + " changes start working after a restart"; }
    public static string Line { get { return FastStartup ? "Choose Restart, not Shut down: Fast Startup would keep the old settings." : "Restart when it suits you. Everything else already works."; } }
    public static string Question(IList<string> ids) {
        List<string> names = ids.Select(i => Tweaks.Get(i)).Where(t => t != null).Select(t => "\u2022  " + t.Title).ToList(); int more = ids.Count - Math.Min(6, names.Count);
        return "Restart the PC now?\r\n\r\nSave your work and close your games first." + (names.Count == 0 ? "" : "\r\n\r\nAfter the restart:\r\n" + string.Join("\r\n", names.Take(6).ToArray()) + (more > 0 ? "\r\nand " + more + " more" : ""));
    }
}

class RestartBar : RoundPanel {
    readonly Label head, line; public readonly AButton Go, Hide_;
    public RestartBar(Action restart, Action hide) {
        BackColor = Anim.Mix(Theme.Card, Theme.Warn, 0.07f); Lit = Theme.Warn; Visible = false; AccessibleName = "Restart needed"; AccessibleRole = AccessibleRole.Alert;
        head = Words(Theme.Bold, Theme.Warn); line = Words(Theme.Small, Theme.Text);
        Go = new AButton(); Go.Text = "Restart now"; Go.Glyph = "refresh"; Go.Font = Theme.Bold; Go.Cursor = Cursors.Hand; Go.SetBase(Theme.Warn, Anim.Mix(Theme.Warn, Color.White, 0.18f)); Go.Click += delegate { restart(); }; Controls.Add(Go);
        Hide_ = new AButton(); Hide_.Text = "\u2715"; Hide_.Font = Theme.Small; Hide_.Cursor = Cursors.Hand; Hide_.AccessibleName = "Hide until the next change"; Hide_.SetBase(BackColor, Anim.Mix(BackColor, Theme.Warn, 0.2f)); Hide_.Click += delegate { hide(); }; Controls.Add(Hide_);
        TweakCard.Tips.SetToolTip(Hide_, "Hide until the next change");
    }
    Label Words(Font f, Color col) { Label l = new Label(); l.UseMnemonic = false; l.AutoEllipsis = true; l.Font = f; l.ForeColor = col; Controls.Add(l); return l; }
    public int Tall { get { return 24 + head.Font.Height + line.Font.Height + 4; } }
    public void Say(int n) { head.Text = RestartNote.Head(n); line.Text = RestartNote.Line; }
    protected override void OnSizeChanged(EventArgs e) {
        base.OnSizeChanged(e); if (Hide_ == null || Width < 200) return;
        int w = TextRenderer.MeasureText(Go.Text, Go.Font).Width + 62; Hide_.SetBounds(Width - 44, (Height - 32) / 2, 32, 32); Go.SetBounds(Hide_.Left - 8 - w, (Height - 36) / 2, w, 36);
        int room = Go.Left - 18 - 12; head.SetBounds(18, 12, room, head.Font.Height + 2); line.SetBounds(18, 12 + head.Font.Height + 3, room, line.Font.Height + 2);
    }
}

partial class MainForm {
    RestartBar restartBar; int restartRev; bool restartHidden;

    void BuildRestartBar() {
        restartBar = new RestartBar(RestartPc, delegate { restartHidden = true; ShowRestart(); }); Controls.Add(restartBar);
        Timer look = new Timer(); look.Interval = 1000; look.Tick += delegate { RestartLook(); }; look.Start(); Disposed += delegate { look.Dispose(); };
    }
    void RestartLook() { if (restartRev == RestartNote.Rev || profBusy) return; restartRev = RestartNote.Rev; restartHidden = false; ShowRestart(); }
    void ShowRestart() {
        int n = restartHidden ? 0 : RestartNote.Ids().Count; if (n > 0) restartBar.Say(n);
        if (restartBar.Visible == n > 0) return;
        restartBar.Visible = n > 0; Relayout();
    }
    // The room the bar takes above the page.
    int LayRestart(int w) {
        if (restartBar == null || !restartBar.Visible) return 0;
        int x = Math.Max(Fluid.X0, (w - SideW - ContentW) / 2); restartBar.SetBounds(SideW + x, TopH, ContentW, restartBar.Tall); return restartBar.Height + 10;
    }

    void RestartPc() {
        if (profBusy) { SetStatus("Wait a moment: other changes are still running."); return; }
        if (Msg.Show(this, RestartNote.Question(RestartNote.Ids()), "Believer Tweaks", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes || SignInTask.DevRun) return;
        string o = Sys.Run("shutdown.exe", "/r /t 5").Trim();
        if (o.Length > 0) Msg.Show(this, "Windows could not restart the PC: " + o + "\r\n\r\nRestart it from the Start menu.", "Believer Tweaks", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
