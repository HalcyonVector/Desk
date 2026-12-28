// The notifications Windows is holding for you.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Win32;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

static class Notices
{
    static readonly DateTime Start = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    static DateTimeOffset seen = DateTimeOffset.Now;

    // The switch in Windows' settings under System, Notifications.
    public static bool TurnedOff
    {
        get
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\PushNotifications"))
                return key != null && key.GetValue("ToastEnabled") is int && (int)key.GetValue("ToastEnabled") == 0;
        }
    }

    static async Task<List<UserNotification>> All()
    {
        var listener = UserNotificationListener.Current;
        if (listener.GetAccessStatus() != UserNotificationListenerAccessStatus.Allowed) return new List<UserNotification>();
        return (await LaptopControls.Wait(listener.GetNotificationsAsync(NotificationKinds.Toast)).ConfigureAwait(false)).ToList();
    }

    public static async Task<bool> AnyNew()
    {
        var all = await All().ConfigureAwait(false);
        return all.Any(notice => notice.CreationTime > seen);
    }

    public static async Task<object> List()
    {
        var all = TurnedOff ? new List<UserNotification>() : await All();
        seen = DateTimeOffset.Now;
        return new Dictionary<string, object>
        {
            { "off", TurnedOff },
            { "allowed", UserNotificationListener.Current.GetAccessStatus() == UserNotificationListenerAccessStatus.Allowed },
            { "list", all.OrderByDescending(notice => notice.CreationTime).Take(60).Select(Describe).ToList() },
        };
    }

    static Dictionary<string, object> Describe(UserNotification notice)
    {
        string app = "", id = "";
        try
        {
            app = notice.AppInfo.DisplayInfo.DisplayName;
            id = notice.AppInfo.AppUserModelId;
        }
        catch (Exception) { } // from a program Windows has no record of
        var content = notice.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric);
        var lines = content == null ? new string[0] : content.GetTextElements().Select(line => line.Text).ToArray();
        return new Dictionary<string, object>
        {
            { "id", notice.Id },
            { "app", app },
            { "appId", id },
            { "title", lines.FirstOrDefault() ?? "" },
            { "text", string.Join("\n", lines.Skip(1)) },
            { "at", (notice.CreationTime.UtcDateTime - Start).TotalMilliseconds },
        };
    }

    public static void Remove(IEnumerable<uint> ids)
    {
        foreach (uint id in ids) UserNotificationListener.Current.RemoveNotification(id);
    }
}
