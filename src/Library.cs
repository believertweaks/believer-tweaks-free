// The Tweak Library page (3.0): every library setting (Catalog.cs) on its own switch.
// Top: a summary with a ring (how many are on), a search box over all settings. Then one chip per category.
// Below: the chosen category with Apply recommended and Undo, and its switches. Only settings that can change on this PC are listed:
// the first time the page opens, each one is checked in the background (is the app installed, does the service or task exist...).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class MainForm {
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")] static extern IntPtr CueSend(IntPtr h, int msg, IntPtr w, string l);
    Panel libPage; ChipFlow libChips; Field libSearch; MeterBar libRing; Label libHead, libLine; Timer libTimer;
    string libCat = "best"; bool libScanned, libScanning;
    HashSet<string> libAvail = new HashSet<string>();
    List<Control> libDyn = new List<Control>(); List<KeyValuePair<Tweak, Toggle>> libPairs = new List<KeyValuePair<Tweak, Toggle>>();
    List<ChipBtn> libChipBtns = new List<ChipBtn>();
    const int LibX = 24 + 16;  // pages shift their controls 16 px right once they are built; controls added later do it themselves

    void BuildLibrary() {
        Panel p = NewPage("Tweak Library", "Every setting on its own switch. All of it can be undone.");
        libPage = p;
        Banner h = p.Controls.OfType<Banner>().First(); h.Room(256); int top = MeterLine(p, 84, out libRing, out libHead, out libLine) + 16;
        libLine.Text = "Opens with a quick check of this PC.";
        libSearch = Txt(h, 742 - 240, 17, 240, false);
        libSearch.HandleCreated += delegate { try { CueSend(libSearch.Box.Handle, 0x1501, (IntPtr)1, "Filter the library"); } catch { } };
        libTimer = new Timer(); libTimer.Interval = 250; libTimer.Tick += delegate { libTimer.Stop(); ShowLib(); };
        libSearch.TextChanged += delegate { libTimer.Stop(); libTimer.Start(); };
        libChips = new ChipFlow(); libChips.SetBounds(24, top, 742, 40); p.Controls.Add(libChips);
        foreach (CatDef c in new[] { Catalog.Best, Catalog.Active }.Concat(Catalog.Cats)) {
            ChipBtn b = new ChipBtn(); b.Key = c.Key; b.Tint = Theme.Good; b.Text = c.Short; b.Sel = c.Key == libCat;
            b.Width = b.PreferredWidth(); libChips.Controls.Add(b); libChipBtns.Add(b);
            string key = c.Key; b.Click += delegate { libCat = key; libSearch.Text = ""; ShowLib(); };
        }
        // 4.0: the categories only a paid plan has, locked (Locked.cs). Their names come from the public catalog.
        foreach (LockedCat c in Locked.Cats) {
            if (Catalog.Cats.Any(k => k.Key == c.Key)) continue;
            ChipBtn b = new ChipBtn(); b.Key = c.Key; b.Tint = Theme.Ice; b.Text = c.Short.Length > 0 ? c.Short : c.Title; b.Count = Locked.Plan(c.Tier);
            b.AccessibleName = b.Text + ", locked, in " + b.Count;
            b.Width = b.PreferredWidth(); libChips.Controls.Add(b); libChipBtns.Add(b);
            string key = c.Key; b.Click += delegate { libCat = key; libSearch.Text = ""; ShowLib(); };
        }
        libChips.Height = libChips.Flow(742);
    }

    // Called when the page opens: the first time, find out which settings apply to this PC.
    void LibOpen() {
        if (libScanned || libScanning) return;
        libScanning = true; libLine.Text = "Checking which settings apply to this PC...";
        List<Tweak> all = Catalog.Items.ToList(); HashSet<string> ok = new HashSet<string>();
        Bg(delegate {
            foreach (Tweak t in all) { bool on = false; try { on = t.IsOn(); } catch { } if (on || t.WhyNot() == null) ok.Add(t.Id); }
            return null;
        }, delegate(string ignored) {
            libAvail = ok; libScanned = true; libScanning = false;
            UpdateLibHead(); ShowLib();
        });
    }

    List<Tweak> LibAvailable(string cat) { return LibIn(cat).Where(t => libAvail.Contains(t.Id)).ToList(); }
    internal static List<Tweak> LibIn(string cat) {
        if (cat == "best") return Catalog.Items.Where(t => t.Rec && t.Cat != "apps" && (t.Tier < 2 || License.IsPremium)).ToList();
        if (cat == "active") return Catalog.Items.Where(t => t.IsOn()).ToList();
        return Catalog.Items.Where(t => cat == null || t.Cat == cat).ToList();
    }

    void UpdateLibHead() {
        if (libHead == null || !libScanned) return;
        List<Tweak> av = LibAvailable(null); int on = av.Count(t => t.IsOn());
        libRing.Set(on, av.Count);
        libHead.Text = on == 0 ? av.Count + (av.Count == 1 ? " setting can change on this PC" : " settings can change on this PC") : on + " of " + av.Count + (av.Count == 1 ? " setting on" : " settings on");
        int rec = av.Count(t => t.Rec && !t.IsOn() && !InUse.Quick(t));
        libLine.Text = rec > 0 ? (rec == 1 ? "1 recommended setting is still off" : rec + " recommended settings are still off") : "Everything recommended is on";
        foreach (ChipBtn b in libChipBtns) {
            List<Tweak> l = LibAvailable(b.Key);
            int lit = l.Count(t => t.IsOn()); b.Count = b.Key == "active" || lit == 0 ? l.Count.ToString() : lit + "/" + l.Count; b.Lit = lit > 0; b.Width = b.PreferredWidth();
            b.Off = l.Count == 0 && b.Key != "active";  // nothing to change there on this PC
            b.Visible = !b.Off; b.Invalidate();
        }
        if (started) { PageView pv = (PageView)libPage; if (pv.Visible) Reflow(pv); else pv.Dirty = true; }
    }

    // Shows the chosen category, or the search results when the search box has text.
    void ShowLib() { if (libScanned) Design(libPage, ShowLibNow); }
    void ShowLibNow() {
        Panel p = libPage; p.SuspendLayout();
        p.AutoScrollPosition = new Point(0, 0);
        foreach (Control c in libDyn) { p.Controls.Remove(c); c.Dispose(); }
        libDyn.Clear();
        foreach (KeyValuePair<Tweak, Toggle> kv in libPairs) pairs.Remove(kv);
        libPairs.Clear();
        string q = libSearch.Text.Trim();
        bool search = q.Length >= 2;
        foreach (ChipBtn b in libChipBtns) { b.Sel = !search && b.Key == libCat; b.Invalidate(); }
        int y = libChips.Bottom + 14, before = p.Controls.Count, pairsBefore = pairs.Count;
        List<Tweak> list;
        string ql = q.ToLowerInvariant();
        bool lockedCat = !search && Catalog.Cat(libCat) == null && Locked.Cat(libCat) != null;  // 4.0: a paid category, locked
        int lockedHits = search ? Locked.Items.Concat(Locked.Pages).Count(i => Hit(i.Title, ql) || Hit(i.Desc, ql)) : 0;
        if (lockedCat) list = new List<Tweak>();
        else if (search) {
            list = LibAvailable(null).Where(t => Hit(t.Title, ql) || Hit(t.Desc, ql) || Hit(Catalog.Cat(t.Cat).Title, ql)).ToList();
            string found = list.Count > 0 ? "Found " + list.Count + " for “" + q + "”" : lockedHits > 0 ? "Nothing in Free for “" + q + "”" : "Nothing found for “" + q + "”.";
            Label hl = Lbl(p, found, Theme.Bold, Theme.Text, LibX + 2, y, 700, 22);
            y += 32;
        } else {
            CatDef cd = Catalog.Cat(libCat);
            list = LibAvailable(libCat);
            // the card grows to fit its description
            int subH = TextRenderer.MeasureText(cd.Sub, Theme.Small, new Size(360, 400), TextFormatFlags.WordBreak).Height + 4;
            int cardH = Math.Max(84, 40 + subH + 10);
            RoundPanel h = new RoundPanel(); h.SetBounds(LibX, y, 742, cardH); p.Controls.Add(h);
            IconBox ib = new IconBox(cd.Icon); ib.Tint = Theme.Ice; ib.BackColor = Color.Transparent; ib.Location = new Point(18, 20); h.Controls.Add(ib);
            Label tl = Lbl(h, cd.Title, Theme.Head, Theme.Text, 64, 14, 360, 24);
            if (cd.Tier >= 2) {  // a Premium category: its tag next to the title
                tl.Width = TextRenderer.MeasureText(cd.Title, Theme.Head).Width + 4;
                PillLabel pl = new PillLabel(); pl.Text = "PREMIUM"; pl.Font = Theme.Caps; pl.ForeColor = License.IsPremium ? Theme.Good : Theme.Accent;
                pl.SetBounds(tl.Right + 8, 17, TextRenderer.MeasureText(pl.Text, Theme.Caps).Width + 14, 20); h.Controls.Add(pl);
            }
            Label sub = Lbl(h, cd.Sub, Theme.Small, Theme.Dim, 64, 40, 360, subH);
            int by = (cardH - 36) / 2;
            bool locked = cd.Tier >= 2 && !License.IsPremium;
            Button un = Btn(h, "Undo", false, 742 - 20 - 180 - 10 - 90, by, 90, delegate { LibUndo(libCat); }); un.Height = 36;  // undo is never locked
            Button ap = libCat == "active" ? null : locked ? Btn(h, "Upgrade to Premium", true, 742 - 20 - 180, by, 180, delegate { NeedPremium(Catalog.Cat(libCat).Title); })
                               : Btn(h, "Apply recommended", true, 742 - 20 - 180, by, 180, delegate { LibApply(libCat); });
            if (ap != null) ap.Height = 36; else un.Left = 742 - 20 - 90;
            y += cardH + 16;
        }
        int missing = search || lockedCat || libCat == "best" || libCat == "active" ? 0 : Catalog.In(libCat).Count - list.Count;
        if (list.Count > 0) y = AddTweakList(p, list, y) + 12;
        if (!search && !lockedCat && list.Count == 0) { Lbl(p, libCat == "active" ? "Nothing from the library is on yet." : "Nothing to change here: this PC is already clean in this category.", Theme.Body, libCat == "active" ? Theme.Dim : Theme.Good, LibX + 2, y, 700, 22); y += 30; }
        if (missing > 0) { Lbl(p, missing + " more in this category are not on this PC or Windows already has them set.", Theme.Small, Theme.Dim, LibX + 2, y, 700, 18); y += 28; }
        // 4.0: what a paid plan adds here, locked: a paid category in full, otherwise the paid settings of this category or search
        if (lockedCat) y = LockedCategory(p, libCat, y);
        else if (search) y = LockedTail(p, Locked.Items.Concat(Locked.Pages).Where(i => Hit(i.Title, ql) || Hit(i.Desc, ql)), y, "?" + ql);
        else if (libCat == "best") y = LockedTail(p, Locked.Items.Where(i => i.Rec), y, libCat);
        else if (libCat != "active") y = LockedTail(p, Locked.In(libCat), y, libCat);
        for (int i = before; i < p.Controls.Count; i++) { Control c = p.Controls[i]; libDyn.Add(c); if (c.Left < LibX) c.Left += 16; }
        for (int i = pairsBefore; i < pairs.Count; i++) libPairs.Add(pairs[i]);
        p.AutoScrollMinSize = new Size(0, y + 10);
        p.ResumeLayout();
        Polish(p);
    }
    static bool Hit(string s, string ql) { return s != null && s.ToLowerInvariant().Contains(ql); }

    void LibApply(string cat) {
        if (profBusy) return;
        if (Settings.ReadOnly) { SetStatus("Read-only mode is on: turn it off in Settings to change the system."); return; }
        List<Tweak> cand = LibAvailable(cat).Where(t => t.Rec && !t.IsOn()).ToList();
        if (cand.Count > 0 && !CanApply(cand[0])) { NeedPro("Applying tweaks"); return; }
        Cursor = Cursors.WaitCursor;
        string left; List<Tweak> todo = InUse.Split(cand.Where(t => CanApply(t) && t.WhyNot() == null).ToList(), out left);
        Cursor = Cursors.Default;
        string title = Catalog.Cat(cat).Title;
        if (todo.Count == 0) { SetStatus(left.Length > 0 ? "Nothing was changed in " + title + ": this PC uses what is left. Switch it on by hand if you want it." : "No recommended changes available in " + title + " on this PC."); return; }
        // The text of the question before a whole category is applied.
        string names = string.Join("\r\n", todo.Take(20).Select(t => "• " + t.Title).ToArray()) + (todo.Count > 20 ? "\r\nand " + (todo.Count - 20) + " more" : "");
        if (Msg.Show(this, "Apply " + todo.Count + " recommended setting(s) in " + title + "?\r\n\r\n" + names + left + "\r\n\r\nReview your backups before applying these settings.", "Believer Tweaks", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        string restoreNote;
        if (!ConfirmOnUI(out restoreNote)) return;
        Cursor = Cursors.WaitCursor;
        int ok = 0, k = 0; string err = null;
        string operation = Guid.NewGuid().ToString("N");
        foreach (Tweak t in todo) {
            k++; SetStatus("Applying " + k + " of " + todo.Count + ": " + t.Title); Application.DoEvents();
            try { t.Enable(operation); ok++; } catch (Exception ex) { err = t.Title + " — " + ex.Message; }
        }
        profBusy = false; Cursor = Cursors.Default; RefreshToggles(); UpdateLibHead();
        SetStatus(err != null ? "Error: " + err + " (" + ok + " other setting(s) applied)" : "Applied " + ok + " setting(s) in " + title + ".");
        ShowRestoreNote(restoreNote);
    }

    void LibUndo(string cat) {
        if (profBusy) return;
        List<Tweak> on = LibIn(cat).Where(t => t.IsOn()).ToList();
        string title = Catalog.Cat(cat).Title;
        if (on.Count == 0) { SetStatus("Nothing to undo in " + title + ": none of its settings are on."); return; }
        if (Msg.Show(this, "Switch off the " + on.Count + " setting(s) that are on in " + title + "? Your original settings are put back.", "Believer Tweaks", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        profBusy = true; Cursor = Cursors.WaitCursor; int n = 0, k = 0;
        foreach (Tweak t in on) {
            k++; SetStatus("Reverting " + k + " of " + on.Count + ": " + t.Title); Application.DoEvents();
            try { t.Disable(); n++; } catch (Exception ex) { SetStatus("Revert error: " + t.Title + " — " + ex.Message); }
        }
        profBusy = false; Cursor = Cursors.Default; RefreshToggles(); UpdateLibHead();
        SetStatus("Reverted " + n + " setting(s) in " + title + ".");
    }
}

// A row of chips that wraps to the width it gets.
class ChipFlow : Panel, IFlow {
    public ChipFlow() { BackColor = Theme.Bg; DoubleBuffered = true; }
    public int Flow(int width) {
        int x = 0, y = 0;
        foreach (Control c in Controls) { ChipBtn b = c as ChipBtn; if (b == null || b.Off) continue; if (x > 0 && x + b.Width > width) { x = 0; y += 40; } b.Location = new Point(x, y); x += b.Width + 8; }
        return y + 34;
    }
}

// A category chip: name and "on/available" count in a pill. Selected = lighter fill and an accent outline.
class ChipBtn : Control {
    public string Key, Count = ""; public bool Sel, Lit, Off; float hov; public Color Tint = Color.Empty;
    public ChipBtn() {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand; Font = Theme.Body; Height = 32; AccessibleRole = AccessibleRole.PushButton; Keyb.Act(this, delegate { OnClick(EventArgs.Empty); });
    }
    string Shown { get { return Text; } }
    public int PreferredWidth() {
        int w = TextRenderer.MeasureText(Shown, Theme.Body).Width + 26;
        if (Count.Length > 0) w += TextRenderer.MeasureText(Count, Theme.Small).Width + 8;
        return w;
    }
    protected override void OnMouseEnter(EventArgs e) { hov = 1; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hov = 0; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
        Color tc = Tint.IsEmpty ? Theme.Accent2 : Tint, fill = Sel ? Anim.Mix(Theme.Card, tc, 0.20f) : Anim.Mix(Theme.Card, Theme.CardHi, hov * 0.6f), edge = Sel ? Anim.Mix(Theme.Border, tc, 0.70f) : Theme.Border;
        using (GraphicsPath gp = G.RR(new Rectangle(0, 0, Width - 1, Height - 1), (Height - 1) / 2)) {
            using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, gp);
            using (Pen p = new Pen(edge)) g.DrawPath(p, gp);
        }
        int tw = TextRenderer.MeasureText(Shown, Theme.Body).Width;
        TextRenderer.DrawText(g, Shown, Theme.Body, new Rectangle(13, 0, tw + 4, Height), Sel ? Theme.Text : Anim.Mix(Theme.Dim, Theme.Text, hov), TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        if (Count.Length > 0) TextRenderer.DrawText(g, Count, Theme.Small, new Rectangle(13 + tw + 6, 0, Width - tw - 19, Height), Lit ? Theme.Good : Theme.Dim, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        if (Focused && ShowFocusCues) Keyb.Ring(g, new Rectangle(1, 1, Width - 3, Height - 3), 5);
    }
}
