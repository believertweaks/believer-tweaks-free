// Account, license and offline-permit logic. The server is the only authority: the client only trusts a permit signed with the server's private key.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

class ApiResult {
    public int Status; public Dictionary<string, object> Json = new Dictionary<string, object>();
    public bool Ok { get { return Status >= 200 && Status < 300; } }
    public string Error { get { return Json.ContainsKey("error") ? Convert.ToString(Json["error"]) : (Status == 0 ? "offline" : (Ok ? null : "http_" + Status)); } }
}

static class Api {
    static JavaScriptSerializer J = new JavaScriptSerializer();
    public static string Access, Refresh;
    static readonly object RefreshLock = new object();
    public static string Base {
        get {
            return ServerConfig.Url.TrimEnd('/');
        }
    }
    public static bool Configured {
        get {
            Uri uri;
            return Uri.TryCreate(Base, UriKind.Absolute, out uri) && uri.UserInfo.Length == 0
                && (uri.Scheme == "https" || (uri.Scheme == "http" && uri.IsLoopback))
                && License.PublicKeyXml.Length > 20;
        }
    }

    public static string S(Dictionary<string, object> d, string k) { object v; return d != null && d.TryGetValue(k, out v) && v != null ? Convert.ToString(v) : ""; }
    public static long L(Dictionary<string, object> d, string k) { long n; return long.TryParse(S(d, k), out n) ? n : 0; }

    public static ApiResult Call(string method, string path, object body, bool auth) {
        string previous = Refresh;
        ApiResult r = Send(method, path, body, auth);
        if (!auth || r.Status != 401 || previous == null) return r;
        lock (RefreshLock) {
            if (Refresh == null) return r;
            if (Refresh == previous) {
                ApiResult rr = Send("POST", "/api/refresh", new Dictionary<string, object> { { "refresh", previous } }, false);
                if (Refresh != previous) return r;
                if (!rr.Ok) {
                    if (rr.Status == 401) { Access = null; Refresh = null; Vault.Clear(); }
                    return r;
                }
                Access = S(rr.Json, "access");
                Refresh = S(rr.Json, "refresh");
                Vault.SaveSession();
            }
        }
        return Send(method, path, body, auth);
    }

    static ApiResult Send(string method, string path, object body, bool auth) {
        ApiResult res = new ApiResult();
        try {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
            HttpWebRequest rq = (HttpWebRequest)WebRequest.Create(Base + path);
            rq.AllowAutoRedirect = false;
            rq.Method = method; rq.Timeout = 15000; rq.ReadWriteTimeout = 15000; rq.UserAgent = "BelieverTweaks/" + AppInfo.Version; rq.ContentType = "application/json";
            if (auth && Access != null) rq.Headers["Authorization"] = "Bearer " + Access;
            if (body != null) {
                byte[] data = Encoding.UTF8.GetBytes(J.Serialize(body));
                rq.ContentLength = data.Length;
                using (Stream s = rq.GetRequestStream()) s.Write(data, 0, data.Length);
            }
            using (HttpWebResponse resp = (HttpWebResponse)rq.GetResponse()) { res.Status = (int)resp.StatusCode; ReadBody(resp, res); }
        } catch (WebException we) {
            HttpWebResponse er = we.Response as HttpWebResponse;
            if (er != null) using (er) {
                res.Status = (int)er.StatusCode;
                try { ReadBody(er, res); } catch (IOException) { }
            }
        } catch (Exception) { res.Status = 0; }
        return res;
    }

    static void ReadBody(HttpWebResponse resp, ApiResult res) {
        using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) {
            StringBuilder text = new StringBuilder();
            char[] buffer = new char[8192];
            int count;
            while ((count = sr.Read(buffer, 0, buffer.Length)) > 0) {
                if (text.Length + count > J.MaxJsonLength) throw new IOException("API response too large.");
                text.Append(buffer, 0, count);
            }
            try {
                var data = J.DeserializeObject(text.ToString()) as Dictionary<string, object>;
                if (data != null) { res.Json = data; return; }
            } catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            if (res.Ok) res.Status = 0;
        }
    }

    // Human-readable explanation of an error: what happened and what to do.
    public static string Explain(ApiResult r) {
        switch (r.Error) {
            case "offline": return "No connection to the server. Check your internet and try again. Your tweaks can still be reverted offline.";
            case "invalid_credentials": return "Wrong e-mail or password.";
            case "expired": return "The sign-in took too long. Start it again.";
            case "denied": return "Sign-in was cancelled in the browser. You can try again.";
            case "discord_error": return "Discord did not confirm the sign-in. Try again in a minute.";
            case "discord_not_configured": return "Sign-in with Discord is not set up on the server yet.";
            case "invalid_nickname": return "Use 2-24 letters, digits, spaces, dots, dashes or underscores.";
            case "confirm_required": return "Type DELETE to confirm.";
            case "email_not_verified": return "Confirm your e-mail first: paste the code from the message we sent you and press Confirm.";
            case "too_many_attempts": return "Too many wrong attempts. Try again in " + Math.Max(1, Convert.ToInt32(L(r.Json, "retry_after") / 60)) + " min or reset your password.";
            case "rate_limited": return "Too many requests. Please wait a few minutes.";
            case "blocked": return "This account is blocked" + (S(r.Json, "reason").Length > 0 ? ": " + S(r.Json, "reason") : "") + ". Contact support.";
            case "device_limit": return "Your plan covers " + S(r.Json, "limit") + (S(r.Json, "limit") == "1" ? " PC" : " PCs") + " and every place is taken. Sign in to the Believer Tweaks app on this PC: it can move a place here.";
            case "device_not_active": return "This PC was signed out of your account. Sign out and sign in again.";
            case "weak_password": return "Use at least 10 characters with some variety.";
            case "invalid_email": return "That e-mail address does not look right.";
            case "invalid_token": return "The code is wrong or expired. Request a new one.";
            case "invalid_code": return "This promo code is not valid.";
            case "already_used": return "You have already used this code.";
            case "not_on_sale": return "Plus and Premium are not on sale right now. Watch our Discord server for the launch.";
            case "no_subscription": return "This account has no subscription. If you paid with another account, sign in with that one.";
            default: return "Server error (" + r.Error + "). Try again later.";
        }
    }
}

// The refresh token is stored encrypted for the current Windows user (DPAPI); passwords are never stored.
static class Vault {
    static string FilePath { get { return Path.Combine(Store.Dir, "session.dat"); } }
    static readonly byte[] Ent = Encoding.UTF8.GetBytes("BelieverTweaks.session.v1");
    public static void SaveSession() {
        try {
            if (Api.Refresh == null) { Clear(); return; }
            Directory.CreateDirectory(Store.Dir);
            File.WriteAllBytes(FilePath, ProtectedData.Protect(Encoding.UTF8.GetBytes(Api.Refresh), Ent, DataProtectionScope.CurrentUser));
        } catch { }
    }
    public static string LoadRefresh() {
        try { return File.Exists(FilePath) ? Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(FilePath), Ent, DataProtectionScope.CurrentUser)) : null; }
        catch { return null; }
    }
    public static void Clear() { try { File.Delete(FilePath); } catch { } }
}

// Pseudonymous installation id: SHA-256 of a random GUID created on first start. No hardware serials are collected.
static class Device {
    public static string Id {
        get {
            string g = Settings.Get("install", "");
            if (g.Length == 0) { g = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"); Settings.Set("install", g); }
            return Sha256(g);
        }
    }
    public static string Sha256(string s) {
        using (SHA256 h = SHA256.Create()) {
            StringBuilder sb = new StringBuilder();
            foreach (byte b in h.ComputeHash(Encoding.UTF8.GetBytes(s))) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}

static class License {
    // Set in ServerConfig.cs. While it is empty (or no server URL is set) the app runs in developer mode and every feature is unlocked.
    public const string PublicKeyXml = ServerConfig.PublicKeyXml;

    public static string Plan = "free", Email = "", Status = "", Nickname = "", DiscordName = "";
    public static bool Member = true, RateOpen;  // RateOpen: the server takes stars from this account now
    public static List<string> Features = new List<string>();
    public static long ProUntil, PermitExp, PermitIat;
    static readonly string[] Free = { "diagnostics", "proof_lab_basic", "revert" };
    static readonly string[] Basic = { "tweaks_basic" };  // the free plan (Discord members): valid while the signed permit is
    static JavaScriptSerializer J = new JavaScriptSerializer();

    // The dedicated self-test entry point exits before normal app startup.
    internal static bool RunningSelfTest { get; set; }
    public static bool Enforced { get { return Api.Configured && !RunningSelfTest; } }
    public static long Now() { return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds; }
    public static string Date(long ts) { return ts <= 0 ? "-" : (ts > 4000000000L ? "lifetime" : new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(ts).ToLocalTime().ToString("yyyy-MM-dd")); }

    // Reverting changes and diagnostics are never locked: users must always be able to restore their system.
    public static bool Has(string feature) {
        if (!Enforced) return true;
        if (Array.IndexOf(Free, feature) >= 0) return true;
        if (!Features.Contains(feature)) return false;
        if (Array.IndexOf(Basic, feature) >= 0) return PermitOk(PermitExp, PermitIat, Now(), LastSeen());
        return Effective(Plan, ProUntil, PermitExp, PermitIat, Now(), LastSeen()) != "free";
    }

    // A separately bought product (Believer Aim): in the signed permit's features while the permit is valid, whatever the plan.
    public static bool HasAddon(string feature) {
        if (!Enforced) return true;
        return Features.Contains(feature) && PermitOk(PermitExp, PermitIat, Now(), LastSeen());
    }

    // Pro: paid plan, grant or launch access. Free: only the basic tweaks.
    public static bool IsPro { get { return !Enforced || Has("apply_tweaks"); } }

    // Tiers (3.0): any paid plan is Plus; the "premium" feature makes it Premium. Plans bought as Pro before 3.0 count as
    // Premium, also while an older server does not send the feature yet. TierOverride: developer screenshots only (-1 = off).
    public static int TierOverride = -1;
    public static bool IsPremium { get { if (TierOverride >= 0) return TierOverride >= 2; return !Enforced || (IsPro && (Features.Contains("premium") || Legacy(Plan))); } }
    public static bool Legacy(string plan) { return plan == "pro" || plan == "lifetime" || plan == "launch" || (plan ?? "").StartsWith("pro_"); }
    public static string TierName { get { return !IsPro ? "Free" : IsPremium ? "Premium" : "Plus"; } }

    public static bool PermitOk(long permitExp, long permitIat, long now, long lastSeen) {
        return permitExp > now && now + 3600 >= lastSeen && now + 3600 >= permitIat;
    }

    public static long LastSeen() { long n; return long.TryParse(Settings.Get("lastseen", "0"), out n) ? n : 0; }
    public static void Touch() { long now = Now(); if (now > LastSeen()) Settings.Set("lastseen", now.ToString()); }

    // "pro" only while the permit and the paid period are valid and the clock was not turned back.
    public static string Effective(string plan, long proUntil, long permitExp, long permitIat, long now, long lastSeen) {
        if (plan == "free" || permitExp <= now || proUntil <= now) return "free";
        if (now + 3600 < lastSeen || now + 3600 < permitIat) return "free";
        return plan;
    }

    public static bool VerifyWith(string xml, string payloadB64, string sigB64) {
        try {
            using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider()) {
                rsa.FromXmlString(xml);
                return rsa.VerifyData(Convert.FromBase64String(payloadB64), "SHA256", Convert.FromBase64String(sigB64));
            }
        } catch { return false; }
    }

    static string PermitFile { get { return Path.Combine(Store.Dir, "permit.json"); } }

    public static void Reset() { Nickname = ""; DiscordName = ""; Member = true; RateOpen = false; Settings.Set("nick", ""); Plan = "free"; Features = new List<string>(); ProUntil = 0; PermitExp = 0; PermitIat = 0; Status = ""; try { File.Delete(PermitFile); } catch { } }

    // Applies a permit received from the server (or read from disk). Returns false if the signature or device does not match.
    public static bool Apply(string payloadB64, string sigB64, string deviceId, string xml) {
        if (!VerifyWith(xml, payloadB64, sigB64)) return false;
        Dictionary<string, object> p = J.DeserializeObject(Encoding.UTF8.GetString(Convert.FromBase64String(payloadB64))) as Dictionary<string, object>;
        if (p == null || Api.S(p, "dev") != deviceId) return false;
        Plan = Api.S(p, "plan"); ProUntil = Api.L(p, "pro_until"); PermitExp = Api.L(p, "exp"); PermitIat = Api.L(p, "iat");
        Features = new List<string>();
        object raw; if (p.TryGetValue("features", out raw) && raw is System.Collections.IEnumerable && !(raw is string)) foreach (object o in (System.Collections.IEnumerable)raw) Features.Add(Convert.ToString(o));
        return true;
    }

    public static void SavePermit(string payloadB64, string sigB64) {
        try { Directory.CreateDirectory(Store.Dir); File.WriteAllText(PermitFile, J.Serialize(new Dictionary<string, object> { { "payload", payloadB64 }, { "signature", sigB64 } })); } catch { }
    }

    public static void LoadCached() {
        try {
            if (!Enforced || !File.Exists(PermitFile)) return;
            Dictionary<string, object> d = J.DeserializeObject(File.ReadAllText(PermitFile)) as Dictionary<string, object>;
            if (d != null) Apply(Api.S(d, "payload"), Api.S(d, "signature"), Device.Id, PublicKeyXml);
        } catch { }
    }

    // Online refresh: asks the server for the current state and a fresh signed permit. Returns null on success, otherwise an explanation.
    public static string Sync() {
        if (!Enforced) return null;
        ApiResult me = Api.Call("GET", "/api/me", null, true);
        if (me.Status == 0) return Api.Explain(me);
        if (!me.Ok) return null; // not signed in
        Email = Api.S(me.Json, "email"); Status = Api.S(me.Json, "subscription_status");
        Nickname = Api.S(me.Json, "nickname"); DiscordName = Api.S(me.Json, "discord_name"); Member = Api.S(me.Json, "discord_member") != "False"; RateOpen = Api.S(me.Json, "rate_open") == "True";
        Settings.Set("nick", Nickname);
        ApiResult pr = Api.Call("POST", "/api/permit", new Dictionary<string, object>(), true);
        if (!pr.Ok) return Api.Explain(pr);
        string pl = Api.S(pr.Json, "payload"), sg = Api.S(pr.Json, "signature");
        if (!Apply(pl, sg, Device.Id, PublicKeyXml)) return "The server permit could not be verified. Update the app or contact support.";
        SavePermit(pl, sg); Touch();
        return null;
    }
}
