// File Explorer's sidebar ignores desktop.ini for the folders Windows makes for you. It asks for the icon
// of the folder's class instead, which can be set for one user, without administrator rights.
using System;
using Microsoft.Win32;

static class SidebarIcon
{
    const string Classes = @"Software\Classes\CLSID\";

    public static void Wear(string[] ids, string icon)
    {
        foreach (string id in ids)
        {
            string place = Classes + id + @"\DefaultIcon";
            using (var now = Registry.CurrentUser.OpenSubKey(place))
                if (now != null && !IsOurs(now)) continue; // you, or another program, set this one
            using (var key = Registry.CurrentUser.CreateSubKey(place)) key.SetValue("", icon + ",0");
        }
    }

    public static void TakeOff(string[] ids)
    {
        foreach (string id in ids)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(Classes + id, true))
            {
                if (key == null) continue;
                using (var icon = key.OpenSubKey("DefaultIcon")) if (icon == null || !IsOurs(icon)) continue;
                key.DeleteSubKeyTree("DefaultIcon");
                if (key.SubKeyCount + key.ValueCount > 0) continue;
            }
            Registry.CurrentUser.DeleteSubKey(Classes + id, false);
        }
    }

    static bool IsOurs(RegistryKey icon)
    {
        return ((icon.GetValue("") as string) ?? "").StartsWith(GlassFolderIcon.Place, StringComparison.OrdinalIgnoreCase);
    }
}
