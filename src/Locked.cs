// Free app only. 4.0: the paid settings, shown locked in the Free library. Only their public names and one-line descriptions, from the catalog
// the website shows (deploy\site\catalog.js, built in as the resource "catalog.js"): no definitions, values, texts or code of the
// paid app. Without the resource (a build that left it out) the library simply shows no locked cards. A locked card opens the
// unlock: the switches themselves come with the full app, with the same undo.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

class LockedCat { public string Key = "", Title = "", Short = "", Sub = "", Icon = "library"; public int Tier; }
class LockedItem { public string Cat = "", Title = "", Desc = "", Note = ""; public int Tier; public bool Rec; }

static class Locked {
    static List<LockedCat> cats; static List<LockedItem> items, pages;
    public static List<LockedCat> Cats { get { Load(); return cats; } }
    public static List<LockedItem> Items { get { Load(); return items; } }
    public static List<LockedItem> Pages { get { Load(); return pages; } }  // the paid settings on the full app's own pages (FPS, GPU, input, network, system)
    public static List<LockedItem> In(string cat) { return Items.Where(i => i.Cat == cat).ToList(); }
    public static LockedCat Cat(string key) { return Cats.FirstOrDefault(c => c.Key == key); }
    public static string Plan(int tier) { return tier >= 2 ? "Premium" : "Plus"; }

    static void Load() {
        if (cats != null) return;
        cats = new List<LockedCat>(); items = new List<LockedItem>(); pages = new List<LockedItem>();
        try {
            string js;
            using (Stream s = typeof(Locked).Assembly.GetManifestResourceStream("catalog.js")) {
                if (s == null) return;
                using (StreamReader r = new StreamReader(s, Encoding.UTF8)) js = r.ReadToEnd();
            }
            Parse(js, cats, items, pages); pages.RemoveAll(p => Tweaks.All.Any(t => t.Title == p.Title));  // a setting this app has is never shown as locked
        } catch { cats.Clear(); items.Clear(); pages.Clear(); }
    }

    // "window.CATALOG = {...};": the categories a paid plan adds, and every item the Free app does not have.
    internal static void Parse(string js, List<LockedCat> outCats, List<LockedItem> outItems, List<LockedItem> outPages) {
        int a = js.IndexOf('{'), b = js.LastIndexOf('}');
        if (a < 0 || b <= a) return;
        JavaScriptSerializer j = new JavaScriptSerializer(); j.MaxJsonLength = 8 * 1024 * 1024;
        Dictionary<string, object> d = j.DeserializeObject(js.Substring(a, b - a + 1)) as Dictionary<string, object>;
        if (d == null) return;
        object[] cs = d.ContainsKey("cats") ? d["cats"] as object[] : null, its = d.ContainsKey("items") ? d["items"] as object[] : null, pgs = d.ContainsKey("pages") ? d["pages"] as object[] : null;
        if (cs != null) foreach (object o in cs) {
            Dictionary<string, object> c = o as Dictionary<string, object>; if (c == null) continue;
            LockedCat lc = new LockedCat(); lc.Key = S(c, "key"); lc.Title = S(c, "title"); lc.Short = S(c, "short"); lc.Sub = S(c, "sub"); lc.Tier = N(c, "tier");
            string icon = S(c, "icon"); if (icon.Length > 0) lc.Icon = icon;
            if (lc.Tier >= 1 && lc.Key.Length > 0 && lc.Title.Length > 0) outCats.Add(lc);
        }
        if (its != null) foreach (object o in its) {
            Dictionary<string, object> i = o as Dictionary<string, object>; if (i == null) continue;
            bool free = B(i, "free");
            LockedItem li = new LockedItem(); li.Cat = S(i, "cat"); li.Title = S(i, "t"); li.Desc = S(i, "d"); li.Tier = N(i, "tier");
            li.Rec = B(i, "rec");
            if (!free && li.Tier >= 1 && li.Title.Length > 0) outItems.Add(li);
        }
        if (pgs != null) foreach (object o in pgs) {
            Dictionary<string, object> i = o as Dictionary<string, object>; if (i == null) continue;
            LockedItem li = new LockedItem(); li.Title = S(i, "t"); li.Desc = S(i, "d"); li.Tier = N(i, "tier"); li.Note = S(i, "note");
            if (li.Tier >= 1 && li.Title.Length > 0) outPages.Add(li);
        }
    }
    static bool B(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is bool && (bool)v; }
    static string S(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v) : ""; }
    static int N(Dictionary<string, object> d, string k) { object v; int n; return d.TryGetValue(k, out v) && v != null && int.TryParse(Convert.ToString(v), out n) ? n : 0; }
}

partial class MainForm {
    // A paid category: its card with the unlock button, then every setting in it, locked.
    int LockedCategory(Panel p, string key, int y) {
        LockedCat c = Locked.Cat(key); if (c == null) return y;
        List<LockedItem> list = Locked.In(key);
        int subH = TextRenderer.MeasureText(c.Sub, Theme.Small, new Size(360, 400), TextFormatFlags.WordBreak).Height + 4;
        int cardH = Math.Max(84, 40 + subH + 10);
        RoundPanel h = new RoundPanel(); h.SetBounds(LibX, y, 742, cardH); p.Controls.Add(h);
        IconBox ib = new IconBox(c.Icon); ib.Tint = Theme.Ice; ib.BackColor = Color.Transparent; ib.Location = new Point(18, 20); h.Controls.Add(ib);
        Lbl(h, c.Title, Theme.Head, Theme.Text, 64, 14, 360, 24);
        Lbl(h, c.Sub, Theme.Small, Theme.Dim, 64, 40, 360, subH);
        Button un = Btn(h, "Unlock with " + Locked.Plan(c.Tier), true, 742 - 20 - 200, (cardH - 36) / 2, 200, delegate { OpenUnlock(Locked.Plan(c.Tier)); }); un.Height = 36;
        y += cardH + 10;
        Lbl(p, list.Count + (list.Count == 1 ? " setting" : " settings") + " in " + Locked.Plan(c.Tier) + ". They switch on in the full app, with the same undo as here.", Theme.Small, Theme.Dim, LibX + 2, y, 700, 18);
        y += 28;
        foreach (LockedItem i in list) y = LockedRow(p, i, y);
        return y;
    }

    // Under a Free category or a search: the paid settings that belong there, eight at first, all of them on "Show all".
    string lockedOpen;  // the category or search shown in full
    int LockedTail(Panel p, IEnumerable<LockedItem> source, int y, string key) {
        List<LockedItem> list = source.ToList(); if (list.Count == 0) return y;
        bool plus = list.Any(i => i.Tier < 2), premium = list.Any(i => i.Tier >= 2);
        y += 6;
        Lbl(p, list.Count + " more in " + (plus && premium ? "Plus and Premium" : premium ? "Premium" : "Plus"), Theme.Bold, Theme.Text, LibX + 2, y, 600, 22);
        y += 26;
        bool all = lockedOpen == key;
        foreach (LockedItem i in all ? list : list.Take(8).ToList()) y = LockedRow(p, i, y);
        if (list.Count > 8 && !all) {
            Chip more = new Chip("Show all " + list.Count, Theme.Ice, true); more.Location = new Point(LibX, y + 4);
            more.AccessibleName = "Show all " + list.Count + " locked settings";
            more.Click += delegate { lockedOpen = key; ShowLib(); }; p.Controls.Add(more); y += 40;
        }
        return y;
    }

    // Under the free settings of the Tweaks page: the paid ones of the full app's own pages. Six at first, all of them on "Show all".
    Action lockedPagesAll;
    int LockedPages(Panel p, int y) {
        List<LockedItem> list = Locked.Pages; if (list.Count == 0) return y;
        const int first = 6;
        Lbl(p, list.Count + " more tweaks like these in Plus", Theme.Bold, Theme.Text, 26, y, 600, 22);
        Lbl(p, "For FPS, the graphics card, input, network and Windows. They switch on in the full app, with the same undo.", Theme.Small, Theme.Dim, 26, y + 22, 700, 18);
        y += 50;
        foreach (LockedItem i in list.Take(first)) y = LockedRow(p, i, y, 24);
        if (list.Count <= first) return y;
        int from = y; Chip more = new Chip("Show all " + list.Count, Theme.Ice, true); more.Location = new Point(24, y + 4);
        more.AccessibleName = "Show all " + list.Count + " locked tweaks"; p.Controls.Add(more);
        lockedPagesAll = delegate {
            Design(p, delegate {
                p.Controls.Remove(more); int yy = from;
                foreach (LockedItem i in list.Skip(first)) yy = LockedRow(p, i, yy, LibX);
                p.AutoScrollMinSize = new Size(0, yy + 20); Polish(p);
            });
        };
        more.Click += delegate { lockedPagesAll(); };
        return y + 40;
    }

    int LockedRow(Panel p, LockedItem i, int y, int x = LibX) {
        // the description gets up to two lines, measured at the width it is drawn at
        int dh = Math.Min(34, TextRenderer.MeasureText(i.Desc, Theme.Small, new Size(500, 400), TextFormatFlags.WordBreak).Height + 2), rh = 44 + dh;
        RoundPanel r = new RoundPanel(); r.SetBounds(x, y, 742, rh); r.Cursor = Cursors.Hand; p.Controls.Add(r);
        IconBox ic = new IconBox("lock"); ic.Tint = Theme.Ice; ic.Soft = true; r.Controls.Add(ic); ic.Location = new Point(16, (rh - ic.Height) / 2);
        Label t = Lbl(r, i.Title + (i.Note.Length > 0 ? " (" + i.Note + ")" : ""), Theme.Bold, Theme.Text, 64, 11, 500, 20); t.AutoEllipsis = true;
        Label d = Lbl(r, i.Desc, Theme.Small, Theme.Dim, 64, 32, 500, dh); d.AutoEllipsis = true;
        string plan = Locked.Plan(i.Tier);
        Chip u = new Chip("Unlock with " + plan, Theme.Ice, true); u.Location = new Point(742 - 18 - u.Width, (rh - u.Height) / 2);
        u.AccessibleName = "Unlock with " + plan + ": " + i.Title; r.Controls.Add(u); Fluid.Set(u, "R");  // stays at the right edge, its own size
        EventHandler go = delegate { OpenUnlock(plan); };
        u.Click += go; r.Click += go; t.Click += go; d.Click += go; ic.Click += go;
        return y + rh + 8;
    }
}
