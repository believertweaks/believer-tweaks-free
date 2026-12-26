// The Account page. Signed out: one card with "Create account" and "Sign in". Signed in: who you are (picture, name, plan), four
// facts, what the plan has, your name, codes, your PCs and the sign-in. E-mail and password are changed on the website (/account).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

// One fact: a drawing, what it is, and its value.
class AccFact : RoundPanel {
    readonly Label cap, val; readonly IconBox icon;
    public AccFact(string key, string caption) {
        Glow = true; icon = new IconBox(key); icon.Tint = Theme.Ice; icon.BackColor = Color.Transparent; Controls.Add(icon); Fluid.Set(icon, "L");
        cap = Text1(caption, Theme.Small, Theme.Dim); val = Text1("-", Theme.Head, Theme.Text);
    }
    Label Text1(string s, Font f, Color c) { Label l = new Label(); l.UseMnemonic = false; l.AutoEllipsis = true; l.Text = s; l.Font = f; l.ForeColor = c; Controls.Add(l); Fluid.Set(l, "W"); return l; }
    public void Place(int x, int y, int w, int h) { SetBounds(x, y, w, h); icon.SetBounds(12, (h - 30) / 2, 30, 30); cap.SetBounds(48, h / 2 - 22, w - 54, 20); val.SetBounds(47, h / 2 - 2, w - 53, 24); }
    public void Show(string caption, string value) { cap.Text = caption; val.Text = value; }
}

// Lines with a tick in front.
class TickList : Control {
    string[] lines = new string[0]; public const int Step = 23;
    public TickList() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false); TabStop = false; AccessibleRole = AccessibleRole.StaticText; }
    public string[] Lines { set { lines = value; AccessibleName = string.Join(", ", value); Invalidate(); } }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        using (Pen p = new Pen(Theme.Good, 1.8f)) {
            p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
            for (int i = 0; i < lines.Length; i++) {
                int y = i * Step; g.DrawLines(p, new[] { new Point(2, y + 11), new Point(5, y + 14), new Point(11, y + 7) });
                TextRenderer.DrawText(g, lines[i], Theme.Body, new Rectangle(22, y, Width - 22, Step), Theme.Text, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
        }
    }
}

partial class MainForm {
    Button accPro, accUp, accJoin; AvatarView accAvatar; PillLabel accPlanTag; Label accName, accSub, accPlanHead, accMember, accCreator, accNone; Field txtNick, txtCreator; string accAvatarUrl;
    AccFact[] accFacts = new AccFact[4]; TickList accTicks; RoundPanel accPcs, accCrea, accSafe; List<Control> accRows = new List<Control>(); string accRowsOf; int accTall = 700;
    const int AccPcsY = 436, AccRow = 54;

    static string NiceDate(long ts) { return ts <= 0 ? "-" : ts > 4000000000L ? "Lifetime" : new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(ts).ToLocalTime().ToString("d MMM yyyy", CultureInfo.InvariantCulture); }
    T Follow<T>(T c, string how) where T : Control { Fluid.Set(c, how); return c; }

    void BuildAccount() {
        Panel p = NewPage("Account", "Your profile, plan and PCs.");
        pnlIn = new SubPage(); pnlIn.SetBounds(0, 88, 790, 300); pnlIn.BackColor = Theme.Bg; p.Controls.Add(pnlIn);
        pnlOut = new SubPage(); pnlOut.SetBounds(0, 88, 790, accTall); pnlOut.BackColor = Theme.Bg; pnlOut.Visible = false; p.Controls.Add(pnlOut);

        // signed out
        RoundPanel c = Card(24, 0, 742, 168); pnlIn.Controls.Add(c);
        IconBox who = new IconBox("account"); who.Tint = Theme.Ice; who.SetBounds(20, 18, 44, 44); c.Controls.Add(who);
        Follow(Lbl(c, "You are not signed in", Theme.Head, Theme.Text, 74, 20, 600, 24), "W");
        Follow(Lbl(c, Edition.IsFree ? "An account is free, no payment. Use Discord or your e-mail." : "Use the account that has Plus or Premium.", Theme.Small, Theme.Dim, 74, 46, 640, 20), "W");
        Btn(c, "Create account", true, 24, 104, 180, delegate { if (!NeedServer()) ShowGate(true); });
        Btn(c, "Sign in", false, 216, 104, 130, delegate { if (!NeedServer()) ShowGate(false); });
        accMsg = Follow(Lbl(c, "", Theme.Small, Theme.Warn, 366, 106, 356, 36), "W");
        devNote = Lbl(pnlIn, "Licensing is not configured in this build (developer mode): every feature is unlocked. To require sign-in, fill in the server address and public key in ServerConfig.cs and rebuild.", Theme.Small, Theme.Dim, 28, 182, 710, 40);

        // who you are
        RoundPanel a = Card(24, 0, 742, 128); pnlOut.Controls.Add(a);
        accAvatar = Follow(new AvatarView(), "L"); accAvatar.SetBounds(24, 24, 80, 80); accAvatar.Dot = Theme.On; a.Controls.Add(accAvatar);
        accName = Follow(Lbl(a, "", Theme.Title, Theme.Text, 120, 25, 420, 38), "W"); accName.AutoEllipsis = true;
        accPlanTag = Follow(new PillLabel(), "L"); accPlanTag.Font = Theme.Caps; accPlanTag.SetBounds(126, 71, 60, 22); a.Controls.Add(accPlanTag);
        accSub = Follow(Lbl(a, "", Theme.Small, Theme.Dim, 200, 74, 330, 20), "W"); accSub.AutoEllipsis = true;
        accPro = Follow(Btn(a, "See plans", true, 558, 22, 164, delegate { if (Edition.IsFree && License.Has("apply_tweaks")) OpenProDownload(); else if (License.IsPro) OpenManagePlan(); else OpenCheckout(); }), "R");
        Follow(Btn(a, "Sign out", false, 558, 68, 164, delegate { DoSignOut(); }), "R");

        // four facts
        string[] icons = { "pro", "system", "account", "net" };
        for (int i = 0; i < 4; i++) { accFacts[i] = new AccFact(icons[i], ""); accFacts[i].Place(24 + i * 377 / 2, 140, 176 + i % 2, 84); pnlOut.Controls.Add(accFacts[i]); }

        // the plan
        RoundPanel pc = Card(24, 236, 365, 188); pnlOut.Controls.Add(pc);
        accPlanHead = Follow(Lbl(pc, "", Theme.Bold, Theme.Text, 18, 14, 330, 22), "W");
        accTicks = Follow(new TickList(), "W"); accTicks.SetBounds(20, 40, 325, 4 * TickList.Step); pc.Controls.Add(accTicks);
        accMember = Follow(Lbl(pc, "", Theme.Small, Theme.Warn, 18, 42, 330, 60), "W");
        accJoin = Follow(Btn(pc, "Join our Discord", true, 20, 136, 190, delegate { OpenInvite(); }), "L"); accJoin.Visible = false;
        accUp = Follow(Btn(pc, "Upgrade to Premium", true, 20, 136, 190, delegate { OpenUpgrade(); }), "L"); accUp.Visible = false;  // Plus: same place as Join (never both)
        Follow(Btn(pc, "Refresh", false, 235, 136, 110, delegate { Bg(delegate { return License.Sync(); }, delegate(string m) { SetStatus(m ?? "Your plan is up to date."); RefreshAccountView(); RefreshToggles(); }); }), "R");

        // name and promo code
        RoundPanel nc = Card(401, 236, 365, 88); pnlOut.Controls.Add(nc);
        Follow(Lbl(nc, "Your name in the app", Theme.Bold, Theme.Text, 18, 12, 330, 22), "W");
        txtNick = Follow(Txt(nc, 20, 41, 217, false), "W"); txtNick.MaxLength = 24; txtNick.Cue = "Only you see it";
        txtNick.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DoSaveNick(); } };
        Follow(Btn(nc, "Save", false, 249, 38, 96, delegate { DoSaveNick(); }), "R");
        RoundPanel ec = Card(401, 336, 365, 88); pnlOut.Controls.Add(ec);
        Follow(Lbl(ec, "Promo code", Theme.Bold, Theme.Text, 18, 12, 330, 22), "W");
        txtPromo = Follow(Txt(ec, 20, 41, 217, false), "W");
        txtPromo.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DoRedeem(); } };
        Follow(Btn(ec, "Redeem", false, 249, 38, 96, delegate { DoRedeem(); }), "R");

        // PCs: the rows come from the server's answer (AccPcRows)
        accPcs = Card(24, AccPcsY, 742, 116); pnlOut.Controls.Add(accPcs);
        Follow(Lbl(accPcs, "Your PCs", Theme.Bold, Theme.Text, 18, 18, 300, 22), "L");
        Follow(Btn(accPcs, "Sign out other sessions", false, 532, 10, 190, delegate { DoRevokeOthers(); }), "R");
        accNone = Follow(Lbl(accPcs, "The list loads when the server answers.", Theme.Small, Theme.Dim, 18, 68, 600, 20), "W");

        // creator code, and the account itself
        accCrea = Card(24, AccPcsY + 128, 365, 156); pnlOut.Controls.Add(accCrea);
        Follow(Lbl(accCrea, "Creator code", Theme.Bold, Theme.Text, 18, 12, 330, 22), "W");
        txtCreator = Follow(Txt(accCrea, 20, 41, 217, false), "W"); txtCreator.MaxLength = 20;
        txtCreator.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DoCreator(); } };
        Follow(Btn(accCrea, "Save", false, 249, 38, 96, delegate { DoCreator(); }), "R");
        accCreator = Follow(Lbl(accCrea, "", Theme.Small, Theme.Dim, 18, 86, 330, 62), "W");
        accSafe = Card(401, AccPcsY + 128, 365, 156); pnlOut.Controls.Add(accSafe);
        Follow(Lbl(accSafe, "Sign-in and password", Theme.Bold, Theme.Text, 18, 12, 330, 22), "W");
        Follow(Lbl(accSafe, "You change them on our website, in your browser.", Theme.Small, Theme.Dim, 18, 36, 330, 20), "W");
        Follow(Btn(accSafe, "Open my account online", false, 20, 66, 325, delegate { if (NeedServer()) return; if (!OpenUrl(Api.Base + "/account")) SetStatus("Could not open the browser. Open this address yourself: " + Api.Base + "/account"); }), "W");
        Follow(LinkLike(accSafe, "Delete my account", 18, 118, 200, delegate { DoDelete(); }), "L");
        AccHeight(false);
    }

    // The height of the page: signed out it is one card, signed in it depends on the number of PCs.
    void AccHeight(bool signedIn) {
        Panel page = pnlIn.Parent as Panel; if (page == null) return; int h = 88 + (signedIn ? accTall : 230);
        Design(page, delegate { pnlOut.Height = accTall; page.AutoScrollMinSize = new Size(0, h); });
    }

    void FillAccount() {
        Dictionary<string, object> me = lastMe != null && lastMe.Ok ? lastMe.Json : null; string name = DisplayName(); bool pro = License.IsPro;
        accName.Text = name.Length > 0 ? name : "Player";
        if (!txtNick.Focused && !txtNick.Box.Focused) txtNick.Text = License.Nickname;
        string dn = me != null ? Api.S(me, "discord_name") : License.DiscordName; bool mail = me != null && Api.S(me, "login") == "email";
        accSub.Text = dn.Length > 0 ? "Discord: " + dn : mail ? "Signed in with e-mail" : "";
        accAvatar.Letter = accName.Text;
        string au = me != null ? Api.S(me, "avatar_url") : "";
        if (au != accAvatarUrl) { accAvatarUrl = au; LoadAvatar(au); }
        accPro.Text = !pro ? "See plans" : (Edition.IsFree ? "Download Pro app" : "Manage plan"); accPro.Visible = !pro || Edition.IsFree || (me != null && Api.S(me, "manage_billing") == "True");
        string plan = me != null && Api.S(me, "plan_name").Length > 0 ? Api.S(me, "plan_name") : License.TierName;
        accPlanTag.Text = pro ? License.TierName : "Free"; accPlanTag.ForeColor = pro ? Theme.Good : Theme.Dim; accPlanTag.Tint = pro ? Theme.Good : Color.Empty;
        accPlanTag.Width = TextRenderer.MeasureText(accPlanTag.Text, Theme.Caps).Width + 16;
        int subX = accPlanTag.Right + 8; accSub.SetBounds(subX, accSub.Top, accSub.Right - subX, accSub.Height);

        long next = me != null ? Api.L(me, "next_billing") : 0;
        accFacts[0].Show("Plan", plan);
        accFacts[1].Show("PCs in use", me != null ? Api.S(me, "devices_active") + " of " + Api.S(me, "device_limit") : "-");
        if (pro) accFacts[2].Show(next > 0 ? "Next payment" : "Plan until", NiceDate(next > 0 ? next : me != null ? Api.L(me, "access_until") : License.ProUntil));
        else accFacts[2].Show("Sign-in", dn.Length > 0 ? "Discord" : mail ? "E-mail" : "-");
        accFacts[3].Show("Offline until", NiceDate(License.PermitExp));

        bool member = me != null ? Api.S(me, "discord_member") != "False" : License.Member, ask = !member && !pro;
        accPlanHead.Text = ask ? "Join our Discord server" : pro ? "What you have with " + License.TierName : "What you have for free";
        accTicks.Lines = (pro ? ProList : FreeList).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries); accTicks.Visible = !ask;
        accMember.Text = ask ? "You are not in our Discord server: the free plan is for its members. Join, then press Refresh." : "";
        accMember.Visible = accJoin.Visible = ask; accUp.Visible = !Edition.IsFree && pro && !License.IsPremium && !ask;

        string crc = me != null ? Api.S(me, "creator") : "", crn = me != null ? Api.S(me, "creator_name") : "";
        if (!txtCreator.Focused && !txtCreator.Box.Focused) txtCreator.Text = crc;
        accCreator.Text = crc.Length > 0 ? "You support " + (crn.Length > 0 ? crn : crc) + ": they get a share of what you pay for Pro. Clear the box and Save to stop." : "Got a code from a streamer or YouTuber? They get a share of what you pay, your price stays the same.";
        accCreator.ForeColor = crc.Length > 0 ? Theme.Good : Theme.Dim;
        AccPcRows();
    }

    // One row for each PC. Built again only when the answer changed.
    void AccPcRows() {
        object raw; List<Dictionary<string, object>> l = new List<Dictionary<string, object>>();
        if (lastDev != null && lastDev.Ok && lastDev.Json.TryGetValue("devices", out raw) && raw is System.Collections.IEnumerable) foreach (object o in (System.Collections.IEnumerable)raw) { Dictionary<string, object> d = o as Dictionary<string, object>; if (d != null) l.Add(d); }
        l = l.OrderBy(d => Api.S(d, "current") == "True" ? 0 : 1).ThenByDescending(d => Api.L(d, "last_seen")).ToList();
        string sig = string.Join("|", l.Select(d => Api.S(d, "id") + "," + Api.S(d, "name") + "," + Api.L(d, "last_seen") + "," + Api.S(d, "current")).ToArray());
        if (sig == accRowsOf) return; accRowsOf = sig;
        Panel page = (Panel)pnlOut.Parent;
        Design(page, delegate {
            foreach (Control c in accRows) { accPcs.Controls.Remove(c); c.Dispose(); } accRows.Clear();
            accNone.Visible = l.Count == 0; int y = 58;
            foreach (Dictionary<string, object> d in l) {
                string id = Api.S(d, "id"), n = Api.S(d, "name").Length > 0 ? Api.S(d, "name") : "PC without a name"; bool here = Api.S(d, "current") == "True";
                RoundPanel r = new RoundPanel(); r.Plain = true; r.BackColor = Theme.Card; r.SetBounds(12, y, 718, AccRow); Fluid.Set(r, "W");
                Panel line = Follow(new Panel(), "W"); line.BackColor = Theme.Border; line.SetBounds(8, 0, 702, 1); r.Controls.Add(line);
                IconBox ic = Follow(new IconBox("game"), "L"); ic.Tint = here ? Theme.Good : Theme.Dim; ic.SetBounds(8, 12, 32, 32); r.Controls.Add(ic);
                Follow(Lbl(r, n, Theme.Bold, Theme.Text, 48, 8, 480, 20), "W").AutoEllipsis = true;
                Follow(Lbl(r, "Last used " + NiceDate(Api.L(d, "last_seen")) + ", added " + NiceDate(Api.L(d, "activated_at")), Theme.Small, Theme.Dim, 48, 28, 480, 20), "W").AutoEllipsis = true;
                if (here) { PillLabel tag = Follow(new PillLabel(), "R"); tag.Font = Theme.Caps; tag.Text = "This PC"; tag.ForeColor = tag.Tint = Theme.Good; tag.SetBounds(636, 16, 74, 22); r.Controls.Add(tag); }
                else { Button b = Follow(Btn(r, "Remove", false, 614, 11, 96, delegate { DoDeactivate(id, n); }), "R"); b.Height = 34; b.AccessibleName = "Remove " + n; }
                accPcs.Controls.Add(r); accRows.Add(r); y += AccRow;
            }
            accPcs.Height = l.Count == 0 ? 116 : y + 8;
            accCrea.Top = accSafe.Top = accPcs.Bottom + 12;
            accTall = accCrea.Bottom + 24; pnlOut.Height = accTall;
            if (pnlOut.Visible || Api.Access != null || Api.Refresh != null) page.AutoScrollMinSize = new Size(0, 88 + accTall);
        });
    }

    int sampleTier = -2;
    internal void AccountSampleEnd() { License.Features = new List<string>(); License.TierOverride = sampleTier; License.PermitExp = License.PermitIat = License.ProUntil = 0; License.Plan = "free"; License.Nickname = ""; lastMe = null; lastDev = null; RefreshAccountView(); }
    // Pictures only: a made-up account. 0 Free, 1 Plus, 2 Premium with three PCs, 3 Free without the Discord server.
    internal void AccountSample(int k) {
        long now = License.Now(), day = 86400; int tier = k == 3 ? 0 : k; List<object> dv = new List<object>();
        string[] pcs = { "GAMING-PC", "LAPTOP", "DESKTOP-7K2QF9" };
        for (int i = 0; i < (tier == 2 ? 3 : 1); i++) dv.Add(new Dictionary<string, object> { { "id", i + 1 }, { "name", pcs[i] }, { "current", i == 0 }, { "last_seen", now - i * 6 * day }, { "activated_at", now - (40 + 30 * i) * day } });
        lastDev = new ApiResult { Status = 200, Json = new Dictionary<string, object> { { "devices", dv.ToArray() } } };
        lastMe = new ApiResult { Status = 200, Json = new Dictionary<string, object> { { "discord_name", k == 1 ? "" : "tester" }, { "login", k == 1 ? "email" : "discord" }, { "avatar_url", "" }, { "manage_billing", tier > 0 }, { "plan_name", tier == 0 ? "Free" : tier == 1 ? "Plus" : "Premium" },
            { "devices_active", dv.Count }, { "device_limit", tier == 2 ? 3 : 1 }, { "access_until", now + 200 * day }, { "next_billing", tier == 2 ? now + 200 * day : 0 }, { "discord_member", k != 3 }, { "creator", tier == 2 ? "TESTER" : "" }, { "creator_name", "" } } };
        License.Features = tier == 0 ? new List<string>() : tier == 1 ? new List<string> { "apply_tweaks" } : new List<string> { "apply_tweaks", "premium" }; if (sampleTier < -1) sampleTier = License.TierOverride; License.TierOverride = -1; License.PermitIat = now; License.PermitExp = now + 7 * day; License.Plan = tier == 0 ? "free" : "sample"; License.ProUntil = tier == 0 ? 0 : now + 200 * day;
        License.Nickname = "Tester"; pnlIn.Visible = false; pnlOut.Visible = true; devNote.Visible = false; FillAccount(); AccHeight(true);
        navAccount.Caption = "Tester"; navAccount.Sub = "Online, " + (tier == 0 ? "Free" : tier == 1 ? "Plus" : "Premium"); navAccount.SubDot = Theme.On; navAccount.Invalidate();
    }
}
