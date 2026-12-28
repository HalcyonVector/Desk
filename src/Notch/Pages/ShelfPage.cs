// Files dropped on the notch, to be dragged out somewhere else later, and the newest downloads.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

class ShelfPage : NotchPage
{
    const int PerRow = 5;
    const float Tile = 92, TileHeight = 98, Gap = 13, FirstRow = 94;
    static readonly RectangleF ShelfTab = new RectangleF(24, 54, 68, 28);
    static readonly RectangleF DownloadsTab = new RectangleF(98, 54, 132, 28);
    static readonly RectangleF AllArea = new RectangleF(394, 54, 72, 28);
    static readonly RectangleF ClearArea = new RectangleF(472, 54, 64, 28);
    static readonly RectangleF Empty = new RectangleF(24, FirstRow, Width - 2 * Side, TileHeight);

    readonly NotchShelf shelf;
    readonly Action stepAside;
    public bool Dropping; // files are being held over the notch
    bool downloads;

    public ShelfPage(NotchShelf shelf, Action stepAside)
    {
        this.shelf = shelf;
        this.stepAside = stepAside;
    }

    public override string Title { get { return "Shelf"; } }
    public override string Glyph { get { return "\uE8B7"; } }
    public override Color Accent { get { return Color.FromArgb(150, 196, 244); } }
    float Rows { get { return Shown.Count > PerRow ? 2 * TileHeight + Gap : TileHeight; } }
    public override float Height { get { return FirstRow + Rows + 18; } }

    List<string> Shown { get { return downloads ? shelf.Downloads : shelf.Files; } }

    public override void Opened() { shelf.Read(); }

    public void Drop(string[] files)
    {
        downloads = false;
        shelf.Put(files);
    }

    void Show(bool newest)
    {
        downloads = newest;
        Changed();
    }

    static RectangleF TileArea(int index)
    {
        float left = Side + index % PerRow * (Tile + Gap), top = FirstRow + index / PerRow * (TileHeight + Gap);
        return new RectangleF(left, top, Tile, TileHeight);
    }

    static RectangleF CrossArea(int index)
    {
        var tile = TileArea(index);
        return new RectangleF(tile.Right - 25, tile.Y + 3, 22, 22);
    }

    // What lies on top comes last.
    public override void AddButtons(List<NotchButton> all)
    {
        Add(all, ShelfTab, delegate { Show(false); });
        Add(all, DownloadsTab, delegate { Show(true); });
        for (int i = 0; i < Shown.Count; i++)
        {
            string file = Shown[i];
            all.Add(new NotchButton
            {
                Area = TileArea(i),
                Click = delegate { Open(file); },
                Files = delegate { return new[] { file }; },
            });
            if (!downloads) Add(all, CrossArea(i), delegate { shelf.Take(file); });
        }
        if (downloads || shelf.Files.Count == 0) return;
        all.Add(new NotchButton { Area = AllArea, Files = delegate { return shelf.Files.ToArray(); } });
        Add(all, ClearArea, shelf.Clear);
    }

    void Open(string file)
    {
        stepAside();
        try { System.Diagnostics.Process.Start(file); }
        catch (Exception problem) { Program.Log("shelf open " + problem.Message); } // no app for it, or it has just gone
    }

    public override void Draw(NotchPen pen)
    {
        pen.Chip(ShelfTab, "Shelf", !downloads);
        pen.Chip(DownloadsTab, "New downloads", downloads);
        if (Dropping || Shown.Count == 0)
        {
            DrawEmpty(pen);
            return;
        }
        if (!downloads)
        {
            pen.Chip(AllArea, "Drag all", false);
            pen.Chip(ClearArea, "Clear", false);
        }
        for (int i = 0; i < Shown.Count; i++) DrawTile(pen, i);
    }

    void DrawEmpty(NotchPen pen)
    {
        if (Dropping) pen.Fill(Empty, 14, Color.FromArgb(36, pen.Accent));
        pen.Outline(Empty, 14, Dropping ? pen.Accent : Color.FromArgb(70, 255, 255, 255), true);
        string first = Dropping ? "Let go to keep them here" : downloads ? "No downloads yet" : "Drop files here";
        string second = "They stay in their own folder. Drag them out when you need them";
        if (downloads && !Dropping) second = "The five newest show here";
        var firstLine = new RectangleF(Empty.X, Empty.Y + 26, Empty.Width, 24);
        var secondLine = new RectangleF(Empty.X, Empty.Y + 50, Empty.Width, 20);
        pen.Write(first, pen.Strong, NotchPen.White, firstLine, NotchPen.Middle);
        pen.Write(second, pen.Small, NotchPen.Quiet, secondLine, NotchPen.Middle);
    }

    void DrawTile(NotchPen pen, int index)
    {
        string file = Shown[index];
        var area = TileArea(index);
        bool overCross = !downloads && pen.IsOver(CrossArea(index)), over = pen.IsOver(area) || overCross;
        pen.Fill(area, 12, over ? NotchPen.Soft : NotchPen.Faint);
        var preview = shelf.PreviewOf(file);
        var place = new RectangleF(area.X + 18, area.Y + 8, 56, 56);
        if (preview != null) pen.Picture(preview, place, 6);
        else pen.Write("\uE8A5", pen.BigGlyph, NotchPen.Quiet, place, NotchPen.Middle);
        var name = new RectangleF(area.X + 6, area.Y + 68, area.Width - 12, 20);
        pen.Write(Path.GetFileName(file), pen.Small, NotchPen.White, name, NotchPen.Middle);
        if (!over || downloads) return;
        pen.Fill(CrossArea(index), 11, overCross ? NotchPen.Red : Color.FromArgb(200, 40, 48, 50));
        var ink = overCross ? NotchPen.Dark : NotchPen.White;
        pen.Write("\uE8BB", pen.SmallGlyph, ink, CrossArea(index), NotchPen.Middle);
    }
}
