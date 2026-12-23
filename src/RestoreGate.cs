using System;
using System.IO;
using System.Text;
using System.Windows.Forms;

// One decision per profile. A previous request in this session is not evidence of a new point.
static class RestoreGate {
    internal enum Choice { Cancel, Retry, Continue }

    internal static bool Run(bool request, Func<string> create, Func<string, Choice> ask,
                             Action check, out string note) {
        note = null;
        while (true) {
            string error = "Restore point switched off.";
            if (request) {
                try { error = create(); } catch (Exception ex) { error = ex.Message; }
                if (error == null) {
                    if (note != null) note += " Windows accepted the retry.";
                    break;
                }
                error = "Restore point failed. " + error;
            }
            note = error;
            Choice choice;
            try { choice = ask(error); } catch { choice = Choice.Cancel; }
            if (choice == Choice.Retry) { request = true; continue; }
            if (choice != Choice.Continue) return false;
            note += " You chose to continue without a point.";
            break;
        }
        try { check(); return true; }
        catch (Exception ex) {
            note = "Cannot verify rollback files. " + ex.Message + (note == null ? "" : " " + note);
            return false;
        }
    }

    static void CheckFile(string path, bool journal) {
        try {
            using (FileStream file = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            using (StreamReader reader = new StreamReader(file, new UTF8Encoding(false, true))) {
                string line;
                while ((line = reader.ReadLine()) != null) {
                    string[] row = line.Split('\t');
                    if (row[0].Length == 0 || row.Length < (journal ? 7 : 2))
                        throw new InvalidDataException("Invalid record in " + Path.GetFileName(path));
                    if (journal && (row[2].Length == 0 || row[3].Length == 0 || row[6].Length == 0))
                        throw new InvalidDataException("Incomplete journal entry.");
                    if (journal && row[6] == "pending")
                        throw new InvalidDataException("An earlier change was cut short. Close the app completely and start it again: it finishes that change first.");
                }
            }
        } catch (FileNotFoundException) {
            if (!journal && File.Exists(path + ".bak")) CheckFile(path + ".bak", false);
        }
    }

    internal static void CheckStorage() {
        Directory.CreateDirectory(Store.Dir);
        CheckFile(Path.Combine(Store.Dir, "journal.log"), true);
        CheckFile(Store.BackupFile, false);
        CheckFile(Store.StateFile, false);
        foreach (string path in new string[] { Store.BackupFile, Store.StateFile }) {
            if (File.Exists(path + ".new") || Directory.Exists(path + ".new"))
                throw new IOException("An unfinished backup write needs review.");
        }
        string probe = Path.Combine(Store.Dir, Guid.NewGuid().ToString("N") + ".probe");
        using (var f = new FileStream(probe, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
                                      4096, FileOptions.DeleteOnClose)) {
            f.WriteByte(1); f.Flush(true); f.Position = 0;
            if (f.ReadByte() != 1) throw new IOException("Rollback storage check failed.");
        }
    }

    public static bool Confirm(Form owner, bool request, out string note, Func<string> create = null) {
        return Run(request, create ?? Sys.CreateRestorePoint, delegate(string error) {
            return (Choice)owner.Invoke(new Func<Choice>(delegate {
                if (owner.IsDisposed || !owner.Visible) return Choice.Cancel;
                using (Form dialog = new Form()) {
                    dialog.Text = "Restore point";
                    dialog.StartPosition = FormStartPosition.CenterParent;
                    dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                    dialog.MaximizeBox = dialog.MinimizeBox = dialog.ShowInTaskbar = false;
                    dialog.BackColor = Theme.Bg;
                    dialog.ClientSize = new System.Drawing.Size(560, 220);
                    TextBox message = new TextBox();
                    message.ReadOnly = message.Multiline = true;
                    message.ScrollBars = ScrollBars.Vertical;
                    message.BackColor = Theme.Card; message.ForeColor = Theme.Text; message.Font = Theme.Body;
                    message.SetBounds(16, 16, 528, 128);
                    message.Text = error + "\r\n\r\nNo settings changed. Without a restore point, recovery options are limited. Continuing requires a rollback storage check.";
                    dialog.Controls.Add(message);
                    Button cancel = MainForm.MkBtn("Cancel", true);
                    Button retry = MainForm.MkBtn(error == "Restore point switched off." ? "Create point" : "Try again", false);
                    Button proceed = MainForm.MkBtn("Continue without a point", false);
                    cancel.SetBounds(16, 160, 110, 40); retry.SetBounds(136, 160, 120, 40);
                    proceed.SetBounds(266, 160, 278, 40);
                    cancel.DialogResult = DialogResult.Cancel;
                    retry.DialogResult = DialogResult.Retry;
                    proceed.DialogResult = DialogResult.Yes;
                    dialog.Controls.AddRange(new Control[] { cancel, retry, proceed });
                    dialog.CancelButton = dialog.AcceptButton = cancel;
                    dialog.ActiveControl = cancel;
                    DialogResult result = dialog.ShowDialog(owner);
                    return result == DialogResult.Retry ? Choice.Retry : result == DialogResult.Yes ? Choice.Continue : Choice.Cancel;
                }
            }));
        }, CheckStorage, out note);
    }
}

partial class MainForm {
    bool ConfirmOnUI(out string note) {
        profBusy = true;
        if (RestoreGate.Confirm(this, true, out note, delegate { return RestoreWindow(this); })) return true;
        profBusy = false;
        SetStatus("Stopped. No settings changed. " + note);
        Msg.Show(this, "No settings changed. " + note, "Stopped", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    void ShowRestoreNote(string note) {
        if (note != null) Msg.Show(this, note, "Restore point", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
