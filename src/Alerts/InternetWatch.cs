// Decides when a lost connection is news: only one that was there before, and only when it stays away.
using System;
using Windows.Networking.Connectivity;

enum InternetState { None, NoAnswer, Online }

class InternetWatch
{
    static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    DateTime goneSince = DateTime.MaxValue;
    bool wasOnline;

    // It was told about, and has not come back since.
    public bool Lost { get; private set; }

    public static InternetState Now()
    {
        var network = NetworkInformation.GetInternetConnectionProfile();
        if (network == null) return InternetState.None;
        bool online = network.GetNetworkConnectivityLevel() == NetworkConnectivityLevel.InternetAccess;
        return online ? InternetState.Online : InternetState.NoAnswer;
    }

    public DeskAlert Look(InternetState state, DateTime now)
    {
        if (state == InternetState.Online)
        {
            bool back = Lost;
            Rest();
            wasOnline = true;
            return back ? Back() : null;
        }
        if (!wasOnline || Lost) return null;
        if (goneSince == DateTime.MaxValue) goneSince = now;
        if (now - goneSince < Patience) return null;
        Lost = true;
        return Gone(state == InternetState.NoAnswer);
    }

    // After sleep the connection needs a moment, so what was known before no longer counts.
    public void Rest()
    {
        Lost = false;
        wasOnline = false;
        goneSince = DateTime.MaxValue;
    }

    DeskAlert Gone(bool connected)
    {
        return new DeskAlert
        {
            Kind = "internet",
            Title = connected ? "Connected, but no internet" : "No internet",
            Note = connected ? "The network may want you to sign in" : "The connection was lost",
            Glyph = "\uF384",
            // Windows' own test page: a network with a sign-in page answers with that instead.
            Opens = connected ? "http://www.msftconnecttest.com/redirect" : "ms-settings:network",
            Warning = true,
            Over = delegate { return !Lost; },
        };
    }

    static DeskAlert Back()
    {
        return new DeskAlert { Kind = "internet", Title = "Back online", Note = "The internet works again", Glyph = "\uE701", Opens = "ms-settings:network" };
    }
}
