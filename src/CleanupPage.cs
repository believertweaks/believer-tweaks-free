// The Cleanup page: how much can be freed at the top, then one row per place with its size, the biggest first.
// Places with nothing in them are only named in one line, so the list shows what is worth cleaning.
// Sizes and cleaning run in the background. Files in use are skipped, and folders that are links to other places are never followed (Sys.DeleteContents).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class MainForm {
    List<CleanItem> clean = new List<CleanItem>(); List<Control> cleanDyn = new List<Control>();
    Panel cleanPage; MeterBar cleanBar; int cleanTop; Label cleanHead, cleanLine; Button cleanGo; bool cleanBusy, cleanScanned;

    void BuildClean() {
        Panel p = NewPage("Cleanup", "Free up disk space. Check the sizes, then clean."); cleanPage = p; clean = Places();
        Banner h = p.Controls.OfType<Banner>().First(); h.Room(330); cleanTop = MeterLine(p, 84, out cleanBar, out cleanHead, out cleanLine) + 18; cleanHead.Text = "Calculating sizes...";
        Btn(h, "Check again", false, 742 - 180 - 10 - 120, 14, 120, delegate { ScanClean(); }).Height = 40;
        cleanGo = Btn(h, "Clean selected", true, 742 - 180, 14, 180, delegate { DoClean(); }); cleanGo.Height = 40;
    }

    // The places that can be cleaned, for this page and for the console utility (utility\Utility.cs).
    internal static List<CleanItem> Places() {
        List<CleanItem> clean = new List<CleanItem>();
        string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        clean.Add(new CleanItem("User temp files", true, new string[] { Path.GetTempPath() }));
        clean.Add(new CleanItem("Windows temp files", true, new string[] { Path.Combine(win, "Temp") }));
        // not ticked by itself: people keep files in the bin that they still want back
        CleanItem bin = new CleanItem("Recycle Bin", false, new string[0]); bin.Bin = true; clean.Add(bin);
        CleanItem wu = new CleanItem("Windows Update download cache", true, new string[] { Path.Combine(win, @"SoftwareDistribution\Download") }); wu.Svc = "wuauserv"; clean.Add(wu);
        clean.Add(new CleanItem("Fortnite logs", true, new string[] { Path.Combine(la, @"FortniteGame\Saved\Logs") }));
        string ro = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        clean.Add(new CleanItem("Chrome cache (not passwords or history)", false, new string[] { Path.Combine(la, @"Google\Chrome\User Data\Default\Cache"), Path.Combine(la, @"Google\Chrome\User Data\Default\Code Cache"), Path.Combine(la, @"Google\Chrome\User Data\Default\GPUCache") }));
        clean.Add(new CleanItem("Edge cache (not passwords or history)", false, new string[] { Path.Combine(la, @"Microsoft\Edge\User Data\Default\Cache"), Path.Combine(la, @"Microsoft\Edge\User Data\Default\Code Cache"), Path.Combine(la, @"Microsoft\Edge\User Data\Default\GPUCache") }));
        List<string> ff = new List<string>();
        try { string fp = Path.Combine(la, @"Mozilla\Firefox\Profiles"); if (Directory.Exists(fp)) foreach (string d in Directory.GetDirectories(fp)) ff.Add(Path.Combine(d, "cache2")); } catch { }
        clean.Add(new CleanItem("Firefox cache (not passwords or history)", false, ff.ToArray()));
        clean.Add(new CleanItem("Discord cache (you stay signed in)", false, new string[] { Path.Combine(ro, @"discord\Cache"), Path.Combine(ro, @"discord\Code Cache"), Path.Combine(ro, @"discord\GPUCache") }));
        clean.Add(new CleanItem("GPU shader cache (the first game launch after cleaning may stutter)", false, FnUpdate.ShaderPlaces(la).ToArray()));
        return clean;
    }

    void ScanClean() { ScanClean(null); }
    void ScanClean(string after) {
        if (cleanBusy) return;
        cleanBusy = true; cleanGo.Enabled = false; cleanHead.Text = "Calculating sizes..."; cleanLine.Text = "";
        Bg(delegate {
            foreach (CleanItem ci in clean) { long s = 0; foreach (string pth in ci.Paths) s += Sys.DirSize(pth); ci.Size = ci.Bin ? Sys.BinSize() : s; }
            return null;
        }, delegate(string ignored) { cleanBusy = false; cleanScanned = true; ShowClean(); SetStatus(after ?? "Ready."); });
    }

    void ShowClean() { Design(cleanPage, ShowCleanNow); }
    void ShowCleanNow() {
        Panel p = cleanPage; p.SuspendLayout(); p.AutoScrollPosition = Point.Empty;
        foreach (Control c in cleanDyn) { p.Controls.Remove(c); c.Dispose(); } cleanDyn.Clear();
        List<CleanItem> has = clean.Where(c => c.Size >= 100 * 1024).OrderByDescending(c => c.Size).ToList(), none = clean.Where(c => c.Size < 100 * 1024).ToList();
        int y = cleanTop;
        if (has.Count > 0) {
            RoundPanel box = new RoundPanel(); box.SetBounds(LibX, y, 742, has.Count * 40 + 16); p.Controls.Add(box); cleanDyn.Add(box);
            long max = has[0].Size; int ry = 8;
            foreach (CleanItem ci in has) {
                CleanItem it = ci; CleanRow r = new CleanRow(it, (float)it.Size / max); r.SetBounds(8, ry, 726, 40); box.Controls.Add(r); ry += 40;
                r.CheckedChanged += delegate { it.Sel = r.Checked; CleanSum(); };
            }
            y = box.Bottom + 14;
        }
        if (none.Count > 0) {
            string names = string.Join(", ", none.Select(c => Short(c.Name)).ToArray());
            Label l = Lbl(p, "Already clean: " + names, Theme.Small, Theme.Dim, LibX + 4, y, 730, 18); l.Height = TextRenderer.MeasureText(l.Text, l.Font, new Size(730, 400), TextFormatFlags.WordBreak).Height + 4; cleanDyn.Add(l); y = l.Bottom + 8;
        }
        Label n = Lbl(p, "Browser and Discord caches are off by default. Shader caches are never cleaned unless you tick them yourself.", Theme.Small, Theme.Dim, LibX + 4, y, 730, 34); cleanDyn.Add(n); y = n.Bottom;
        p.AutoScrollMinSize = new Size(0, y + 12); p.ResumeLayout(); CleanSum(); Polish(p);
    }
    static string Short(string s) { int i = s.IndexOf(" ("); return i > 0 ? s.Substring(0, i) : s; }

    void CleanSum() {
        if (!cleanScanned || cleanBusy) return;
        long all = clean.Sum(c => c.Size), sel = clean.Where(c => c.Sel).Sum(c => c.Size);
        cleanHead.Text = all < 1024 * 1024 ? "Nothing to clean" : Sys.Mb(all) + " can be freed";
        cleanLine.Text = sel > 0 ? "Selected: " + Sys.Mb(sel) : "Nothing selected.";
        cleanGo.Enabled = sel > 0; cleanBar.Share(sel, all);
    }

    internal static long CleanOne(CleanItem ci) {
        long n = 0; bool ran = ci.Svc != null && Sys.Run("sc.exe", "query " + ci.Svc).Contains("RUNNING");  // put back as it was: a stopped service stays stopped
        if (ran) Sys.Run("net", "stop " + ci.Svc + " /y");
        try { foreach (string pth in ci.Paths) n += Sys.DeleteContents(pth); } finally { if (ran) Sys.Run("net", "start " + ci.Svc); }
        return n;
    }
    void DoClean() {
        if (cleanBusy || !cleanScanned) return;
        if (Settings.ReadOnly) { SetStatus("Read-only mode is on: turn it off in Settings to change the system."); return; }
        List<CleanItem> todo = clean.Where(c => c.Sel && c.Size > 0).ToList(); if (todo.Count == 0) { SetStatus("Nothing selected."); return; }
        if (todo.Any(c => c.Bin) && Msg.Show(this, "Empty the Recycle Bin too? Files in it can't be restored afterwards.", "Believer Tweaks", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) todo = todo.Where(c => !c.Bin).ToList();
        if (todo.Count == 0) return;
        cleanBusy = true; cleanGo.Enabled = false; cleanHead.Text = "Cleaning..."; cleanLine.Text = ""; long freed = 0;
        Bg(delegate {
            foreach (CleanItem ci in todo) {
                if (ci.Bin) { try { Sys.EmptyBin(); freed += Math.Max(0, ci.Size - Sys.BinSize()); } catch { } } else freed += CleanOne(ci);
            }
            return null;
        }, delegate(string err) {
            cleanBusy = false; Settings.Set("clean_last", DateTime.Now.ToString("s"));
            ScanClean(err ?? "Freed: " + Sys.Mb(freed) + " (files in use by programs were skipped).");
        });
    }
}

// One place to clean: tick, name, a thin bar for its share of the biggest one, and its size on the right.
class CleanRow : FlatCheck {
    readonly CleanItem item; readonly float share;
    public CleanRow(CleanItem ci, float part) { item = ci; share = part; Text = ci.Name; Checked = ci.Sel; if (TextRenderer.MeasureText(ci.Name, Theme.Body).Width > NameW) Font = Theme.Small; }
    public const int NameW = 726 - 224 - 32;  // room for the name
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e); Graphics g = e.Graphics;
        Rectangle right = new Rectangle(Width - 224, 0, 224, Height);
        using (SolidBrush b = new SolidBrush(Parent != null ? Parent.BackColor : Theme.Card)) g.FillRectangle(b, right);
        int w = Math.Max(3, (int)(110 * share)), by = Height / 2 - 2;
        using (SolidBrush b = new SolidBrush(Theme.CardHi)) g.FillRectangle(b, right.X + 8, by, 110, 4);
        using (SolidBrush b = new SolidBrush(Checked ? Theme.Good : Theme.Dim)) g.FillRectangle(b, right.X + 8, by, w, 4);
        TextRenderer.DrawText(g, Sys.Mb(item.Size), Theme.Body, new Rectangle(right.X + 124, 0, 92, Height), Checked ? Theme.Text : Theme.Dim, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
    }
}
