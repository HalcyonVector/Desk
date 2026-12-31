// Connects the moving wallpaper to the desktop page, which says what should move and where the widgets are.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

partial class DeskForm
{
    LifeWindow life;
    bool lifeFailed;

    void SetLife(object value)
    {
        var effects = Many(value);
        if (effects.Count == 0)
        {
            EndLife();
            return;
        }
        if (lifeFailed) return;
        try
        {
            if (life == null)
            {
                life = new LifeWindow();
                life.Join(Native.GetParent(Handle));
            }
            PlaceLife();
            life.Play(effects, Size);
            life.ShowIt(!covered);
        }
        catch (Exception problem) // an older Windows: the picture simply stays still
        {
            lifeFailed = true;
            Program.Log("moving wallpaper " + problem.Message);
            EndLife();
        }
    }

    void EndLife()
    {
        if (life == null) return;
        life.Dispose();
        life = null;
    }

    void PlaceLife()
    {
        if (life == null) return;
        var at = new Native.POINT();
        Native.ClientToScreen(Handle, ref at);
        Native.ScreenToClient(Native.GetParent(Handle), ref at);
        life.PlaceAt(new Point(at.X, at.Y), Size);
    }

    // `value`: the places of the widgets, as parts of the page from 0 to 1.
    void LeaveOutOfLife(object value)
    {
        if (life == null) return;
        life.LeaveOut(Many(value).Select(its => Rectangle.FromLTRB(
            Along(its, "left", Width), Along(its, "top", Height), Along(its, "right", Width), Along(its, "bottom", Height))));
    }

    static int Along(Dictionary<string, object> place, string side, int length)
    {
        return (int)Math.Round(Convert.ToDouble(place[side]) * length);
    }

    static List<Dictionary<string, object>> Many(object value)
    {
        return (value as IEnumerable ?? new object[0]).OfType<Dictionary<string, object>>().ToList();
    }
}
