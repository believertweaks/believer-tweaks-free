// Self-test of the plans in the app: the numbers of the website, and what each plan sees locked.
using System;
using System.Collections.Generic;
using System.Linq;

static class PlanTest {
    public static void Run(Action<string, bool, string> check) {
        check("plans: 100, 247 and 260 settings, as on the website", Locked.Total(0) == 100 && Locked.Total(1) == 247 && Locked.Total(2) == 260, Locked.Total(0) + ", " + Locked.Total(1) + ", " + Locked.Total(2));
    }

    // One app for every plan: which locked cards each plan sees, and on which page they stand.
    public static void OneApp(Action<string, bool, string> check) {
        int was = License.TierOverride;
        try {
            List<LockedItem> all = Locked.Items.Concat(Locked.Pages).ToList(); string[] tabs = MainForm.TabDefs.Select(d => d.Key).ToArray();
            check("one app: every locked page setting knows its page", Locked.Pages.All(i => Array.IndexOf(tabs, i.Page) >= 0), string.Join(", ", Locked.Pages.Where(i => Array.IndexOf(tabs, i.Page) < 0).Select(i => i.Title).ToArray()));
            License.TierOverride = 1; int plus = Locked.More(all).Count; bool top = Locked.More(all).All(i => i.Tier == 2);
            License.TierOverride = 2; int prem = Locked.More(all).Count; License.TierOverride = was;
            if (Edition.IsFree) check("one app: Free sees all 160 others locked", Locked.More(all).Count == 160, Locked.More(all).Count + "");
            else check("one app: Plus sees only Premium settings locked, Premium none", plus <= 11 && top && prem == 0, plus + " and " + prem);
            check("one app: what is locked stands in a section of Tweaks", !Edition.IsFree || Locked.Items.All(i => MainForm.HubCat(i.Cat) != null) && MainForm.HubLocked("best").Count > 0 && MainForm.HubLocked("active").Count == 0 && Locked.Pages.Count(i => i.Note == "risky") == MainForm.HubLocked("risky").Count, null);
        } finally { License.TierOverride = was; }
    }

}
