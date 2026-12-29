// The Account page. Signed out: one card with "Create account" and "Sign in". Signed in: a player card on the left (picture, name, plan),
// the plan with its days and three numbers of this PC on the right, below them the PCs and one list with codes, sign-in and offline use.
// E-mail and password are changed on the website (/account).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

// One number of this PC: a drawing and what it is, the value, a line below. A click opens the page it comes from.
class AccFact : RoundPanel {
    readonly Label cap, val, sub; readonly IconBox icon;
    public AccFact(string key, string caption, Action open) {
        Glow = true; icon = new IconBox(key); icon.Tint = Theme.Ice; icon.BackColor = Color.Transparent; icon.SetBounds(12, 11, 30, 30); Controls.Add(icon); Fluid.Set(icon, "L");
        cap = Text1(caption, Theme.Small, Theme.Dim, 44, 15, 20); val = Text1("-", Theme.Big, Theme.Text, 13, 43, 32); sub = Text1("", Theme.Small, Theme.Dim, 16, 77, 20);
        Cursor = Cursors.Hand; Click += delegate { open(); }; foreach (Control c in Controls) c.Click += delegate { open(); };
    }
    Label Text1(string s, Font f, Color c, int x, int y, int h) { Label l = new Label(); l.UseMnemonic = false; l.AutoEllipsis = true; l.Text = s; l.Font = f; l.ForeColor = c; l.SetBounds(x, y, 156 - x - 8, h); Controls.Add(l); Fluid.Set(l, "W"); return l; }
    public void Show(string value, string under) { val.Text = value; sub.Text = under; }
}

// A tag in the middle of its line, as wide as its word.
class AccTag : PillLabel {
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        int w = Math.Min(Width - 1, TextRenderer.MeasureText(Text, Font).Width + 18); Rectangle r = new Rectangle((Width - w) / 2, 0, w, Height - 1);
        using (GraphicsPath gp = G.RR(r, 7)) using (SolidBrush b = new SolidBrush(Tint.IsEmpty ? Theme.CardHi : Color.FromArgb(26, Tint))) g.FillPath(b, gp);
        TextRenderer.DrawText(g, Text, Font, r, ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    }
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
    Button accPro, accUp, accJoin, accEdit, accOut; AvatarView accAvatar; AccTag accPlanTag; Label accName, accSub, accPlanName, accDays, accUntil, accMember, accCreator, accNone, accUse, accOffline; Field txtNick, txtCreator; string accAvatarUrl; bool accEditing;
    AccFact[] accFacts = new AccFact[3]; TickList accTicks; RoundPanel accPcs, accMore; List<Control> accRows = new List<Control>(); string accRowsOf; int accTall = 900;
    const int AccPcsY = 384, AccRow = 54;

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

        // the player card
        RoundPanel a = Card(24, 0, 236, 372); pnlOut.Controls.Add(a);
        accAvatar = Follow(new AvatarView(), "W"); accAvatar.SetBounds(18, 24, 200, 112); accAvatar.Dot = Theme.On; accAvatar.Ring = Theme.CardHi; a.Controls.Add(accAvatar);
        accName = Follow(Lbl(a, "", Theme.Title, Theme.Text, 12, 146, 212, 38), "W"); accName.AutoEllipsis = true; accName.TextAlign = ContentAlignment.MiddleCenter;
        txtNick = Follow(Txt(a, 18, 149, 200, false), "W"); txtNick.MaxLength = 24; txtNick.Cue = "Only you see it"; txtNick.Visible = false; txtNick.Box.AccessibleName = "Your name in the app";
        txtNick.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DoSaveNick(); } else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; AccEdit(false); } };
        accPlanTag = Follow(new AccTag(), "W"); accPlanTag.Font = Theme.Caps; accPlanTag.SetBounds(18, 192, 200, 22); a.Controls.Add(accPlanTag);
        accSub = Follow(Lbl(a, "", Theme.Small, Theme.Dim, 12, 222, 212, 20), "W"); accSub.AutoEllipsis = true; accSub.TextAlign = ContentAlignment.MiddleCenter;
        accEdit = Follow(Btn(a, "Change name", false, 18, 270, 200, delegate { if (accEditing) DoSaveNick(); else AccEdit(true); }), "W");
        accOut = Follow(Btn(a, "Sign out", false, 18, 316, 200, delegate { if (accEditing) AccEdit(false); else DoSignOut(); }), "W");

        // the plan
        RoundPanel pc = Card(272, 0, 494, 250); pnlOut.Controls.Add(pc);
        Follow(Lbl(pc, "Your plan", Theme.Small, Theme.Dim, 20, 16, 200, 20), "L");
        accPlanName = Follow(Lbl(pc, "", Theme.Page, Theme.Text, 18, 36, 210, 38), "L");
        accDays = Follow(Lbl(pc, "", Theme.Big, Theme.Good, 254, 14, 220, 32), "R"); accDays.TextAlign = ContentAlignment.MiddleRight;
        accUntil = Follow(Lbl(pc, "", Theme.Small, Theme.Dim, 234, 47, 240, 20), "R"); accUntil.TextAlign = ContentAlignment.MiddleRight;
        AccLine(pc, 20, 84, 454);
        accTicks = Follow(new TickList(), "W"); accTicks.SetBounds(20, 94, 454, 4 * TickList.Step); pc.Controls.Add(accTicks);
        accMember = Follow(Lbl(pc, "", Theme.Body, Theme.Warn, 19, 98, 454, 60), "W");
        accPro = Follow(Btn(pc, "See plans", true, 20, 196, 176, delegate { if (Edition.IsFree && License.Has("apply_tweaks")) OpenProDownload(); else if (License.IsPro) OpenManagePlan(); else OpenPlans(null, 0); }), "L");
        accJoin = Follow(Btn(pc, "Join our Discord", true, 20, 196, 176, delegate { OpenInvite(); }), "L"); accJoin.Visible = false;  // same place as See plans (never both)
        accUp = Follow(Btn(pc, "I paid: install it here", false, 204, 196, 170, delegate { UnlockNow(); }), "L"); accUp.Visible = false;  // Unlock.cs
        Follow(Btn(pc, "Refresh", false, 384, 196, 90, delegate { Bg(delegate { return License.Sync(); }, delegate(string m) { SetStatus(m ?? "Your plan is up to date."); RefreshAccountView(); RefreshToggles(); }); }), "R");

        // three numbers of this PC
        accFacts[0] = new AccFact("fps", "Tweaks on", delegate { GoTo(Array.IndexOf(navKeys, "library")); });
        accFacts[1] = new AccFact("backups", "Changes", delegate { GoTo(Array.IndexOf(navKeys, "backups")); });
        accFacts[2] = new AccFact("gamemode", "Last session", delegate { GoTo(Array.IndexOf(navKeys, "gamemode")); });
        for (int i = 0; i < 3; i++) { accFacts[i].SetBounds(272 + i * 169, 262, 156, 110); pnlOut.Controls.Add(accFacts[i]); }

        // PCs: the rows come from the server's answer (AccPcRows)
        accPcs = Card(24, AccPcsY, 742, 116); pnlOut.Controls.Add(accPcs);
        Follow(Lbl(accPcs, "Your PCs", Theme.Bold, Theme.Text, 18, 18, 76, 22), "L");
        accUse = Follow(Lbl(accPcs, "", Theme.Small, Theme.Dim, 98, 19, 300, 20), "L");
        Follow(Btn(accPcs, "Sign out other sessions", false, 532, 10, 190, delegate { DoRevokeOthers(); }), "R");
        accNone = Follow(Lbl(accPcs, "The list loads when the server answers.", Theme.Small, Theme.Dim, 18, 68, 600, 20), "W");

        // codes, sign-in, offline use: one list
        accMore = Card(24, AccPcsY + 128, 742, 346); pnlOut.Controls.Add(accMore);
        AccItem(0, "Promo code", "Got a code from us? Enter it here.");
        txtPromo = Follow(Txt(accMore, 436, 19, 180, false), "R"); txtPromo.Box.AccessibleName = "Promo code";
        txtPromo.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DoRedeem(); } };
        Follow(Btn(accMore, "Redeem", false, 626, 16, 96, delegate { DoRedeem(); }), "R");
        accCreator = AccItem(70, "Creator code", ""); accCreator.Height = 40;
        txtCreator = Follow(Txt(accMore, 436, 98, 180, false), "R"); txtCreator.MaxLength = 20; txtCreator.Box.AccessibleName = "Creator code";
        txtCreator.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; DoCreator(); } };
        Follow(Btn(accMore, "Save", false, 626, 95, 96, delegate { DoCreator(); }), "R");
        AccItem(158, "Sign-in and password", "You change them on our website, in your browser.");
        Follow(Btn(accMore, "Open online", false, 592, 174, 130, delegate { if (NeedServer()) return; if (!OpenUrl(Api.Base + "/account")) SetStatus("Could not open the browser. Open this address yourself: " + Api.Base + "/account"); }), "R");
        accOffline = AccItem(228, "Without internet", "");
        AccLine(accMore, 20, 298, 702);
        Follow(LinkLike(accMore, "Delete my account", 18, 312, 200, delegate { DoDelete(); }), "L");
        AccHeight(false);
    }

    void AccLine(Control c, int x, int y, int w) { Panel line = Follow(new Panel(), "W"); line.BackColor = Theme.Border; line.SetBounds(x, y, w, 1); c.Controls.Add(line); }
    // One entry of the list: a line above it (not the first), its name and what it is for. The control stands at the right.
    Label AccItem(int y, string name, string what) {
        if (y > 0) AccLine(accMore, 20, y, 702);
        Follow(Lbl(accMore, name, Theme.Bold, Theme.Text, 18, y + 14, 300, 22), "L");
        return Follow(Lbl(accMore, what, Theme.Small, Theme.Dim, 18, y + 36, 404, 20), "W");
    }
    // Changing the name happens on the player card itself.
    void AccEdit(bool on) {
        accEditing = on; accName.Visible = !on; txtNick.Visible = on; accEdit.Text = on ? "Save name" : "Change name"; accOut.Text = on ? "Cancel" : "Sign out";
        if (on) { txtNick.Text = License.Nickname; txtNick.Focus(); txtNick.SelectAll(); }
    }

    // The height of the page: signed out it is one card, signed in it depends on the number of PCs.
    void AccHeight(bool signedIn) {
        Panel page = pnlIn.Parent as Panel; if (page == null) return; int h = 88 + (signedIn ? accTall : 230);
        Design(page, delegate { pnlOut.Height = accTall; page.AutoScrollMinSize = new Size(0, h); });
    }

    void FillAccount() {
        Dictionary<string, object> me = lastMe != null && lastMe.Ok ? lastMe.Json : null; string name = DisplayName(); bool pro = License.IsPro;
        accName.Text = name.Length > 0 ? name : "Player";
        string dn = me != null ? Api.S(me, "discord_name") : License.DiscordName; bool mail = me != null && Api.S(me, "login") == "email";
        accSub.Text = dn.Length > 0 ? "Discord: " + dn : mail ? "Signed in with e-mail" : "";
        accAvatar.Letter = accName.Text; accAvatar.Ring = pro ? Theme.Accent : Theme.CardHi;
        string au = me != null ? Api.S(me, "avatar_url") : "";
        if (au != accAvatarUrl) { accAvatarUrl = au; LoadAvatar(au); }

        bool member = me != null ? Api.S(me, "discord_member") != "False" : License.Member, ask = !member && !pro, up = !ask && (Edition.IsFree || pro && !License.IsPremium);
        bool manage = !ask && (!pro || Edition.IsFree || (me != null && Api.S(me, "manage_billing") == "True")), mint = !pro || Edition.IsFree;
        accPro.Text = !pro ? "See plans" : Edition.IsFree ? "Download the full app" : "Manage plan"; accPro.Visible = manage;
        ((AButton)accPro).SetBase(mint ? Theme.Accent : Theme.CardHi, Theme.Hover(mint));  // one mint button on the card: for Plus it is Upgrade
        Design((Panel)pnlOut.Parent, delegate { accUp.Left = manage ? 204 : 20; }); accUp.Visible = up; accJoin.Visible = ask;
        accPlanTag.Text = pro ? License.TierName : "Free"; accPlanTag.ForeColor = pro ? Theme.Good : Theme.Dim; accPlanTag.Tint = pro ? Theme.Good : Color.Empty;
        accPlanName.Text = me != null && Api.S(me, "plan_name").Length > 0 ? Api.S(me, "plan_name") : License.TierName;

        long next = me != null ? Api.L(me, "next_billing") : 0, until = !pro ? 0 : next > 0 ? next : me != null ? Api.L(me, "access_until") : License.ProUntil;
        long days = (until - License.Now() + 86399) / 86400; bool ends = until > 0 && until <= 4000000000L && days > 0;
        accDays.Text = until > 4000000000L ? "Lifetime" : !ends ? "" : days == 1 ? "1 day left" : days + " days left";
        accUntil.Text = !ends ? "" : (next > 0 ? "Next payment " : "Until ") + NiceDate(until);
        accUse.Text = me != null ? Api.S(me, "devices_active") + " of " + Api.S(me, "device_limit") + " in use" : "";
        accOffline.Text = License.PermitExp > 0 ? "The app works on this PC without internet until " + NiceDate(License.PermitExp) + "." : "Go online once, then the app also works without internet for some days.";
        accTicks.Lines = (pro ? ProList : FreeList).Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries); accTicks.Visible = !ask;
        accMember.Text = ask ? "You are not in our Discord server: the free plan is for its members. Join, then press Refresh." : ""; accMember.Visible = ask;
        AccNumbers(Tweaks.Live.Count(t => t.IsOn()), Journal.All().Count, Settings.Get("gm_last", ""));

        string crc = me != null ? Api.S(me, "creator") : "", crn = me != null ? Api.S(me, "creator_name") : "";
        if (!txtCreator.Focused && !txtCreator.Box.Focused) txtCreator.Text = crc;
        accCreator.Text = crc.Length > 0 ? "You support " + (crn.Length > 0 ? crn : crc) + ": they get a share of what you pay. Clear the box and press Save to stop." : "Got a code from a streamer or YouTuber? They get a share of what you pay, your price stays the same.";
        accCreator.ForeColor = crc.Length > 0 ? Theme.Good : Theme.Dim;
        AccPcRows();
    }

    // last: what Game Mode wrote down after the last game: when|how long|which game
    void AccNumbers(int on, int changes, string last) {
        accFacts[0].Show(on + " of " + Tweaks.Live.Count, on == 0 ? "Nothing is on yet" : "On the main pages");
        accFacts[1].Show(changes.ToString(CultureInfo.InvariantCulture), changes == 0 ? "Nothing changed yet" : changes == 1 ? "You can put it back" : "Undo any time");
        string[] l = last.Split('|'); if (l.Length == 3) accFacts[2].Show(l[1], l[2]); else accFacts[2].Show("-", "No game yet");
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
                AccLine(r, 8, 0, 702);
                IconBox ic = Follow(new IconBox("game"), "L"); ic.Tint = here ? Theme.Good : Theme.Dim; ic.SetBounds(8, 12, 32, 32); r.Controls.Add(ic);
                Follow(Lbl(r, n, Theme.Bold, Theme.Text, 48, 8, 480, 20), "W").AutoEllipsis = true;
                Follow(Lbl(r, "Last used " + NiceDate(Api.L(d, "last_seen")) + ", added " + NiceDate(Api.L(d, "activated_at")), Theme.Small, Theme.Dim, 48, 28, 480, 20), "W").AutoEllipsis = true;
                if (here) { PillLabel tag = Follow(new PillLabel(), "R"); tag.Font = Theme.Caps; tag.Text = "This PC"; tag.ForeColor = tag.Tint = Theme.Good; tag.SetBounds(636, 16, 74, 22); r.Controls.Add(tag); }
                else { Button b = Follow(Btn(r, "Remove", false, 614, 11, 96, delegate { DoDeactivate(id, n); }), "R"); b.Height = 34; b.AccessibleName = "Remove " + n; }
                accPcs.Controls.Add(r); accRows.Add(r); y += AccRow;
            }
            accPcs.Height = l.Count == 0 ? 116 : y + 8;
            accMore.Top = accPcs.Bottom + 12;
            accTall = accMore.Bottom + 24; pnlOut.Height = accTall;
            if (pnlOut.Visible || Api.Access != null || Api.Refresh != null) page.AutoScrollMinSize = new Size(0, 88 + accTall);
        });
    }

    int sampleTier = -2;
    internal void AccountSampleEnd() { AccEdit(false); License.Features = new List<string>(); License.TierOverride = sampleTier; License.PermitExp = License.PermitIat = License.ProUntil = 0; License.Plan = "free"; License.Nickname = ""; lastMe = null; lastDev = null; RefreshAccountView(); }
    // Pictures only: a made-up account. 0 Free, 1 Plus (while the name is changed), 2 Premium with three PCs, 3 Free without the Discord server.
    internal void AccountSample(int k) {
        long now = License.Now(), day = 86400; int tier = k == 3 ? 0 : k; List<object> dv = new List<object>();
        string[] pcs = { "GAMING-PC", "LAPTOP", "DESKTOP-7K2QF9" };
        for (int i = 0; i < (tier == 2 ? 3 : 1); i++) dv.Add(new Dictionary<string, object> { { "id", i + 1 }, { "name", pcs[i] }, { "current", i == 0 }, { "last_seen", now - i * 6 * day }, { "activated_at", now - (40 + 30 * i) * day } });
        lastDev = new ApiResult { Status = 200, Json = new Dictionary<string, object> { { "devices", dv.ToArray() } } };
        lastMe = new ApiResult { Status = 200, Json = new Dictionary<string, object> { { "discord_name", k == 1 ? "" : "tester" }, { "login", k == 1 ? "email" : "discord" }, { "avatar_url", "" }, { "manage_billing", tier > 0 }, { "plan_name", tier == 0 ? "Free" : tier == 1 ? "Plus" : "Premium" },
            { "devices_active", dv.Count }, { "device_limit", tier == 2 ? 3 : 1 }, { "access_until", now + 200 * day }, { "next_billing", tier == 2 ? now + 200 * day : 0 }, { "discord_member", k != 3 }, { "creator", tier == 2 ? "TESTER" : "" }, { "creator_name", "" } } };
        License.Features = tier == 0 ? new List<string>() : tier == 1 ? new List<string> { "apply_tweaks" } : new List<string> { "apply_tweaks", "premium" }; if (sampleTier < -1) sampleTier = License.TierOverride; License.TierOverride = -1; License.PermitIat = now; License.PermitExp = now + 7 * day; License.Plan = tier == 0 ? "free" : "sample"; License.ProUntil = tier == 0 ? 0 : now + 200 * day;
        License.Nickname = "Tester"; pnlIn.Visible = false; pnlOut.Visible = true; devNote.Visible = false; FillAccount(); AccHeight(true); AccEdit(k == 1);
        if (k == 2) AccNumbers(21, 48, "|1 h 24 min|Fortnite");
        navAccount.Caption = "Tester"; navAccount.Sub = "Online, " + (tier == 0 ? "Free" : tier == 1 ? "Plus" : "Premium"); navAccount.SubDot = Theme.On; navAccount.Invalidate();
    }
}
