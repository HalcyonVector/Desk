// One message about the laptop itself, such as a low battery.
using System;

class DeskAlert
{
    public string Kind; // the switch in the settings it belongs to
    public string Title, Note, Glyph;
    public string Opens; // the page of Windows' settings, or the web address, behind a click
    public bool Warning; // amber instead of the wallpaper's colour
    public bool Urgent; // shown over a film or a game too, with a sound
    public Func<bool> Over = delegate { return false; }; // no longer true, such as after plugging in
}
