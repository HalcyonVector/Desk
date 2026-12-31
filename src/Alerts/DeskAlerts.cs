// Shows alerts in the notch, or on a card in the corner, and answers the switches in the settings.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Media;
using System.Windows.Forms;

partial class DeskForm
{
    static readonly Color Amber = Color.FromArgb(255, 190, 92);
    readonly AlertMemory alertMemory = new AlertMemory(Path.Combine(Program.Data, "alerts.json"));
    AlertRounds alerts;

    void StartAlerts() { alerts = new AlertRounds(this, alertMemory, ShowAlert); }

    // Gives false while it should wait: a film, a game or a presentation is only disturbed for what is urgent.
    bool ShowAlert(DeskAlert alert)
    {
        bool busy = ReminderCard.MustWait || DockPresence.FillsScreen(AppWindows.GetForegroundWindow(), Screen.PrimaryScreen.Bounds);
        if (busy && !alert.Urgent) return false;
        Action open = delegate { OpenAlert(alert.Opens); };
        var colour = alert.Warning ? Amber : Color.Empty;
        if (notch != null && !busy) // the notch steps aside for a full screen, a card doesn't
            notch.Say(new NotchNotice { Title = alert.Title, Note = alert.Note, Glyph = alert.Glyph, Colour = colour, Clicked = open, Seen = alert.Over });
        else ReminderCard.Pop(alert.Title, alert.Note, open, colour, alert.Over);
        if (alert.Urgent) SystemSounds.Exclamation.Play();
        Program.Log("alert shown: " + alert.Kind);
        return true;
    }

    static void OpenAlert(string address)
    {
        try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
        catch (Exception problem) { Program.Log("alert open " + problem.Message); }
    }

    // asked: nothing to only look, or { kind, on } to change one switch.
    object AnswerAlerts(object asked)
    {
        var change = asked as Dictionary<string, object>;
        if (change != null) alertMemory.Switch((string)change["kind"], (bool)change["on"]);
        return new Dictionary<string, object> { { "off", alertMemory.Off } };
    }

    void TryAlert()
    {
        ShowAlert(new DeskAlert
        {
            Kind = "example", Title = "Battery at 20%", Note = "About 50 min left. Only an example",
            Glyph = "\uEBA1", Opens = "ms-settings:batterysaver", Warning = true,
        });
    }
}
