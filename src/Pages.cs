// New interface: sidebar with sections, Home dashboard, Profiles, Backups, Account, Settings.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

static class Prompt {
    public static string Ask(string title, string label, bool password) {
        Form f = new Form(); f.Text = title; f.FormBorderStyle = FormBorderStyle.FixedDialog; f.StartPosition = FormStartPosition.CenterParent;
        f.ClientSize = new Size(400, 140); f.MaximizeBox = false; f.MinimizeBox = false; f.BackColor = Theme.Card; f.ForeColor = Theme.Text; f.Font = Theme.Body; f.ShowIcon = false;
        Label l = new Label(); l.Text = label; l.SetBounds(16, 14, 368, 20); l.UseMnemonic = false;
        Field t = new Field(); t.SetBounds(16, 40, 368, 34); t.UseSystemPasswordChar = password;
        Button ok = MainForm.MkBtn("OK", true); ok.DialogResult = DialogResult.OK; ok.SetBounds(200, 90, 88, 34);
        Button cn = MainForm.MkBtn("Cancel", false); cn.DialogResult = DialogResult.Cancel; cn.SetBounds(296, 90, 88, 34);
        f.Controls.AddRange(new Control[] { l, t, ok, cn }); f.AcceptButton = ok; f.CancelButton = cn;
        string r = f.ShowDialog() == DialogResult.OK ? t.Text : null; f.Dispose(); return r;
    }
}

partial class MainForm {
    // The same pages in the same menu for everybody: what the own plan does not have is there too, with the button of the plan on it (LockCard.cs,
    // ClosedPages.cs). The button "Upgrade" at the top opens the plans on the website (PlanPage.cs).
    static readonly string[] PageKeys = { "home", "check", "library", "fps", "gpu", "input", "net", "system", "bios", "games", "gamemode", "bench", "lab", "latency", "clean", "startup", "fixes", "backups", "account", "settings", "update", "resources", "dns" };
    string[] navNames = { "Home", "PC Check", "Tweaks", "FPS Boost", "GPU", "Input Lag", "Network", "System", "BIOS", "Games", "Game Mode", "Benchmark", "Smart Lab", "Latency Test", "Cleanup", "Startup", "Fixes", "Undo", "Account", "Settings", "Update", "Resources", "DNS" };
    static readonly string[][] sideMenu = { new[] { "General", "update", "home", "check", "fixes", "resources", "backups", "settings" }, new[] { "Tools", "gamemode", "games", "bench", "lab", "latency", "dns" },
        new[] { "Optimizations", "library", "fps", "gpu", "input", "net", "system", "bios", "clean", "startup" } };
    string[] navKeys = PageKeys;
    AButton upBtn; Label lblHomeTitle, lblEdition, accMsg, devNote;
    bool profBusy;
    Panel[] barBack = new Panel[4], barFill = new Panel[4]; Label[] barVal = new Label[4];
    long lastBytes = -1; DateTime lastT; Hw hw = new Hw(); int tick; bool started;
    Field txtPromo; Panel pnlIn, pnlOut; ApiResult lastMe, lastDev;

    public MainForm() {
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterScreen; ClientSize = StartSize(); MinimumSize = new Size(WinW, MinH);  // a laptop with 1080 lines at 150% has 672 of them for a window
        BackColor = Theme.Bg; DoubleBuffered = true; Text = Edition.Shown;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        BuildChrome(); BuildHome(); BuildCheck();
        BuildLibrary(); BuildTweakTabs();
        BuildClosed("bios"); BuildClosed("games"); BuildGameMode(); BuildBench(); BuildClosed("lab"); BuildClosed("latency");  // ClosedPages.cs
        BuildClean(); BuildStartup(); BuildFixes(); BuildBackups(); BuildAccount(); BuildSettings(); BuildUpdate(); BuildResources(); BuildDns();
        foreach (Panel pg in pages) foreach (Control ctl in pg.Controls) ctl.Left += 16;  // pages are written from x = 24, Fluid counts from 40
        BuildGate(); Polish(this); Relayout(); GoTo(0); UpdateCount(); UpdateEdition();

        timer = new Timer(); timer.Interval = 1000; timer.Tick += delegate { UpdateMetrics(); }; timer.Start();
        bool resumed = StartBackground(); started = true; ScheduleUpdateCheck();
        Timer pcT = new Timer(); pcT.Interval = 4000; pcT.Tick += delegate { pcT.Stop(); pcT.Dispose(); if (checkLast == null) RunCheck(); }; pcT.Start();  // PC Check runs once soon after start
        if (GateNeeded && resumed) SessionEnded();  // the server ended the saved sign-in before this line: the screen has to say so
        else if (GateNeeded) ShowGate(); else if (NoProNeeded) ShowNoPro();
        else FirstStartSteps();
        if (Prefs.Anim) { Opacity = 0; Shown += delegate { Anim.Run(this, "fade", 160, delegate(float t) { Opacity = t; }, delegate { Opacity = 1; }); }; }
        if (Interrupted.Report != null) SetStatus(Interrupted.Report);
        else if (Journal.Pending() > 0) SetStatus("A previous change was interrupted. Open the Undo page to review or revert it.");
    }

    // ---------------------------------------------------------------- window frame
    // Sidebar with three named groups (sideMenu above) and the account card at its bottom. Pages are drawn up for an 840 px wide area and follow the window (Fluid.cs).
    public const int SideW = 212, WinW = SideW + 840, WinH = 720, MinH = 560, TopH = 58;
    ToolTip navTip;

    void BuildChrome() {
        string[] names = navNames;
        navTip = new ToolTip(); navTip.OwnerDraw = true; navTip.InitialDelay = 200; navTip.ReshowDelay = 50; navTip.BackColor = Theme.CardHi;
        navTip.Popup += delegate(object s, PopupEventArgs e) { Size z = TextRenderer.MeasureText(navTip.GetToolTip(e.AssociatedControl), Theme.Body); e.ToolTipSize = new Size(z.Width + 20, z.Height + 12); };
        navTip.Draw += delegate(object s, DrawToolTipEventArgs e) {
            using (SolidBrush b = new SolidBrush(Theme.CardHi)) e.Graphics.FillRectangle(b, e.Bounds);
            using (Pen bp = new Pen(Theme.Border)) e.Graphics.DrawRectangle(bp, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
            TextRenderer.DrawText(e.Graphics, e.ToolTipText, Theme.Body, e.Bounds, Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        Panel side = new Panel(); side.SetBounds(0, 0, SideW, WinH); side.BackColor = Theme.Side; side.MouseDown += Drag; Controls.Add(side); sidePanel = side;
        side.Paint += delegate(object s, PaintEventArgs e) {
            using (Pen p = new Pen(Theme.Border)) e.Graphics.DrawLine(p, SideW - 1, 0, SideW - 1, side.Height);
            foreach (KeyValuePair<string, int> c in sideCaps) TextRenderer.DrawText(e.Graphics, c.Key, Theme.Caps, new Point(24, c.Value), Anim.Mix(Theme.Dim, Theme.Side, 0.25f), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        };
        RoundPanel lg = new RoundPanel(); lg.SetBounds(16, 14, 36, 36); lg.BackColor = Theme.Accent; lg.Lit = Theme.Accent; side.Controls.Add(lg);
        Label fl = Lbl(lg, "BT", Theme.Head, Theme.OnAccent, 2, 7, 33, 22); fl.TextAlign = ContentAlignment.MiddleCenter; fl.BackColor = Theme.Accent; fl.MouseDown += Drag;
        Lbl(side, "Believer Tweaks", Theme.Bold, Theme.Text, 60, 13, SideW - 66, 20).MouseDown += Drag;
        Lbl(side, "v" + AppInfo.Version, Theme.Small, Theme.Dim, 60, 33, 46, 18).MouseDown += Drag;
        Panel top = new Panel(); top.SetBounds(SideW, 0, WinW - SideW, TopH); top.BackColor = Theme.Bg; top.MouseDown += Drag; Controls.Add(top); topPanel = top;
        pageHost = new Panel(); pageHost.SetBounds(SideW, TopH, WinW - SideW, WinH - TopH - 28); pageHost.BackColor = Theme.Bg; Controls.Add(pageHost);
        slim = new SlimBar(); pageHost.Controls.Add(slim); BuildRestartBar();
        // The buttons are made in page order (navs[i] opens pages[i]); LaySidebar puts them under their groups (sideMenu).
        for (int i = 0; i < names.Length; i++) {
            NavBtn b = new NavBtn(navKeys[i], names[i]); int idx = i;
            b.Click += delegate { if (idx == Array.IndexOf(PageKeys, "account")) AccCardClick(); else GoTo(idx); }; navs.Add(b); side.Controls.Add(b);
            if (navKeys[i] == "account") { b.Profile = true; b.SetBounds(12, WinH - 64, SideW - 25, 52); navAccount = b; }
            if (NavHidden(navKeys[i])) b.Visible = false;  // UpdatePage.cs
        }
        BuildSearch(); BuildDiscordNav(top);
        upBtn = (AButton)Btn(top, "Upgrade", true, WinW - SideW - 116 - 48 - 8 - 122, 11, 122, delegate { OpenPlans(null, 0); }); upBtn.Height = 34; upBtn.Glyph = "pro"; upBtn.AccessibleName = "Upgrade: see the plans";
        UpdateSideProfile();
        lblEdition = new PillLabel(); lblEdition.Text = "FREE"; lblEdition.Font = Theme.Caps; lblEdition.ForeColor = Theme.Dim; lblEdition.SetBounds(108, 33, 46, 18); side.Controls.Add(lblEdition);
        lblUpdate = new PillLabel(); lblUpdate.Font = Theme.Caps; lblUpdate.ForeColor = Theme.Good; lblUpdate.SetBounds(40, 18, 130, 20); top.Controls.Add(lblUpdate);
        lblUpdate.Cursor = Cursors.Hand; lblUpdate.Visible = false; lblUpdate.Click += delegate { ShowUpdate(); };
        btnClose = TopBtn("\u2715", WinW - SideW - 44, delegate { Close(); }); btnClose.Top = 14; top.Controls.Add(btnClose);
        btnMax = AddMaxButton(); top.Controls.Add(btnMax);  // FullScreen.cs
        btnMin = TopBtn("\u2013", WinW - SideW - 116, delegate { WindowState = FormWindowState.Minimized; }); btnMin.Top = 14; top.Controls.Add(btnMin);
        status = Lbl(this, "Ready.", Theme.Small, Theme.Dim, SideW + 40, WinH - 24, WinW - SideW - 60, 20);
    }

    Panel NewPage(string title, string sub) {
        PageView p = new PageView(); p.SetBounds(0, 0, WinW - SideW, WinH - TopH - 28); p.Visible = false;
        p.Controls.Add(new Banner(navKeys[pages.Count], title, sub));
        pages.Add(p); pageHost.Controls.Add(p); return p;
    }

    // A bar with a few words under it: what it shows at the left, what follows from it at the right. Returns its bottom.
    int MeterLine(Panel p, int y, out MeterBar bar, out Label left, out Label right) {
        RoundPanel m = new RoundPanel(); m.Plain = true; m.BackColor = Theme.Bg; m.SetBounds(24, y, 742, 36); p.Controls.Add(m);
        bar = new MeterBar(); bar.SetBounds(0, 0, 742, 8); m.Controls.Add(bar); Fluid.Set(bar, "W");
        left = Lbl(m, "", Theme.Bold, Theme.Text, -3, 15, 380, 20); Fluid.Set(left, "L");
        right = Lbl(m, "", Theme.Small, Theme.Dim, 382, 16, 363, 18); right.TextAlign = ContentAlignment.MiddleRight; Fluid.Set(right, "R");
        return y + 36;
    }

    // The account card at the bottom of the sidebar: name and a status line.
    NavBtn navAccount;
    void UpdateSideProfile() {
        if (navAccount == null) return;
        bool signedIn = Api.Refresh != null || Api.Access != null;
        string n = signedIn ? DisplayName() : "";
        navAccount.Caption = n.Length > 0 ? n : (signedIn ? "Account" : "Not signed in");
        if (!License.Enforced) { navAccount.Sub = "Developer build"; navAccount.SubDot = Theme.Warn; }
        else if (!signedIn) { navAccount.Sub = "Sign in"; navAccount.SubDot = Theme.Dim; }
        else { navAccount.Sub = Edition.IsFree ? "Online, Free" : (License.Has("apply_tweaks") ? "Online, " + License.TierName : "Online, no plan"); navAccount.SubDot = Theme.On; }
        navAccount.Invalidate();
    }

    void GoTo(int i) {
        bool changed = false; int was = pages.FindIndex(x => x.Visible);
        bool same = was >= 0 && InHub(navKeys[was]) && InHub(navKeys[i]);  // from section to section the top stays still
        int menu = InHub(navKeys[i]) ? Array.IndexOf(navKeys, "library") : i;
        for (int k = 0; k < pages.Count; k++) {
            if (k == i && !pages[k].Visible) changed = true;
            if (k == i && ((PageView)pages[k]).Dirty) Reflow((PageView)pages[k]);
            pages[k].Visible = (k == i); navs[k].SetSel(k == menu);
        }
        string key = navKeys[i];
        if (changed && status != null) status.Text = "Ready.";
        if (changed) slim.Attach((PageView)pages[i]);
        if (changed && started && !same) { Panel pg = pages[i]; pg.Top = 14; Anim.Run(pg, "slide", 190, delegate(float t) { pg.Top = (int)(14 * (1f - t)); }, null); }
        if (key == "clean" && !cleanScanned) ScanClean();
        if (key == "check" && checkLast == null) RunCheck();
        if (key == "startup") LoadStartup();
        if (key == "backups") LoadBackups();
        if (key == "fixes") FixesOpen();
        if (key == "resources") ResShow(resTab);
        if (key == "dns") DnsOpen();
        if (key == "account") RefreshAccountView();
        if (InHub(key)) LibOpen();
        if (key == "home" && changed) { RefreshChecklist(); RefreshHomeResults(); }
    }

    void Bg(Func<string> work, Action<string> done) {
        System.Threading.ThreadPool.QueueUserWorkItem(delegate {
            string res;
            try { res = work(); } catch (Exception ex) { res = "Error: " + ex.Message; }
            try { BeginInvoke((MethodInvoker)delegate { done(res); }); } catch { }
        });
    }

    Field Txt(Control parent, int x, int y, int w, bool pass) {
        Field t = new Field(); t.SetBounds(x, y - 1, w, 32); t.UseSystemPasswordChar = pass;
        parent.Controls.Add(t); return t;
    }

    void StyleList(ListView l, int stateCol) {
        l.View = View.Details; l.FullRowSelect = true; l.HideSelection = false; l.BorderStyle = BorderStyle.None;
        l.BackColor = Theme.Card; l.ForeColor = Theme.Text; l.Font = Theme.Body; l.OwnerDraw = true;
        l.DrawColumnHeader += delegate(object s1, DrawListViewColumnHeaderEventArgs ev) {
            using (SolidBrush br = new SolidBrush(Theme.CardHi)) ev.Graphics.FillRectangle(br, ev.Bounds);
            TextRenderer.DrawText(ev.Graphics, ev.Header.Text, Theme.Small, new Rectangle(ev.Bounds.X + 6, ev.Bounds.Y, ev.Bounds.Width - 8, ev.Bounds.Height), Theme.Dim, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        };
        l.DrawItem += delegate(object s2, DrawListViewItemEventArgs ev) { };
        l.DrawSubItem += delegate(object s3, DrawListViewSubItemEventArgs ev) {
            using (SolidBrush br = new SolidBrush(ev.Item.Selected ? Theme.Sel : Theme.Card)) ev.Graphics.FillRectangle(br, ev.Bounds);
            Color fg = Theme.Text;
            if (ev.ColumnIndex == stateCol) fg = (ev.SubItem.Text == "ok" || ev.SubItem.Text == "reverted") ? Theme.Good : Theme.Warn;
            TextRenderer.DrawText(ev.Graphics, ev.SubItem.Text, Theme.Body, new Rectangle(ev.Bounds.X + 6, ev.Bounds.Y, ev.Bounds.Width - 8, ev.Bounds.Height), fg, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.Left);
        };
    }

    void NeedPro(string what) {
        bool signedIn = Api.Refresh != null || Api.Access != null;
        if (!signedIn) { GoTo(Array.IndexOf(navKeys, "account")); SetStatus(what + ": sign in first. Reverting changes always works."); return; }
        OpenPlans(what, 1);
    }

    // Something of Premium was asked for with Plus: the plans on the website. A running Plus subscription is moved up there after one more
    // confirmation; nothing is charged from the app.
    void NeedPremium(string what) { OpenPlans(what, 2); }

    void UpdateEdition() {
        if (lblEdition == null) return;
        lblEdition.Text = !License.Enforced ? "DEV" : Edition.Badge; lblEdition.Width = Math.Max(46, TextRenderer.MeasureText(lblEdition.Text, lblEdition.Font).Width + 12);
        lblEdition.ForeColor = !Edition.IsFree && License.Enforced ? Theme.Good : Theme.Dim;
        UpdateSideProfile(); if (upBtn != null) upBtn.Visible = !TopPlan; ShowMine();
    }

bool StartBackground() {  // true: a sign-in was saved on this PC
        bool resumed = false;
        System.Threading.ThreadPool.QueueUserWorkItem(delegate {
            Hw h = HwInfo.Detect();
            try { BeginInvoke((MethodInvoker)delegate { hw = h; }); } catch { }
            PcParts parts = PcParts.Read(h);
            try { BeginInvoke((MethodInvoker)delegate { pcParts = parts; HomeMonitorText(); }); } catch { }
        });
        if (License.Enforced) {
            License.LoadCached(); UpdateEdition();
            string rt = Vault.LoadRefresh();
            if (rt != null) {
                resumed = true; int login = Api.Resume(rt); SyncResult r = null;
                Bg(delegate { r = License.Sync(login); return null; }, delegate(string wrong) {
                    if (GateNeeded) { SessionEnded(); return; }
                    if (login != Api.Login || r == null) return;  // another account signed in meanwhile
                    if (r.Text != null) SetStatus(r.Text);
                    RefreshAccountView(); AfterSync(true);
                });
            }
        }
        if (!Quiet) Bg(delegate { AutoStart.Refresh(); UpdWatch.Refresh(); return null; }, delegate(string m) { });  // Tray.cs
        return resumed;
    }

    // ---------------------------------------------------------------- Home
    float NetUtil() {
        long total = 0, speed = 0;
        foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces()) {
            if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
            try { IPv4InterfaceStatistics st = ni.GetIPv4Statistics(); total += st.BytesReceived + st.BytesSent; speed = Math.Max(speed, ni.Speed); } catch { }
        }
        DateTime t = DateTime.UtcNow; float res = 0;
        if (lastBytes >= 0 && speed > 0) { double sec = (t - lastT).TotalSeconds; if (sec > 0) res = (float)Math.Min(100.0, (total - lastBytes) * 8.0 / sec / speed * 100.0); }
        lastBytes = total; lastT = t; return Math.Max(0f, res);
    }

    void UpdateMetrics() {
        tick++; HomeLiveTick();
        RateTick();  // Community.cs
        if (tick % 60 == 0) License.Touch();
        if (License.Enforced && Api.Refresh != null && !loginBusy && tick % (License.Confirmed ? 3600 : 120) == (License.Confirmed ? 3599 : 119)) { bool sure = License.Confirmed; int plan = OwnPlan; SyncBg(delegate(SyncResult r) { if (r.Ok != sure || OwnPlan != plan) AfterSync(false); else UpdateEdition(); }); }
        if (Vault.Unsaved && tick % 60 == 30) Bg(delegate { Api.SaveAgain(); return null; }, delegate(string m) { });
        if (Vault.Unsaved != unsavedTold && !gate.Visible) { unsavedTold = Vault.Unsaved; if (unsavedTold) SetStatus("You are signed in, but Windows could not save it (is the disk full?). After closing the app you have to sign in again."); }
    }

bool unsavedTold;
    // The plan may be another one than before: the screen "Plus or Premium needed" and the switches follow it.
    void AfterSync(bool starting) {  // starting: the app was just opened; later the screen never comes over the pages in the middle of something
        UpdateEdition(); RefreshToggles();
        if (gate.Visible && gateView != "nopro") return;
        if (NoProNeeded) { if (gate.Visible ? gMain.Enabled : starting) ShowNoPro(); } else if (gate.Visible) HideGate();
    }

    void Say(string m) { accMsg.Text = m ?? ""; }

    string DisplayName() {
        string n = License.Nickname.Length > 0 ? License.Nickname : Settings.Get("nick", "");
        return n.Length > 0 ? n : License.DiscordName;
    }

    void RefreshAccountView() {
        bool signedIn = Api.Access != null || Api.Refresh != null;
        if (!signedIn && accEditing) AccEdit(false);
        pnlIn.Visible = !signedIn; pnlOut.Visible = signedIn; devNote.Visible = !License.Enforced;
        AccHeight(signedIn);
        UpdateEdition(); UpdateWelcome();
        if (!signedIn) return;
        FillAccount(); int login = Api.Login; ApiResult me = null, dev = null;
        Bg(delegate {
            me = Api.Call("GET", "/api/me", null, true, login); dev = Api.Call("GET", "/api/devices", null, true, login);
            if (me.Ok) Api.While(login, delegate { License.DiscordName = Api.S(me.Json, "discord_name"); License.Member = Api.S(me.Json, "discord_member") != "False"; License.KeepNick(Api.S(me.Json, "nickname")); });
            return me.Status == 0 ? "Offline: showing the saved permit." : null;
        }, delegate(string msg) {
            if (login != Api.Login || me == null || dev == null || me.Error == "session_changed") return;  // the answer is about another sign-in
            lastMe = me; lastDev = dev; if (msg != null) SetStatus(msg); FillAccount(); UpdateWelcome();
        });
    }

    bool firstVisit;  // nobody has signed in here before: "Welcome" instead of "Welcome back", until the app is opened again
    void UpdateWelcome() {
        UpdateSideProfile();
        if (lblHomeTitle == null) return;
        string n = (Api.Refresh != null || Api.Access != null) ? DisplayName() : "";
        lblHomeTitle.Text = (firstVisit ? "Welcome" : "Welcome back") + (n.Length > 0 ? ", " + n : "");
        if (n.Length > 0) Settings.Set("greeted", "1");
    }

    // Discord avatars come only from Discord's own image server.
    void LoadAvatar(string url) {
        if (!url.StartsWith("https://cdn.discordapp.com/avatars/")) { accAvatar.SetImage(null); navAccount.SetPic(null); return; }
        System.Threading.ThreadPool.QueueUserWorkItem(delegate {
            Image img = null;
            try {
                ServicePointManagerTls();
                using (System.Net.WebClient wc = new System.Net.WebClient()) {
                    byte[] b = wc.DownloadData(url);
                    if (b.Length < 512 * 1024) using (MemoryStream ms = new MemoryStream(b)) img = new Bitmap(Image.FromStream(ms));
                }
            } catch { img = null; }
            try { BeginInvoke((MethodInvoker)delegate { if (url == accAvatarUrl) { accAvatar.SetImage(img); navAccount.SetPic(img == null ? null : new Bitmap(img)); } }); } catch { }
        });
    }
    static void ServicePointManagerTls() { System.Net.ServicePointManager.SecurityProtocol = (System.Net.SecurityProtocolType)3072; }

    Dictionary<string, object> Body(params string[] kv) {
        Dictionary<string, object> d = new Dictionary<string, object>();
        for (int i = 0; i + 1 < kv.Length; i += 2) d[kv[i]] = kv[i + 1];
        return d;
    }

    bool NeedServer() { if (Api.Configured) return false; Say("Licensing is not configured in this build (developer mode)."); return true; }

    void DoSaveNick() {
        string n = txtNick.Text.Trim();
        if (n.Length < 2) { SetStatus("Use at least 2 characters for your name."); return; }
        int login = Api.Login;
        Bg(delegate { return SendNick(login, n); }, delegate(string m) { if (login != Api.Login) return; if (m != null) { SetStatus(m); return; } SetStatus("Saved: your name is " + License.Nickname + "."); AccEdit(false); FillAccount(); UpdateWelcome(); });
    }

    string SendNick(int login, string n) {
        ApiResult r = Api.Call("POST", "/api/me/nickname", Body("nickname", n), true, login); if (!r.Ok) return Api.Explain(r);
        Api.While(login, delegate { License.KeepNick(Api.S(r.Json, "nickname")); }); return null;
    }

    // What the window still shows of an account that is not signed in any more.
    void AccountGone() {
        lastMe = null; lastDev = null; accAvatarUrl = null; accAvatar.SetImage(null); navAccount.SetPic(null); txtPromo.Text = "";
        if (planPoll != null) planPoll.Stop();  // it waited for a plan of that account
    }

    // This PC forgets the account at once; the server is told after that, and both results are said as they are.
    void DoSignOut() {
        OldSession o = Api.End(Api.Login); if (o == null) return;
        AccountGone(); RefreshAccountView(); RefreshToggles(); if (GateNeeded) ShowGate(); bool closed = false;
        SetStatus("Signed out on this PC.");
        Bg(delegate { closed = Api.Revoke(o); return null; }, delegate(string wrong) {
            string m = SignedOutText(o.Gone, closed); if (Api.Refresh == null) SetStatus(m);
            if (!(o.Gone && closed) && gate.Visible && gateView == "signin" && gDiscord.Enabled) GateError(m);
        });
    }
    internal static string SignedOutText(bool here, bool server) {
        return here && server ? "Signed out."
            : here ? "Signed out on this PC. The server did not answer: after the next sign-in, press Sign out other sessions in Account."
            : server ? "Signed out. Windows kept the old sign-in file, but the server does not take it any more."
            : "Not signed out fully: the server did not answer and Windows kept the sign-in file. If the next start signs you in, sign out again.";
    }
    // Buying and managing Pro happen in the browser (Creem). Signed in, the server gives a one-time link that opens the
    // plans already tied to this account; signed out, the plans page asks for a sign-in first.
    void OpenCheckout() { OpenBillingPage("buy", "Finish the payment in the browser, then press Refresh on the Account page."); }
    void OpenManagePlan() { OpenBillingPage("manage", "Your subscription opened in the browser: change the plan, the card, or cancel there."); }

    void OpenBillingPage(string kind, string done) {
        if (NeedServer()) return;
        Bg(delegate {
            if (Api.Access == null && Api.Refresh == null) return kind == "buy" ? Api.Base + "/buy" : kind == "upgrade" ? Api.Base + "/buy?tier=premium" : "Sign in with the account that has your subscription.";
            ApiResult r = Api.Call("POST", "/api/billing/link", Body("kind", kind), true);
            if (r.Ok && Api.S(r.Json, "url").StartsWith(Api.Base + "/")) return Api.S(r.Json, "url");
            if (r.Status == 401 && (kind == "buy" || kind == "upgrade")) return Api.Base + (kind == "buy" ? "/buy" : "/buy?tier=premium");
            return Api.Explain(r);
        }, delegate(string s) {
            if (!s.StartsWith(Api.Base + "/")) { SetStatus(s); return; }
            if (OpenUrl(s)) SetStatus(done); else SetStatus("Could not open the browser. Open this address yourself: " + s);
        });
    }

    void DoDeactivate(string id, string name) {
        if (Msg.Show(this, "Remove " + name + " from your account? It gets signed out and its place is free again. Its tweaks stay as they are.", "Remove a PC", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        int login = Api.Login;
        Bg(delegate { ApiResult r = Api.Call("POST", "/api/devices/" + id + "/deactivate", new Dictionary<string, object>(), true, login); return r.Ok ? "The PC was removed." : Api.Explain(r); }, delegate(string msg) { SetStatus(msg); RefreshAccountView(); });
    }

    void DoRevokeOthers() {
        int login = Api.Login;
        Bg(delegate { ApiResult r = Api.Call("POST", "/api/sessions/revoke-others", new Dictionary<string, object>(), true, login); return r.Ok ? "Other sessions were signed out." : Api.Explain(r); }, delegate(string msg) { SetStatus(msg); });
    }

    void DoRedeem() {
        string code = txtPromo.Text.Trim();
        if (code.Length == 0) return;
        int login = Api.Login;
        Bg(delegate {
            ApiResult r = Api.Call("POST", "/api/redeem", Body("code", code), true, login); if (!r.Ok) return Api.Explain(r);
            return License.Sync(login).Ok ? "Code accepted." : "Code accepted. Your plan could not be loaded yet: press Refresh in a minute, the code is not needed again.";
        }, delegate(string msg) { if (login != Api.Login) return; SetStatus(msg); UpdateEdition(); RefreshAccountView(); RefreshToggles(); });
    }

    void DoCreator() {
        string code = txtCreator.Text.Trim();
        if (NeedServer()) return; int login = Api.Login; ApiResult got = null;
        Bg(delegate {
            ApiResult r = Api.Call("POST", "/api/me/creator", Body("code", code), true, login);
            if (!r.Ok) return r.Error == "invalid_code" ? "No creator has the code " + code.ToUpper() + ". Check the spelling." : Api.Explain(r);
            got = r; string n = Api.S(r.Json, "creator_name");
            return code.Length == 0 ? "Creator code removed." : "Thanks for supporting " + (n.Length > 0 ? n : code.ToUpper()) + ".";
        }, delegate(string msg) { if (login != Api.Login) return; if (got != null) lastMe = got; SetStatus(msg); FillAccount(); });
    }

    void DoDelete() {
        string typed = Prompt.Ask("Delete account", "Type DELETE to delete your account, devices and name:", false);
        if (typed == null) return;
        if (typed.Trim() != "DELETE") { SetStatus("Not deleted: type DELETE in capital letters to confirm."); return; }
        if (Msg.Show(this, "This permanently deletes your account and devices, and cancels your subscription if you have one. Payment records are kept only in anonymised form as required for accounting. Your tweaks stay as they are (revert them first if you want). Continue?", "Delete account", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        int login = Api.Login; bool deleted = false, fresh = false;
        Bg(delegate {
            ApiResult r = Api.Call("DELETE", "/api/account", Body("confirm", "DELETE"), true, login);
            fresh = !r.Ok && Api.NeedsFresh(r);
            if (!r.Ok) return Api.Explain(r);
            deleted = true; Api.End(login); return "Account deleted.";
        }, delegate(string msg) {
            if (fresh && login == Api.Login) {  // signed in long ago: the page in the browser asks who it is and can delete the account too
                string page = Api.Base + "/account?other=1";
                msg = "Nothing was deleted yet. To be sure it is you, sign in " + (OpenUrl(page) ? "on the page in your browser" : "on this page: " + page) + " and press Delete my account there.";
            }
            SetStatus(msg); if (!deleted) return;  // nothing was deleted: the account stays on the screen and it can be tried again
            AccountGone(); RefreshAccountView(); RefreshToggles(); if (GateNeeded) { ShowGate(); gateMsg.ForeColor = Theme.Dim; gateMsg.Text = msg; }
        });
    }
}
