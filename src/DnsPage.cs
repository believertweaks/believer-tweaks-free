// The page DNS, the same in every plan: asks well-known public DNS servers and the one of your router or provider for a few names,
// puts them in order of their answer time and switches to the one you choose. The switch is an ordinary setting of the app ("dnspick"):
// it is on the Undo page, in Revert everything and in the rescue file, and undo puts back the servers this PC had.
// Changed with netsh interface ipv4 / ipv6 set dnsservers (Microsoft Learn: netsh interface), which writes the value NameServer of the connection.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Windows.Forms;

class DnsProv {
    public string Key, Name, Note; public string[] V4, V6;
    public DnsProv(string key, string name, string note, string[] v4, string[] v6) { Key = key; Name = name; Note = note; V4 = v4; V6 = v6; }
    public bool Auto { get { return Key == "auto"; } }
}
class DnsCard { public string Id; public int Index; public bool V6; }

static class DnsPick {
    static string[] A(params string[] s) { return s; }
    // The addresses are the ones the makers publish for everybody.
    public static readonly DnsProv[] Public = {
        new DnsProv("cloudflare", "Cloudflare", "No filter", A("1.1.1.1", "1.0.0.1"), A("2606:4700:4700::1111", "2606:4700:4700::1001")),
        new DnsProv("google", "Google", "No filter", A("8.8.8.8", "8.8.4.4"), A("2001:4860:4860::8888", "2001:4860:4860::8844")),
        new DnsProv("quad9", "Quad9", "Blocks known harmful sites", A("9.9.9.9", "149.112.112.112"), A("2620:fe::fe", "2620:fe::9")),
        new DnsProv("nextdns", "NextDNS", "No filter without an account", A("45.90.28.0", "45.90.30.0"), A("2a07:a8c0::", "2a07:a8c1::")),
        new DnsProv("opendns", "OpenDNS", "Blocks known phishing sites", A("208.67.222.222", "208.67.220.220"), A("2620:119:35::35", "2620:119:53::53")),
        new DnsProv("adguard", "AdGuard", "Blocks ads and trackers, can break some pages", A("94.140.14.14", "94.140.15.15"), A("2a10:50c0::ad1:ff", "2a10:50c0::ad2:ff")),
        new DnsProv("controld", "Control D", "No filter", A("76.76.2.0", "76.76.10.0"), A("2606:1a40::", "2606:1a40:1::"))
    };
    public static DnsProv Automatic(string[] servers) { return new DnsProv("auto", "Automatic", "From your router or provider", servers, A()); }
    public static DnsProv Find(string key) { return key == "auto" ? Automatic(A()) : Public.FirstOrDefault(p => p.Key == key); }

    // ------------------------------------------------------------ measuring
    public static readonly string[] Names = { "epicgames.com", "www.fortnite.com", "store.epicgames.com", "discord.com", "www.youtube.com", "www.google.com" };
    public const double NotYet = -2, NoAnswer = -1; const int Wait = 1000;

    internal static byte[] Ask(int id, string name) {
        List<byte> b = new List<byte> { (byte)(id >> 8), (byte)id, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0 };
        foreach (string part in name.Split('.')) { b.Add((byte)part.Length); b.AddRange(Encoding.ASCII.GetBytes(part)); }
        b.AddRange(new byte[] { 0, 0, 1, 0, 1 }); return b.ToArray();  // an address (A), internet
    }
    // The answer to this very question, and a real one: "no such name" counts, "server failure" and "refused" don't.
    internal static bool Fits(byte[] a, int id) { return a != null && a.Length >= 12 && a[0] == (byte)(id >> 8) && a[1] == (byte)id && (a[2] & 0x80) != 0 && ((a[3] & 15) == 0 || (a[3] & 15) == 3); }

    static double One(string server, string name, int id) {
        try {
            IPAddress ip = IPAddress.Parse(server);
            using (UdpClient u = new UdpClient(ip.AddressFamily)) {
                u.Connect(ip, 53); byte[] q = Ask(id, name); Stopwatch sw = Stopwatch.StartNew(); u.Send(q, q.Length);
                while (true) {
                    int left = Wait - (int)sw.ElapsedMilliseconds; if (left <= 0) return NoAnswer;
                    u.Client.ReceiveTimeout = left; IPEndPoint from = null; byte[] a = u.Receive(ref from);
                    if (Fits(a, id)) return sw.Elapsed.TotalMilliseconds;
                    if (a.Length >= 2 && a[0] == q[0] && a[1] == q[1]) return NoAnswer;
                }
            }
        } catch (SocketException) { return NoAnswer; }
    }
    // The middle of the answers. A server that leaves more than a third of the questions open is not in the ranking.
    internal static double Middle(List<double> got, int asked) {
        List<double> ok = got.Where(d => d >= 0).OrderBy(d => d).ToList(); if (ok.Count == 0 || ok.Count * 3 < asked * 2) return NoAnswer;
        int n = ok.Count; return n % 2 == 1 ? ok[n / 2] : (ok[n / 2 - 1] + ok[n / 2]) / 2;
    }
    // Every server gets the same names, one server after the other in every round, so a short hiccup of the line hits all of them alike.
    public static double[] Measure(DnsProv[] all) {
        List<double>[] got = all.Select(p => new List<double>()).ToArray(); int[] silent = new int[all.Length]; Random rnd = new Random();
        for (int r = -1; r < Names.Length; r++)
            for (int i = 0; i < all.Length; i++) {
                if (silent[i] >= 2) continue;  // two in a row without an answer: not asked again
                double ms = One(all[i].V4[0], Names[Math.Max(0, r)], rnd.Next(1, 65535)); silent[i] = ms < 0 ? silent[i] + 1 : 0;
                if (r >= 0) got[i].Add(ms);  // the first round only wakes the line up
            }
        return got.Select(g => Middle(g, Names.Length)).ToArray();
    }
    // Fastest first, silent ones last.
    internal static int[] Order(double[] ms) { return Enumerable.Range(0, ms.Length).OrderBy(i => ms[i] >= 0 ? ms[i] : ms[i] == NotYet ? 1e8 : 1e9).ThenBy(i => i).ToArray(); }

    // ------------------------------------------------------------ this PC. The self-test puts its own pieces here, so it never touches Windows
    const string Root4 = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\", Root6 = @"SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters\Interfaces\", Val = "NameServer";
    internal static string Path(string id, bool six) { return (six ? Root6 : Root4) + id; }
    internal static Func<List<DnsCard>> Cards = RealCards;
    internal static Func<string, int> IndexOf = RealIndex;
    internal static Func<string, string, string> Read = delegate(string path, string name) { return Reg.Read("HKLM", path, name); };
    internal static Action<string> Save = delegate(string path) { Reg.Save("HKLM", path, Val); };
    internal static Action<string> PutBack = delegate(string path) { Reg.Restore("HKLM", path, Val); };
    internal static Func<string, int> Netsh = delegate(string args) { if (SignInTask.DevRun) throw new InvalidOperationException("Test runs never change the DNS servers."); return Fix.Quiet("netsh", args); };
    internal static Action Flush = delegate { Fix.Quiet("ipconfig", "/flushdns"); };
    internal static Func<string, string[]> Live = RealLive;

    static bool Real(NetworkInterface n) { return n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel && n.NetworkInterfaceType != NetworkInterfaceType.Ppp; }
    static int Idx(IPInterfaceProperties p) { try { IPv4InterfaceProperties v = p.GetIPv4Properties(); return v == null ? -1 : v.Index; } catch (NetworkInformationException) { return -1; } }
    // Connections that lead to the internet: up, and with a gateway. A VPN keeps its own servers.
    static List<DnsCard> RealCards() {
        List<DnsCard> r = new List<DnsCard>();
        foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces()) {
            if (n.OperationalStatus != OperationalStatus.Up || !Real(n)) continue; IPInterfaceProperties p = n.GetIPProperties();
            if (!p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any))) continue;
            int i = Idx(p); if (i < 0) continue; DnsCard c = new DnsCard(); c.Id = n.Id; c.Index = i;
            c.V6 = p.UnicastAddresses.Any(a => a.Address.AddressFamily == AddressFamily.InterNetworkV6 && (a.Address.GetAddressBytes()[0] & 0xE0) == 0x20);  // a public IPv6 address (2000::/3)
            r.Add(c);
        }
        return r;
    }
    static int RealIndex(string id) { NetworkInterface n = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase)); return n == null ? -1 : Idx(n.GetIPProperties()); }
    static string[] RealLive(string id) {
        NetworkInterface n = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(x => string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase));
        return n == null ? A() : n.GetIPProperties().DnsAddresses.Where(a => a.AddressFamily == AddressFamily.InterNetwork).Select(a => a.ToString()).ToArray();
    }
    // A list of servers as Windows writes it: with commas or spaces between them. Only real addresses are kept.
    internal static string[] Split(string s) { IPAddress ip; return (s ?? "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries).Where(x => IPAddress.TryParse(x, out ip)).ToArray(); }
    static bool Same(string[] a, string[] b) { return a.Length == b.Length && a.Zip(b, (x, y) => IPAddress.Parse(x).Equals(IPAddress.Parse(y))).All(x => x); }

    // servers == nothing: automatic, from the router.
    internal static List<string> Commands(int index, bool six, string[] servers) {
        string net = "interface " + (six ? "ipv6" : "ipv4"), n = index.ToString(CultureInfo.InvariantCulture); List<string> r = new List<string>();
        if (servers.Length == 0) { r.Add(net + " set dnsservers name=" + n + " source=dhcp"); return r; }
        r.Add(net + " set dnsservers name=" + n + " source=static address=" + servers[0] + " register=primary validate=no");
        for (int i = 1; i < servers.Length; i++) r.Add(net + " add dnsservers name=" + n + " address=" + servers[i] + " index=" + (i + 1) + " validate=no");
        return r;
    }
    static bool Put(int index, bool six, string[] servers) { foreach (string c in Commands(index, six, servers)) if (Netsh(c) != 0) return false; return true; }

    static List<KeyValuePair<string, bool>> Saved() {  // the connections whose servers were saved, true = IPv6
        List<KeyValuePair<string, bool>> r = new List<KeyValuePair<string, bool>>();
        foreach (string k in Store.Load(Store.BackupFile).Keys) {
            string[] p = k.Split('|'); if (p.Length != 3 || p[0] != "HKLM" || p[2] != Val) continue;
            if (p[1].StartsWith(Root4)) r.Add(new KeyValuePair<string, bool>(p[1].Substring(Root4.Length), false)); else if (p[1].StartsWith(Root6)) r.Add(new KeyValuePair<string, bool>(p[1].Substring(Root6.Length), true));
        }
        return r;
    }
    static string[] SavedServers(string path) {
        string v; if (!Store.Load(Store.BackupFile).TryGetValue("HKLM|" + path + "|" + Val, out v)) return A(); UndoSeals.Need("HKLM|" + path + "|" + Val, v);
        string[] p = v.Split('\t'); return p[0] == "1" && p.Length > 2 ? Split(Encoding.UTF8.GetString(Convert.FromBase64String(p[2]))) : A();
    }

    class Step { public DnsCard Card; public bool Six, New; public string[] Before; }
    public static void On() {
        DnsProv p = Find(Settings.Get("dns_pick", "")); if (p == null) throw new Exception("Choose a DNS server on the page DNS first.");
        List<DnsCard> cards = Cards(); if (cards.Count == 0) throw new Exception("No connected network adapter was found.");
        Tweak old = Tweaks.Get("dns"); if (old != null && old.IsOn()) old.Disable();  // the setting of earlier versions: its original goes back first
        List<Step> done = new List<Step>();
        try {
            foreach (DnsCard c in cards) foreach (bool six in new[] { false, true }) {
                string path = Path(c.Id, six); bool kept = Saved().Any(k => k.Value == six && string.Equals(k.Key, c.Id, StringComparison.OrdinalIgnoreCase));
                if (six && !c.V6 && !kept) continue;
                Step s = new Step(); s.Card = c; s.Six = six; s.New = !kept; s.Before = Split(Read(path, Val)); Save(path); done.Add(s);
                string[] want = six ? p.V6 : p.Auto ? A() : p.V4;
                if (!Put(c.Index, six, want) || !Same(Split(Read(path, Val)), want)) throw new Exception("Windows did not take the new DNS server.");
                if (!six && !p.Auto && !Took(c.Id, want[0])) throw new Exception("Windows keeps using another DNS server. One is probably set for this network in Windows Settings, Network and internet.");
            }
        } catch (Exception e) {
            string left = null;
            foreach (Step s in Enumerable.Reverse(done)) { try { if (!Put(s.Card.Index, s.Six, s.Before)) left = "?"; if (s.New) PutBack(Path(s.Card.Id, s.Six)); } catch (Exception x) { left = x.Message; } }
            throw new Exception(e.Message + (left == null ? " Your DNS servers are as before." : " Check the DNS servers of your connection in Windows Settings."));
        }
        try { Flush(); } catch { }  // only old answers in the memory
    }
    static bool Took(string id, string first) {
        for (int i = 0; i < 12; i++) { string[] l = Live(id); if (l.Length > 0 && l[0] == first) return true; System.Threading.Thread.Sleep(250); }
        return false;
    }
    public static void Off() {
        List<KeyValuePair<string, bool>> all = Saved(); if (all.Count == 0) throw new Exception("The saved DNS servers are missing. Set DNS to automatic in Windows Settings, Network and internet.");
        foreach (KeyValuePair<string, bool> k in all) {
            string path = Path(k.Key, k.Value); int i = IndexOf(k.Key);
            // A failed live change must not consume the backup. A second undo retries the remaining adapters.
            if (i >= 0) {
                string[] want = SavedServers(path);
                if (!Put(i, k.Value, want) || !Same(Split(Read(path, Val)), want))
                    throw new Exception("Windows did not restore the DNS servers. The remaining backups are saved. Try again.");
            }
            PutBack(path);
        }
        try { Flush(); } catch { }
    }
    static bool Holds() {
        DnsProv p = Find(Settings.Get("dns_pick", "")); if (p == null) return false;
        var saved = Saved();
        return saved.Count > 0 && saved.All(k => Same(Split(Read(Path(k.Key, k.Value), Val)), p.Auto ? A() : k.Value ? p.V6 : p.V4));
    }
    static string Why() { return IPGlobalProperties.GetIPGlobalProperties().DomainName.Length > 0 && InDomain() ? "This PC belongs to a company or school network, which needs its own DNS server" : null; }
    static bool InDomain() { return !string.IsNullOrEmpty(Reg.Read("HKLM", @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters", "Domain")); }

    public static readonly Tweak Switch = new Tweak("dnspick", "net", "DNS server", "Windows asks the DNS server you chose on the page DNS. It does not change your ping in a match.", false, false)
        .With(On, Off).Watch(Holds).Needs(Why).Does("netsh: sets the DNS servers of the connected network adapters, for IPv4 and, if this PC has it, IPv6, and clears the DNS cache. The servers you had (or automatic) are saved and put back.");

    // What Windows uses now: the first server of the first connection, and what the router gave it.
    public static void Now(out string first, out string[] router) {
        first = null; router = A(); List<DnsCard> c = Cards(); if (c.Count == 0) return;
        first = Live(c[0].Id).FirstOrDefault(); router = Split(Read(Path(c[0].Id, false), "DhcpNameServer"));
    }

    // ------------------------------------------------------------ self-test: a made-up PC, nothing of Windows
    internal static void Test(Action<string, bool, string> check) {
        byte[] q = Ask(0x1234, "epicgames.com"); check("dns: the question has the right form", q.Length == 12 + 15 + 4 && q[0] == 0x12 && q[1] == 0x34 && q[12] == 9 && q[22] == 3 && q[26] == 0 && q[28] == 1, null);
        byte[] a = (byte[])q.Clone(); a[2] = 0x81; a[3] = 0x80; byte[] bad = (byte[])a.Clone(); bad[3] = 0x82;
        check("dns: only a real answer to the own question counts", Fits(a, 0x1234) && !Fits(a, 0x1235) && !Fits(q, 0x1234) && !Fits(bad, 0x1234) && !Fits(new byte[3], 0x1234), null);
        check("dns: middle of the answers, and silent servers", Middle(new List<double> { 30, 10, 20, -1 }, 4) == 20 && Middle(new List<double> { 10, 20 }, 2) == 15 && Middle(new List<double> { 10, -1, -1 }, 3) == NoAnswer && Middle(new List<double>(), 6) == NoAnswer, null);
        check("dns: fastest first, silent ones last", string.Join(",", Order(new[] { 30, NoAnswer, 12, NotYet, 12.0 })) == "2,4,0,3,1", null);
        IPAddress ip; check("dns: every server has two valid addresses of both kinds", Public.All(p => p.V4.Length == 2 && p.V6.Length == 2 && p.V4.All(x => IPAddress.TryParse(x, out ip) && ip.AddressFamily == AddressFamily.InterNetwork) && p.V6.All(x => IPAddress.TryParse(x, out ip) && ip.AddressFamily == AddressFamily.InterNetworkV6)) && Public.SelectMany(p => p.V4.Concat(p.V6)).Distinct().Count() == 4 * Public.Length, null);
        check("dns: commands for Windows", Commands(7, false, A("1.1.1.1", "1.0.0.1")).SequenceEqual(new[] { "interface ipv4 set dnsservers name=7 source=static address=1.1.1.1 register=primary validate=no", "interface ipv4 add dnsservers name=7 address=1.0.0.1 index=2 validate=no" }) && Commands(7, true, A()).Single() == "interface ipv6 set dnsservers name=7 source=dhcp", null);
        check("dns: only addresses are read from the registry", Split("192.168.1.1 8.8.8.8,x & y").SequenceEqual(A("192.168.1.1", "8.8.8.8")) && Split(null).Length == 0, null);

        var o1 = Cards; var o2 = IndexOf; var o3 = Read; var o4 = Save; var o5 = PutBack; var o6 = Netsh; var o7 = Flush; var o8 = Live; string pick = Settings.Get("dns_pick", "");
        Dictionary<string, string> reg = new Dictionary<string, string>(); string p4 = Path("{A}", false), p6 = Path("{A}", true); reg[p4] = "10.0.0.5,10.0.0.6"; reg[p6] = ""; int fail = -1, calls = 0;
        try {
            Cards = delegate { return new List<DnsCard> { new DnsCard { Id = "{A}", Index = 7, V6 = true } }; }; IndexOf = delegate { return 7; };
            Read = delegate(string p, string n) { string v; return reg.TryGetValue(p, out v) ? v : null; }; Flush = delegate { };
            Save = delegate(string p) { var m = Store.Load(Store.BackupFile); string k = "HKLM|" + p + "|" + Val; if (m.ContainsKey(k)) return; m[k] = "1\tString\t" + Convert.ToBase64String(Encoding.UTF8.GetBytes(reg[p])); UndoSeals.Seal(k, m[k]); Store.Save(Store.BackupFile, m); };
            PutBack = delegate(string p) { string[] s = SavedServers(p); var m = Store.Load(Store.BackupFile); m.Remove("HKLM|" + p + "|" + Val); Store.Save(Store.BackupFile, m); reg[p] = string.Join(",", s); };
            Live = delegate { return Split(reg[p4]); };
            Netsh = delegate(string c) {
                if (calls++ == fail) return 1; string p = c.Contains("ipv6") ? p6 : p4; int at = c.IndexOf(" address="); string ad = at < 0 ? "" : c.Substring(at + 9).Split(' ')[0];
                reg[p] = c.Contains(" add ") ? reg[p] + "," + ad : ad; return 0;
            };
            Settings.Set("dns_pick", "cloudflare"); On(); bool one = reg[p4] == "1.1.1.1,1.0.0.1" && reg[p6] == "2606:4700:4700::1111,2606:4700:4700::1001" && Holds();
            Settings.Set("dns_pick", "google"); bool gone = !Holds(); On(); bool two = reg[p4] == "8.8.8.8,8.8.4.4" && Holds();
            string six = reg[p6]; reg[p6] = "";
            check("dns: a change to IPv6 alone is detected", !Holds(), null);
            reg[p6] = six;
            Settings.Set("dns_pick", "quad9"); calls = 0; fail = 2; string said = null; try { On(); } catch (Exception e) { said = e.Message; } fail = -1;
            check("dns: a failed change leaves the servers as they were", said != null && said.EndsWith("as before.") && reg[p4] == "8.8.8.8,8.8.4.4" && Saved().Count == 2, said);
            Settings.Set("dns_pick", "auto"); On(); bool auto = reg[p4] == "" && reg[p6] == "" && Holds();
            calls = 0; fail = 0; bool refused = false;
            try { Off(); } catch (Exception e) { refused = e.Message.Contains("did not restore"); } finally { fail = -1; }
            check("dns: Windows refusing undo leaves backups for another try", refused && Saved().Count == 2, null);
            Off();
            check("dns: no backup cannot confirm an active choice", !Holds(), null);
            check("dns: choose, change and undo put back the first servers", one && gone && two && auto && reg[p4] == "10.0.0.5,10.0.0.6" && reg[p6] == "" && Saved().Count == 0, reg[p4]);
            Settings.Set("dns_pick", "google"); calls = 0; fail = 0; try { On(); } catch { } fail = -1;
            check("dns: a failed first change leaves nothing behind", reg[p4] == "10.0.0.5,10.0.0.6" && Saved().Count == 0, null);
        } finally { Cards = o1; IndexOf = o2; Read = o3; Save = o4; PutBack = o5; Netsh = o6; Flush = o7; Live = o8; Settings.Set("dns_pick", pick); }
        bool stopped = false; try { Netsh("interface show interface"); } catch (InvalidOperationException) { stopped = true; }
        check("dns: test runs can't change this PC, and the switch can be undone everywhere", stopped && Tweaks.Everything.Contains(Switch) && Tweaks.Get("dnspick") == Switch, null);
    }
}

// One server: place, name with its addresses, answer time and the button.
class DnsLine : Control {
    public const int H = 68; public DnsProv P; public int Rank; public double Ms = DnsPick.NotYet; public bool Best, InUse, Busy, Last; public readonly Button Pick;
    public DnsLine(Action<DnsProv> choose) {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); SetStyle(ControlStyles.Selectable, false);
        Height = H; Pick = MainForm.MkBtn("Choose", false); Pick.Click += delegate { choose(P); }; Controls.Add(Pick); Place();
    }
    protected override void OnResize(EventArgs e) { base.OnResize(e); Place(); }
    void Place() { if (Pick != null) Pick.SetBounds(Width - 96, (H - 38) / 2, 96, 38); }
    public void Set() { Pick.Visible = !InUse; Pick.AccessibleName = P == null ? "" : "Choose " + P.Name; AccessibleName = P == null ? "" : P.Name + ", " + Time(); Invalidate(); }
    string Time() { return Busy ? "Testing" : Ms >= 0 ? (Ms < 1 ? "under 1 ms" : Math.Round(Ms).ToString("0", CultureInfo.InvariantCulture) + " ms") : Ms == DnsPick.NoAnswer ? "No answer" : "Not tested"; }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent == null ? Theme.Card : Parent.BackColor); if (P == null) return;
        const TextFormatFlags tf = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        Rectangle sq = new Rectangle(0, (H - 38) / 2, 38, 38);
        using (GraphicsPath gp = G.RR(sq, 10)) using (Pen p = new Pen(Anim.Mix(Theme.Border, Theme.Text, 0.12f))) g.DrawPath(p, gp);
        TextRenderer.DrawText(g, Rank.ToString(CultureInfo.InvariantCulture), Theme.Bold, sq, Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        int x = 56, time = Math.Max(400, (int)(Width * 0.57)); int nw = TextRenderer.MeasureText(g, P.Name, Theme.Bold, Size.Empty, TextFormatFlags.NoPadding).Width;
        TextRenderer.DrawText(g, P.Name, Theme.Bold, new Rectangle(x, 13, nw + 4, 22), Theme.Text, tf); int ax = x + nw + 12, end = time - 14;
        if (Best) {
            const string w = "Fastest"; int cw = TextRenderer.MeasureText(g, w, Theme.Small, Size.Empty, TextFormatFlags.NoPadding).Width + 34; int aw = TextRenderer.MeasureText(g, string.Join(" / ", P.V4.Take(2).ToArray()), Theme.Small, Size.Empty, TextFormatFlags.NoPadding).Width; Rectangle c = new Rectangle(Math.Min(ax + aw + 14, end - cw), 12, cw, 24); end = c.X - 6;
            using (GraphicsPath gp = G.RR(c, 7)) using (SolidBrush b = new SolidBrush(Anim.Mix(Parent.BackColor, Theme.Accent, 0.14f))) g.FillPath(b, gp);
            using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillPolygon(b, new[] { new PointF(c.X + 16, c.Y + 5), new PointF(c.X + 9.5f, c.Y + 13.2f), new PointF(c.X + 13.6f, c.Y + 13.2f), new PointF(c.X + 12.2f, c.Y + 19), new PointF(c.X + 18.6f, c.Y + 10.8f), new PointF(c.X + 14.6f, c.Y + 10.8f) });
            TextRenderer.DrawText(g, w, Theme.Small, new Rectangle(c.X + 24, c.Y, cw - 26, 24), Theme.Accent, tf);
        }
        TextRenderer.DrawText(g, string.Join(" / ", P.V4.Take(2).ToArray()), Theme.Small, new Rectangle(ax, 13, Math.Max(0, end - ax), 22), Theme.Dim, tf);
        TextRenderer.DrawText(g, P.Note, Theme.Small, new Rectangle(x, 36, Math.Max(0, time - 14 - x), 20), Theme.Dim, tf);
        const string lab = "Response time"; int lw = TextRenderer.MeasureText(g, lab, Theme.Small, Size.Empty, TextFormatFlags.NoPadding).Width; Rectangle lr = new Rectangle(time, 0, lw + 4, H); TextRenderer.DrawText(g, lab, Theme.Small, lr, Theme.Dim, tf);
        int dx = lr.Right + 10; using (Pen p = new Pen(Theme.Border)) g.DrawLine(p, dx, H / 2 - 9, dx, H / 2 + 9);
        Color t = Busy || Ms == DnsPick.NotYet ? Theme.Dim : Ms < 0 ? Theme.Bad : Ms < 50 ? Theme.Good : Ms < 120 ? Theme.Warn : Theme.Bad; using (SolidBrush b = new SolidBrush(t)) g.FillEllipse(b, dx + 12, H / 2f - 4, 8, 8);
        TextRenderer.DrawText(g, Time(), Ms >= 0 && !Busy ? Theme.Bold : Theme.Small, new Rectangle(dx + 28, 0, Math.Max(0, Width - 104 - dx - 28), H), Ms >= 0 && !Busy ? Theme.Text : Theme.Dim, tf);
        if (InUse) TextRenderer.DrawText(g, "In use", Theme.Bold, new Rectangle(Width - 96, 0, 96, H), Theme.Good, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        if (!Last) using (Pen p = new Pen(Theme.Border)) g.DrawLine(p, 0, H - 1, Width, H - 1);
    }
}

partial class MainForm {
    PageView dnsPage; RoundPanel dnsTop, dnsRest; Label dnsWhen, dnsSay; Button dnsBack; readonly List<DnsLine> dnsLines = new List<DnsLine>();
    DnsProv[] dnsAll = DnsPick.Public; double[] dnsMs; string dnsFirst; DateTime dnsAt = DateTime.MinValue; bool dnsBusy; Timer dnsClock;

    void BuildDns() {
        Panel p = NewPage("DNS", "Finds the DNS server that answers fastest on your connection."); dnsPage = (PageView)p;
        RoundPanel h = Card(24, 92, 742, 68); p.Controls.Add(h);
        int tw = TextRenderer.MeasureText("Rank DNS servers", Theme.Head).Width; Fluid.Set(Lbl(h, "Rank DNS servers", Theme.Head, Theme.Text, 20, 22, tw + 4, 24), "L");
        HelpDot q = new HelpDot(); q.Location = new Point(26 + tw, 24); q.AccessibleName = "What is a DNS server?"; h.Controls.Add(q); Fluid.Set(q, "L"); q.Click += delegate { Msg.Show(this, DnsHelp, "Rank DNS servers", MessageBoxButtons.OK, MessageBoxIcon.Information); };
        Panel line = new Panel(); line.BackColor = Theme.Border; line.SetBounds(60 + tw, 24, 1, 20); h.Controls.Add(line); Fluid.Set(line, "L");
        dnsWhen = Lbl(h, "", Theme.Small, Theme.Dim, 72 + tw, 25, 200, 18); Fluid.Set(dnsWhen, "L");
        dnsBack = Btn(h, "Put back my DNS", false, 742 - 16 - 170, 14, 170, delegate { DnsUndo(); }); dnsBack.Height = 40; Fluid.Set(dnsBack, "R"); navTip.SetToolTip(dnsBack, "Goes back to the DNS servers this PC had before");
        IconBtn again = new IconBtn("refresh"); again.SetBounds(dnsBack.Left - 10 - 44, 14, 44, 40); again.AccessibleName = "Test again"; again.Click += delegate { DnsTest(); }; h.Controls.Add(again); Fluid.Set(again, "R"); navTip.SetToolTip(again, "Test again");
        dnsTop = Card(24, 172, 742, DnsLine.H + 12); dnsRest = Card(24, dnsTop.Bottom + 12, 742, 100); p.Controls.Add(dnsTop); p.Controls.Add(dnsRest);
        dnsSay = Lbl(p, "", Theme.Small, Theme.Dim, 28, 0, 734, 36); Fluid.Set(dnsSay, "W");
        dnsClock = new Timer(); dnsClock.Interval = 15000; dnsClock.Tick += delegate { if (dnsPage.Visible) DnsAgo(); }; dnsClock.Start();
        DnsFill(DnsPick.Public);
    }
    const string DnsHelp = "A DNS server turns a name such as epicgames.com into an address. Windows asks it whenever a program opens a new connection.\r\n\r\nEach server is asked for the same six names. The time shown is the middle of its answers from this PC, right now.\r\n\r\n"
        + "A faster server can shorten the wait when the launcher, a store or a website opens. It does not change your ping or FPS in a match.\r\n\r\nKeep Automatic if you use a VPN of your work or school, a parental filter, or names of your own home network.";

    // The rows for these servers. Their number changes only when the router has a server of its own or not.
    void DnsFill(DnsProv[] all) {
        dnsAll = all; dnsMs = all.Select(x => DnsPick.NotYet).ToArray();
        Design(dnsPage, delegate {
            while (dnsLines.Count > all.Length) { DnsLine x = dnsLines[dnsLines.Count - 1]; dnsLines.Remove(x); dnsRest.Controls.Remove(x); x.Dispose(); }
            while (dnsLines.Count < all.Length) {
                int i = dnsLines.Count; DnsLine l = new DnsLine(DnsChoose); l.SetBounds(18, i == 0 ? 6 : 6 + (i - 1) * DnsLine.H, 706, DnsLine.H); (i == 0 ? dnsTop : dnsRest).Controls.Add(l); Fluid.Set(l, "W"); dnsLines.Add(l);
            }
            dnsRest.Height = 12 + (all.Length - 1) * DnsLine.H; dnsSay.Top = dnsRest.Bottom + 12; dnsPage.AutoScrollMinSize = new Size(0, dnsSay.Bottom + 12);
        });
        DnsShow();
    }
    DnsProv DnsUsed() {
        if (DnsPick.Switch.IsOn()) {
            DnsProv selected = dnsAll.FirstOrDefault(p => p.Key == Settings.Get("dns_pick", ""));
            if (selected != null && selected.V4.Contains(dnsFirst)) return selected;
        }
        return dnsFirst == null ? null : dnsAll.FirstOrDefault(p => p.V4.Contains(dnsFirst));
    }
    void DnsShow() {
        int[] order = DnsPick.Order(dnsMs); DnsProv used = DnsUsed(); bool on = DnsPick.Switch.IsOn();
        for (int k = 0; k < order.Length; k++) {
            DnsLine l = dnsLines[k]; l.P = dnsAll[order[k]]; l.Rank = k + 1; l.Ms = dnsMs[order[k]]; l.Best = k == 0 && l.Ms >= 0 && !dnsBusy; l.Busy = dnsBusy; l.InUse = l.P == used; l.Last = k == 0 || k == order.Length - 1; l.Pick.Enabled = !profBusy && !dnsBusy && l.Ms != DnsPick.NoAnswer; l.Set();
        }
        dnsBack.Enabled = on && !profBusy && !dnsBusy; DnsAgo();
        dnsSay.Text = (used != null ? "In use now: " + used.Name + ". " : dnsFirst != null ? "In use now: " + dnsFirst + ". " : "") + (!dnsBusy && dnsAt != DateTime.MinValue && dnsMs.All(m => m < 0) ? "No server answered. Check your internet connection, then test again." : "The launcher, stores and websites can open a little faster. Your ping in a match stays the same.");
    }
    void DnsAgo() {
        int m = (int)(DateTime.Now - dnsAt).TotalMinutes;
        dnsWhen.Text = dnsBusy ? "Testing..." : dnsAt == DateTime.MinValue ? "Not tested yet" : m < 1 ? "Updated just now" : m < 60 ? "Updated " + m + (m == 1 ? " minute ago" : " minutes ago") : "Updated " + m / 60 + (m / 60 == 1 ? " hour ago" : " hours ago");
    }
    void DnsOpen() {
        if (SignInTask.DevRun && Environment.GetEnvironmentVariable("BT_DNS_REAL") != "1") { if (dnsAt == DateTime.MinValue) DnsSample(); return; }  // BT_DNS_REAL=1: a real measurement, nothing is changed
        if (dnsAt == DateTime.MinValue || (DateTime.Now - dnsAt).TotalMinutes > 30) DnsTest(); else DnsShow();
    }
    void DnsSample() { DnsFill(DnsPick.Public.Concat(new[] { DnsPick.Automatic(new[] { "192.168.1.1" }) }).ToArray()); dnsMs = new double[] { 14, 17, 26, 21, 29, 38, DnsPick.NoAnswer, 19 }; dnsFirst = "192.168.1.1"; dnsAt = DateTime.Now; DnsShow(); }

    void DnsTest() {
        if (dnsBusy || profBusy) return; dnsBusy = true; DnsShow(); string first = null; DnsProv[] all = null; double[] ms = null;
        Bg(delegate {
            string[] router; DnsPick.Now(out first, out router);
            // A router that hands out one of the public servers would only be the same server twice.
            all = router.Length == 0 || DnsPick.Public.Any(p => p.V4.Contains(router[0])) ? DnsPick.Public : DnsPick.Public.Concat(new[] { DnsPick.Automatic(router) }).ToArray();
            ms = DnsPick.Measure(all); return "";
        }, delegate(string r) {
            dnsBusy = false; if (ms == null) { DnsShow(); SetStatus("Error: the DNS test failed. " + r); return; }
            dnsFirst = first; dnsAt = DateTime.Now; if (!ReferenceEquals(all, dnsAll)) DnsFill(all); dnsMs = ms; DnsShow();
        });
    }
    void DnsChoose(DnsProv p) {
        if (profBusy || dnsBusy || p == null) return;
        if (!License.Has(Edition.IsFree ? "tweaks_basic" : "apply_tweaks")) { NeedPro("Another DNS server"); return; }
        if (Settings.ReadOnly) { SetStatus("Read-only mode is on: turn it off in Settings to change the system."); return; }
        string note; if (!ConfirmOnUI(out note)) return;
        string was = Settings.Get("dns_pick", ""); Settings.Set("dns_pick", p.Key);
        DnsWork("Switching to " + p.Name + "...", delegate { DnsPick.Switch.Enable(); }, p.Auto ? "DNS is automatic now." : "DNS is " + p.Name + " now.", delegate { Settings.Set("dns_pick", was); }, note);
    }
    void DnsUndo() { if (!profBusy && !dnsBusy && DnsPick.Switch.IsOn()) DnsWork("Putting your DNS servers back...", DnsPick.Switch.Disable, "DNS is back as it was.", null, null); }
    void DnsWork(string doing, Action work, string done, Action failed, string note) {
        profBusy = true; SetStatus(doing); DnsShow(); string first = dnsFirst;
        Bg(delegate {
            string err = ""; try { work(); } catch (Exception e) { err = e.Message; }
            try { string[] r; DnsPick.Now(out first, out r); } catch { }
            return err;
        }, delegate(string err) {
            profBusy = false; if (err.Length > 0 && failed != null) failed(); dnsFirst = first; RefreshToggles(); DnsShow(); SetStatus(err.Length > 0 ? "Error: " + err : done); if (note != null) ShowRestoreNote(note);
        });
    }
}
