using System;
using System.Windows.Forms;

// A sign-in task, because Windows holds back programs in the Startup folder.
static class Autostart
{
    const string Name = "Desk at sign-in";
    static dynamic Folder(out dynamic service)
    {
        service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
        service.Connect();
        return service.GetFolder("\\");
    }

    public static bool Enabled()
    {
        try { dynamic s; dynamic t = Folder(out s).GetTask(Name);
            return (bool)t.Enabled && string.Equals((string)t.Definition.Actions.Item(1).Path, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase); }
        catch (Exception) { return false; }
    }

    public static void Change(bool on)
    {
        try { Set(on); }
        catch (Exception x)
        {
            Program.Log("autostart failed " + x.Message);
            MessageBox.Show("Windows did not allow the startup change.\n\n" + x.Message, "Desk");
        }
    }

    static void Set(bool on)
    {
        dynamic s;
        dynamic folder = Folder(out s);
        if (!on) { if (Enabled()) folder.DeleteTask(Name, 0); return; }
        string user = System.Security.Principal.WindowsIdentity.GetCurrent().Name;
        dynamic t = s.NewTask(0);
        t.RegistrationInfo.Description = "Shows Desk as the desktop when you sign in.";
        t.Settings.DisallowStartIfOnBatteries = false;
        t.Settings.StopIfGoingOnBatteries = false;
        t.Settings.ExecutionTimeLimit = "PT0S";
        t.Settings.Priority = 4; // normal; tasks default to below normal
        dynamic trigger = t.Triggers.Create(9); // at sign-in
        trigger.UserId = user;
        dynamic action = t.Actions.Create(0);
        action.Path = Application.ExecutablePath;
        action.WorkingDirectory = Program.Home;
        folder.RegisterTaskDefinition(Name, t, 6, user, null, 3, null);
    }
}
