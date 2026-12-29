// Link to our Discord community, shown to everyone: in the top bar, on the sign-in screen and in Account.
// The server sends the invite (FN_DISCORD_INVITE) in /api/version; it is cached so the link also shows offline.
// Only Discord invite links are kept, and the link only appears once the server has one.
// Also here: the request for stars (Rate.cs), once, only after a week and with a No thanks, and the link to our free Believer Aim.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

partial class MainForm {
    NavBtn navDiscord; Label gateDiscord;

    internal static bool IsInvite(string s) {
        return s != null && Regex.IsMatch(s, @"\Ahttps://(discord\.gg|discord\.com/invite)/[A-Za-z0-9-]{2,32}\z");
    }

    internal static string DiscordInvite { get { string s = Settings.Get("discord_invite", ""); return IsInvite(s) ? s : ""; } }

    // The value the server sent; an empty one removes the link (the server no longer has an invite).
    void SetInvite(string inv) {
        if (!IsInvite(inv)) inv = "";
        if (inv != Settings.Get("discord_invite", "")) Settings.Set("discord_invite", inv);
        ShowInvite();
    }

    void ShowInvite() {
        bool on = DiscordInvite.Length > 0;
        if (navDiscord != null) navDiscord.Visible = on;
        if (gateDiscord != null) gateDiscord.Visible = on;
    }

    void BuildDiscordNav(Control side) {
        navDiscord = new NavBtn("discord", "Join our Discord"); navDiscord.IconColor = DiscordBlue; navDiscord.Compact = true;
        navDiscord.SetBounds(WinW - SideW - 116 - 8 - 40, 11, 40, 34); navDiscord.Visible = false;
        if (navTip != null) navTip.SetToolTip(navDiscord, "Join our Discord");
        navDiscord.Click += delegate { OpenInvite(); };
        side.Controls.Add(navDiscord);
        ShowInvite();
    }

    void OpenInvite() {
        string inv = DiscordInvite;
        if (inv.Length == 0 && lastMe != null && lastMe.Ok) inv = Api.S(lastMe.Json, "discord_invite");
        if (!IsInvite(inv)) { SetStatus("The Discord link is not available yet. Try again later."); return; }
        if (OpenUrl(inv)) SetStatus("Opened our Discord in your browser.");
        else SetStatus("Could not open the browser. Open this address yourself: " + inv);
    }

    // ---- A week after the first signed-in day the window for stars (Rate.cs) opens by itself, once. After "Later" the help card on Home
    // still asks, for two weeks at most, and never again once stars were sent or "No thanks" was pressed. Never while a game runs, and
    // only while the server says that this account can rate (a week with the app, nothing written yet). Nothing about this PC is sent.
    internal const int ReviewAfter = 7, ReviewFor = 14;
    internal static bool ReviewDev;  // for a picture
    bool reviewOn;

    static string DayText(DateTime d) { return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
    static bool DayOf(string s, out DateTime d) { return DateTime.TryParseExact(s ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d); }

    // The first day with the app. Who had it before this version: the day of the oldest change in the history.
    internal static string FirstDay(List<JournalEntry> log, DateTime today) {
        DateTime first = today, d;
        foreach (JournalEntry e in log) if (e.Time != null && e.Time.Length >= 10 && DayOf(e.Time.Substring(0, 10), out d) && d < first) first = d;
        return DayText(first);
    }
    internal static bool ReviewDue(string since, string shown, string done, DateTime today) {
        DateTime a, b;
        if (done == "1" || !DayOf(since, out a) || (today - a).TotalDays < ReviewAfter) return false;
        return !DayOf(shown, out b) || (today - b).TotalDays < ReviewFor;
    }
    internal static bool ReviewFits(bool open, bool game) { return open && !game; }
    static bool GameOpen() {
        foreach (PlayGame g in PlayGame.Choices(null, null, false)) { Process[] ps = Process.GetProcessesByName(g.Proc); foreach (Process p in ps) p.Dispose(); if (ps.Length > 0) return true; }
        return false;
    }
    bool ReviewNow() {
        if (ReviewDev) return true;
        if (SignInTask.DevRun || Api.Access == null || !License.RateOpen) return false;
        DateTime today = DateTime.Today, d;
        if (!DayOf(Settings.Get("used_since", ""), out d)) Settings.Set("used_since", FirstDay(Journal.All(), today));
        if (!ReviewDue(Settings.Get("used_since", ""), Settings.Get("review_shown", ""), Settings.Get("review_done", "0"), today)) return false;
        if (!ReviewFits(License.RateOpen, GameOpen())) return false;
        if (!DayOf(Settings.Get("review_shown", ""), out d)) Settings.Set("review_shown", DayText(today));
        return true;
    }
    // For three days after an update of the game the same card leads to "After a Fortnite update" on Fixes, until it was pressed once.
    bool fnOn; string fnTicks = ""; internal static bool FnDev;
    bool FnNews() {
        if (SignInTask.DevRun && !FnDev) return false;
        try {
            string exe = Sys.FnExe(); if (exe == null || !File.Exists(exe)) return false;
            FnFacts f = new FnFacts { Found = true, Updated = File.GetLastWriteTime(exe) }; fnTicks = f.Updated.Ticks.ToString();
            return FnDev || FnUpdate.Due(f, Settings.Get("fn_shown", ""), DateTime.Now);
        } catch { return false; }
    }
    // The third card at the top of Home: help on Discord, the request, or an update of the game.
    LinkText reviewNo;
    void UpdateHelpCard() {
        fnOn = FnNews(); if (fnOn) { reviewOn = false; ReviewNoShow(); hqVal[2].Text = "Fortnite was updated"; hqSub[2].Text = "See what it changed here"; hqGo[2].Text = "Check it"; hqIcon[2].Key = "gamemode"; return; }
        reviewOn = ReviewNow(); ReviewNoShow();
        hqVal[2].Text = reviewOn ? "How is it going?" : "Need help?"; hqSub[2].Text = reviewOn ? "Good or bad, tell us" : "Ask us and other players";
        hqGo[2].Text = reviewOn ? "Rate the app" : "Open Discord"; hqIcon[2].Key = reviewOn ? "news" : "help";
    }
    // The way out of the request: one press and it never comes back.
    void ReviewNoShow() {
        reviewNo.Visible = reviewOn; if (reviewOn) reviewNo.BringToFront();
    }
    void ReviewNever() { Settings.Set("review_done", "1"); UpdateHelpCard(); SetStatus("All right. We will not ask again."); }
    void HelpCardClick() {
        if (fnOn) { Settings.Set("fn_shown", fnTicks); GoTo(Array.IndexOf(PageKeys, "fixes")); UpdateHelpCard(); return; }
        if (!reviewOn) { OpenInvite(); return; }
        RateAsk();
    }

    // Once a second (Pages.cs). The window opens only over our own Home page, in front and with nothing else open: never over a game,
    // another program or a question of ours.
    bool rateSeen;
    void RateTick() {
        if (tick % 5 != 0 || SignInTask.DevRun) return;
        if (reviewOn && GameOpen()) { UpdateHelpCard(); return; }
        if (!reviewOn && !fnOn && tick % 30 == 0 && License.RateOpen && ReviewNow()) UpdateHelpCard();
        if (!reviewOn || rateSeen || tick < 20 || Settings.Get("rate_asked", "0") == "1") return;
        if (Form.ActiveForm != this || WindowState == FormWindowState.Minimized || !pages[0].Visible || (gate != null && gate.Visible) || AskBusy()) return;
        RateAsk();
    }
    bool AskBusy() { return false; }
    static string RateSend(Dictionary<string, object> d) { return RateWindow.Why(Api.Call("POST", "/api/review", d, true)); }
    void RateAsk() {
        rateSeen = true; Settings.Set("rate_asked", "1");
        using (RateWindow w = new RateWindow(DisplayName(), RateSend)) {
            DialogResult r = w.ShowDialog(this);
            if (w.Never) { ReviewNever(); return; }
            if (r != DialogResult.OK) return;
            License.RateOpen = false; Settings.Set("review_done", "1"); UpdateHelpCard();
            SetStatus(w.Shares ? "Thank you! Our team looks at your words first, then they show up on the website." : "Thank you! Your rating is saved.");
        }
    }

    // ---- Believer Aim, our free aim trainer: the last card on Home. Opens it when it is installed, otherwise its download.
    RoundPanel homeAim; Label aimSub; Button aimGo;
    void AddAimCard(Panel p, int y) {
        RoundPanel c = homeAim = Card(24, y, 742, 76); p.Controls.Add(c);
        IconBox ib = new IconBox("input"); ib.Tint = Theme.Accent; ib.BackColor = Color.Transparent; ib.Location = new Point(18, 20); c.Controls.Add(ib);
        Lbl(c, "Believer Aim is free", Theme.Bold, Theme.Text, 68, 16, 480, 22);
        aimSub = Lbl(c, "", Theme.Small, Theme.Dim, 68, 40, 490, 18); aimSub.AutoEllipsis = true;
        aimGo = Btn(c, "Download", false, 580, 19, 140, delegate { OpenAim(); });
        UpdateAimCard();
    }
    void UpdateAimCard() {
        if (aimGo == null) return;
        bool here = AimApp.Find() != null; aimGo.Text = here ? "Open" : "Download";
        aimSub.Text = here ? "It is installed on this PC. Warm up before you play." : "Train with your own Fortnite sensitivity. A separate app, no account needed.";
    }
    void OpenAim() {
        string exe = AimApp.Find();
        if (exe == null) { OpenAppDownload("aim_url", "Believer Aim"); return; }
        // through Explorer, so it starts with normal rights and not with ours
        try { using (Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + exe + "\"")) { } SetStatus("Opening Believer Aim."); }
        catch (Exception e) { SetStatus("Could not open Believer Aim: " + e.Message); }
    }
}

// Believer Aim on this PC. Its installer writes the folder under HKLM, where only an administrator can change it.
static class AimApp {
    public static string Find() {
        try {
            using (RegistryKey lm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Default))
            using (RegistryKey k = lm.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\BelieverAim")) return InFolder(k == null ? null : k.GetValue("InstallLocation") as string);
        } catch { return null; }
    }
    public static string InFolder(string dir) {
        try { if (string.IsNullOrEmpty(dir) || !Path.IsPathRooted(dir) || dir.IndexOf('"') >= 0) return null; string f = Path.Combine(dir, "BelieverAim.exe"); return File.Exists(f) ? f : null; } catch { return null; }
    }
}
