// Free app only: the page "Get Pro". What Plus and Premium add, and what of it is for the parts of this PC.
// The numbers are counted from the public list the website shows (Locked.cs). Prices come from the public price list of our server,
// asked for without the account when the page is opened. About the PC it only reads names: the parts Home shows already, the board
// from the registry and the network card that is online. Nothing of that is sent anywhere, nothing on the PC changes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

class PcNote {
    public string Icon, Title, Text; public int Tier;  // 0 = in every edition
    public PcNote(string icon, string title, string text, int tier) { Icon = icon; Title = title; Text = text; Tier = tier; }
}

// What the page knows about this PC. Empty = Windows did not say it: the card about it is left out.
class PcSeen {
    public string Cpu = "", Gpu = "", Vendor = "", Board = "", Net = ""; public bool Wifi; public int Stutters;

    public static string MakerOf(string gpu) {
        gpu = gpu ?? "";
        if (Regex.IsMatch(gpu, @"NVIDIA|GeForce|\b[RG]TX\b|Quadro", RegexOptions.IgnoreCase)) return "NVIDIA";
        if (Regex.IsMatch(gpu, @"\bAMD\b|Radeon", RegexOptions.IgnoreCase)) return "AMD";
        return Regex.IsMatch(gpu, @"Intel|\bArc\b", RegexOptions.IgnoreCase) ? "Intel" : "";
    }

    // "Micro-Star International Co., Ltd." + "B650 GAMING PLUS WIFI (MS-7E26)" -> "MSI B650 GAMING PLUS WIFI"
    public static string BoardName(string maker, string product) {
        product = Regex.Replace(product ?? "", @"\s*\(MS-\w+\)\s*$", "").Trim(); maker = (maker ?? "").Trim();
        if (product.Length < 3 || Regex.IsMatch(product, @"to be filled|default string|not applicable|^unknown|^none$|base ?board", RegexOptions.IgnoreCase)) return "";
        string m = Regex.IsMatch(maker, "asus", RegexOptions.IgnoreCase) ? "ASUS" : Regex.IsMatch(maker, "micro-star|^msi", RegexOptions.IgnoreCase) ? "MSI"
                 : Regex.IsMatch(maker, "gigabyte", RegexOptions.IgnoreCase) ? "Gigabyte" : Regex.IsMatch(maker, "asrock", RegexOptions.IgnoreCase) ? "ASRock" : "";
        return m == "" || product.StartsWith(m, StringComparison.OrdinalIgnoreCase) ? product : m + " " + product;
    }

    static string Bios(string name) {
        try { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS")) return k == null ? "" : Convert.ToString(k.GetValue(name)); }
        catch { return ""; }
    }

    // Board and network card. A cable comes before Wi-Fi; adapters of a VPN or a virtual machine don't count.
    internal static Action<PcSeen> ReadRest = delegate(PcSeen s) {
        s.Board = BoardName(Bios("BaseBoardManufacturer"), Bios("BaseBoardProduct"));
        try {
            NetworkInterface best = null;
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces()) {
                bool wifi = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
                if (ni.OperationalStatus != OperationalStatus.Up || (!wifi && ni.NetworkInterfaceType != NetworkInterfaceType.Ethernet && ni.NetworkInterfaceType != NetworkInterfaceType.GigabitEthernet)) continue;
                if (Regex.IsMatch(ni.Description, @"virtual|hyper-v|vpn|\bTAP\b|wireguard|wintun|vmware|bluetooth", RegexOptions.IgnoreCase)) continue;
                bool way = false; try { way = ni.GetIPProperties().GatewayAddresses.Count > 0; } catch { }
                if (way && (best == null || (best.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 && !wifi))) best = ni;
            }
            if (best != null) { s.Net = Regex.Replace(best.Description, @"\s*(\((R|TM)\)|#\d+|\b(PCIe )?(GbE )?Family Controller\b|\bNetwork Adapter\b)", "", RegexOptions.IgnoreCase).Trim(); s.Wifi = best.NetworkInterfaceType == NetworkInterfaceType.Wireless80211; }
        } catch { }
    };
}

class PlanPrice { public int Days; public string Text; }

static class PlanFacts {
    // Settings of the NVIDIA driver do nothing on a PC with another card: they are not counted for it.
    public static bool Fits(LockedItem i, string vendor) { return vendor == "" || vendor == "NVIDIA" || !i.Title.StartsWith("NVIDIA:", StringComparison.Ordinal); }
    public static int More(int tier, string vendor) { return Locked.Items.Concat(Locked.Pages).Count(i => i.Tier <= tier && Fits(i, vendor)); }

    // The plans on sale ("plus" or "premium") from GET /api/plans, the longest first; a plan without an end comes last with Days = 0.
    public static List<PlanPrice> Prices(Dictionary<string, object> json, string plan) {
        List<PlanPrice> r = new List<PlanPrice>(); if (json == null) return r;
        foreach (string list in new[] { "plans", "once" }) {
            object o; object[] rows = json.TryGetValue(list, out o) ? o as object[] : null; if (rows == null) continue;
            List<PlanPrice> some = new List<PlanPrice>();
            foreach (object x in rows) {
                Dictionary<string, object> d = x as Dictionary<string, object>; if (d == null) continue;
                string price = Api.S(d, "price").Trim(); long days = list == "once" ? 0 : Api.L(d, "period_days");
                if (!Api.S(d, "id").StartsWith(plan + "_", StringComparison.Ordinal) || Api.S(d, "buy_url") == "") continue;
                if (!Regex.IsMatch(price, @"^\D{0,4}\d{1,4}([.,]\d{1,2})?\D{0,4}$") || (list == "plans" && (days < 1 || days > 3660))) continue;
                PlanPrice p = new PlanPrice(); p.Days = (int)days; p.Text = price; some.Add(p);
            }
            r.AddRange(some.OrderByDescending(p => p.Days));
        }
        return r;
    }
    // "$34.99 for 12 months, $5.99 for 1 month"
    public static string PriceLine(List<PlanPrice> all) {
        List<PlanPrice> timed = all.Where(p => p.Days > 0).ToList(), show = new List<PlanPrice>(); if (all.Count == 0) return "";
        if (timed.Count > 0) show.Add(timed[0]); if (timed.Count > 1) show.Add(timed[timed.Count - 1]);
        List<string> t = show.Select(p => { int m = Math.Max(1, (int)Math.Round(p.Days / 30.4)); return p.Text + " for " + m.ToString(CultureInfo.InvariantCulture) + (m == 1 ? " month" : " months"); }).ToList();
        PlanPrice once = all.FirstOrDefault(p => p.Days == 0); if (once != null) t.Add(once.Text + " once");
        return string.Join(", ", t.ToArray());
    }

    // Six cards: what the plans do with the parts of this PC, filled up with what every PC gets.
    public static List<PcNote> Notes(PcSeen s) {
        List<PcNote> r = new List<PcNote>();
        if (s.Stutters > 0) r.Add(new PcNote("bench", s.Stutters + (s.Stutters == 1 ? " stutter" : " stutters") + " in your last run", "Freeze Detective looks for the cause of every freeze in your next Benchmark run.", 2));
        if (s.Gpu != "" && s.Vendor == "NVIDIA") r.Add(new PcNote("gpu", s.Gpu, "Driver settings for Fortnite only, live clock and temperature, and what holds the card back.", 1));
        else if (s.Gpu != "" && (s.Vendor == "AMD" || s.Vendor == "Intel")) r.Add(new PcNote("gpu", s.Gpu, "What to set in the driver app for this card, and whether the card or the processor limits your FPS.", 1));
        if (s.Cpu != "") r.Add(new PcNote("system", s.Cpu, "A Believer power plan made for this processor, with values Windows hides.", 2));
        if (s.Board != "") r.Add(new PcNote("bios", s.Board, "The BIOS checklist: what to set on this PC, what to leave alone and where to find it.", 2));
        if (s.Net != "") r.Add(new PcNote("net", s.Net, s.Wifi ? "Checks the Wi-Fi link and finds out if lag starts at home, at your provider or on the way." : "Checks the card, the cable and its speed, and finds out where lag starts.", 1));
        r.Add(new PcNote("gamemode", "Game Mode for every game", "Background apps get less CPU time while you play. Everything goes back when the game closes.", 1));
        r.Add(new PcNote("backups", "The same undo", "A restore point first, every change in the journal, one or all taken back at any time.", 0));
        r.Add(new PcNote("latency", "Latency and mouse tests", "How long this PC takes to react, and how steady your mouse reports.", 1));
        r.Add(new PcNote("lock", "Settings Guard", "Puts your settings back when an update of Windows or a driver resets them.", 1));
        r.Add(new PcNote("lab", "Smart Lab", "Tests a change in your own runs and says if it helped.", 1));
        r.Add(new PcNote("route", "Find the lag", "Shows if it starts at home, at your provider or on the way to the servers.", 1));
        return r.Take(6).ToList();
    }
}

partial class MainForm {
    Panel planPage; Label planPc, planPlusNo, planPremNo, planPlusPrice, planPremPrice; List<RoundPanel> planCards = new List<RoundPanel>(); int planCardsY;
    bool planSeen, planAsking; DateTime planAsked = DateTime.MinValue;

    void BuildProPage() {
        Panel p = planPage = NewPage("Plus and Premium", "What they add to Free. One app, the same Discord account.");
        int h = Theme.Large ? 352 : 312;
        planPlusNo = PlanCard(p, 24, h, 1, "Plus", "2 PCs", new[] { "Pages for FPS, GPU, input, network and system", "Game Mode: more CPU for the game you play", "Checks: bottleneck, latency, network, mouse",
            "Find the lag and your best Fortnite region", "Settings Guard puts back what gets reset" }, out planPlusPrice);
        planPremNo = PlanCard(p, 24 + 377, h, 2, "Premium", "3 PCs", new[] { "Everything in Plus", "Freeze Detective: looks for the cause of freezes", "BIOS checklist and a power plan for your CPU",
            "Smart Lab finds the setting that costs FPS", "Interrupt map and network card tuner" }, out planPremPrice);
        int y = 90 + h + 12;
        RoundPanel paid = Card(24, y, 742, 88); p.Controls.Add(paid);
        IconBox ib = new IconBox("check"); ib.Tint = Theme.Good; ib.BackColor = Color.Transparent; ib.Location = new Point(18, 24); paid.Controls.Add(ib);
        Lbl(paid, "14-day refund on your first purchase", Theme.Bold, Theme.Text, 64, 14, 380, 22);
        Lbl(paid, "No questions asked. After paying, the app installs right here: your changes, journal and sign-in stay.", Theme.Small, Theme.Dim, 64, 38, 400, 34);
        Btn(paid, "I paid: install Pro here", false, 742 - 20 - 220, 10, 220, delegate { UnlockNow(); }).Height = 36;
        Chip web = new Chip("Download in the browser", Theme.Ice, true); web.Location = new Point(742 - 20 - web.Width, 56); web.Click += delegate {
            if (!License.Has("apply_tweaks")) { SetStatus("This account has no Plus or Premium plan yet. After paying, press Refresh in Account."); return; }
            OpenProDownload();
        };
        paid.Controls.Add(web); Fluid.Set(web, "R");
        y += 88 + 20;
        Lbl(p, "On this PC", Theme.Head, Theme.Text, 23, y, 600, 26); y += 28;
        planPc = Lbl(p, "", Theme.Small, Theme.Dim, 24, y, 700, 18); planCardsY = y + 26;
        PlanNotes(new PcSeen(), 24);
    }

    Label PlanCard(Panel p, int x, int h, int tier, string name, string pcs, string[] lines, out Label price) {
        RoundPanel c = Card(x, 90, 365, h); if (tier == 2) c.Hero = true; p.Controls.Add(c);
        Lbl(c, name, Theme.Title, Theme.Text, 17, 14, 200, 36);
        PillLabel pill = new PillLabel(); pill.Text = pcs; pill.Font = Theme.Small; pill.ForeColor = Theme.Dim; pill.SetBounds(365 - 20 - 60, 22, 60, 24); c.Controls.Add(pill); Fluid.Set(pill, "R");
        Label no = Lbl(c, "", Theme.Bold, Theme.Text, 20, 54, 325, 22);
        price = Lbl(c, "Prices open in the browser", Theme.Small, Theme.Text, 20, 78, 325, 18);
        int step = Theme.Large ? 34 : 26, y = 110;
        foreach (string s in lines) {
            Label tick = Lbl(c, "\u2713", Theme.Bold, Theme.Good, 20, y, 18, 20); Fluid.Set(tick, "L");
            Label t = Lbl(c, s, Theme.Body, Theme.Text, 42, y, 305, 20); t.AutoEllipsis = true; Fluid.Set(t, "W"); y += step;
        }
        string kind = tier == 2 ? "upgrade" : "buy";  // "upgrade" opens the Premium plans alone, "buy" all of them with Plus first
        Button b = Btn(c, "Get " + name, tier == 2, 20, h - 20 - 40, 325, delegate { BuyAndWait(kind); }); b.Height = 40; Fluid.Set(b, "W");
        return no;
    }

    // The page was opened: what Home read about the PC at the start, plus the board and the network card. Then the prices, at most every ten minutes.
    void PlanOpen() {
        if (planPage == null) return;
        if (!planSeen && pcParts != null) {
            planSeen = true; PcSeen s = new PcSeen(); s.Cpu = pcParts.Cpu; string full = hw == null || hw.Gpu == "?" ? pcParts.Gpu : hw.Gpu;
            s.Gpu = pcParts.Card ? pcParts.Gpu : ""; s.Vendor = PcSeen.MakerOf(full); if (s.Vendor == "") s.Vendor = PcSeen.MakerOf(s.Gpu);
            Bg(delegate {
                PcSeen.ReadRest(s);
                try { BenchRun last = BenchLoad().LastOrDefault(); if (last != null) s.Stutters = last.Stutters; } catch { }
                return null;
            }, delegate(string ignored) { Design(planPage, delegate { PlanNotes(s, LibX); }); });
        }
        if (SignInTask.DevRun || !Api.Configured || planAsking || (DateTime.UtcNow - planAsked).TotalMinutes < 10) return;
        planAsking = true; Dictionary<string, object> json = null;
        Bg(delegate { ApiResult r = Api.Call("GET", "/api/plans", null, false); if (r.Ok) json = r.Json; return null; },
           delegate(string ignored) { planAsking = false; if (json == null) return; planAsked = DateTime.UtcNow; PlanPrices(json); });
    }

    void PlanPrices(Dictionary<string, object> json) {
        string plus = PlanFacts.PriceLine(PlanFacts.Prices(json, "plus")), prem = PlanFacts.PriceLine(PlanFacts.Prices(json, "premium"));
        if (plus != "") planPlusPrice.Text = plus + ", plus tax"; if (prem != "") planPremPrice.Text = prem + ", plus tax";
    }

    void PlanNotes(PcSeen s, int left0) {  // left0: where cards start, 24 while the page is being built, LibX later
        int plus = PlanFacts.More(1, s.Vendor), prem = PlanFacts.More(2, s.Vendor), left = PlanFacts.More(2, "") - prem;
        planPlusNo.Text = plus > 0 ? plus + " more settings than Free" : "The whole Tweak Library"; planPremNo.Text = prem > 0 ? prem + " more settings than Free" : "The whole Tweak Library";
        planPc.Text = left > 0 ? "The " + left + " settings for NVIDIA cards are not counted above: this PC has another card." : "What the plans do with the parts inside.";
        foreach (RoundPanel old in planCards) { planPage.Controls.Remove(old); old.Dispose(); } planCards.Clear();
        List<PcNote> all = PlanFacts.Notes(s); int tall = Theme.Large ? 172 : 144;
        for (int i = 0; i < all.Count; i++) {
            PcNote n = all[i]; RoundPanel c = Card(left0 + (i % 3) * 252, planCardsY + (i / 3) * (tall + 12), 238, tall); planPage.Controls.Add(c); planCards.Add(c);
            IconBox ib = new IconBox(n.Icon); ib.Tint = Theme.Ice; ib.BackColor = Color.Transparent; ib.Location = new Point(16, 14); c.Controls.Add(ib);
            PillLabel pill = new PillLabel(); pill.Text = n.Tier == 0 ? "All" : Locked.Plan(n.Tier); pill.Font = Theme.Small; pill.ForeColor = Theme.Dim; pill.SetBounds(238 - 16 - 72, 18, 72, 22); c.Controls.Add(pill); Fluid.Set(pill, "R");
            Label t = Lbl(c, n.Title, Theme.Bold, Theme.Text, 16, 52, 206, 22); t.AutoEllipsis = true; t.UseMnemonic = false; Fluid.Set(t, "W");
            Label d = Lbl(c, n.Text, Theme.Small, Theme.Dim, 16, 76, 206, tall - 84); d.UseMnemonic = false; Fluid.Set(d, "W");
        }
        planPage.AutoScrollMinSize = new Size(0, planCardsY + ((all.Count + 2) / 3) * (tall + 12) + 12);
    }
}
