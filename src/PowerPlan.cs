// The power plan of Believer Tweaks (3.5): a copy of the plan this PC uses now, with the processor at full speed while it is plugged in.
// The user's own plan is never written to. Switching it off goes back to that plan and deletes the copy, so nothing of it stays behind.
// Basic is in every edition. Performance (Plus and Premium) also keeps drives, ports and cores awake; its extra values come from the pack.
// On battery the copy behaves exactly like the user's plan: only the plugged-in values are changed.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

static class PowerPlan {
    internal const string Ours = "be11e5e5-7a3c-4c51-9d0e-350c1a0b7e01", Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
    const string Cpu = "54533251-82be-4824-96c1-47b60b740d00";
    internal class Value { public readonly string Sub, Set; public readonly int V; public Value(string sub, string set, int v) { Sub = sub; Set = set; V = v; } }

    // How it reaches Windows. The self-test puts a made-up PC in their place.
    internal static Func<string> Active = Sys.ActiveScheme;
    internal static Func<string, bool> Exists = delegate(string id) { return Sys.Run("powercfg", "/list").IndexOf(id, StringComparison.OrdinalIgnoreCase) >= 0; };
    internal static Action<string, string> Copy = delegate(string from, string to) { Sys.Run("powercfg", "/duplicatescheme " + from + " " + to); };
    internal static Action<string, string> Name = delegate(string id, string name) { Sys.Run("powercfg", "/changename " + id + " \"" + name + "\" \"Made by Believer Tweaks. Switch it off in the app to go back to your own plan.\""); };
    internal static Func<string, string, string, string> Read = delegate(string id, string sub, string set) { return Sys.ReadPower(id, sub, set, false); };
    internal static Action<string, string, string, int> Write = delegate(string id, string sub, string set, int v) { Sys.WritePower(id, sub, set, v.ToString(), null); };
    internal static Action<string> Activate = delegate(string id) { Sys.Run("powercfg", "/setactive " + id); };
    internal static Action<string> Delete = delegate(string id) { Sys.Run("powercfg", "/delete " + id); };
    internal static Func<bool> Battery = delegate { return (SystemInformation.PowerStatus.BatteryChargeStatus & BatteryChargeStatus.NoSystemBattery) == 0; };

    static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
    public static bool Full { get { return !Edition.IsFree && Settings.Get("plan_kind", "basic") == "full"; } }
    public static string Title(bool full) { return full ? "Believer Performance" : "Believer Basic"; }

    // Maximum processor state, energy preference and cooling policy; on desktops also the minimum processor state.
    internal static List<Value> Values(bool full, bool battery) {
        List<Value> r = new List<Value> { new Value(Cpu, "bc5038f7-23e0-4960-96da-33abaf5935ec", 100), new Value(Cpu, "36687f9e-e3a5-4dbf-b1dc-15eb381c6863", 0), new Value(Cpu, "94d3a615-a899-4ac5-ae2b-e4d8f634367f", 1) };
        if (!battery) r.Add(new Value(Cpu, "893dee8e-2bef-41e0-89c6-b55d0929964c", 100));
        return r;
    }

    public static void On() {
        Dictionary<string, string> m = Store.Load(Store.BackupFile); string was, set, kind; bool full = Full, first = !m.TryGetValue("power", out was) || was.Length != 36;
        string now = Active(); if (now.Length != 36) throw new Exception("Cannot read the active power plan.");
        if (first) {
            was = Same(now, Ours) ? Balanced : now;  // our copy with no saved plan: the app's data was deleted by hand, so the Windows standard is the way back
            m["power"] = was; Store.Save(Store.BackupFile, m);
        }
        m.TryGetValue("power_set", out set); m.TryGetValue("power_kind", out kind);
        if (Same(set, Ours) && kind == (full ? "full" : "basic") && Exists(Ours)) {  // made before and still there: only Windows or another program switched away from it
            if (!Same(now, Ours)) Activate(Ours);
            if (Same(Active(), Ours)) return;
        }
        string back = Same(now, Ours) ? was : now;
        try {
            string from = Exists(was) ? was : Balanced;
            if (Same(now, Ours)) { Activate(from); if (Same(Active(), Ours)) throw new Exception("Windows did not switch back to your own plan."); }
            if (Exists(Ours)) { Delete(Ours); if (Exists(Ours)) throw new Exception("Windows did not delete the old copy of the plan."); }
            Copy(from, Ours); if (!Exists(Ours)) throw new Exception("Windows did not make a copy of your power plan.");
            Name(Ours, Title(full));
            foreach (Value v in Values(full, Battery())) if (Read(Ours, v.Sub, v.Set) != null) Write(Ours, v.Sub, v.Set, v.V);  // a setting this PC does not have is left out
            Activate(Ours); if (!Same(Active(), Ours)) throw new Exception("The new plan was not activated.");
        } catch {
            bool clean = false;
            try {
                if (!Same(Active(), back)) Activate(back);
                clean = Same(Active(), back); if (clean && Exists(Ours)) Delete(Ours);
            } catch { clean = false; }
            if (clean && first) { m = Store.Load(Store.BackupFile); m.Remove("power"); Store.Save(Store.BackupFile, m); }
            throw;
        }
        m = Store.Load(Store.BackupFile); m["power_set"] = Ours; m["power_kind"] = full ? "full" : "basic"; Store.Save(Store.BackupFile, m);
    }

    // Still on the plan the tweak picked? (Windows and driver updates sometimes switch back to Balanced.) Up to 3.4 that was High Performance.
    public static bool Holds() {
        string a = Active(); if (a.Length != 36) throw new Exception("powercfg gave no active plan");
        Dictionary<string, string> m = Store.Load(Store.BackupFile); string set;
        if (m.TryGetValue("power_set", out set) && set.Length == 36) return Same(a, set);
        return Same(a, "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c") || (m.ContainsKey("power") && !Same(a, m["power"]));
    }

    public static void Off() {
        Dictionary<string, string> m = Store.Load(Store.BackupFile); string was;
        if (m.TryGetValue("power", out was) && was.Length > 0) {
            string to = Exists(was) ? was : Exists(Balanced) ? Balanced : null;  // the plan was deleted in the meantime: the Windows standard
            if (to == null) throw new Exception("Could not restore the original plan.");
            Activate(to); if (!Same(Active(), to)) throw new Exception("Could not restore the original plan.");
            if (Exists(Ours)) Delete(Ours);
            m.Remove("power");
        }
        m.Remove("power_set"); m.Remove("power_kind"); Store.Save(Store.BackupFile, m);
    }

    // A setting switched on while our copy was active was written into the copy, and is gone together with it.
    internal static bool WentWithCopy(string scheme) { return Same(scheme, Ours) && !Exists(Ours); }

    [DllImport("powrprof.dll")] static extern uint PowerReadFriendlyName(IntPtr root, ref Guid plan, IntPtr sub, IntPtr set, byte[] buffer, ref uint size);
    // The name of the plan in use, as Windows shows it. Empty when Windows gives none.
    public static string ActiveName() {
        Guid g; if (!Guid.TryParse(Active(), out g)) return "";
        uint size = 1024; byte[] b = new byte[size]; if (PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, b, ref size) != 0 || size > b.Length) return "";
        return Encoding.Unicode.GetString(b, 0, (int)size).TrimEnd('\0').Trim();
    }
}
