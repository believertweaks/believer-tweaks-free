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
    static readonly string[] PageKeys = { "home", "check", "tweaks", "library", "bench", "clean", "startup", "fixes", "backups", "pro", "account", "settings", "update" };
    string[] navNames = { "Home", "PC Check", "Tweaks", "Tweak Library", "Benchmark", "Cleanup", "Startup", "Fixes", "Undo", "Get Pro", "Account", "Settings", "Update" };
    // The menu: the name of a group, then its pages.
    static readonly string[][] sideMenu = { new[] { "General", "update", "home", "check", "fixes", "backups", "settings" }, new[] { "Tools", "bench", "pro" }, new[] { "Optimizations", "tweaks", "library", "clean", "startup" } };
    string[] navKeys = PageKeys;
    Label lblHomeTitle, lblCount, lblEdition, accMsg, devNote, lblAcc;
    bool profBusy;
    Panel[] barBack = new Panel[4], barFill = new Panel[4]; Label[] barVal = new Label[4];
    long lastBytes = -1; DateTime lastT; Hw hw = new Hw(); int tick; bool started;
    Field txtPromo; ListView lvDev; Panel pnlIn, pnlOut; ApiResult lastMe, lastDev;

    public MainForm() {
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.CenterScreen; ClientSize = StartSize(); MinimumSize = new Size(WinW, MinH);  // a laptop with 1080 lines at 150% has 672 of them for a window
        BackColor = Theme.Bg; DoubleBuffered = true; Text = Edition.Name;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        BuildChrome(); BuildHome(); BuildCheck();
        BuildFreeTweaks(); BuildLibrary(); BuildBench(); BuildClean(); BuildStartup(); BuildFixes(); BuildBackups(); BuildProPage(); BuildAccount(); BuildSettings(); BuildUpdate();
        foreach (Panel pg in pages) foreach (Control ctl in pg.Controls) ctl.Left += 16;  // pages are written from x = 24, Fluid counts from 40
        BuildGate(); Polish(this); Relayout(); GoTo(0); UpdateCount(); UpdateEdition();

        timer = new Timer(); timer.Interval = 1000; timer.Tick += delegate { UpdateMetrics(); }; timer.Start();
        StartBackground(); started = true; ScheduleUpdateCheck();
        Timer pcT = new Timer(); pcT.Interval = 4000; pcT.Tick += delegate { pcT.Stop(); pcT.Dispose(); if (checkLast == null) RunCheck(); }; pcT.Start();  // PC Check runs once soon after start
        if (GateNeeded) ShowGate(); else if (NoProNeeded) ShowNoPro();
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
        slim = new SlimBar(); pageHost.Controls.Add(slim);
        // The buttons are made in page order (navs[i] opens pages[i]); LaySidebar puts them under their groups (sideMenu).
        for (int i = 0; i < names.Length; i++) {
            NavBtn b = new NavBtn(navKeys[i], names[i]); int idx = i;
            b.Click += delegate { GoTo(idx); }; navs.Add(b); side.Controls.Add(b);
            if (navKeys[i] == "account") { b.Profile = true; b.SetBounds(12, WinH - 64, SideW - 25, 52); navAccount = b; }
            if (navKeys[i] == "pro") b.Lit = Theme.Accent;
            if (NavHidden(navKeys[i])) b.Visible = false;  // UpdatePage.cs
        }
        BuildSearch(); BuildDiscordNav(top);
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
        else if (!signedIn) { navAccount.Sub = Theme.Large ? "Sign in" : "Sign in with Discord"; navAccount.SubDot = Theme.Dim; }
        else { navAccount.Sub = Edition.IsFree ? "Online, Free" : (License.Has("apply_tweaks") ? "Online, " + License.TierName : "Online, no plan"); navAccount.SubDot = Theme.On; }
        navAccount.Invalidate();
    }

    void GoTo(int i) {
        bool changed = false;
        for (int k = 0; k < pages.Count; k++) {
            if (k == i && !pages[k].Visible) changed = true;
            if (k == i && ((PageView)pages[k]).Dirty) Reflow((PageView)pages[k]);
            pages[k].Visible = (k == i); navs[k].SetSel(k == i);
        }
        string key = navKeys[i];
        if (changed && status != null) status.Text = "Ready.";
        if (changed) slim.Attach((PageView)pages[i]);
        if (changed && started) { Panel pg = pages[i]; pg.Top = 14; Anim.Run(pg, "slide", 190, delegate(float t) { pg.Top = (int)(14 * (1f - t)); }, null); }
        if (key == "clean" && !cleanScanned) ScanClean();
        if (key == "check" && checkLast == null) RunCheck();
        if (key == "startup") LoadStartup();
        if (key == "backups") LoadBackups();
        if (key == "fixes") FixesOpen();
        if (key == "account") RefreshAccountView();
        if (key == "library") LibOpen();
        if (key == "pro") PlanOpen();  // PlanPage.cs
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
        if (!signedIn) { GoTo(Array.IndexOf(navKeys, "account")); SetStatus(what + ": sign in with Discord first. Reverting changes always works."); return; }
        GoTo(Array.IndexOf(navKeys, "pro")); SetStatus(what + " is in Believer Tweaks Pro. Reverting changes is always free.");
    }

    // Plus -> Premium: asks first, then opens the Premium plans in the browser. A running Plus subscription is moved up there
    // after one more confirmation on the page; nothing is charged from the app.
    void NeedPremium(string what) {
        if (Msg.Show(this, what + " is in Believer Tweaks Premium.\r\n\r\nOpen the Premium plans in the browser? If you pay for Plus now, you only pay the difference for the rest of this period.", "Believer Tweaks", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes) OpenUpgrade();
        else SetStatus(what + " is in Believer Tweaks Premium. Reverting changes is always free.");
    }
    void OpenUpgrade() { OpenBillingPage("upgrade", "The Premium plans opened in the browser. After paying, press Refresh on the Account page."); }

    void UpdateEdition() {
        if (lblEdition == null) return;
        lblEdition.Text = !License.Enforced ? "DEV" : Edition.Badge;
        lblEdition.ForeColor = !Edition.IsFree && License.Enforced ? Theme.Good : Theme.Dim;
        UpdateSideProfile();
    }

void StartBackground() {
        System.Threading.ThreadPool.QueueUserWorkItem(delegate {
            Hw h = HwInfo.Detect();
            try { BeginInvoke((MethodInvoker)delegate { hw = h; }); } catch { }
            PcParts parts = PcParts.Read(h);
            try { BeginInvoke((MethodInvoker)delegate { pcParts = parts; HomeMonitorText(); }); } catch { }
            try { BeginInvoke((MethodInvoker)delegate { if (navKeys[Math.Max(0, pages.FindIndex(x => x.Visible))] == "pro") PlanOpen(); }); } catch { }  // the page was open before the parts were known
        });
        if (License.Enforced) {
            License.LoadCached(); UpdateEdition();
            string rt = Vault.LoadRefresh();
            if (rt != null) {
                Api.Refresh = rt;
                Bg(delegate { return License.Sync(); }, delegate(string msg) { if (msg != null) SetStatus(msg); UpdateEdition(); RefreshAccountView(); if (GateNeeded && !gate.Visible) ShowGate(); else if (NoProNeeded) ShowNoPro(); else if (gate.Visible && gateView == "nopro") HideGate(); });
            }
        }
        if (!Quiet) Bg(delegate { AutoStart.Refresh(); UpdWatch.Refresh(); return null; }, delegate(string m) { });  // Tray.cs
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
        if (tick % 60 == 0) License.Touch();
        if (License.Enforced && Api.Refresh != null && tick % 3600 == 3599) Bg(delegate { return License.Sync(); }, delegate(string msg) { UpdateEdition(); });
    }

// ---------------------------------------------------------------- Account
    // Signed in with Discord: the name the user picked, the plan (Free / Pro), devices, promo code. No e-mail or password here.
    Button accPro, accUp; AvatarView accAvatar; Label accName, accSub, accPlanTag, accMember, accCreator; Field txtNick, txtCreator; Button accJoin; string accAvatarUrl;

    void BuildAccount() {
        Panel p = NewPage("Account", "Your name, plan and PCs.");
        pnlIn = new SubPage(); pnlIn.SetBounds(0, 88, 790, 300); pnlIn.BackColor = Theme.Bg; p.Controls.Add(pnlIn);
        pnlOut = new SubPage(); pnlOut.SetBounds(0, 88, 790, 900); pnlOut.BackColor = Theme.Bg; pnlOut.Visible = false; p.Controls.Add(pnlOut);
        // signed out
        RoundPanel c = Card(24, 0, 742, 150); pnlIn.Controls.Add(c);
        Lbl(c, "Not signed in", Theme.Head, Theme.Text, 20, 16, 400, 24);
        Lbl(c, Edition.IsFree ? "Sign in with your Discord account to use Believer Tweaks Free on this PC. It is free: no payment, no new password." : "Sign in with the Discord account that has Plus or Premium.", Theme.Small, Theme.Dim, 20, 46, 700, 36);
        Button sd = Btn(c, "Continue with Discord", true, 20, 92, 240, delegate { if (NeedServer()) return; ShowGate(); });
        AButton sda = sd as AButton; if (sda != null) sda.SetBase(DiscordBlue, Anim.Mix(DiscordBlue, Color.White, 0.12f));
        accMsg = Lbl(c, "", Theme.Small, Theme.Warn, 280, 100, 440, 36);
        devNote = Lbl(pnlIn, "Licensing is not configured in this build (developer mode): every feature is unlocked. To require sign-in, fill in the server address and public key in ServerConfig.cs and rebuild.", Theme.Small, Theme.Dim, 28, 164, 710, 40);

        // signed in: profile
        RoundPanel a = Card(24, 0, 742, 112); pnlOut.Controls.Add(a);
        accAvatar = new AvatarView(); accAvatar.SetBounds(20, 20, 72, 72); a.Controls.Add(accAvatar);
        accName = Lbl(a, "", Theme.Title, Theme.Text, 108, 22, 300, 36);
        accPlanTag = Lbl(a, "FREE", Theme.Caps, Theme.Dim, 108, 66, 50, 20); accPlanTag.TextAlign = ContentAlignment.MiddleCenter; accPlanTag.BorderStyle = BorderStyle.FixedSingle;
        accSub = Lbl(a, "", Theme.Small, Theme.Dim, 168, 67, 300, 20);
        accPro = Btn(a, "See plans", true, 560, 16, 164, delegate { if (Edition.IsFree && License.Has("apply_tweaks")) OpenProDownload(); else if (License.IsPro) OpenManagePlan(); else OpenCheckout(); });
        Btn(a, "Sign out", false, 560, 60, 164, delegate { DoSignOut(); });

        // name
        RoundPanel nc = Card(24, 128, 742, 92); pnlOut.Controls.Add(nc);
        Lbl(nc, "YOUR NAME", Theme.Caps, Theme.Dim, 20, 14, 200, 16);
        txtNick = Txt(nc, 20, 40, 320, false); txtNick.MaxLength = 24;
        txtNick.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DoSaveNick(); } };
        Btn(nc, "Save", false, 352, 37, 110, delegate { DoSaveNick(); });
        Lbl(nc, "Shown on the Home screen. Only you see it.", Theme.Small, Theme.Dim, 476, 46, 250, 20);

        // plan
        RoundPanel pc = Card(24, 236, 742, 216); pnlOut.Controls.Add(pc);
        Lbl(pc, "PLAN", Theme.Caps, Theme.Dim, 20, 14, 200, 16);
        lblAcc = Lbl(pc, "", Theme.Body, Theme.Text, 20, 38, 330, 86);
        accMember = Lbl(pc, "", Theme.Small, Theme.Warn, 20, 126, 330, 34);
        accJoin = Btn(pc, "Join our Discord", true, 20, 164, 190, delegate { OpenInvite(); }); accJoin.Visible = false;
        accUp = Btn(pc, "Upgrade to Premium", true, 20, 164, 190, delegate { OpenUpgrade(); }); accUp.Visible = false;  // Plus: same place as Join (never both)
        Btn(pc, "Refresh", false, 220, 164, 130, delegate { Bg(delegate { return License.Sync(); }, delegate(string m) { if (m != null) SetStatus(m); RefreshAccountView(); RefreshToggles(); }); });
        Panel vs = new Panel(); vs.SetBounds(370, 20, 1, 176); vs.BackColor = Theme.Border; pc.Controls.Add(vs);
        Lbl(pc, "FREE APP", Theme.Caps, Theme.Dim, 392, 14, 150, 16);
        Lbl(pc, FreeList, Theme.Small, Theme.Dim, 392, 38, 160, 110);
        Lbl(pc, "PRO APP", Theme.Caps, Theme.Good, 566, 14, 150, 16);
        Lbl(pc, ProList, Theme.Small, Theme.Text, 566, 38, 170, 110);

        // devices
        RoundPanel d = Card(24, 468, 742, 226); pnlOut.Controls.Add(d);
        Lbl(d, "DEVICES", Theme.Caps, Theme.Dim, 20, 14, 200, 16);
        lvDev = new ListView(); lvDev.SetBounds(12, 36, 718, 130); StyleList(lvDev, -1); d.Controls.Add(lvDev);
        lvDev.Columns.Add("Device", 260); lvDev.Columns.Add("Activated", 150); lvDev.Columns.Add("Last seen", 150); lvDev.Columns.Add("This PC", 100);
        Btn(d, "Deactivate selected", false, 12, 176, 200, delegate { DoDeactivate(); });
        Btn(d, "Sign out other sessions", false, 222, 176, 230, delegate { DoRevokeOthers(); });

        // promo code, creator code and delete
        RoundPanel ec = Card(24, 710, 742, 166); pnlOut.Controls.Add(ec);
        Lbl(ec, "PROMO CODE", Theme.Caps, Theme.Dim, 20, 14, 200, 16); txtPromo = Txt(ec, 20, 40, 220, false);
        Btn(ec, "Redeem", false, 250, 37, 110, delegate { DoRedeem(); });
        Panel cs = new Panel(); cs.SetBounds(380, 16, 1, 96); cs.BackColor = Theme.Border; ec.Controls.Add(cs);
        Lbl(ec, "CREATOR CODE", Theme.Caps, Theme.Dim, 400, 14, 200, 16); txtCreator = Txt(ec, 400, 40, 196, false); txtCreator.MaxLength = 20;
        txtCreator.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DoCreator(); } };
        Btn(ec, "Save", false, 606, 37, 118, delegate { DoCreator(); });
        accCreator = Lbl(ec, "", Theme.Small, Theme.Dim, 400, 76, 324, 36);
        Btn(ec, "Delete my account", false, 20, 118, 184, delegate { DoDelete(); });
        p.AutoScrollMinSize = new Size(0, 88 + 900);
    }

    void Say(string m) { accMsg.Text = m ?? ""; }

    string DisplayName() {
        string n = License.Nickname.Length > 0 ? License.Nickname : Settings.Get("nick", "");
        return n.Length > 0 ? n : License.DiscordName;
    }

    void RefreshAccountView() {
        bool signedIn = Api.Access != null || Api.Refresh != null;
        pnlIn.Visible = !signedIn; pnlOut.Visible = signedIn; devNote.Visible = !License.Enforced;
        Panel accPage = pnlIn.Parent as Panel; if (accPage != null) accPage.AutoScrollMinSize = new Size(0, signedIn ? 88 + 900 : 88 + 210);  // signed out: one card, nothing to scroll to
        UpdateEdition(); UpdateWelcome();
        if (!signedIn) return;
        FillAccount();
        Bg(delegate {
            lastMe = Api.Call("GET", "/api/me", null, true); lastDev = Api.Call("GET", "/api/devices", null, true);
            if (lastMe.Ok) { License.Nickname = Api.S(lastMe.Json, "nickname"); License.DiscordName = Api.S(lastMe.Json, "discord_name"); License.Member = Api.S(lastMe.Json, "discord_member") != "False"; Settings.Set("nick", License.Nickname); }
            return lastMe.Status == 0 ? "Offline: showing the saved permit." : null;
        }, delegate(string msg) { if (msg != null) SetStatus(msg); FillAccount(); UpdateWelcome(); });
    }

    bool firstVisit;  // nobody has signed in here before: "Welcome" instead of "Welcome back", until the app is opened again
    void UpdateWelcome() {
        UpdateSideProfile();
        if (lblHomeTitle == null) return;
        string n = (Api.Refresh != null || Api.Access != null) ? DisplayName() : "";
        lblHomeTitle.Text = (firstVisit ? "Welcome" : "Welcome back") + (n.Length > 0 ? ", " + n : "");
        if (n.Length > 0) Settings.Set("greeted", "1");
    }

    void FillAccount() {
        Dictionary<string, object> me = lastMe != null && lastMe.Ok ? lastMe.Json : null;
        string name = DisplayName();
        accName.Text = name.Length > 0 ? name : "Player";
        if (!txtNick.Focused) txtNick.Text = License.Nickname;
        string dn = me != null ? Api.S(me, "discord_name") : License.DiscordName;
        accSub.Text = dn.Length > 0 ? "Discord: " + dn : "";
        accAvatar.Letter = accName.Text.Length > 0 ? accName.Text.Substring(0, 1).ToUpper() : "?";
        string au = me != null ? Api.S(me, "avatar_url") : "";
        if (au != accAvatarUrl) { accAvatarUrl = au; LoadAvatar(au); }
        bool pro = License.IsPro;
        accPro.Text = !pro ? "See plans" : (Edition.IsFree ? "Download Pro app" : "Manage plan"); accPro.Visible = !pro || Edition.IsFree || (me != null && Api.S(me, "manage_billing") == "True");
        accPlanTag.Text = Edition.IsFree ? (pro ? "PRO" : "FREE") : License.TierName.ToUpperInvariant(); accPlanTag.ForeColor = pro ? Theme.Good : Theme.Dim;
        accPlanTag.Width = TextRenderer.MeasureText(accPlanTag.Text, Theme.Caps).Width + 16; accSub.Left = accPlanTag.Right + 10;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("Plan: " + (me != null ? Api.S(me, "plan_name") : (pro ? License.TierName : "Free")));
        if (pro) sb.AppendLine("Access until: " + License.Date(me != null ? Api.L(me, "access_until") : License.ProUntil));
        if (me != null && Api.L(me, "next_billing") > 0) sb.AppendLine("Next billing: " + License.Date(Api.L(me, "next_billing")));
        sb.AppendLine("Devices: " + (me != null ? Api.S(me, "devices_active") + " of " + Api.S(me, "device_limit") : "-"));
        sb.AppendLine("Works offline until: " + License.Date(License.PermitExp));
        lblAcc.Text = sb.ToString();
        bool member = me != null ? Api.S(me, "discord_member") != "False" : License.Member;
        accMember.Text = member || pro ? "" : "You are not in our Discord server: the free plan is for its members. Join, then press Refresh.";
        accMember.Visible = accMember.Text.Length > 0; accJoin.Visible = accMember.Visible;
        accUp.Visible = !Edition.IsFree && pro && !License.IsPremium && !accJoin.Visible;
        string crc = me != null ? Api.S(me, "creator") : "", crn = me != null ? Api.S(me, "creator_name") : "";
        if (!txtCreator.Focused) txtCreator.Text = crc;
        accCreator.Text = crc.Length > 0 ? "You support " + (crn.Length > 0 ? crn : crc) + ": they get a share of what you pay for Pro. Clear the box and Save to stop." : "Got a code from a streamer or YouTuber? Put it here: they get a share of what you pay, your price stays the same.";
        accCreator.ForeColor = crc.Length > 0 ? Theme.Good : Theme.Dim;
        lvDev.Items.Clear();
        object raw;
        if (lastDev != null && lastDev.Ok && lastDev.Json.TryGetValue("devices", out raw) && raw is System.Collections.IEnumerable) {
            foreach (object o in (System.Collections.IEnumerable)raw) {
                Dictionary<string, object> d = o as Dictionary<string, object>; if (d == null) continue;
                ListViewItem it = new ListViewItem(Api.S(d, "name")); it.SubItems.Add(License.Date(Api.L(d, "activated_at"))); it.SubItems.Add(License.Date(Api.L(d, "last_seen")));
                it.SubItems.Add(Api.S(d, "current") == "True" ? "yes" : ""); it.Tag = Api.S(d, "id"); lvDev.Items.Add(it);
            }
        }
    }

    // Discord avatars come only from Discord's own image server.
    void LoadAvatar(string url) {
        if (!url.StartsWith("https://cdn.discordapp.com/avatars/")) { accAvatar.SetImage(null); return; }
        System.Threading.ThreadPool.QueueUserWorkItem(delegate {
            Image img = null;
            try {
                ServicePointManagerTls();
                using (System.Net.WebClient wc = new System.Net.WebClient()) {
                    byte[] b = wc.DownloadData(url);
                    if (b.Length < 512 * 1024) using (MemoryStream ms = new MemoryStream(b)) img = new Bitmap(Image.FromStream(ms));
                }
            } catch { img = null; }
            try { BeginInvoke((MethodInvoker)delegate { if (url == accAvatarUrl) accAvatar.SetImage(img); }); } catch { }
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
        Bg(delegate { ApiResult r = Api.Call("POST", "/api/me/nickname", Body("nickname", n), true); if (!r.Ok) return Api.Explain(r); License.Nickname = Api.S(r.Json, "nickname"); Settings.Set("nick", License.Nickname); return null; },
           delegate(string m) { if (m != null) { SetStatus(m); return; } SetStatus("Saved: your name is " + License.Nickname + "."); FillAccount(); UpdateWelcome(); });
    }

    void DoSignOut() {
        Bg(delegate { try { Api.Call("POST", "/api/logout", null, true); } catch { } Api.Access = null; Api.Refresh = null; Vault.Clear(); License.Reset(); return null; },
           delegate(string msg) { lastMe = null; lastDev = null; accAvatarUrl = null; SetStatus("Signed out."); RefreshAccountView(); if (GateNeeded) ShowGate(); });
    }

    // Buying and managing Pro happen in the browser (Creem). Signed in, the server gives a one-time link that opens the
    // plans already tied to this Discord account; signed out, the plans page asks for a Discord sign-in first.
    void OpenCheckout() { OpenBillingPage("buy", "Finish the payment in the browser, then press Refresh on the Account page."); }
    void OpenManagePlan() { OpenBillingPage("manage", "Your subscription opened in the browser: change the plan, the card, or cancel there."); }

    void OpenBillingPage(string kind, string done) {
        if (NeedServer()) return;
        Bg(delegate {
            if (Api.Access == null && Api.Refresh == null) return kind == "buy" ? Api.Base + "/buy" : kind == "upgrade" ? Api.Base + "/buy?tier=premium" : "Sign in with the Discord account that has your subscription.";
            ApiResult r = Api.Call("POST", "/api/billing/link", Body("kind", kind), true);
            if (r.Ok && Api.S(r.Json, "url").StartsWith(Api.Base + "/")) return Api.S(r.Json, "url");
            if (r.Status == 401 && (kind == "buy" || kind == "upgrade")) return Api.Base + (kind == "buy" ? "/buy" : "/buy?tier=premium");
            return Api.Explain(r);
        }, delegate(string s) {
            if (!s.StartsWith(Api.Base + "/")) { SetStatus(s); return; }
            if (OpenUrl(s)) SetStatus(done); else SetStatus("Could not open the browser. Open this address yourself: " + s);
        });
    }

    void DoDeactivate() {
        if (lvDev.SelectedItems.Count == 0) { SetStatus("Select a device first."); return; }
        string id = Convert.ToString(lvDev.SelectedItems[0].Tag);
        Bg(delegate { ApiResult r = Api.Call("POST", "/api/devices/" + id + "/deactivate", new Dictionary<string, object>(), true); return r.Ok ? "Device deactivated." : Api.Explain(r); }, delegate(string msg) { SetStatus(msg); RefreshAccountView(); });
    }

    void DoRevokeOthers() {
        Bg(delegate { ApiResult r = Api.Call("POST", "/api/sessions/revoke-others", new Dictionary<string, object>(), true); return r.Ok ? "Other sessions were signed out." : Api.Explain(r); }, delegate(string msg) { SetStatus(msg); });
    }

    void DoRedeem() {
        string code = txtPromo.Text.Trim();
        if (code.Length == 0) return;
        Bg(delegate { ApiResult r = Api.Call("POST", "/api/redeem", Body("code", code), true); if (!r.Ok) return Api.Explain(r); License.Sync(); return "Code accepted."; },
           delegate(string msg) { SetStatus(msg); UpdateEdition(); RefreshAccountView(); RefreshToggles(); });
    }

    void DoCreator() {
        string code = txtCreator.Text.Trim();
        if (NeedServer()) return;
        Bg(delegate {
            ApiResult r = Api.Call("POST", "/api/me/creator", Body("code", code), true);
            if (!r.Ok) return r.Error == "invalid_code" ? "No creator has the code " + code.ToUpper() + ". Check the spelling." : Api.Explain(r);
            lastMe = r; string n = Api.S(r.Json, "creator_name");
            return code.Length == 0 ? "Creator code removed." : "Thanks for supporting " + (n.Length > 0 ? n : code.ToUpper()) + ".";
        }, delegate(string msg) { SetStatus(msg); FillAccount(); });
    }

    void DoDelete() {
        string typed = Prompt.Ask("Delete account", "Type DELETE to delete your account, devices and name:", false);
        if (typed == null) return;
        if (typed.Trim() != "DELETE") { SetStatus("Not deleted: type DELETE in capital letters to confirm."); return; }
        if (Msg.Show(this, "This permanently deletes your account and devices, and cancels your subscription if you have one. Payment records are kept only in anonymised form as required for accounting. Your tweaks stay as they are (revert them first if you want). Continue?", "Delete account", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        Bg(delegate {
            ApiResult r = Api.Call("DELETE", "/api/account", Body("confirm", "DELETE"), true);
            if (!r.Ok) return Api.Explain(r);
            Api.Access = null; Api.Refresh = null; Vault.Clear(); License.Reset(); return "Account deleted.";
        }, delegate(string msg) { SetStatus(msg); lastMe = null; lastDev = null; RefreshAccountView(); if (GateNeeded) ShowGate(); });
    }
}
