// The PC Check page (both apps): runs PcCheck in the background, lists what it found with a fix or a how-to for each,
// and shows the result on Home and as a dot next to "PC Check" in the sidebar.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class MainForm {
    Panel checkPage; RoundPanel checkHead; Label checkTitle, checkSub; IconBox checkIcon; Button checkRun;
    List<Control> checkRows = new List<Control>(); List<Finding> checkLast; bool checkBusy; int pcProblems = -1;

    void BuildCheck() {
        Panel p = NewPage("PC Check", "Setup mistakes that cost you FPS: monitor, cable, memory, drivers.");
        checkPage = p;
        checkHead = Card(24, 92, 742, 96); p.Controls.Add(checkHead);
        checkIcon = new IconBox("check"); checkIcon.Size = new Size(44, 44); checkIcon.Location = new Point(20, 26); checkHead.Controls.Add(checkIcon);
        checkTitle = Lbl(checkHead, "Not checked yet", Theme.Big, Theme.Text, 78, 18, 440, 32);
        checkSub = Lbl(checkHead, "Takes a few seconds. Nothing is changed unless you press a button.", Theme.Small, Theme.Dim, 80, 52, 460, 18);
        checkRun = Btn(checkHead, "Check now", true, 742 - 20 - 150, 29, 150, delegate { RunCheck(); });
        // 4.0: the X-Ray (PC Check plus latency, router, background apps and settings, with a score) opens again from here
        Chip xray = new Chip("X-Ray", Theme.Ice, true); xray.Location = new Point(742 - 20 - 150 - 14 - xray.Width, 36);
        xray.AccessibleName = "Open the X-Ray of this PC"; xray.Click += delegate { ShowXRay(null); }; checkHead.Controls.Add(xray); xray.BringToFront(); Fluid.Set(xray, "R");
    }

    void RunCheck() {
        if (checkBusy) return;
        checkBusy = true; if (checkRun != null) { checkRun.Enabled = false; checkRun.Text = "Checking..."; }
        Hw h = hw;
        System.Threading.ThreadPool.QueueUserWorkItem(delegate {
            List<Finding> res; try { res = PcCheck.Run(h); } catch (Exception ex) { res = new List<Finding> { new Finding("err", Finding.Info, "Check failed", ex.Message) }; }
            try { BeginInvoke((MethodInvoker)delegate { checkBusy = false; ShowCheck(res); }); } catch { }
        });
    }

    void ShowCheck(List<Finding> res) { Design(checkPage, delegate { ShowCheckNow(res); }); }
    void ShowCheckNow(List<Finding> res) {
        checkLast = res; BiosTrayNote(res); BiosWatch.Keep(false);
        int bad = res.Count(f => f.Level == Finding.Bad), warn = res.Count(f => f.Level == Finding.Warn), tips = res.Count(f => f.Level == Finding.Info);
        pcProblems = bad + warn;
        checkRun.Enabled = true; checkRun.Text = "Check again";
        checkTitle.Text = pcProblems == 0 ? "No problems found" : pcProblems + (pcProblems == 1 ? " problem found" : " problems found");
        checkSub.Text = res.Count + " checks" + (tips > 0 ? ", " + tips + (tips == 1 ? " tip" : " tips") : "") + ", checked at " + DateTime.Now.ToString("h:mm tt");
        checkIcon.Tint = bad > 0 ? Theme.Bad : (warn > 0 ? Theme.Warn : Theme.On); checkIcon.Invalidate();

        foreach (Control c in checkRows) { checkPage.Controls.Remove(c); c.Dispose(); }
        checkRows.Clear();
        int y = 202 + checkPage.AutoScrollPosition.Y;
        foreach (Finding f in res) {
            int tw = f.Action.Length > 0 ? 500 : 560, th = TextRenderer.MeasureText(f.Text, Theme.Small, new Size(tw, 400), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 2, h = Math.Max(38 + th + 14, f.Other.Length > 0 ? 88 : 0);
            RoundPanel c = Card(40, y, 742, h);
            Color tint = f.Level == Finding.Bad ? Theme.Bad : (f.Level == Finding.Warn ? Theme.Warn : (f.Level == Finding.Info ? Theme.Ice : Theme.On));
            IconBox ib = new IconBox(CheckIcon(f.Id)); ib.Tint = tint; ib.Location = new Point(18, (h - ib.Height) / 2); c.Controls.Add(ib);
            Label ti = Lbl(c, f.Title, Theme.Bold, Theme.Text, 68, 14, tw, 20); ti.AutoEllipsis = true;
            Lbl(c, f.Text, Theme.Small, Theme.Dim, 68, 37, tw, th);
            if (f.Action.Length > 0) {
                Finding ff = f; bool primary = f.Action == "Fix" || f.Action.StartsWith("Set ");
                Button b = Btn(c, f.Action, primary, 742 - 18 - 150, (h - 36) / 2, 150, delegate { CheckAction(ff); }); b.Height = 36;
                if (f.Other.Length > 0) { b.Top -= 12; Label o = LinkLike(c, f.Other, 742 - 18 - 150, b.Bottom + 5, 150, delegate { BiosWatch.Keep(true); RunCheck(); }); o.TextAlign = ContentAlignment.MiddleCenter; o.BackColor = Color.Transparent; }
            }
            else {
                PillLabel pl = new PillLabel(); pl.Text = f.Level == Finding.Ok ? "GOOD" : f.Level == Finding.Info ? "TIP" : "CHECK"; pl.Font = Theme.Caps; pl.ForeColor = tint; pl.Size = new Size(TextRenderer.MeasureText(pl.Text, Theme.Caps).Width + 18, 22);
                pl.Location = new Point(742 - 20 - pl.Width, (h - 22) / 2); c.Controls.Add(pl);
            }
            if (f.Level == Finding.Bad || f.Level == Finding.Warn) c.Lit = tint;
            checkPage.Controls.Add(c); checkRows.Add(c);  // Polish() runs on it through ControlAdded
            y += h + 10;
        }
        checkPage.AutoScrollMinSize = new Size(0, y - checkPage.AutoScrollPosition.Y + 10);
        UpdateCheckBadge();
    }

    static string CheckIcon(string id) {
        switch (id) { case "hz": case "cable": return "game"; case "driver": case "gpu": return "gpu"; case "plan": return "boost"; case "disk": case "fnhdd": return "disk"; case "ram": return "memory"; case "biosreset": case "biosnew": return "bios"; case "battery": return "battery"; default: return "info"; }
    }
    void UpdateCheckBadge() {
        if (checkLast != null) NavDot("check", checkLast.Any(f => f.Level == Finding.Bad) ? Theme.Bad : (pcProblems > 0 ? Theme.Warn : Theme.On));
        UpdateHomeStatus();
    }

    // ---------------------------------------------------------------- fixes and how-tos
    void CheckAction(Finding f) {
        switch (f.Id) {
            case "hz": FixHz((PcCheck.Screen)f.Data); return;
            case "driver":
                if (!OpenUrl(f.Data as string)) SetStatus("Could not open the browser. Open this address yourself: " + f.Data);
                else SetStatus("Opened the driver download page. Install it, then press Check again.");
                return;
            case "gpu":
            case "plan": if (ApplyTweakById(f.Id == "gpu" ? "gpupref" : "power")) RunCheck(); return;
            case "disk": GoTo(Array.IndexOf(navKeys, "clean")); return;
            case "biosnew": BiosWatch.Keep(true); RunCheck(); return;
            case "biosreset":
                bool[] lost = (bool[])f.Data; Info("Put the BIOS settings back", BiosWatch.HowTo(lost[0], lost[1])); return;
            case "ram":
                Info("Turn on XMP / EXPO",
                    "XMP (Intel) or EXPO / DOCP (AMD) is a BIOS switch that runs your memory at the speed printed on its box.\r\n\r\n" +
                    "1. Restart the PC and press Delete or F2 while it starts to open the BIOS.\r\n" +
                    "2. Find XMP, EXPO, DOCP or \"Memory profile\" (often on the first screen or under Overclocking / Ai Tweaker).\r\n" +
                    "3. Set it to Profile 1 (or Enabled), then Save & Exit (usually F10).\r\n\r\n" +
                    "If the PC does not start after this, it goes back to the old setting on its own after a few tries; you can also turn XMP off again the same way.");
                return;
            case "fnhdd":
                Info("Move Fortnite to an SSD",
                    "In Epic Games Launcher: Library > Fortnite > the three dots > Manage > Move, then pick a folder on your SSD.\r\n\r\n" +
                    "If Move is not offered: uninstall Fortnite and install it again, choosing a folder on the SSD. Your account, skins and settings stay.");
                return;
        }
    }

    void Info(string title, string text) { Msg.Show(this, text, title, MessageBoxButtons.OK, MessageBoxIcon.Information); }

    // Turns one tweak on the same way its switch does (licence check, restore point, journal).
    bool ApplyTweakById(string id) {
        Tweak t = Tweaks.All.FirstOrDefault(x => x.Id == id); if (t == null) return false;
        if (t.IsOn()) { SetStatus(t.Title + " is already on."); return true; }
        if (!CanApply(t)) { NeedPro("Applying tweaks"); return false; }
        if (Settings.ReadOnly) { SetStatus("Read-only mode is on: turn it off in Settings to apply fixes."); return false; }
        if (!ConfirmUse(t)) { SetStatus("Not changed: " + t.Title + "."); return false; }
        try { MakeRestore(); t.Enable(); SetStatus("Enabled: " + t.Title + (t.Reboot ? " (reboot required)" : "")); }
        catch (Exception ex) { SetStatus("Error: " + t.Title + " — " + ex.Message); return false; }
        RefreshToggles(); return true;
    }

    // New refresh rate with a 15-second "keep?" window, like Windows does: if the screen goes black, it comes back on its own.
    void FixHz(PcCheck.Screen s) {
        if (Settings.ReadOnly) { SetStatus("Read-only mode is on: turn it off in Settings to apply fixes."); return; }
        int old = s.Hz, r = PcCheck.SetHz(s.Dev, s.MaxHz);
        if (r != 0) {
            SetStatus("Windows did not accept " + s.MaxHz + " Hz (code " + r + "). Set it in Settings > Display > Advanced display.");
            try { Process.Start("ms-settings:display-advanced"); } catch { }
            return;
        }
        Form f = new Form(); f.Text = "Keep this refresh rate?"; f.FormBorderStyle = FormBorderStyle.FixedDialog; f.StartPosition = FormStartPosition.CenterParent;
        f.MaximizeBox = false; f.MinimizeBox = false; f.ShowInTaskbar = false; f.ClientSize = new Size(420, 150); f.BackColor = Theme.Bg; f.ForeColor = Theme.Text; f.TopMost = true;
        Lbl(f, "Now at " + s.MaxHz + " Hz. Keep it?", Theme.Head, Theme.Text, 20, 16, 380, 26);
        Label left = Lbl(f, "", Theme.Small, Theme.Dim, 20, 48, 380, 34);
        int sec = 15; bool keep = false;
        Timer tm = new Timer(); tm.Interval = 1000;
        Action tick = delegate { left.Text = "If you press nothing, the screen goes back to " + old + " Hz in " + sec + " s."; };
        tick(); tm.Tick += delegate { sec--; if (sec <= 0) { tm.Stop(); f.Close(); } else tick(); };
        Btn(f, "Keep " + s.MaxHz + " Hz", true, 20, 94, 180, delegate { keep = true; tm.Stop(); f.Close(); });
        Btn(f, "Go back", false, 210, 94, 120, delegate { tm.Stop(); f.Close(); });
        tm.Start(); f.ShowDialog(this); tm.Dispose(); f.Dispose();
        if (keep) SetStatus("Enabled: " + s.MaxHz + " Hz. You can change it back in Settings > Display > Advanced display.");
        else { PcCheck.SetHz(s.Dev, old); SetStatus("Refresh rate back to " + old + " Hz."); }
        RunCheck();
    }
}
