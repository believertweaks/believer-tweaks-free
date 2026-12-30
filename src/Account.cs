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

// A sign-in that ended on this PC. Its keys are only needed once more: to end it on the server too.
class OldSession {
    public string Access, Refresh;
    public bool Gone;  // the next start of the app does not find it any more
}

static class Api {
    static JavaScriptSerializer J = new JavaScriptSerializer();
    // The sign-in of this PC. Every sign-in has its own number: it stays while the keys are renewed and changes with a sign-in, a sign-out
    // or when the server ends it. Whoever asked for something under an older number gets "session_changed", so a late answer or a second
    // try never reaches the account that is signed in now. Changed only here, under SessionLock (never held during a request).
    public static string Access { get; private set; }
    public static string Refresh { get; private set; }
    static volatile int login;
    public static int Login { get { return login; } }
    static readonly object SessionLock = new object(), RefreshLock = new object();
    // The server said that this sign-in is over (not: it could not be reached). Comes on any thread.
    public static Action Ended;

    // A new sign-in: nothing of the account before it stays. Vault.Unsaved tells when Windows could not keep it.
    public static int SignIn(string access, string refresh) {
        lock (SessionLock) { login++; License.Reset(); Access = access; Refresh = refresh; Vault.SaveSession(); return login; }
    }
    // The sign-in kept from the last time.
    public static int Resume(string refresh) { lock (SessionLock) { login++; Access = null; Refresh = refresh; return login; } }
    // Ends this sign-in on this PC, with its profile and plan. null: it was not the current one any more.
    public static OldSession End(int which) {
        lock (SessionLock) {
            if (which != login || (Access == null && Refresh == null)) return null;
            OldSession o = new OldSession { Access = Access, Refresh = Refresh };
            login++; Access = null; Refresh = null;
            o.Gone = Vault.Clear(o.Refresh); License.Reset();
            return o;
        }
    }
    // Does something only while this sign-in is the current one.
    public static bool While(int which, Action act) { lock (SessionLock) { if (which != login) return false; act(); return true; } }
    public static void SaveAgain() { lock (SessionLock) { if (Refresh != null && Vault.Unsaved) Vault.SaveSession(); } }

    // Ends a sign-in on the server. true: the server confirmed it, or had ended it before.
    public static bool Revoke(OldSession o) {
        lock (RefreshLock) {  // a renewal that is under way is finished first: it closes what it got by itself
            if (o.Access != null && Send("POST", "/api/logout", null, o.Access).Ok) return true;
            if (o.Refresh == null) return false;
            ApiResult rr = Send("POST", "/api/refresh", new Dictionary<string, object> { { "refresh", o.Refresh } }, null);
            if (Refused(rr)) return true;
            return rr.Ok && S(rr.Json, "access").Length > 0 && Send("POST", "/api/logout", null, S(rr.Json, "access")).Ok;
        }
    }
    static bool Refused(ApiResult r) { return r.Status == 401 && r.Error == "unauthorized"; }  // our server's own word, not that of a proxy on the way
    static ApiResult Changed() { return new ApiResult { Status = 401, Json = new Dictionary<string, object> { { "error", "session_changed" } } }; }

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

    public static ApiResult Call(string method, string path, object body, bool auth) { return Call(method, path, body, auth, Login); }

    // which: the sign-in this is asked for (Api.Login at the moment of the click). A job with several requests passes the same one to all.
    public static ApiResult Call(string method, string path, object body, bool auth, int which) {
        if (!auth) return Send(method, path, body, null);
        string access, refresh;
        lock (SessionLock) { if (which != login || (Access == null && Refresh == null)) return Changed(); access = Access; refresh = Refresh; }  // without keys nothing is asked
        ApiResult r = Send(method, path, body, access);
        if (r.Status == 401 && refresh != null) {
            ApiResult why = Renew(which, refresh, out access);
            r = why ?? Send(method, path, body, access);
        }
        return which == login ? r : Changed();
    }

    // New keys for the same sign-in. null: they are here; otherwise why not (no connection, a server error, or the sign-in is over).
    static ApiResult Renew(int which, string old, out string access) {
        access = null; bool over = false;
        lock (RefreshLock) {
            lock (SessionLock) {
                if (which != login) return Changed();
                if (Refresh != old) { access = Access; return null; }  // another request renewed them meanwhile
            }
            ApiResult rr = Send("POST", "/api/refresh", new Dictionary<string, object> { { "refresh", old } }, null);
            string a = S(rr.Json, "access"), n = S(rr.Json, "refresh");
            if (rr.Ok && a.Length > 0 && n.Length > 0) {
                if (While(which, delegate { Access = a; Refresh = n; Vault.SaveSession(); })) { access = a; return null; }
                Send("POST", "/api/logout", null, a);  // signed out meanwhile: the new keys are not left behind on the server
                return Changed();
            }
            if (rr.Ok) return new ApiResult { Status = 502 };
            if (!Refused(rr)) return rr;
            over = End(which) != null;
        }
        Action ended = Ended; if (over && ended != null) ended();
        return Changed();
    }
    static ApiResult Send(string method, string path, object body, string access) {
        ApiResult res = new ApiResult();
        try {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
            HttpWebRequest rq = (HttpWebRequest)WebRequest.Create(Base + path);
            rq.AllowAutoRedirect = false;
            rq.Method = method; rq.Timeout = 15000; rq.ReadWriteTimeout = 15000; rq.UserAgent = "BelieverTweaks/" + AppInfo.Version; rq.ContentType = "application/json";
            if (access != null) rq.Headers["Authorization"] = "Bearer " + access;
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
    // The server deletes an account only soon after a sign-in: an app that was left open is not enough.
    public static bool NeedsFresh(ApiResult r) { return S(r.Json, "reason") == "reauth_required"; }

    public static string Explain(ApiResult r) {
        switch (r.Error) {
            case "offline": return "No connection to the server. Check your internet and try again. Your tweaks can still be reverted offline.";
            case "invalid_credentials": return "Wrong e-mail or password.";
            case "session_changed": return "This sign-in ended while the app was working. Sign in and try again.";
            case "billing_unreachable": return "Your subscription could not be cancelled, so nothing was deleted. Try again in a minute.";
            case "expired": return NeedsFresh(r) ? "This needs a sign-in from the last 10 minutes. Nothing was changed." : "The sign-in took too long. Start it again.";
            case "denied": return "Sign-in was cancelled in the browser. You can try again.";
            case "discord_error": return "Discord did not confirm the sign-in. Try again in a minute.";
            case "discord_not_configured": return "Sign-in is not available right now. Try again later.";
            case "invalid_nickname": return "Use 2-24 letters, digits, spaces, dots, dashes or underscores.";
            case "confirm_required": return "Type DELETE to confirm.";
            case "email_not_verified": return "Confirm your e-mail first: paste the code from the message we sent you and press Confirm.";
            case "too_many_attempts": return "Too many wrong attempts. Try again in " + Math.Max(1, Convert.ToInt32(L(r.Json, "retry_after") / 60)) + " min or reset your password.";
            case "rate_limited": return L(r.Json, "retry_after") > 0 ? "Too many tries. Try again in " + Math.Max(1, (L(r.Json, "retry_after") + 59) / 60) + " min." : "Too many requests. Please wait a few minutes.";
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

// Small files that must never be half written: the new one is written beside the old one, swapped in whole and read back.
static class SafeFile {
    public static bool Write(string f, byte[] data) {
        string tmp = f + ".new";
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            using (FileStream s = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None)) { s.Write(data, 0, data.Length); s.Flush(true); }
            if (!File.Exists(f)) File.Move(tmp, f);
            else try { File.Replace(tmp, f, null); } catch (IOException) { File.Copy(tmp, f, true); File.Delete(tmp); }  // some disks can't swap
            if (Same(File.ReadAllBytes(f), data)) return true;
        } catch (Exception) { }  // full disk, no access, held by another program: the caller says so
        Delete(tmp); return false;
    }
    static bool Same(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }
    // true: the file is not there any more
    public static bool Delete(string f) {
        for (int i = 0; i < 3; i++) {
            try { if (!File.Exists(f)) return true; File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); } catch (Exception) { System.Threading.Thread.Sleep(40); }  // an antivirus holds a new file for a moment
        }
        return !File.Exists(f);
    }
}

// The refresh token is stored encrypted for the current Windows user (DPAPI); passwords are never stored.
static class Vault {
    static string FilePath { get { return Path.Combine(Store.Dir, "session.dat"); } }
    static readonly byte[] Ent = Encoding.UTF8.GetBytes("BelieverTweaks.session.v1");
    public static volatile bool Unsaved;  // signed in, but only until the app is closed
    public static bool SaveSession() {
        if (Api.Refresh == null) return Clear(null);
        byte[] data = null;
        try { data = ProtectedData.Protect(Encoding.UTF8.GetBytes(Api.Refresh), Ent, DataProtectionScope.CurrentUser); } catch (CryptographicException) { }
        bool ok = data != null && SafeFile.Write(FilePath, data);
        if (!ok) SafeFile.Delete(FilePath);  // what lies there is another sign-in, or keys the server does not take any more
        Unsaved = !ok; return ok;
    }
    public static string LoadRefresh() {
        try {
            if (!File.Exists(FilePath)) return null;
            string s = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(FilePath), Ent, DataProtectionScope.CurrentUser));
            if (s.Length == 0) return null;
            if (Settings.Get("signed_out", "") == Device.Sha256(s)) { SafeFile.Delete(FilePath); return null; }
            return s;
        } catch (Exception) { return null; }
    }
    // true: the next start does not find this sign-in. A file that can't be deleted is noted as signed out (only a hash of its content).
    public static bool Clear(string refresh) {
        Unsaved = false; SafeFile.Delete(FilePath + ".new");
        if (SafeFile.Delete(FilePath)) return true;
        if (refresh == null) return false;
        try { Settings.Set("signed_out", Device.Sha256(refresh)); return true; } catch (Exception) { return false; }
    }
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

// What the server said about the account. Signed in, but the plan could not be asked for, is not the same as "no plan".
enum SyncState { Ok, SignedOut, Offline, Failed }
class SyncResult {
    public SyncState State = SyncState.Ok;
    public string Text;   // what to tell the player: always when it is not Ok, sometimes with Ok too
    public bool Profile;  // the name and the rest of the profile are here
    public bool Ok { get { return State == SyncState.Ok; } }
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

    // Confirmed: the last answer of the server about this plan was read and verified. Problem: why not ("" = not asked yet).
    public static volatile bool Confirmed;
    public static volatile string Problem = "";

    public static void KeepNick(string n) { Nickname = n; try { Settings.Set("nick", n); } catch (Exception) { } }  // a full disk must not stop a sign-in or a sign-out

    public static bool Reset() {
        Email = ""; DiscordName = ""; Member = true; RateOpen = false; KeepNick(""); Plan = "free"; Features = new List<string>(); ProUntil = 0; PermitExp = 0; PermitIat = 0; Status = "";
        Confirmed = false; Problem = "";
        return SafeFile.Delete(PermitFile);
    }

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

    // The permit before it stays when this fails: it is of the same account (Reset removes that of another one).
    public static bool SavePermit(string payloadB64, string sigB64) {
        return SafeFile.Write(PermitFile, new UTF8Encoding(false).GetBytes(J.Serialize(new Dictionary<string, object> { { "payload", payloadB64 }, { "signature", sigB64 } })));
    }

    public static void LoadCached() {
        try {
            if (!Enforced || !File.Exists(PermitFile)) return;
            Dictionary<string, object> d = J.DeserializeObject(File.ReadAllText(PermitFile)) as Dictionary<string, object>;
            if (d != null) Apply(Api.S(d, "payload"), Api.S(d, "signature"), Device.Id, PublicKeyXml);
        } catch { }
    }

    // Online refresh for one sign-in (Api.Login at the moment it was asked for): the current state and a fresh signed permit.
    public static SyncResult Sync(int which) {
        if (!Enforced) return new SyncResult { Profile = true };
        ApiResult me = Api.Call("GET", "/api/me", null, true, which);
        if (!me.Ok) return Failed(which, me, false);
        bool now = Api.While(which, delegate {
            Email = Api.S(me.Json, "email"); Status = Api.S(me.Json, "subscription_status");
            DiscordName = Api.S(me.Json, "discord_name"); Member = Api.S(me.Json, "discord_member") != "False"; RateOpen = Api.S(me.Json, "rate_open") == "True";
            KeepNick(Api.S(me.Json, "nickname"));
        });
        ApiResult pr = now ? Api.Call("POST", "/api/permit", new Dictionary<string, object>(), true, which) : me;
        if (now && !pr.Ok) return Failed(which, pr, true);
        string pl = Api.S(pr.Json, "payload"), sg = Api.S(pr.Json, "signature"); bool good = false, kept = false;
        now = now && Api.While(which, delegate {
            good = Apply(pl, sg, Device.Id, PublicKeyXml); Confirmed = good;
            if (good) { kept = SavePermit(pl, sg); Problem = ""; try { Touch(); } catch (Exception) { } }
            else Problem = "The server permit could not be verified. Update the app or contact support.";
        });
        if (!now) return new SyncResult { State = SyncState.SignedOut, Text = "This sign-in is over." };
        if (!good) return new SyncResult { State = SyncState.Failed, Text = Problem, Profile = true };
        return new SyncResult { Profile = true, Text = kept ? null : "Windows could not save your plan for the time without internet. Is the disk full?" };
    }

    static SyncResult Failed(int which, ApiResult r, bool profile) {
        string why = Api.Explain(r);
        if (r.Error == "session_changed" || !Api.While(which, delegate { Confirmed = false; Problem = why; })) return new SyncResult { State = SyncState.SignedOut, Text = why };
        return new SyncResult { State = r.Status == 0 ? SyncState.Offline : SyncState.Failed, Text = why, Profile = profile };
    }
}
