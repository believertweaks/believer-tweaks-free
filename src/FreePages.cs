// Pages that exist only in Believer Tweaks Free (Tweaks, Get Pro), and the download links both apps use to send people to the other one.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class MainForm {
    // The download pages of both apps come from the server (/api/version: free_url, pro_url); https only.
    void OpenAppDownload(string field, string what) {
        Bg(delegate {
            ApiResult r = Api.Call("GET", "/api/version?app=" + Edition.Id, null, false);
            string u = r.Ok ? Api.S(r.Json, field) : "";
            return u.StartsWith("https://") ? u : "!" + (r.Status == 0 ? "No connection to the server. Try again later." : what + " is not available for download yet. Watch our Discord server.");
        }, delegate(string u) {
            if (u.StartsWith("!")) { SetStatus(u.Substring(1)); return; }
            if (!OpenUrl(u)) SetStatus("Could not open the browser. Open this address yourself: " + u);
        });
    }
    // The full app is only for Plus and Premium: a one-time link (15 minutes) opens its download already signed in; the server
    // sends the installer when this account has a plan, and otherwise shows the plans. Not signed in: the page asks for Discord.
    void OpenProDownload() {
        if (Api.Access == null) { OpenAppDownload("pro_url", "Believer Tweaks Pro"); return; }
        Bg(delegate {
            ApiResult r = Api.Call("POST", "/api/billing/link", Body("kind", "download"), true);
            string u = r.Ok ? Api.S(r.Json, "url") : "";
            return u.StartsWith(Api.Base + "/download/pro?") ? u : "";
        }, delegate(string u) {
            if (u.Length == 0) { OpenAppDownload("pro_url", "Believer Tweaks Pro"); return; }
            if (OpenUrl(u)) SetStatus("The download opens in your browser. It starts when this Discord account has Plus or Premium.");
            else SetStatus("Could not open the browser. Open this address yourself: " + u);
        });
    }
    void OpenFreeDownload() { OpenAppDownload("free_url", "Believer Tweaks Free"); }

    void BuildFreeTweaks() {
        Panel p = NewPage("Tweaks", "Twelve safe Windows settings for Fortnite. All of them can be undone.");
        // Toolbar: how many are on, apply the recommended set (with a review list), revert everything.
        Banner b = p.Controls.OfType<Banner>().First(); b.Room(370); Label note; int top = MeterLine(p, 84, out freeBar, out lblApplied, out note) + 18; note.Text = "Your own values are saved before anything changes";
        Btn(b, "Revert everything", false, 742 - 180 - 10 - 160, 14, 160, delegate { RevertAll(); }).Height = 40;
        Btn(b, "Apply recommended", true, 742 - 180, 14, 180, delegate { OptimizeNow(); }).Height = 40;
        top = AddPresetCard(p, top) + 12; int y = AddTweakList(p, new List<Tweak>(Tweaks.All), top) + 20;
        RoundPanel lib = Card(24, y, 742, 76); p.Controls.Add(lib);
        IconBox li = new IconBox("library"); li.Tint = Tints.Page("library"); li.Location = new Point(18, 20); lib.Controls.Add(li);
        Lbl(lib, Catalog.Items.Count() + " more free settings are in the Tweak Library", Theme.Bold, Theme.Text, 68, 13, 480, 22);
        Lbl(lib, "Ads and suggestions, privacy, built-in apps and more: each on its own switch.", Theme.Small, Theme.Dim, 68, 38, 490, 34);
        Btn(lib, "Open library", false, 580, 19, 140, delegate { GoTo(Array.IndexOf(navKeys, "library")); });
        y += 88;
        RoundPanel more = Card(24, y, 742, 76); p.Controls.Add(more);
        IconBox mi = new IconBox("pro"); mi.Tint = Tints.Page("pro"); mi.Location = new Point(18, 20); more.Controls.Add(mi);
        Lbl(more, "More tweaks are in Believer Tweaks Pro", Theme.Bold, Theme.Text, 68, 13, 480, 22);
        Lbl(more, "Deep tweaks for drivers and the CPU, a latency test, a mouse test and Game Mode.", Theme.Small, Theme.Dim, 68, 38, 490, 34);
        Btn(more, "See Pro", false, 580, 19, 140, delegate { GoTo(Array.IndexOf(navKeys, "pro")); });
        y = LockedPages(p, y + 96);
        p.AutoScrollMinSize = new Size(0, y + 20);
    }
    Label lblApplied; MeterBar freeBar;

}
