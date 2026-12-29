// The page "Update", in every edition. It is in the menu only while the server has a newer version, in the accent colour and at the
// top. It opens by itself once for every new version and again after three days, but only from Home, and never over a question,
// the sign-in, a hidden window or while Fortnite runs. The download, its check and the installer are in Updates.cs.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

static class UpdNews {
    const int Days = 3;  // "Later": quiet for this long
    public static string Seen(string latest, DateTime today) { return latest + "|" + today.Date.Ticks.ToString(CultureInfo.InvariantCulture); }
    // seen = what Seen wrote when the page opened by itself the last time.
    public static bool Offer(string latest, string seen, DateTime today) {
        if (Upd.Parse(latest) == null) return false;
        string[] p = (seen ?? "").Split('|'); long t;
        if (p.Length != 2 || p[0] != latest || !long.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out t)) return true;
        long gone = today.Date.Ticks - t; return gone < 0 || gone >= Days * TimeSpan.TicksPerDay;
    }
    // The notes of the server as short lines: one per line, or one per sentence when they come as one text. At most eight.
    public static List<string> Lines(string notes) {
        List<string> r = new List<string>();
        foreach (string row in (notes ?? "").Replace("\r", "").Split('\n'))
            foreach (string s in Regex.Split(row, @"(?<=[.!])\s+(?=[A-Z])")) {
                string x = Regex.Replace(s, @"[\p{C}\s]+", " ").Trim().TrimStart('-', '*', ' '); if (x.Length == 0) continue;
                r.Add(x.Length > 160 ? x.Substring(0, 157).TrimEnd() + "..." : x); if (r.Count == 8) return r;
            }
        return r;
    }
    // Words of the page for a state, without the window (self-test).
    public static string[] Head(string latest, string have, bool newer, bool old, bool running) {
        if (running) return new[] { "Updating to " + latest, "The app closes and opens again by itself. You don't have to do anything." };
        if (newer) return new[] { "Believer Tweaks " + latest + " is here", old ? "Your version " + have + " is no longer supported. Undo keeps working." : "You have " + have + "." };
        return new[] { Upd.Parse(latest) == null ? "Believer Tweaks " + have : "You have the newest version", Upd.Parse(latest) == null ? "Not checked yet." : "Believer Tweaks " + have + ". A new version shows up here by itself." };
    }
}

partial class MainForm {
    RoundPanel upCard, upNewsCard, upHowCard; Label upTitle, upSub, upState; MeterBar upBar; Button upGo, upSide; RowList upHow; Label[] upLine; DotView[] upDot;
    bool upThere, upRun, upOffered; int upPct; string upErr = "";

    // A page that is not in the menu right now.
    bool NavHidden(string key) { return key == "update" ? !upThere : key != "library" && InHub(key); }  // the pages of Hub.cs share one entry

    void BuildUpdate() {
        Panel p = NewPage("Update", "New versions of Believer Tweaks.");
        upCard = Card(24, 92, 742, 150); p.Controls.Add(upCard);
        IconBox ib = new IconBox("update"); ib.Tint = Theme.Accent; ib.BackColor = Color.Transparent; ib.SetBounds(20, 20, 36, 36); upCard.Controls.Add(ib);
        upTitle = Lbl(upCard, "", Theme.Title, Theme.Text, 68, 16, 650, 36); Fluid.Set(upTitle, "W");
        upSub = Lbl(upCard, "", Theme.Body, Theme.Dim, 70, 54, 650, 22); Fluid.Set(upSub, "W");
        upGo = Btn(upCard, "Update now", true, 70, 90, 180, delegate { UpGo(); }); upGo.Height = 40; Fluid.Set(upGo, "L");
        upSide = Btn(upCard, "Later", false, 260, 90, 120, delegate { UpSide(); }); upSide.Height = 40; Fluid.Set(upSide, "L");
        upBar = new MeterBar(); upBar.SetBounds(70, 94, 650, 8); upCard.Controls.Add(upBar); Fluid.Set(upBar, "W");
        upState = Lbl(upCard, "", Theme.Small, Theme.Dim, 70, 110, 650, 36); Fluid.Set(upState, "W");

        upNewsCard = Card(24, 254, 742, 100); p.Controls.Add(upNewsCard); Lbl(upNewsCard, "What is new", Theme.Head, Theme.Text, 23, 14, 400, 24);
        upLine = new Label[8]; upDot = new DotView[8];
        for (int i = 0; i < 8; i++) {
            upDot[i] = new DotView(Theme.Good); upDot[i].SetBounds(26, 60, 6, 6); upNewsCard.Controls.Add(upDot[i]);
            upLine[i] = Lbl(upNewsCard, "", Theme.Body, Theme.Text, 44, 52, 676, 22); Fluid.Set(upLine[i], "W");
        }
        upHowCard = Card(24, 366, 742, 230); p.Controls.Add(upHowCard); Lbl(upHowCard, "How it works", Theme.Head, Theme.Text, 23, 14, 400, 24);
        upHow = new RowList(); upHow.SetBounds(2, 44, 738, 60); Fluid.Set(upHow, "W"); upHowCard.Controls.Add(upHow);
        Activated += delegate { UpdOffer(); };  // the app was in the tray or behind another window when the check ran
        UpShow();
    }

    bool UpLink { get { return updUrl != null && updUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase); } }

    void UpShow() {
        if (upCard == null) return;
        bool here = Upd.CanInstall(updUrl, updSha); string[] w = UpdNews.Head(updLatest, AppInfo.Version, upThere, updOld, upRun);
        upTitle.Text = w[0]; upSub.Text = w[1]; upSub.ForeColor = upThere && updOld && !upRun ? Theme.Warn : Theme.Dim;
        upGo.Visible = !upRun; upSide.Visible = !upRun && upThere; upBar.Visible = upRun;
        UpText(upGo, !upThere ? "Check again" : upErr.Length > 0 && here ? "Try again" : here ? "Update now" : UpLink ? "Open the download page" : "Check again");
        UpText(upSide, upErr.Length > 0 ? "Download in the browser" : "Later"); upSide.Left = upGo.Right + 10;
        upState.Text = upRun ? (upPct >= 100 ? "Checked. The installer starts now." : "Downloading: " + upPct + "%") : upErr; upState.ForeColor = upRun ? Theme.Dim : Theme.Warn;
        upState.Top = upRun ? 110 : 138; upState.Height = upRun ? 20 : 36; upState.Visible = upState.Text.Length > 0; upCard.Height = upRun ? 146 : upErr.Length > 0 ? 184 : 150; upBar.Set(upPct, 100);

        List<string> news = upThere ? UpdNews.Lines(updNotes) : new List<string>(); int y = 50;
        for (int i = 0; i < 8; i++) {
            bool on = i < news.Count; upLine[i].Visible = upDot[i].Visible = on; if (!on) continue;
            int h = TextRenderer.MeasureText(news[i], Theme.Body).Width > 660 ? 44 : 22; upLine[i].Text = news[i]; upLine[i].SetBounds(upLine[i].Left, y, upLine[i].Width, h); upDot[i].Top = y + 5; y += h + 6;
        }
        upNewsCard.Visible = news.Count > 0; upNewsCard.Top = upCard.Bottom + 12; upNewsCard.Height = y + 12;

        List<RowList.Row> rows = new List<RowList.Row>();
        rows.Add(UpRow("backups", "Your settings stay", "What is switched on, the saved old values and your sign-in are kept."));
        if (here) { rows.Add(UpRow("check", "The file is checked first", "It runs only when it is exactly the one our server signed.")); rows.Add(UpRow("latency", "About a minute", "The app closes, installs the new version and opens again. Close your game first.")); }
        else rows.Add(UpRow("update", "Install it over this version", "Download the installer in the browser and open it. You don't have to remove anything."));
        upHowCard.Visible = upThere; upHow.Set(rows); upHowCard.Top = news.Count > 0 ? upNewsCard.Bottom + 12 : upCard.Bottom + 12; upHowCard.Height = upHow.Bottom + 8;
        PageView pg = (PageView)pages[Array.IndexOf(navKeys, "update")]; pg.AutoScrollMinSize = new Size(0, (upThere ? upHowCard.Bottom : upCard.Bottom) + 16);
    }
    static RowList.Row UpRow(string icon, string title, string sub) { RowList.Row r = new RowList.Row(); r.Icon = icon; r.Tint = Theme.Ice; r.Title = title; r.Sub = sub; r.Right = ""; return r; }
    static void UpText(Button b, string text) { b.Text = text; b.Width = Math.Max(120, TextRenderer.MeasureText(text, b.Font).Width + 40); }

    void UpGo() {
        if (!upThere || !Upd.CanInstall(updUrl, updSha) && !UpLink) { CheckUpdates(true); return; }
        if (updInstalling) { SetStatus("Another download is already running. Wait a moment."); return; }
        if (Upd.CanInstall(updUrl, updSha)) { InstallUpdate(); return; }
        if (!OpenUrl(updUrl)) SetStatus("Could not open the browser. Open this address yourself: " + updUrl);
    }
    void UpSide() {
        if (upErr.Length == 0) { GoTo(0); SetStatus("The new version stays in the menu under Update."); return; }
        string page = !string.IsNullOrEmpty(updPage) && updPage.StartsWith("https://") ? updPage : updUrl; if (!OpenUrl(page)) SetStatus("Could not open the browser. Open this address yourself: " + page);
    }

    // The answer of the server is there: the tab appears or goes away.
    void UpdFound(bool newer) {
        bool was = upThere; upThere = newer; int i = Array.IndexOf(navKeys, "update");
        if (was != newer) { navs[i].Visible = newer; navs[i].Lit = newer ? Theme.Accent : Color.Empty; LaySidebar(sidePanel.Height); }
        UpShow();
    }
    void UpdOffer() {
        if (!upThere || upRun || upOffered || SignInTask.DevRun) return;
        if (!Visible || WindowState == FormWindowState.Minimized || !CanFocus || OverlayUp || (xr != null && xr.Visible) || !pages[0].Visible) return;
        if (!updOld && !UpdNews.Offer(updLatest, Settings.Get("upd_seen", ""), DateTime.Now)) { upOffered = true; return; }
        try { if (FnConfig.Running()) return; } catch { return; }
        upOffered = true; Settings.Set("upd_seen", UpdNews.Seen(updLatest, DateTime.Now)); ShowUpdate();
    }
    void ShowUpdate() { UpShow(); GoTo(Array.IndexOf(navKeys, "update")); }

    // Only for pictures: a made-up new version. how: 0 there, 1 downloading, 2 failed, 3 only in the browser, 4 nothing new.
    internal void UpSample(int how) {
        updLatest = how == 4 ? AppInfo.Version : "9.9.0"; updUrl = how == 3 ? "https://example.com/download/pro" : "https://example.com/BelieverTweaks-Setup.exe"; updSha = how == 3 ? "" : new string('a', 64); updOld = false;
        updNotes = "After a Fortnite update: see on one page what it changed here. New versions get a page of their own. Fixed: clearing the shader cache now covers AMD and Intel too.";
        upRun = how == 1; upPct = how == 1 ? 43 : 0; upErr = how == 2 ? "The download failed: the connection was closed. Nothing was changed." : ""; UpdFound(how != 4);
    }
}
