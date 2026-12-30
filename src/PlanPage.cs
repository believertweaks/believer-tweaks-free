// Everything about a plan happens on our website: "Upgrade" at the top and every button Plus or Premium open its section with the plans.
// Afterwards the app looks for the new plan by itself. Free then offers to install the full app right here (Unlock.cs); Plus gets the settings
// of Premium from the server and starts once again (PackArrived).
using System;
using System.Windows.Forms;

partial class MainForm {
    const string PlansUrl = "https://believertweaks.com/#plans";

    // The plan this app works with now: 0 Free, 1 Plus, 2 Premium. The Free app can know a paid plan that is not installed yet.
    static int OwnPlan {
        get {
            if (!Edition.IsFree && License.TierOverride >= 0) return License.TierOverride;
            if (!License.Enforced) return Edition.IsFree ? 0 : 2; return !License.Has("apply_tweaks") ? 0 : License.IsPremium ? 2 : 1;
        }
    }
    static bool TopPlan { get { return !Edition.IsFree && OwnPlan == 2; } }  // nothing above it

    // what: the name of what was asked for, or null. need: the lowest plan that has it (0: just the plans).
    void OpenPlans(string what, int need) {
        if (OwnPlan > 0 && OwnPlan >= need) { UnlockNow(); return; }  // paid already: only the full app is missing
        bool open = OpenUrl(PlansUrl);
        SetStatus((what == null || need == 0 ? "" : what + " is in " + (need == 2 ? "Premium" : "Plus and Premium") + ". ") + (open ? "The plans are open in your browser." : "Could not open the browser. Open this address yourself: " + PlansUrl));
        if (open) PlanWait();
    }

    // Looks for the new plan every 30 seconds for 20 minutes.
    Timer planPoll; DateTime planUntil; bool planLook; int planHad;
    void PlanWait() {
        if (!Api.Configured || (Api.Access == null && Api.Refresh == null)) return;  // signed out: there is no account to ask about
        planUntil = DateTime.UtcNow.AddMinutes(20); planHad = OwnPlan;
        unlockAsked = false;
        if (planPoll == null) { planPoll = new Timer(); planPoll.Interval = 30000; planPoll.Tick += delegate { PlanTick(); }; }
        planPoll.Stop(); planPoll.Start();
    }
    void PlanTick() {
        if (DateTime.UtcNow > planUntil) { planPoll.Stop(); return; }
        if (planLook || updInstalling) return;
        if (unlockBusy) return;
        planLook = true; int login = Api.Login;
        Bg(delegate { License.Sync(login); return null; }, delegate(string ignored) {
            planLook = false; if (login != Api.Login || OwnPlan <= planHad) return;
            planPoll.Stop(); planHad = OwnPlan; UpdateEdition(); RefreshAccountView(); RefreshToggles();
            if (unlockAsked) return; unlockAsked = true; UnlockNow();
        });
    }
}
