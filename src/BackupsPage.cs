// Backups page: what is switched on right now (each with its own Undo), undo for everything, the history of every change with
// its old value, and a short code that moves a set of tweaks to another PC.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

partial class MainForm {
    StatBox bkOn, bkSaved, bkLast; RoundPanel bkOnCard, bkHistCard; RowList bkOnList; MiniTable bkHist; Label bkOnMore, bkHistMore; bool bkAllOn; int bkRows = 12; PageView bkPage;

    void BuildBackups() {
        Panel p = NewPage("Undo", "What was changed on this PC and how to put it back. Free in every plan."); bkPage = (PageView)p;
        bkOn = new StatBox("SWITCHED ON", 24, 92, 239, 90); bkSaved = new StatBox("CHANGES MADE", 275, 92, 239, 90); bkLast = new StatBox("LAST CHANGE", 526, 92, 240, 90);
        foreach (StatBox b in new[] { bkOn, bkSaved, bkLast }) p.Controls.Add(b);
        int y = 194;

        // undo: the last changes, everything, or without the app at all
        RoundPanel u = Card(24, y, 742, 124); p.Controls.Add(u);
        IconBox ib = new IconBox("backups"); ib.Tint = Theme.Ice; ib.BackColor = Color.Transparent; ib.SetBounds(20, 18, 36, 36); u.Controls.Add(ib);
        Lbl(u, "Put changes back", Theme.Head, Theme.Text, 69, 14, 300, 24);
        rescueLine = Lbl(u, "", Theme.Small, Theme.Dim, 70, 40, 650, 18);
        Btn(u, "Undo last changes", true, 70, 70, 190, delegate { UndoLast(); });
        Btn(u, "Revert everything", false, 270, 70, 180, delegate { RevertAll(); LoadBackups(); });
        Button rf = Btn(u, "Save rescue file", false, 460, 70, 170, delegate { SaveRescue(); }); Fluid.Set(rf, "L");
        HelpDot hd = new HelpDot(); navTip.SetToolTip(hd, "A small registry file: a double click puts your original values back, even without this app"); hd.Location = new Point(642, 80); u.Controls.Add(hd); Fluid.Set(hd, "L");
        y = u.Bottom + 12;
        bkOnCard = Card(24, y, 742, 120); p.Controls.Add(bkOnCard);
        Lbl(bkOnCard, "On right now", Theme.Head, Theme.Text, 20, 14, 400, 24);
        bkOnMore = LinkLbl(bkOnCard, "", 722 - 160, 18, 160, delegate { bkAllOn = !bkAllOn; LoadBackups(); });
        bkOnList = new RowList(); bkOnList.EmptyText = "Nothing is switched on yet. Every tweak you turn on appears here with its own Undo button."; bkOnList.SetBounds(2, 48, 738, 60); Fluid.Set(bkOnList, "W"); bkOnCard.Controls.Add(bkOnList);

        bkHistCard = Card(24, y + 132, 742, 200); p.Controls.Add(bkHistCard);
        Lbl(bkHistCard, "History", Theme.Head, Theme.Text, 20, 14, 200, 24);
        Button b1 = SetBtn("Verify all", delegate { VerifyAll(); }), b2 = SetBtn("Export", delegate { ExportJournal(); }), b3 = SetBtn("Open folder", delegate { try { Process.Start(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + Store.Dir + "\""); } catch { } });
        int bx = 722; foreach (Button b in new[] { b3, b2, b1 }) { b.Height = 32; bx -= b.Width; b.Location = new Point(bx, 12); bx -= 8; bkHistCard.Controls.Add(b); Fluid.Set(b, "R"); }
        navTip.SetToolTip(b1, "Checks that every change is still in place, for example after a Windows update");
        bkHist = new MiniTable(new[] { "TIME", "CHANGE", "SETTING", "WAS", "NOW", "STATE" }, new[] { 17, 33, 20, 11, 11, 10 }); bkHist.SetBounds(10, 54, 722, 60); Fluid.Set(bkHist, "W"); bkHistCard.Controls.Add(bkHist);
        bkHistMore = LinkLbl(bkHistCard, "Show more", 20, 130, 200, delegate { bkRows += 40; LoadBackups(); }); bkHistMore.TextAlign = ContentAlignment.MiddleLeft;
        p.AutoScrollMinSize = new Size(0, bkHistCard.Bottom + 16);
    }

    // A quiet text link: brighter under the mouse.
    Label LinkLbl(Control parent, string text, int x, int y, int w, Action click) {
        Label l = Lbl(parent, text, Theme.Small, Theme.Dim, x, y, w, 18); l.TextAlign = ContentAlignment.MiddleRight; l.Cursor = Cursors.Hand;
        l.MouseEnter += delegate { l.ForeColor = Theme.Text; }; l.MouseLeave += delegate { l.ForeColor = Theme.Dim; }; l.Click += delegate { click(); }; return l;
    }

    static DateTime JTime(string s) { DateTime d; return DateTime.TryParseExact(s, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : DateTime.MinValue; }
    static string JShort(DateTime d) { return d == DateTime.MinValue ? "" : d.Date == DateTime.Today ? "Today, " + d.ToString("HH:mm", CultureInfo.InvariantCulture) : d.ToString(d.Year == DateTime.Today.Year ? "MMM d, HH:mm" : "MMM d, yyyy", CultureInfo.InvariantCulture); }
    static string JValue(string v) { return v == "<absent>" ? "not set" : v; }

    void LoadBackups() { if (bkPage != null) Design(bkPage, LoadBackupsNow); }
    void LoadBackupsNow() {
        RescueShow();
        List<JournalEntry> all = Journal.All(); List<Tweak> on = Tweaks.Everything.Where(t => t.IsOn()).ToList();
        Dictionary<string, DateTime> when = new Dictionary<string, DateTime>(); foreach (JournalEntry e in all) if (e.State == "ok" || e.State == "drifted") when[e.Tweak] = JTime(e.Time);
        on = on.OrderByDescending(t => when.ContainsKey(t.Id) ? when[t.Id] : DateTime.MinValue).ToList();
        int changes = all.Count(e => e.State == "ok" || e.State == "drifted"); DateTime lastT = all.Count == 0 ? DateTime.MinValue : JTime(all[all.Count - 1].Time);
        bkOn.Set(on.Count.ToString(), on.Count == 0 ? "No tweaks yet" : on.Any(t => t.Reboot) ? "Some need a restart to work" : "Listed below, each with Undo", on.Count > 0 ? Theme.Good : Color.Empty);
        bkSaved.Set(changes.ToString(), changes == 0 ? "Nothing changed yet" : "Each with its old value", Color.Empty);
        bkLast.Set(lastT == DateTime.MinValue ? "—" : lastT.Date == DateTime.Today ? lastT.ToString("HH:mm", CultureInfo.InvariantCulture) : lastT.ToString("MMM d", CultureInfo.InvariantCulture), lastT == DateTime.MinValue ? "No history yet" : lastT.Date == DateTime.Today ? "Today" : lastT.ToString("HH:mm", CultureInfo.InvariantCulture), Color.Empty);

        const int few = 6; List<RowList.Row> rows = new List<RowList.Row>();
        foreach (Tweak t in bkAllOn ? on : on.Take(few).ToList()) {
            Tweak tw = t; RowList.Row r = new RowList.Row(); r.Icon = TweakIcon(t); r.Tint = TweakTint(t); r.Title = t.Title; DateTime d; when.TryGetValue(t.Id, out d);
            r.Sub = (d == DateTime.MinValue ? "Switched on" : "Since " + JShort(d)) + (t.Regs.Count > 0 ? ", " + t.Regs.Count + (t.Regs.Count == 1 ? " value" : " values") : "") + (t.Reboot ? ", works after a restart" : "");
            r.Acts = new[] { "Undo" }; r.Do = delegate { UndoOne(tw); }; rows.Add(r);
        }
        bkOnList.Set(rows); bkOnList.Height = Math.Max(1, rows.Count) * RowList.RowH; bkOnMore.Visible = on.Count > few; bkOnMore.Text = bkAllOn ? "Show fewer" : "Show all " + on.Count;
        bkOnCard.Height = bkOnList.Bottom + 8;

        List<MiniTable.Row> hist = new List<MiniTable.Row>();
        for (int i = all.Count - 1; i >= 0 && hist.Count < bkRows; i--) {
            JournalEntry e = all[i]; Tweak t = Tweaks.Get(e.Tweak); string[] k = e.Key.Split('|');
            MiniTable.Row r = new MiniTable.Row(); bool act = k[0] == "action";
            // the tweak's name and the value's name; Export has the full registry paths
            r.T = new[] { JShort(JTime(e.Time)), t != null ? t.Title : e.Tweak, k.Length == 3 && k[2].Length > 0 ? k[2] : act ? "—" : e.Key.Replace('|', '\\'), act ? "—" : JValue(e.Old), act ? "—" : JValue(e.New), e.State };
            r.Tint = e.State == "ok" || e.State == "reverted" ? Theme.Good : Theme.Warn; hist.Add(r);
        }
        bkHist.Set(hist); bkHist.EmptyText = "No changes yet."; bkHistMore.Visible = all.Count > hist.Count;
        bkHistMore.Top = bkHist.Bottom + 8; bkHistCard.Top = bkOnCard.Bottom + 12; bkHistCard.Height = (bkHistMore.Visible ? bkHistMore.Bottom : bkHist.Bottom) + 14;
        bkPage.AutoScrollMinSize = new Size(0, bkHistCard.Bottom + 16);
    }

    void UndoOne(Tweak t) {
        try { t.Disable(); SetStatus("Reverted: " + t.Title + (t.Reboot ? " (reboot required)" : "")); } catch (Exception ex) { SetStatus("Error: " + t.Title + " — " + ex.Message); }
        RefreshToggles(); LoadBackups();
    }

    internal static int CountDrift(List<JournalEntry> all, Func<string,string,string,string> read, out int checkedN) {
        HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); checkedN = 0; int drift = 0;
        foreach (JournalEntry e in Enumerable.Reverse(all)) {
            if (e.State != "ok" && e.State != "reverted" && e.State != "drifted") continue;
            if (!seen.Add(e.Key)) continue;
            string[] k = e.Key.Split('|');
            if (k.Length != 3 || (k[0] != "HKLM" && k[0] != "HKCU")) continue;
            checkedN++;
            string actual = read(k[0], k[1], k[2]), expected = e.New == "<absent>" ? null : e.New;
            if (actual != expected) drift++;
        }
        return drift;
    }

    void VerifyAll() {
        int checkedN;
        int drift = CountDrift(Journal.All(), Reg.Read, out checkedN);
        LoadBackups();
        if (checkedN == 0) { SetStatus("No recorded registry values to verify."); return; }
        SetStatus(drift == 0 ? "Verified " + checkedN + " setting(s): all match the journal." : "Verified " + checkedN + " setting(s): " + drift + " changed since (drifted). Switch the tweak on again or undo it.");
    }

    void ExportJournal() {
        using (SaveFileDialog d = new SaveFileDialog()) {
            d.Filter = "CSV (*.csv)|*.csv"; d.FileName = "BelieverTweaks_journal.csv";
            if (d.ShowDialog(this) != DialogResult.OK) return;
            StringBuilder sb = new StringBuilder("time,tweak,setting,was,now,state,operation\r\n");
            foreach (JournalEntry e in Journal.All()) sb.AppendLine("\"" + e.Time + "\",\"" + e.Tweak + "\",\"" + e.Key.Replace('|', '\\') + "\",\"" + e.Old.Replace("\"", "'") + "\",\"" + e.New.Replace("\"", "'") + "\",\"" + e.State + "\",\"" + e.Operation + "\"");
            try { File.WriteAllText(d.FileName, sb.ToString(), Encoding.UTF8); SetStatus("Journal exported."); } catch (Exception ex) { SetStatus("Error: " + ex.Message); }
        }
    }
}
