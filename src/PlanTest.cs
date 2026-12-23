// Self-test of the page "Get Pro" (PlanPage.cs): what is counted for this PC, the prices from the server and the cards about its parts.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Web.Script.Serialization;

static class PlanTest {
    // An answer of GET /api/plans, cut to what the page reads. With "all" every plan of today is on sale and none is without an end.
    public static Dictionary<string, object> Sample(bool all) {
        string s = "{'plans':[{'id':'free','price':'$0','period_days':0,'buy_url':''},{'id':'plus_1m','price':'$4.99','period_days':30,'buy_url':'u'},{'id':'plus_3m','price':'$12.99','period_days':90,'buy_url':'u'},"
            + "{'id':'plus_12m','price':'$34.99','period_days':365,'buy_url':'u'},{'id':'premium_1m','price':'$8.99','period_days':30,'buy_url':'" + (all ? "u" : "") + "'},{'id':'premium_12m','price':'$59.99','period_days':365,'buy_url':'u'}],"
            + "'once':[" + (all ? "" : "{'id':'premium_life','price':'$49.99','buy_url':'u'},{'id':'plus_life','price':'ask us','buy_url':'u'}") + "]}";
        return new JavaScriptSerializer().DeserializeObject(s) as Dictionary<string, object>;
    }

    public static void Run(Action<string, bool, string> check) {
        int nv = Locked.Items.Concat(Locked.Pages).Count(i => i.Title.StartsWith("NVIDIA:", StringComparison.Ordinal)), plus = PlanFacts.More(1, "NVIDIA"), prem = PlanFacts.More(2, "NVIDIA");
        check("plan page: the numbers of the website", plus == 144 && prem == 155 && PlanFacts.More(2, "") == 155 && nv > 0 && PlanFacts.More(2, "AMD") == 155 - nv, plus + " and " + prem + ", " + nv + " for NVIDIA cards");
        string a = PlanFacts.PriceLine(PlanFacts.Prices(Sample(false), "plus")), b = PlanFacts.PriceLine(PlanFacts.Prices(Sample(false), "premium"));
        check("plan page: prices of the server, only plans on sale", a == "$34.99 for 12 months, $4.99 for 1 month" && b == "$59.99 for 12 months, $49.99 once", a + " / " + b);
        check("plan page: no prices without an answer", PlanFacts.PriceLine(PlanFacts.Prices(null, "plus")) == "" && PlanFacts.PriceLine(PlanFacts.Prices(new Dictionary<string, object>(), "plus")) == "", null);
        check("plan page: makers and board names", PcSeen.MakerOf("NVIDIA GeForce RTX 4060") == "NVIDIA" && PcSeen.MakerOf("Radeon RX 7600") == "AMD" && PcSeen.MakerOf("Intel(R) Arc(TM) B580") == "Intel" && PcSeen.MakerOf("?") == ""
            && PcSeen.BoardName("Micro-Star International Co., Ltd.", "B650 GAMING PLUS WIFI (MS-7E26)") == "MSI B650 GAMING PLUS WIFI" && PcSeen.BoardName("ASUSTeK COMPUTER INC.", "ROG STRIX B650-A") == "ASUS ROG STRIX B650-A"
            && PcSeen.BoardName("X", "To be filled by O.E.M.") == "" && PcSeen.BoardName(null, null) == "" && PcSeen.BoardName("HP", "8906") == "8906", null);
        List<PcNote> none = PlanFacts.Notes(new PcSeen()), all = PlanFacts.Notes(Other(1));
        check("plan page: six cards, about the parts that are there", none.Count == 6 && none.All(n => n.Tier < 2) && all.Count == 6 && all[0].Title == "1 stutter in your last run" && !all.Any(n => n.Text.Contains("NVIDIA"))
            && all.Concat(none).All(n => n.Text.EndsWith(".", StringComparison.Ordinal) && n.Text.Length <= 105), string.Join(", ", all.Select(n => n.Title).ToArray()));
    }

    // Made-up parts: another card, a long board name and Wi-Fi.
    public static PcSeen Other(int stutters) {
        PcSeen s = new PcSeen(); s.Cpu = "Core i5-14600KF"; s.Gpu = "Radeon RX 7800 XT"; s.Vendor = "AMD"; s.Board = "Gigabyte Z790 AORUS ELITE AX"; s.Net = "Intel Wi-Fi 6E AX211 160MHz"; s.Wifi = true; s.Stutters = stutters; return s;
    }
}
