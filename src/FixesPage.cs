// Fixes page: leftovers of other tweak tools (Leftovers.cs) and repairs for things that go wrong around games: the connection,
// the graphics driver, sound, the clock, the taskbar, damaged Windows files. A repair runs only when its button is pressed.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

class FixItem {
    public string Id, Icon, Area, Title, Sub, Ask; public string State = ""; public Color Tint = Color.Empty;
    public Func<Action<string>, string> Work;  // gets a place to report progress; returns what was done, "!..." when it failed
}

static class Fix {
    // Runs a tool and reports the percentages it prints. Returns its exit code.
    public static int Tool(string file, string args, Encoding enc, Action<string> progress, string what) {
        ProcessStartInfo psi = new ProcessStartInfo(file, args); psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; if (enc != null) psi.StandardOutputEncoding = enc;
        using (Process p = Process.Start(psi)) {
            StringBuilder line = new StringBuilder(); int ch, last = -1;
            while ((ch = p.StandardOutput.Read()) >= 0) {
                if (ch == '\r' || ch == '\n') { line.Length = 0; continue; } line.Append((char)ch); if (ch != '%') continue;
                int pc = Percent(line.ToString()); if (pc >= 0 && pc != last) { last = pc; progress(what + " " + pc + "%"); }
            }
            p.WaitForExit(); return p.ExitCode;
        }
    }
    public static int Percent(string s) { Match m = Regex.Match(s, @"(\d{1,3})(?:[.,]\d+)?\s*%\s*$"); int n; return m.Success && int.TryParse(m.Groups[1].Value, out n) && n <= 100 ? n : -1; }
    internal static int Quiet(string file, string args) { if (!Path.IsPathRooted(file)) file = Path.Combine(Environment.SystemDirectory, file + ".exe");  /* never looked up in the app folder or PATH */ ProcessStartInfo psi = new ProcessStartInfo(file, args); psi.UseShellExecute = false; psi.CreateNoWindow = true; using (Process p = Process.Start(psi)) { p.WaitForExit(); return p.ExitCode; } }

    public static string Renew(Action<string> say) {
        say("Renewing..."); Sys.Run("ipconfig", "/flushdns"); Sys.Run("ipconfig", "/release"); Sys.Run("ipconfig", "/renew");
        return Sys.Gateway() != null ? "Connected again, with a fresh address." : "!The connection did not come back by itself. Unplug the cable or turn Wi-Fi off and on.";
    }
    public static string ResetNet(Action<string> say) {
        say("Resetting..."); int a = Quiet("netsh", "winsock reset"); Quiet("netsh", "int ip reset"); Sys.Run("ipconfig", "/flushdns");
        return a == 0 ? "Done. Restart the PC to finish." : "!Windows did not reset the network (code " + a + ").";
    }
    public static string RestartGpu(Action<string> say) {
        say("Restarting..."); int ok = 0, code = 0; string pnp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"System32\pnputil.exe");
        foreach (string id in Sys.DedicatedGpus().Distinct()) { code = Quiet(pnp, "/restart-device \"" + id + "\""); if (code == 0 || code == 3010) ok++; }
        return ok == 0 ? "!Windows did not restart the driver. Restart the PC instead." : code == 3010 ? "Windows wants a restart of the PC to finish." : "The graphics driver was restarted.";
    }
    public static string Clock(Action<string> say) {
        say("Setting the clock..."); Quiet("net", "start w32time"); int c = Quiet("w32tm", "/resync /force"); if (c != 0) { System.Threading.Thread.Sleep(2500); c = Quiet("w32tm", "/resync"); }
        return c == 0 ? "The clock is set from the internet." : "!The time server did not answer. Check the connection and try again.";
    }
    public static string Sound(Action<string> say) {
        say("Restarting..."); Quiet("net", "stop audiosrv /y"); Quiet("net", "stop AudioEndpointBuilder /y"); Quiet("net", "start AudioEndpointBuilder"); int c = Quiet("net", "start audiosrv");
        return c == 0 || Sys.Run("sc.exe", "query audiosrv").Contains("RUNNING") ? "Windows sound was restarted." : "!Windows sound did not start. Restart the PC.";
    }
    public static string Taskbar(Action<string> say) {
        say("Restarting..."); int me = Process.GetCurrentProcess().SessionId, n = 0;
        foreach (Process p in Process.GetProcessesByName("explorer")) { try { if (p.SessionId == me) { p.Kill(); p.WaitForExit(3000); } } catch { } finally { p.Dispose(); } }
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Explorer");
        try { foreach (string f in Directory.GetFiles(dir, "*cache_*.db")) try { File.Delete(f); n++; } catch { } } catch { }
        for (int i = 0; i < 16; i++) { System.Threading.Thread.Sleep(500); Process[] e = Process.GetProcessesByName("explorer"); foreach (Process x in e) x.Dispose(); if (e.Length > 0) return "The taskbar was restarted. Icons are rebuilt as you see them."; }  // Windows starts it again by itself
        return "!The taskbar did not come back by itself. Press Ctrl+Shift+Esc, choose Run new task and type explorer.";  // started from here it would run as administrator
    }
    public static string Files(Action<string> say) {
        say("Starting..."); int a = Tool("dism.exe", "/Online /Cleanup-Image /RestoreHealth", null, say, "Step 1 of 2:");
        say("Step 2 of 2..."); Tool("sfc.exe", "/scannow", Encoding.Unicode, say, "Step 2 of 2:");
        return a == 0 ? "Done. Damaged files were replaced if there were any. Restart the PC." : "!Windows could not repair everything (code 0x" + a.ToString("X8") + "). Check the internet connection and try again.";
    }
}

partial class MainForm {
    PageView fixPage; RoundPanel loCard, fixCard; RowList loList, fixList; Label loState; List<FixItem> fixes = new List<FixItem>(); string fixRunning; bool loBusy, loDone;

    void BuildFixes() {
        Panel p = NewPage("Fixes", "When something is broken: one button each. Nothing runs by itself."); fixPage = (PageView)p;
        BuildFnCard(p); loCard = Card(24, 180, 742, 140); p.Controls.Add(loCard);
        IconBox ib = new IconBox("check"); ib.Tint = Theme.Ice; ib.BackColor = Color.Transparent; ib.SetBounds(20, 18, 36, 36); loCard.Controls.Add(ib);
        Lbl(loCard, "Leftovers of other tweak tools", Theme.Head, Theme.Text, 69, 14, 420, 24);
        loState = Lbl(loCard, "Checking...", Theme.Small, Theme.Dim, 70, 40, 600, 18); Fluid.Set(loState, "W");
        LinkLbl(loCard, "Check again  ›", 722 - 130, 18, 130, delegate { FixScan(); });
        loList = new RowList(); loList.FirstActMain = false; loList.SetBounds(2, 70, 738, 60); Fluid.Set(loList, "W"); loCard.Controls.Add(loList);

        fixCard = Card(24, 244, 742, 200); p.Controls.Add(fixCard);
        Lbl(fixCard, "Quick fixes", Theme.Head, Theme.Text, 20, 14, 420, 24);
        fixList = new RowList(); fixList.SetBounds(2, 46, 738, 60); Fluid.Set(fixList, "W"); fixCard.Controls.Add(fixList);

        Action<string, string, string, string, string, string, Func<Action<string>, string>> add = delegate(string id, string icon, string area, string title, string sub, string ask, Func<Action<string>, string> work) { FixItem f = new FixItem(); f.Id = id; f.Icon = icon; f.Area = area; f.Title = title; f.Sub = sub; f.Ask = ask; f.Work = work; fixes.Add(f); };
        add("renew", "net", "net", "Renew the connection", "Lag or “no internet” that a restart of the PC would fix.", "Renew the connection now?\r\n\r\nThe internet drops for a few seconds. Do not do this in the middle of a match.", Fix.Renew);
        add("netreset", "route", "net", "Reset the network settings", "For a connection that other tools or VPNs have broken. Needs a restart.", "Reset the Windows network settings?\r\n\r\nWinsock and TCP/IP go back to the Windows standard. A fixed IP address, VPN programs and network tweaks have to be set up again. This cannot be undone, and the PC needs a restart.", Fix.ResetNet);
        add("gpu", "gpu", "gpu", "Restart the graphics driver", "Flicker, a black game window, or FPS that stay low until a restart.", "Restart the graphics driver?\r\n\r\nClose your game and other programs that use the graphics card first. The screen goes black for a few seconds.", Fix.RestartGpu);
        add("shader", "clean", "fps", "Clear the shader cache", "Stutter or broken textures after an update of the game or the driver. The next game start takes longer.", "Clear the shader cache?\r\n\r\nClose Fortnite and the Epic Games Launcher first. The graphics driver builds the cache again, so the first match after this may stutter.", FnUpdate.ClearShaders);
        add("sound", "sound", "gamemode", "Restart Windows sound", "No sound, no microphone, or crackling in the game.", "Restart Windows sound?\r\n\r\nSound stops for a moment. Some programs need to be opened again to play sound.", Fix.Sound);
        add("clock", "latency", "system", "Set the clock", "A wrong clock breaks the Epic sign-in and matchmaking.", null, Fix.Clock);
        add("taskbar", "system", "system", "Repair the taskbar and icons", "White icons, a stuck taskbar or Start menu.", "Restart the taskbar?\r\n\r\nOpen folder windows close. Programs and games stay open.", Fix.Taskbar);
        add("files", "fixes", "system", "Repair Windows files", "Crashes and errors that nothing else fixes. Takes 5 to 30 minutes.", "Check and repair the Windows files?\r\n\r\nWindows compares its own files with the originals and replaces damaged ones (DISM and SFC). It takes 5 to 30 minutes. You can keep using the PC, but do not restart it.", Fix.Files);
        FixShow();
    }
    void FixesOpen() { if (!loDone) FixScan(); }

    List<KeyValuePair<Leftover, string>> loFound = new List<KeyValuePair<Leftover, string>>();
    void FixScan() {
        if (loBusy) return; loBusy = true; loState.Text = "Checking..."; loState.ForeColor = Theme.Dim; List<KeyValuePair<Leftover, string>> res = null;
        Bg(delegate { FnLook(); res = Leftovers.Scan(); return null; }, delegate(string err) { loBusy = false; loDone = true; loFound = res ?? new List<KeyValuePair<Leftover, string>>(); FixShow(); if (err != null) loState.Text = err; });
    }

    // Deletes what the cleanup item with this name holds; returns the bytes freed. Files in use are skipped.
    long CleanBytes(string prefix) {
        long n = 0;
        foreach (CleanItem ci in clean) { if (!ci.Name.StartsWith(prefix) || ci.Bin || ci.Svc != null) continue; foreach (string path in ci.Paths) { try { n += Sys.DeleteContents(path); } catch { } } }
        return n;
    }

    void FixShow() { if (fixPage != null) Design(fixPage, FixShowNow); }
    void FixShowNow() {
        FnShow(); loCard.Top = fnCard.Bottom + 12;
        int bad = loFound.Count(k => k.Value != null);
        if (loDone) { loState.Text = bad == 0 ? "All good: " + Leftovers.All.Count + " settings that other tools often break are fine." : bad == 1 ? "1 setting holds this PC back. Put back the Windows standard:" : bad + " settings hold this PC back. Put back the Windows standard:"; loState.ForeColor = bad == 0 ? Theme.Good : Theme.Warn; }
        List<RowList.Row> rows = new List<RowList.Row>();
        foreach (KeyValuePair<Leftover, string> k in loFound.OrderBy(k => k.Value == null ? 1 : 0)) {
            Leftover l = k.Key; bool on = k.Value == null; RowList.Row r = new RowList.Row(); r.Icon = on ? "check" : "alert"; r.Tint = on ? Theme.Good : Theme.Warn; r.Title = l.Fix.Title; r.Sub = on ? "Fixed here. The Windows standard is in place." : l.Why;
            r.Right = on ? "" : k.Value; r.RightTint = Theme.Warn; r.Acts = new[] { on ? "Undo" : "Fix" }; r.Do = delegate { LeftoverSwitch(l, !on); }; rows.Add(r);
        }
        loList.Visible = rows.Count > 0; if (rows.Count > 0) loList.Set(rows); loCard.Height = rows.Count > 0 ? loList.Bottom + 8 : 76;

        rows = new List<RowList.Row>();
        foreach (FixItem x in fixes) {
            FixItem f = x; RowList.Row r = new RowList.Row(); r.Icon = f.Icon; r.Tint = HomeTint(f.Area); r.Title = f.Title; r.Sub = f.State.Length > 0 ? f.State : f.Sub; r.Right = ""; bool mine = fixRunning == f.Id;
            r.Acts = new[] { mine ? "Working" : "Run" }; r.Do = delegate { FixRun(f); }; rows.Add(r);
        }
        fixList.Set(rows); fixCard.Top = loCard.Bottom + 12; fixCard.Height = fixList.Bottom + 8;
        fixPage.AutoScrollMinSize = new Size(0, fixCard.Bottom + 16);
    }

    void LeftoverSwitch(Leftover l, bool on) {
        if (on && !CanApply(l.Fix)) { NeedPro("Applying fixes"); return; }
        if (Settings.ReadOnly) { SetStatus("Read-only mode is on: turn it off in Settings first."); return; }
        try {
            if (on) { if (l.Fix.IsOn()) l.Fix.Disable(); MakeRestore(); l.Fix.Enable(); SetStatus("Saved: the Windows standard is back. Restart the PC to finish."); }
            else { if (Msg.Show(this, "Put the old value back?\r\n\r\n" + l.Fix.Title + ". " + l.Why, "Fixes", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return; l.Fix.Disable(); SetStatus("Reverted: the old value is back."); }
        } catch (Exception ex) { SetStatus("Error: " + l.Fix.Title + " — " + ex.Message); }
        UpdateCount(); FixScan();
    }

    void FixRun(FixItem f) {
        if (fixRunning != null) { SetStatus("One fix at a time: wait until the current one is done."); return; }
        if (Settings.ReadOnly) { SetStatus("Read-only mode is on: turn it off in Settings first."); return; }
        if (f.Ask != null && Msg.Show(this, f.Ask, f.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        fixRunning = f.Id; f.State = "Working..."; FixRow(f);
        Action<string> say = delegate(string s) { try { BeginInvoke((MethodInvoker)delegate { f.State = s; FixRow(f); }); } catch { } };
        Bg(delegate { return f.Work(say); }, delegate(string res) {
            bool bad = res == null || res.StartsWith("!") || res.StartsWith("Error"); string t = (res ?? "Done.").TrimStart('!');
            fixRunning = null; f.State = (bad ? "" : DateTime.Now.ToString("HH:mm") + ", ") + t; FixRow(f); Journal.Add("fix", f.Title, "-", t, bad ? "failed" : "ok"); SetStatus(bad ? "Error: " + f.Title + " — " + t : "Saved: " + t);
        });
    }
    void FixRow(FixItem f) { int i = fixes.IndexOf(f); if (i < 0 || i >= fixList.Rows.Count) return; fixList.Rows[i].Sub = f.State.Length > 0 ? f.State : f.Sub; fixList.Rows[i].Acts = new[] { fixRunning == f.Id ? "Working" : "Run" }; fixList.Invalidate(); }
}
