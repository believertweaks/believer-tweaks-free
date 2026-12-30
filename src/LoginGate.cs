// Sign-in screen shown over the whole window when the build is connected to a server (ServerConfig.cs) and nobody is
// signed in on this PC. The app opens a page of our server in the browser, the user signs in there with Discord or with an e-mail and
// a password, and the app picks up the session (no password is typed into the app). Views: sign in, waiting for
// the browser, pick a name, move the place of an old PC here (the plan has no room for this one). "Revert all changes" stays reachable without an account or internet: users must always be able to undo.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

class GatePanel : Panel {
    public const int Left0 = 430;
    public GatePanel() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); BackColor = Theme.Bg; }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Theme.Bg);
        Rectangle left = new Rectangle(0, 0, Left0, Height);
        using (GraphicsPath lp = new GraphicsPath()) { lp.AddRectangle(left); G.HeroFill(g, lp, left); }
        using (Pen edge = new Pen(Theme.Border)) g.DrawLine(edge, Left0, 0, Left0, Height);
        Rectangle logo = new Rectangle(48, 48, 44, 44);
        using (GraphicsPath gp = G.RR(logo, 11)) using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillPath(b, gp);
        TextRenderer.DrawText(g, "BT", Theme.Head, new Rectangle(49, 49, 44, 44), Theme.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
    }
}

// Two choices next to each other, one of them on: "Create account" and "Sign in". Arrow keys, Space and Enter work too.
class TwoTabs : Control {
    readonly string a, b; bool second; int over = -1; public event Action Picked;
    public TwoTabs(string first, string other) {
        a = first; b = other; Cursor = Cursors.Hand; TabStop = true; AccessibleRole = AccessibleRole.PageTabList; Name1();
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
    }
    void Name1() { AccessibleName = (second ? b : a) + ", chosen. The other choice: " + (second ? a : b); }
    public bool Second { get { return second; } set { second = value; Name1(); Invalidate(); } }
    void Pick(bool v) { if (v == second) return; Second = v; if (Picked != null) Picked(); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Left) Pick(false); else if (e.KeyCode == Keys.Right) Pick(true); else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) Pick(!second); else return;
        e.Handled = true;
    }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); if (e.Button == MouseButtons.Left) Pick(e.X >= Width / 2); }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int n = e.X >= Width / 2 ? 1 : 0; if (n != over) { over = n; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = -1; Invalidate(); }
    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
        using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), 10)) using (SolidBrush s = new SolidBrush(Theme.Card)) using (Pen p = new Pen(Theme.Border)) { g.FillPath(s, gp); g.DrawPath(p, gp); }
        int half = (Width - 8) / 2;
        for (int i = 0; i < 2; i++) {
            bool on = (i == 1) == second; Rectangle r = new Rectangle(4 + i * half, 4, half - 1, Height - 9);
            if (on) using (GraphicsPath gp = G.RR(r, 7)) using (SolidBrush s = new SolidBrush(Anim.Mix(Theme.CardHi, Theme.Text, 0.05f))) g.FillPath(s, gp);
            TextRenderer.DrawText(g, i == 0 ? a : b, Theme.Bold, r, on || over == i ? Theme.Text : Theme.Dim, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
        if (Focused && ShowFocusCues) Keyb.Ring(g, new Rectangle(1, 1, Width - 3, Height - 3), 9);
    }
}

// The code of the sign-in, one tile for each letter: easy to compare with the page in the browser.
class CodeTiles : Control {
    public CodeTiles() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); TabStop = false; AccessibleRole = AccessibleRole.StaticText; }
    protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); AccessibleName = "Code " + string.Join(" ", Array.ConvertAll(Text.ToCharArray(), delegate(char c) { return c.ToString(); })); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
        for (int i = 0; i < Text.Length; i++) {
            Rectangle r = new Rectangle(i * 76, 0, 64, Height - 1);
            using (GraphicsPath gp = G.RR(r, 11)) using (SolidBrush b = new SolidBrush(Theme.Card)) using (Pen p = new Pen(Anim.Mix(Theme.Border, Theme.Accent, 0.35f))) { g.FillPath(b, gp); g.DrawPath(p, gp); }
            TextRenderer.DrawText(g, Text.Substring(i, 1), Theme.Huge, r, Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
    }
}
partial class MainForm {
    internal static readonly Color DiscordBlue = Color.FromArgb(88, 101, 242);
    GatePanel gate; Panel gateForm; Label gateTitle, gateSub, gateMsg, gateWait; CodeTiles gateCode; TwoTabs gateTabs; AButton gDiscord; AvatarView gFace;
    bool gateNew, gateMail = true; string loginWay = "";  // gateNew: "Create account" is chosen; gateMail: the server takes an e-mail and a password; loginWay: which page the browser opens
    Field gNick; ComboBox gMove; Button gMain; string gateView = "signin";
    Dictionary<string, object> moveInfo;  // the server's answer when the plan has no room: limit, devices, moves_left, next_move
    string loginPoll, loginUrl; Timer loginTimer; bool loginBusy;
    // How long this sign-in works, as the server says, on a watch that a change of the Windows clock can't touch.
    System.Diagnostics.Stopwatch loginWatch; TimeSpan loginLife;
    bool LoginOver { get { return loginWatch == null || loginWatch.Elapsed > loginLife; } }
    static int Within(long given, int usual, int least, int most) { return given == 0 ? usual : (int)Math.Max(least, Math.Min(most, given)); }  // 0: the server did not say
    int loginTry, loginTaken;  // loginTry: the number of this attempt, an answer to an older one is thrown away; loginTaken: signed in by it, but its last step still runs

    bool GateNeeded { get { return License.Enforced && Api.Refresh == null; } }

    void BuildGate() {
        Api.Ended = delegate { try { BeginInvoke((MethodInvoker)SessionEnded); } catch (InvalidOperationException) { } };  // no window yet: StartBackground looks by itself
        gate = new GatePanel(); gate.SetBounds(0, 0, WinW, WinH); gate.Visible = false; gate.MouseDown += Drag; Controls.Add(gate);
        // brand side (the logo is painted by GatePanel)
        Lbl(gate, "Believer Tweaks", Theme.Head, Theme.Text, 102, 48, 300, 24).BackColor = Color.Transparent;
        Lbl(gate, Edition.IsFree ? "Free" : "Plus and Premium", Theme.Small, Theme.Dim, 102, 71, 300, 20).BackColor = Color.Transparent;
        Label hl = Lbl(gate, "Get Windows ready\r\nfor Fortnite", Theme.Title, Theme.Text, 44, 128, 370, 76); hl.BackColor = Color.Transparent;
        Label tg = Lbl(gate, "Change settings, measure, undo.", Theme.Body, Theme.Dim, 47, 208, 360, 22); tg.BackColor = Color.Transparent;
        string[] pts = Edition.IsFree
            ? new string[] { "tweaks", (Tweaks.Live.Count + Catalog.Items.Count()) + " settings, each with its own switch", "check", "PC Check finds what holds this PC back", "bench", "FPS benchmark before and after", "backups", "Every change can be undone" }
            : new string[] { "tweaks", "30 tweaks and more than 200 settings", "gamemode", "Game Mode and Boost-Ups", "latency", "Latency and mouse polling tests", "backups", "Every change can be undone" };
        for (int i = 0; i < pts.Length; i += 2) {
            IconBox ic = new IconBox(pts[i]); ic.Tint = Theme.Ice; ic.BackColor = Color.Transparent; ic.SetBounds(46, 251 + i * 21, 30, 30); gate.Controls.Add(ic);
            Lbl(gate, pts[i + 1], Theme.Body, Theme.Text, 84, 259 + i * 21, 330, 22).BackColor = Color.Transparent;
        }
        gateDiscord = LinkLike(gate, "Join our Discord community", 48, 610, 360, delegate { OpenInvite(); }); gateDiscord.BackColor = Color.Transparent;
        LinkLike(gate, "Revert everything (works without an account)", 48, 640, 360, delegate { RevertAll(); }).BackColor = Color.Transparent;
        ShowInvite();

        // window buttons
        gate.Controls.Add(TopBtn("✕", WinW - 44, delegate { Close(); })); gate.Controls.Add(TopBtn("–", WinW - 80, delegate { WindowState = FormWindowState.Minimized; }));

        // form side
        gateForm = new Panel(); gateForm.SetBounds(430 + (WinW - 430 - 440) / 2, 150, 440, 480); gateForm.BackColor = Theme.Bg; gate.Controls.Add(gateForm);
        gateTitle = Lbl(gateForm, "", Theme.Title, Theme.Text, 0, 0, 440, 40);
        gateSub = Lbl(gateForm, "", Theme.Body, Theme.Dim, 2, 44, 430, 60);
        gateTabs = new TwoTabs("Create account", "Sign in"); gateTabs.SetBounds(0, 104, 440, 46); gateForm.Controls.Add(gateTabs);
        gateTabs.Picked += delegate { gateNew = !gateTabs.Second; GateShow("signin"); };
        gDiscord = (AButton)Btn(gateForm, "Continue with Discord", false, 0, 170, 440, delegate { LoginStart("discord"); }); gDiscord.Height = 50; gDiscord.Glyph = "discord"; gDiscord.SetBase(DiscordBlue, Anim.Mix(DiscordBlue, Color.White, 0.12f));
        gateCode = new CodeTiles(); gateCode.SetBounds(1, 112, 300, 72); gateForm.Controls.Add(gateCode);
        gateWait = Lbl(gateForm, "", Theme.Small, Theme.Dim, 0, 200, 430, 20);
        gFace = new AvatarView(); gFace.SetBounds(0, 112, 64, 64); gateForm.Controls.Add(gFace);
        gNick = Txt(gateForm, 0, 0, 440, false); gNick.Font = Fonts.Poppins("", 10.5f); gNick.TextChanged += delegate { gFace.Letter = gNick.Text.Trim().Length > 0 ? gNick.Text.Trim() : "?"; }; gNick.MaxLength = 24; gNick.Height = 40;
        gNick.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; GateSubmit(); } };
        gMove = Combo(gateForm, 0, 114, 440, new string[] { "" }); gMove.Visible = false; gMove.AccessibleName = "The PC you no longer use";
        gMain = Btn(gateForm, "", true, 0, 0, 440, delegate { GateSubmit(); }); gMain.Height = 50;
        gateMsg = Lbl(gateForm, "", Theme.Small, Theme.Warn, 0, 0, 440, 40);
        loginTimer = new Timer(); loginTimer.Interval = 2000; loginTimer.Tick += delegate { LoginPoll(); };
        GateShow("signin");
    }

    Label LinkLike(Control parent, string text, int x, int y, int w, EventHandler click) {
        // a link the keyboard reaches too: "Revert all changes" must work without a mouse
        LinkText l = new LinkText(); l.AutoSize = false; l.Text = text; l.Font = Theme.Small; l.ForeColor = Theme.Accent2; l.SetBounds(x, y, w, 20); parent.Controls.Add(l);
        l.AccessibleName = text; l.Cursor = Cursors.Hand; l.Click += click; l.TextAlign = ContentAlignment.MiddleLeft;
        l.MouseEnter += delegate { l.ForeColor = Theme.Text; }; l.MouseLeave += delegate { l.ForeColor = Theme.Accent2; };
        return l;
    }

    List<Control> gateLinks = new List<Control>();

    void GateShow(string view) {  // the message has two lines, while waiting five: a whole address must fit
        gateView = view; gateMsg.Text = ""; gateMsg.ForeColor = Theme.Warn; gateMsg.Height = (gateMsg.Font.Height + 1) * (view == "waiting" ? 5 : 2) + 2; gMain.Enabled = gDiscord.Enabled = true;
        bool pick = view == "signin"; gateTabs.Visible = gDiscord.Visible = pick; gFace.Visible = view == "nick";
        ((AButton)gMain).Glyph = pick ? "mail" : ""; ((AButton)gMain).SetBase(pick ? Theme.CardHi : Theme.Accent, Theme.Hover(!pick));
        foreach (Control c in gateLinks) { gateForm.Controls.Remove(c); c.Dispose(); } gateLinks.Clear();
        gateCode.Visible = view == "waiting"; gateWait.Visible = view == "waiting"; gNick.Visible = view == "nick"; gMove.Visible = false;
        int y;
        switch (view) {
            case "waiting":
                gateTitle.Text = "Finish in your browser";
                gateSub.Text = "A page opened in your browser. Check that it shows the same code, then continue there.";
                gateWait.Text = "Waiting for your browser...";
                gMain.Visible = false; y = 240;
                gateLinks.Add(LinkLike(gateForm, "Open the page again", 0, y, 200, delegate { if (loginUrl != null) LoginOpen(); }));
                gateLinks.Add(LinkLike(gateForm, "Cancel", 240, y, 200, delegate { LoginCancel(); GateShow("signin"); }));
                ((Label)gateLinks[1]).TextAlign = ContentAlignment.MiddleRight;
                gateMsg.Location = new Point(0, y + 34);
                break;
            case "nick":
                gateTitle.Text = "Pick your name";
                gateSub.Text = "This is how Believer Tweaks greets you. Only you see it, and you can change it later in Account.";
                gNick.Location = new Point(80, 124); gNick.Width = 360;
                gMain.Visible = true; gMain.Text = "Continue"; gMain.Location = new Point(0, 200);
                gateMsg.Location = new Point(0, 262);
                if (gate.Visible) gNick.Focus();
                break;
            case "move": GateMoveView(); break;
            default:
                gateTabs.Second = !gateNew;
                gateTitle.Text = gateNew ? "Create your account" : "Welcome back";
                gateSub.Text = Edition.IsFree ? (gateNew ? "It is free, no payment. Choose how you want to sign in: a page opens in your browser." : "Choose how you signed in before: a page opens in your browser.")
                    : gateNew ? "Then choose Plus or Premium. A page opens in your browser." : "Use the account that has Plus or Premium. A page opens in your browser.";
                gMain.Visible = gateMail; gMain.Text = "Continue with e-mail"; gMain.Location = new Point(0, 232);
                gateMsg.Location = new Point(0, gateMail ? 294 : 232);
                y = 342;
                gateLinks.Add(LinkLike(gateForm, "What do you receive?", 0, y, 200, delegate {
                    Msg.Show(this, "With Discord: your user id, name and avatar. Never your e-mail, messages, servers or password, and we cannot post anything.\r\n\r\nWith e-mail: your address and a scrambled form of your password that nobody can read back. You type the password only on our page in the browser, never in this app.", "What do you receive?", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }));
                break;
        }
        foreach (Control c in gateLinks) gateForm.Controls.Add(c);
    }

    // Nobody has been signed in here yet: the Free app begins with "Create account".
    void ShowGate() { ShowGate(Edition.IsFree && Settings.Get("greeted", "0") != "1"); }
    void ShowGate(bool create) {
        if (gate == null) return; gateNew = create;
        if (xr != null) xr.Visible = false;  // 4.0: the X-Ray waits for the sign-in (XRayNeeded)
        LoginCancel(); SetFull(false, false);  // the sign-in screen is laid out for the normal size
        GateShow("signin"); gate.Visible = true; gate.BringToFront();
        // the public version info tells whether the server is reachable and carries the Discord invite
        bool mail = true;
        Bg(delegate { ApiResult r = Api.Call("GET", "/api/version?app=" + Edition.Id, null, false); mail = !r.Ok || Api.S(r.Json, "email_login") != "False"; return r.Status == 0 ? "offline" : r.Ok ? "ok" + Api.S(r.Json, "discord") : ""; }, delegate(string s) {
            if (s.StartsWith("ok")) SetInvite(s.Substring(2));
            if (mail != gateMail) { gateMail = mail; if (gateView == "signin" && gDiscord.Enabled) { string said = gateMsg.Text; GateShow("signin"); gateMsg.Text = said; } }
            if (s == "offline" && gateView == "signin" && gateMsg.Text.Length == 0) { gateMsg.ForeColor = Theme.Warn; gateMsg.Text = "No connection to the server. Check your internet. Reverting changes works offline (bottom left)."; }
        });
    }

    void HideGate() {
        LoginStop();
        if (NoProNeeded) { ShowNoPro(); return; }
        gate.Visible = false; UpdateEdition(); RefreshAccountView(); RefreshToggles();
        FirstStartSteps();
    }

    // 4.0: after the sign-in, once: the X-Ray, then (Pro) the setup. XrClose goes on to the setup.
    void FirstStartSteps() {
        if (XRayNeeded) { MaybeShowXRay(); return; }
    }

    // Pro app, signed in, but the account has no Pro plan: everything stays behind the "Plus or Premium needed" screen (reverting still works).
    bool NoProNeeded { get { return !Edition.IsFree && License.Enforced && Api.Refresh != null && !License.Has("apply_tweaks"); } }

    void ShowNoPro() {
    }

    void NoProRefresh() {
        GateBusy(true, "Checking your plan...");
        SyncBg(delegate(SyncResult r) {
            if (NoProNeeded) { GateShow("nopro"); GateError(r.Text ?? "No active Plus or Premium plan found. If you just paid, wait a minute and try again."); return; }
            HideGate(); SetStatus(License.TierName + " is active. Welcome, " + DisplayName() + ".");
        });
    }

    void GateBusy(bool b, string msg) { gMain.Enabled = gDiscord.Enabled = !b; gateMsg.ForeColor = Theme.Dim; gateMsg.Text = msg; }
    void GateError(string msg) { gMain.Enabled = gDiscord.Enabled = true; gateMsg.ForeColor = Theme.Warn; gateMsg.Text = msg; }

    // The sign-in page must be on our own server (http only for a local test server).
    bool OpenLoginUrl(string url) {
        if (url.StartsWith("http://localhost") && url.StartsWith(Api.Base + "/") && url.IndexOf('"') < 0) {
            try { System.Diagnostics.Process.Start(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + url + "\""); return true; } catch { return false; }
        }
        return url.StartsWith(Api.Base + "/") && OpenUrl(url);
    }

    void GateSubmit() {
        if (!gMain.Enabled || !gMain.Visible) return;
        if (gateView == "nick") { GateSaveNick(); return; }
        if (gateView == "move") { GateMove(); return; }
        if (gateView == "nopro") { if (License.Confirmed) OpenCheckout(); else NoProRefresh(); return; }
        LoginStart(gateNew ? "signup" : "signin");
    }

    // Set by the automatic test: do not open a real browser.
    internal bool LoginNoBrowser;

    // way: discord, signup or signin. The page shows the code of this sign-in first in every case; a server that does not know the word shows all ways.
    string LoginPage { get { return loginUrl + "&way=" + loginWay; } }
    // The address works once and only for this sign-in: it is shown here, and never written to a file or a report.
    void LoginOpen() { if (!OpenLoginUrl(LoginPage)) GateError("Could not open the browser. Open this address yourself: " + LoginPage); }
    void LoginStart(string way) {
        LoginCancel(); loginWay = way; int mine = loginTry; ApiResult r = null; System.Diagnostics.Stopwatch watch = null;
        GateBusy(true, "Opening the browser...");
        Bg(delegate {
            r = Api.Call("POST", "/api/discord/start", Body("device_id", Device.Id, "device_name", Environment.MachineName), false);
            watch = System.Diagnostics.Stopwatch.StartNew();
            return r.Ok ? null : Api.Explain(r);
        }, delegate(string wrong) {
            if (mine != loginTry) return;  // cancelled, or started again
            if (wrong != null) { GateError(wrong); return; }
            loginPoll = Api.S(r.Json, "poll"); loginUrl = Api.S(r.Json, "url");
            gateCode.Text = Api.S(r.Json, "code");
            loginWatch = watch; loginLife = TimeSpan.FromSeconds(Within(Api.L(r.Json, "expires_in"), 600, 60, 1800)); loginTimer.Interval = 1000 * Within(Api.L(r.Json, "interval"), 2, 2, 15);
            GateShow("waiting");
            if (!LoginNoBrowser) LoginOpen();
            loginTimer.Start();
        });
    }

    // This attempt is over: whatever still comes for it is thrown away.
    void LoginStop() { if (loginTimer != null) loginTimer.Stop(); loginTry++; loginTaken = 0; loginPoll = null; loginBusy = false; }
    // Given up by the player. When the keys are here already, the sign-in is ended again, on the server too.
    void LoginCancel() {
        int taken = loginTaken; LoginStop(); if (taken == 0) return;
        OldSession o = Api.End(taken); if (o != null) { AccountGone(); Bg(delegate { Api.Revoke(o); return null; }, delegate(string m) { }); }
    }
    void LoginPoll() {
        if (loginPoll == null || loginBusy) return;
        if (LoginOver) { LoginStop(); GateShow("signin"); GateError(Api.Explain(new ApiResult { Status = 410, Json = new Dictionary<string, object> { { "error", "expired" } } })); return; }
        LoginAsk(0);
    }

    // Asks whether the sign-in is finished. replace: the PC that gives up its place for this one (0 = none).
    void LoginAsk(long replace) {
        loginBusy = true; int mine = loginTry; string poll = loginPoll; ApiResult r = null;
        Bg(delegate {
            Dictionary<string, object> b = Body("poll", poll); if (replace > 0) b["replace"] = replace;
            r = Api.Call("POST", "/api/discord/poll", b, false);
            // no connection, a server that restarts, or too many questions: this sign-in is not over because of that, keep waiting
            if (r.Status == 0 || r.Status >= 500 || r.Status == 429) return replace > 0 ? "retry" : "wait";
            if (r.Ok) return Api.S(r.Json, "status") == "pending" ? "wait" : "in";
            return r.Error == "device_limit" && r.Json.ContainsKey("moves_left") ? "full" : "no";
        }, delegate(string m) {
            if (mine != loginTry) {  // cancelled meanwhile: the keys that came too late are never written down, and the server closes them
                if (m == "in") { OldSession late = new OldSession { Access = Api.S(r.Json, "access"), Refresh = Api.S(r.Json, "refresh") }; Bg(delegate { Api.Revoke(late); return null; }, delegate(string x) { }); }
                return;
            }
            if (m == "in" && Api.S(r.Json, "access").Length > 0 && Api.S(r.Json, "refresh").Length > 0) { LoginTake(r); return; }  // loginBusy stays on
            loginBusy = false;
            if (m == "wait") { if (r.Status == 429) loginTimer.Interval = Math.Min(15000, loginTimer.Interval * 2); return; }
            if (m == "retry") { GateError(Api.Explain(r)); return; }  // the move can be tried again
            if (m == "full") { loginTimer.Stop(); moveInfo = r.Json; GateShow("move"); return; }  // loginPoll stays: the same sign-in is used for the move
            LoginStop(); GateShow("signin"); GateError(m == "no" ? Api.Explain(r) : "The sign-in did not work. Start it again.");
        });
    }

    // The keys are here and the attempt still counts: from now on this account is the one of this PC. Its profile and plan come next.
    void LoginTake(ApiResult keys) {
        loginTimer.Stop(); int mine = loginTry;
        int login = Api.SignIn(Api.S(keys.Json, "access"), Api.S(keys.Json, "refresh")); loginTaken = login; AccountGone();
        gateWait.Text = "Signing you in...";
        SyncResult s = null;
        Bg(delegate { s = License.Sync(login); return null; }, delegate(string wrong) {
            if (mine != loginTry) return;  // cancelled: LoginCancel ended it
            LoginStop();
            if (login != Api.Login) { GateShow("signin"); GateError("The server ended this sign-in. Start it again."); return; }
            if (s != null && s.Profile && License.Nickname.Length == 0) { gNick.Text = License.DiscordName; GateShow("nick"); gNick.SelectAll(); if (s.Text != null) SetStatus(s.Text); return; }
            HideGate();
            SetStatus(s == null || !s.Ok ? "You are signed in, but your plan could not be loaded. The app looks again by itself. " + (s == null ? "" : s.Text)
                : s.Text ?? "Signed in as " + License.Nickname + ".");
        });
    }

    // The server ended the sign-in (signed out from another PC, removed, too old): nothing of the account stays on the screen.
    void SessionEnded() {
        if (!GateNeeded || IsDisposed) return;  // signed in again meanwhile
        AccountGone(); RefreshAccountView(); RefreshToggles();
        if (gate.Visible && (gateView == "signin" || gateView == "waiting" || gateView == "move")) return;  // already at it
        ShowGate(false); GateError("You were signed out of this account. Sign in again to go on. Your changes can be undone without an account.");
    }

    // Asks for the profile and the plan of the current sign-in. done runs only while it is still the current one.
    void SyncBg(Action<SyncResult> done) {
        int login = Api.Login; SyncResult r = null;
        Bg(delegate { r = License.Sync(login); return null; }, delegate(string wrong) {
            if (login == Api.Login && r != null && r.State != SyncState.SignedOut) done(r);
        });
    }
    // ---- the plan has no room for this PC: after a Windows reinstall or with a new PC nobody can sign out on the old one any more
    static string PcName(Dictionary<string, object> d) { string n = Api.S(d, "name"); if (n.Length == 0) n = "another PC"; return n.Length > 24 ? n.Substring(0, 23) + "\u2026" : n; }
    static string Day(long ts) { return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(ts).ToLocalTime().ToString("MMM d", System.Globalization.CultureInfo.InvariantCulture); }
    static List<Dictionary<string, object>> MoveDevices(Dictionary<string, object> j) {
        object raw; List<Dictionary<string, object>> l = new List<Dictionary<string, object>>();
        if (j != null && j.TryGetValue("devices", out raw) && raw is System.Collections.IEnumerable) foreach (object o in (System.Collections.IEnumerable)raw) { Dictionary<string, object> d = o as Dictionary<string, object>; if (d != null) l.Add(d); }
        return l;
    }

    void GateMoveView() {
        List<Dictionary<string, object>> dv = MoveDevices(moveInfo); long limit = Api.L(moveInfo, "limit"), left = Api.L(moveInfo, "moves_left");
        string pcs = limit == 1 ? "1 PC" : limit + " PCs"; bool can = left > 0 && dv.Count > 0, pick = can && dv.Count > 1; int y = pick ? 166 : 118;
        gateTitle.Text = can ? "Use this PC instead?" : "Your plan covers " + pcs;
        gateSub.Text = !can ? "The place already moved to another PC " + (left > 0 ? "" : "3 times in the last 30 days. The next move opens on " + Day(Api.L(moveInfo, "next_move")) + ". ") + "The PC that has it keeps working."
            : pick ? "Your plan covers " + pcs + ", and all places are taken. Pick the PC you no longer use: it gets signed out, and its tweaks stay as they are."
            : "Your plan covers " + pcs + ", and " + PcName(dv[0]) + " (last used " + Day(Api.L(dv[0], "last_seen")) + ") has the place. It gets signed out, and its tweaks stay as they are.";
        if (pick) { gMove.Items.Clear(); foreach (Dictionary<string, object> d in dv) gMove.Items.Add(PcName(d) + ", last used " + Day(Api.L(d, "last_seen"))); gMove.SelectedIndex = 0; gMove.Visible = true; }
        gMain.Visible = can; gMain.Text = "Use this PC instead"; gMain.Location = new Point(0, y);
        gateMsg.Location = new Point(0, y + 60); gateMsg.ForeColor = Theme.Dim; gateMsg.Text = can ? "Windows reinstalled or a new PC? Your place can move " + (left == 1 ? "once more" : left + " more times") + " in 30 days." : "";
        int ly = can ? y + 104 : y;
        gateLinks.Add(LinkLike(gateForm, "Use another account", 0, ly, 240, delegate { LoginCancel(); GateShow("signin"); }));
        if (!can) gateLinks.Add(LinkLike(gateForm, "Ask for help in our Discord", 0, ly + 30, 240, delegate { OpenInvite(); }));
    }

    void GateMove() {
        List<Dictionary<string, object>> dv = MoveDevices(moveInfo); int i = dv.Count > 1 ? gMove.SelectedIndex : 0;
        if (loginPoll == null || LoginOver) { LoginStop(); GateShow("signin"); GateError("The sign-in took too long. Start it again."); return; }
        if (loginBusy || i < 0 || i >= dv.Count) return;
        GateBusy(true, "Moving your place to this PC..."); LoginAsk(Api.L(dv[i], "id"));
    }

    void GateSaveNick() {
        string n = gNick.Text.Trim();
        if (n.Length < 2) { GateError("Use at least 2 characters."); return; }
        GateBusy(true, "Saving...");
        int login = Api.Login;
        Bg(delegate { return SendNick(login, n); }, delegate(string m) { if (login != Api.Login) return; if (m != null) { GateError(m); return; } HideGate(); SetStatus("Welcome, " + License.Nickname + "."); });
    }
}
