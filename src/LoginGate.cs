// Sign-in screen shown over the whole window when the build is connected to a server (ServerConfig.cs) and nobody is
// signed in on this PC. Sign-in is with Discord only: the app opens a page of our server in the browser, the user confirms
// with Discord there (Discord is only the sign-in, like an e-mail and password), and the app picks up the session (no password is typed into the app). Views: sign in, waiting for
// the browser, pick a name, move the place of an old PC here (the plan has no room for this one). "Revert all changes" stays reachable without an account or internet: users must always be able to undo.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

class GatePanel : Panel {
    public GatePanel() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); BackColor = Theme.Bg; }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Theme.Bg);
        Rectangle left = new Rectangle(0, 0, 430, Height);
        using (GraphicsPath lp = new GraphicsPath()) {
            lp.AddRectangle(left); G.HeroFill(g, lp, left);
        }
        using (Pen edge = new Pen(Theme.Border)) g.DrawLine(edge, 430, 0, 430, Height);
    }
}

partial class MainForm {
    internal static readonly Color DiscordBlue = Color.FromArgb(88, 101, 242);
    GatePanel gate; Panel gateForm; Label gateTitle, gateSub, gateMsg, gatePlans, gateCode, gateWait;
    Field gNick; ComboBox gMove; Button gMain; string gateView = "signin";
    Dictionary<string, object> moveInfo;  // the server's answer when the plan has no room: limit, devices, moves_left, next_move
    string loginPoll, loginUrl; DateTime loginUntil; Timer loginTimer; bool loginBusy;

    bool GateNeeded { get { return License.Enforced && Api.Refresh == null; } }

    void BuildGate() {
        gate = new GatePanel(); gate.SetBounds(0, 0, WinW, WinH); gate.Visible = false; gate.MouseDown += Drag; Controls.Add(gate);
        // brand side
        RoundPanel lg = new RoundPanel(); lg.SetBounds(48, 56, 52, 52); lg.BackColor = Theme.Accent; using (System.Drawing.Drawing2D.GraphicsPath gp = G.RR(new Rectangle(0, 0, 52, 52), 12)) lg.Region = new Region(gp); gate.Controls.Add(lg);
        Label bt = Lbl(lg, "BT", Theme.Head, Theme.OnAccent, 0, 14, 52, 24); bt.TextAlign = ContentAlignment.MiddleCenter; bt.BackColor = Theme.Accent;
        Label nm = Lbl(gate, Edition.Name, Theme.Title, Theme.Text, 44, 124, 370, 40); nm.BackColor = Color.Transparent;
        Label tg = Lbl(gate, "Tune Windows for Fortnite, measure the result and undo any change.", Theme.Body, Theme.Dim, 48, 168, 340, 40); tg.BackColor = Color.Transparent;
        string[] pts = Edition.IsFree
            ? new string[] { (Tweaks.Live.Count + Catalog.Items.Count()) + " settings, each on its own switch", "One-click optimize with a restore point", "PC Check, FPS benchmark, cleanup and fixes", "Every change journaled and reversible" }
            : new string[] { "30 tweaks and a library of more than 200 settings", "Latency test and mouse polling test", "Game Mode and Boost-Ups", "Every change journaled and reversible" };
        for (int i = 0; i < pts.Length; i++) {
            Label dot = Lbl(gate, "✓", Theme.Bold, Theme.Text, 48, 236 + i * 34, 20, 22); dot.BackColor = Color.Transparent;
            Label t = Lbl(gate, pts[i], Theme.Body, Theme.Text, 72, 236 + i * 34, 330, 22); t.BackColor = Color.Transparent;
        }
        gatePlans = Lbl(gate, Edition.IsFree ? "Free with a Discord sign-in.\r\n\r\nWant everything? Believer Tweaks Pro has 30 tweaks, a library of more than 200 settings, a latency test and Game Mode." : "The full app opens with Plus or Premium.\r\n\r\nOn Free? Believer Tweaks Free has the basic tweaks, free with a Discord sign-in.", Theme.Small, Theme.Dim, 48, 404, 350, 90);
        gatePlans.BackColor = Color.Transparent;
        gateDiscord = LinkLike(gate, "Join our Discord community", 48, 610, 360, delegate { OpenInvite(); }); gateDiscord.BackColor = Color.Transparent;
        LinkLike(gate, "Revert all changes (works without an account)", 48, 640, 360, delegate { RevertAll(); }).BackColor = Color.Transparent;
        ShowInvite();

        // window buttons
        gate.Controls.Add(TopBtn("✕", WinW - 44, delegate { Close(); })); gate.Controls.Add(TopBtn("–", WinW - 80, delegate { WindowState = FormWindowState.Minimized; }));

        // form side
        gateForm = new Panel(); gateForm.SetBounds(430 + (WinW - 430 - 440) / 2, 150, 440, 480); gateForm.BackColor = Theme.Bg; gate.Controls.Add(gateForm);
        gateTitle = Lbl(gateForm, "", Theme.Title, Theme.Text, 0, 0, 440, 40);
        gateSub = Lbl(gateForm, "", Theme.Body, Theme.Dim, 2, 44, 430, 60);
        gateCode = Lbl(gateForm, "", new Font("Consolas", 30f, FontStyle.Bold), Theme.Text, 0, 110, 440, 60); gateCode.TextAlign = ContentAlignment.MiddleLeft;
        gateWait = Lbl(gateForm, "", Theme.Small, Theme.Dim, 2, 176, 430, 20);
        gNick = Txt(gateForm, 0, 0, 440, false); gNick.Font = new Font("Segoe UI", 11f); gNick.MaxLength = 24; gNick.Height = 40;
        gNick.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; GateSubmit(); } };
        gMove = Combo(gateForm, 0, 114, 440, new string[] { "" }); gMove.Visible = false; gMove.AccessibleName = "The PC you no longer use";
        gMain = Btn(gateForm, "", true, 0, 0, 440, delegate { GateSubmit(); }); gMain.Height = 48;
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

    void SetMainColor(bool discord) {
        AButton ab = gMain as AButton; if (ab == null) return;
        if (discord) ab.SetBase(DiscordBlue, Anim.Mix(DiscordBlue, Color.White, 0.12f)); else ab.SetBase(Theme.Accent, Theme.Hover(true));
    }

    void GateShow(string view) {
        gateView = view; gateMsg.Text = ""; gateMsg.ForeColor = Theme.Warn; gMain.Enabled = true;
        foreach (Control c in gateLinks) { gateForm.Controls.Remove(c); c.Dispose(); } gateLinks.Clear();
        gateCode.Visible = view == "waiting"; gateWait.Visible = view == "waiting"; gNick.Visible = view == "nick"; gMove.Visible = false;
        int y;
        switch (view) {
            case "waiting":
                gateTitle.Text = "Finish in your browser";
                gateSub.Text = "We opened a page in your browser. Check that it shows this code, then press Continue with Discord there.";
                gateWait.Text = "Waiting for Discord...";
                gMain.Visible = false; y = 214;
                gateLinks.Add(LinkLike(gateForm, "Open the page again", 0, y, 200, delegate { if (loginUrl != null && !OpenLoginUrl(loginUrl)) GateError("Could not open the browser. Open this address yourself: " + loginUrl); }));
                gateLinks.Add(LinkLike(gateForm, "Cancel", 240, y, 200, delegate { LoginStop(); GateShow("signin"); }));
                ((Label)gateLinks[1]).TextAlign = ContentAlignment.MiddleRight;
                gateMsg.Location = new Point(0, y + 34);
                break;
            case "nick":
                gateTitle.Text = "Pick your name";
                gateSub.Text = "This is how Believer Tweaks greets you. Only you see it, and you can change it later in Account.";
                gNick.Location = new Point(0, 112); gNick.Width = 440;
                gMain.Visible = true; gMain.Text = "Continue"; SetMainColor(false); gMain.Location = new Point(0, 170);
                gateMsg.Location = new Point(0, 230);
                if (gate.Visible) gNick.Focus();
                break;
            case "move": GateMoveView(); break;
            default:
                gateTitle.Text = "Sign in";
                gateSub.Text = Edition.IsFree ? "Sign in with your Discord account: no new password to create or remember. Believer Tweaks Free is free." : "Sign in with the Discord account that has Plus or Premium: no password to type here.";
                gMain.Visible = true; gMain.Text = "Continue with Discord"; SetMainColor(true); gMain.Location = new Point(0, 118);
                gateMsg.Location = new Point(0, 178);
                y = 230;
                gateLinks.Add(LinkLike(gateForm, "Why Discord?", 0, y, 200, delegate {
                    Msg.Show(this, "Discord is only used to sign in, instead of an e-mail and a password. Believer Tweaks receives your Discord user id, name and avatar: never your e-mail, messages, servers or password, and it cannot post anything.", "Why Discord?", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }));
                break;
        }
        foreach (Control c in gateLinks) gateForm.Controls.Add(c);
    }

    void ShowGate() {
        if (gate == null) return;
        if (xr != null) xr.Visible = false;  // 4.0: the X-Ray waits for the sign-in (XRayNeeded)
        LoginStop(); SetFull(false, false);  // the sign-in screen is laid out for the normal size
        GateShow("signin"); gate.Visible = true; gate.BringToFront();
        // the public version info tells whether the server is reachable and carries the Discord invite
        Bg(delegate { ApiResult r = Api.Call("GET", "/api/version?app=" + Edition.Id, null, false); return r.Status == 0 ? "offline" : r.Ok ? "ok" + Api.S(r.Json, "discord") : ""; }, delegate(string s) {
            if (s.StartsWith("ok")) SetInvite(s.Substring(2));
            if (s == "offline" && gateView == "signin") { gateMsg.ForeColor = Theme.Warn; gateMsg.Text = "No connection to the server. Check your internet. Reverting changes works offline (bottom left)."; }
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
        Bg(delegate { return License.Sync(); }, delegate(string m) {
            if (NoProNeeded) { GateError(m ?? "No active Plus or Premium plan found. If you just paid, wait a minute and try again."); return; }
            HideGate(); SetStatus("Pro is active. Welcome, " + DisplayName() + ".");
        });
    }

    void GateBusy(bool b, string msg) { gMain.Enabled = !b; gateMsg.ForeColor = Theme.Dim; gateMsg.Text = msg; }
    void GateError(string msg) { gMain.Enabled = true; gateMsg.ForeColor = Theme.Warn; gateMsg.Text = msg; }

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
        if (gateView == "nopro") { OpenCheckout(); return; }
        LoginStart();
    }

    // Set by the automatic test: do not open a real browser.
    internal bool LoginNoBrowser;

    void LoginStart() {
        GateBusy(true, "Opening the browser...");
        Bg(delegate {
            ApiResult r = Api.Call("POST", "/api/discord/start", Body("device_id", Device.Id, "device_name", Environment.MachineName), false);
            if (!r.Ok) return "!" + Api.Explain(r);
            loginPoll = Api.S(r.Json, "poll"); loginUrl = Api.S(r.Json, "url");
            return Api.S(r.Json, "code");
        }, delegate(string code) {
            if (code.StartsWith("!")) { GateError(code.Substring(1)); return; }
            gateCode.Text = code; loginUntil = DateTime.Now.AddMinutes(10);
            GateShow("waiting");
            if (!LoginNoBrowser && !OpenLoginUrl(loginUrl)) GateError("Could not open the browser. Open this address yourself: " + loginUrl);
            loginTimer.Start();
        });
    }

    void LoginStop() { if (loginTimer != null) loginTimer.Stop(); loginPoll = null; loginBusy = false; }

    void LoginPoll() {
        if (loginPoll == null || loginBusy) return;
        if (DateTime.Now > loginUntil) { LoginStop(); GateShow("signin"); GateError(Api.Explain(new ApiResult { Status = 410, Json = new Dictionary<string, object> { { "error", "expired" } } })); return; }
        LoginAsk(0);
    }

    // Asks whether the sign-in is finished. replace: the PC that gives up its place for this one (0 = none).
    void LoginAsk(long replace) {
        loginBusy = true; string poll = loginPoll; Dictionary<string, object> full = null;
        Bg(delegate {
            Dictionary<string, object> b = Body("poll", poll); if (replace > 0) b["replace"] = replace;
            ApiResult r = Api.Call("POST", "/api/discord/poll", b, false);
            if (r.Status == 0) return replace > 0 ? "!" + Api.Explain(r) : "wait";  // network hiccup: keep waiting
            if (r.Ok && Api.S(r.Json, "status") == "pending") return "wait";
            if (r.Error == "device_limit" && r.Json.ContainsKey("moves_left")) { full = r.Json; return "full"; }
            if (!r.Ok) return "!" + Api.Explain(r);
            Api.Access = Api.S(r.Json, "access"); Api.Refresh = Api.S(r.Json, "refresh"); Vault.SaveSession();
            string s = License.Sync(); return s == null ? "ok" : "ok!" + s;
        }, delegate(string m) {
            loginBusy = false;
            if (poll != loginPoll) return;  // cancelled meanwhile
            if (m == "wait") return;
            if (m == "full") { loginTimer.Stop(); moveInfo = full; GateShow("move"); return; }  // loginPoll stays: the same sign-in is used for the move
            if (replace > 0 && m.StartsWith("!No connection")) { GateError(m.Substring(1)); return; }  // the move can be tried again
            LoginStop();
            if (m.StartsWith("!")) { GateShow("signin"); GateError(m.Substring(1)); return; }
            if (m.Length > 2) SetStatus(m.Substring(3));
            if (License.Nickname.Length == 0) { gNick.Text = License.DiscordName; GateShow("nick"); gNick.SelectAll(); return; }
            HideGate(); SetStatus("Signed in as " + License.Nickname + ".");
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
        gMain.Visible = can; gMain.Text = "Use this PC instead"; SetMainColor(false); gMain.Location = new Point(0, y);
        gateMsg.Location = new Point(0, y + 60); gateMsg.ForeColor = Theme.Dim; gateMsg.Text = can ? "Windows reinstalled or a new PC? Your place can move " + (left == 1 ? "once more" : left + " more times") + " in 30 days." : "";
        int ly = can ? y + 104 : y;
        gateLinks.Add(LinkLike(gateForm, "Use another Discord account", 0, ly, 240, delegate { LoginStop(); GateShow("signin"); }));
        if (!can) gateLinks.Add(LinkLike(gateForm, "Ask for help in our Discord", 0, ly + 30, 240, delegate { OpenInvite(); }));
    }

    void GateMove() {
        List<Dictionary<string, object>> dv = MoveDevices(moveInfo); int i = dv.Count > 1 ? gMove.SelectedIndex : 0;
        if (loginPoll == null || DateTime.Now > loginUntil) { LoginStop(); GateShow("signin"); GateError("The sign-in took too long. Press Continue with Discord again."); return; }
        if (loginBusy || i < 0 || i >= dv.Count) return;
        GateBusy(true, "Moving your place to this PC..."); LoginAsk(Api.L(dv[i], "id"));
    }

    void GateSaveNick() {
        string n = gNick.Text.Trim();
        if (n.Length < 2) { GateError("Use at least 2 characters."); return; }
        GateBusy(true, "Saving...");
        Bg(delegate { ApiResult r = Api.Call("POST", "/api/me/nickname", Body("nickname", n), true); if (!r.Ok) return Api.Explain(r); License.Nickname = Api.S(r.Json, "nickname"); Settings.Set("nick", License.Nickname); return null; },
           delegate(string m) { if (m != null) { GateError(m); return; } HideGate(); SetStatus("Welcome, " + License.Nickname + "."); });
    }
}
