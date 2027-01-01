// Where each window's card goes in the switcher: in centred rows, with the pictures as large as the room allows.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

class SwitchCard : IDisposable
{
    public IntPtr Window;
    public string Title;
    public LivePicture Picture;
    public Rectangle Cell, Frame; // the whole card, and where its picture belongs
    public Rectangle From, Now; // where the picture started moving, and where it is
    public Rectangle Drawn; // Now, or a little larger for the chosen one
    public float Lift; // how far it has been chosen, from 0 to 1
    public bool Minimized;

    public void Dispose()
    {
        if (Picture != null) Picture.Dispose();
        Picture = null;
    }
}

static class SwitchLayout
{
    const int Edge = 14, Below = 36, Gap = 4, Shortest = 56; // at 100%
    const float Narrowest = 1.05f, Widest = 2.1f; // of a picture, compared with its height

    // title: the height kept free above each picture. Below it there is room for the icon on its lower edge.
    // Places the cards from 0,0 and gives the size they take together.
    public static Size Arrange(List<SwitchCard> cards, Size room, float scale, int tallest, int title)
    {
        int shortest = (int)(Shortest * scale), height = (int)(tallest * scale);
        var rows = Rows(cards, room.Width, height, scale);
        while (height > shortest && HeightOf(rows, height, scale, title) > room.Height)
        {
            height = height * 95 / 100;
            rows = Rows(cards, room.Width, height, scale);
        }
        rows = Even(cards, rows, room.Width, height, scale);
        int width = rows.Max(row => WidthOf(row, height, scale)), gap = (int)(Gap * scale), y = 0;
        foreach (var row in rows)
        {
            int x = (width - WidthOf(row, height, scale)) / 2;
            foreach (var card in row)
            {
                Place(card, x, y, height, scale, title);
                x = card.Cell.Right + gap;
            }
            y += CellHeight(height, scale, title) + gap;
        }
        return new Size(width, y - gap);
    }

    static void Place(SwitchCard card, int x, int y, int height, float scale, int title)
    {
        int edge = (int)(Edge * scale);
        card.Cell = new Rectangle(x, y, CellWidth(card, height, scale), CellHeight(height, scale, title));
        var space = new Rectangle(x + edge, y + title, card.Cell.Width - 2 * edge, height);
        card.Frame = space;
        if (!card.Picture.Usable) return;
        var size = card.Picture.Size;
        float shrink = Math.Min(1, Math.Min((float)space.Width / size.Width, (float)space.Height / size.Height));
        int width = (int)(size.Width * shrink), tall = (int)(size.Height * shrink);
        card.Frame = new Rectangle(space.X + (space.Width - width) / 2, space.Y + (space.Height - tall) / 2, width, tall);
    }

    static List<List<SwitchCard>> Rows(List<SwitchCard> cards, int room, int height, float scale)
    {
        var rows = new List<List<SwitchCard>>();
        int left = 0;
        foreach (var card in cards)
        {
            int width = CellWidth(card, height, scale) + (int)(Gap * scale);
            if (rows.Count == 0 || width > left)
            {
                rows.Add(new List<SwitchCard>());
                left = room + (int)(Gap * scale);
            }
            rows[rows.Count - 1].Add(card);
            left -= width;
        }
        return rows;
    }

    // Narrows the room for as long as that adds no row, so the last one isn't left with a single window.
    static List<List<SwitchCard>> Even(List<SwitchCard> cards, List<List<SwitchCard>> rows, int room, int height, float scale)
    {
        int count = rows.Count;
        for (int narrower = room * 97 / 100; count > 1 && narrower > room / 3; narrower = narrower * 97 / 100)
        {
            var next = Rows(cards, narrower, height, scale);
            if (next.Count > count) break;
            rows = next;
        }
        return rows;
    }

    static int WidthOf(List<SwitchCard> row, int height, float scale)
    {
        return row.Sum(card => CellWidth(card, height, scale)) + (row.Count - 1) * (int)(Gap * scale);
    }

    static int HeightOf(List<List<SwitchCard>> rows, int height, float scale, int title)
    {
        return rows.Count * CellHeight(height, scale, title) + (rows.Count - 1) * (int)(Gap * scale);
    }

    static int CellHeight(int height, float scale, int title) { return height + title + (int)(Below * scale); }

    static int CellWidth(SwitchCard card, int height, float scale)
    {
        float shape = card.Picture.Usable ? (float)card.Picture.Size.Width / card.Picture.Size.Height : Widest;
        return (int)(Math.Max(Narrowest, Math.Min(Widest, shape)) * height) + 2 * (int)(Edge * scale);
    }
}
