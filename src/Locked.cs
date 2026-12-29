// 4.0: the settings of the paid plans, shown locked behind the own ones (LockCard.cs), in Free and in Plus. Only their public names and one-line descriptions, from the catalog
// the website shows (deploy\site\catalog.js, built in as the resource "catalog.js"): no definitions, values, texts or code of the
// paid app. Without the resource (a build that left it out) the library simply shows no locked cards. A locked card opens the
// page with the plans: the switches themselves come with the full app, with the same undo.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

class LockedCat { public string Key = "", Title = "", Short = "", Sub = "", Icon = "library"; public int Tier; }
class LockedItem { public string Cat = "", Title = "", Desc = "", Note = "", Page = ""; public int Tier; public bool Warn, Big, Reboot, Rec; }

static class Locked {
    static List<LockedCat> cats; static List<LockedItem> items, pages;
    public static List<LockedCat> Cats { get { Load(); return cats; } }
    public static List<LockedItem> Items { get { Load(); return items; } }
    public static List<LockedItem> Pages { get { Load(); return pages; } }  // the paid settings on the full app's own pages (FPS, GPU, input, network, system)
    public static List<LockedItem> In(string cat) { return Items.Where(i => i.Cat == cat).ToList(); }
    public static LockedCat Cat(string key) { return Cats.FirstOrDefault(c => c.Key == key); }
    // Only what the own plan and this app do not have. The full app always has the settings of Plus (or gets them from the server).
    public static List<LockedItem> More(IEnumerable<LockedItem> from) {
        int own = Edition.IsFree ? 0 : License.IsPremium ? 2 : 1; if (own == 2) return new List<LockedItem>(); if (own == 0) return from.ToList();
        HashSet<string> have = new HashSet<string>(Tweaks.Everything.Select(t => t.Title)); return from.Where(i => i.Tier > own && !have.Contains(i.Title)).ToList();
    }
    static int freeAll, paidPages;  // counted on the whole list, for the numbers on the page with the plans
    public static int Total(int tier) { Load(); return items.Count == 0 ? 0 : freeAll + items.Count(i => i.Tier <= tier) + (tier > 0 ? paidPages : 0); }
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
            Parse(js, cats, items, pages); paidPages = pages.Count; int n; freeAll = Regex.Matches(js, "\"free\":true").Count + (int.TryParse(Regex.Match(js, "\"freePageTweaks\":(\\d+)").Groups[1].Value, out n) ? n : 0);
            pages.RemoveAll(p => Tweaks.All.Any(t => t.Title == p.Title));  // a setting this app has is never shown as locked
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
            li.Rec = B(i, "rec"); li.Warn = B(i, "warn"); li.Big = B(i, "big"); li.Reboot = B(i, "reboot");
            if (!free && li.Tier >= 1 && li.Title.Length > 0) outItems.Add(li);
        }
        if (pgs != null) foreach (object o in pgs) {
            Dictionary<string, object> i = o as Dictionary<string, object>; if (i == null) continue;
            LockedItem li = new LockedItem(); li.Title = S(i, "t"); li.Desc = S(i, "d"); li.Tier = N(i, "tier"); li.Note = S(i, "note"); li.Page = S(i, "page"); li.Warn = B(i, "warn"); li.Big = B(i, "big"); li.Reboot = B(i, "reboot");
            if (li.Tier >= 1 && li.Title.Length > 0) outPages.Add(li);
        }
    }
    static bool B(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v is bool && (bool)v; }
    static string S(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v) : ""; }
    static int N(Dictionary<string, object> d, string k) { object v; int n; return d.TryGetValue(k, out v) && v != null && int.TryParse(Convert.ToString(v), out n) ? n : 0; }
}
