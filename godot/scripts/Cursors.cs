using System;
using System.Linq;
using Godot;

namespace HoloRts;

/// <summary>What the mouse looks like. Patrol and PatrolEnd: the first and the second point are chosen. Aid: for abilities that help the own side.</summary>
public enum Pointer { Arrow, Move, Attack, Patrol, PatrolEnd, Harvest, Cast, Aid, Place, Unload, Rally, Grab, Text }

/// <summary>The game's own mouse pointers. They are drawn by the system, so they never lag behind the hand. Every pointer takes the place of one
/// of the shapes a control can ask for; see ShapeOf.</summary>
public static class Cursors
{
    private static readonly Control.CursorShape[] Shapes =
    [
        Control.CursorShape.Arrow, Control.CursorShape.Move, Control.CursorShape.Cross, Control.CursorShape.CanDrop, Control.CursorShape.Forbidden, Control.CursorShape.Bdiagsize, Control.CursorShape.Wait,
        Control.CursorShape.Help, Control.CursorShape.Fdiagsize, Control.CursorShape.Vsize, Control.CursorShape.Hsize, Control.CursorShape.Drag, Control.CursorShape.Ibeam,
    ];

    public static Control.CursorShape ShapeOf(Pointer p) => Shapes[(int)p];

    /// <summary>C is the colour of the action, W white. A dark edge is added around everything. Spot: the pixel that clicks.</summary>
    private sealed record Art(string Color, Vector2I Spot, string[] Rows);

    private static readonly string[] Turns =
    [
        "          C    ",
        "          CC   ",
        " CCCCCCCCCCCC  ",
        "          CC   ",
        "          C    ",
        "               ",
        "               ",
        "       W       ",
        "               ",
        "               ",
        "    C          ",
        "   CC          ",
        "  CCCCCCCCCCCC ",
        "   CC          ",
        "    C          ",
    ];

    private static readonly Art[] All =
    [
        new("ffc53d", new(0, 0),
        [
            "C          ",
            "CC         ",
            "CWC        ",
            "CWWC       ",
            "CWWWC      ",
            "CWWWWC     ",
            "CWWWWWC    ",
            "CWWWWWWC   ",
            "CWWWWWWWC  ",
            "CWWWWCCCCC ",
            "CWWCWWC    ",
            "CWC CWWC   ",
            "CC  CWWC   ",
            "     CWWC  ",
            "      CC   ",
        ]),
        new("5fe07a", new(7, 7),
        [
            "       C       ",
            "     CCCCC     ",
            "      CCC      ",
            "       C       ",
            "               ",
            " C           C ",
            " CC         CC ",
            "CCCC   W   CCCC",
            " CC         CC ",
            " C           C ",
            "               ",
            "       C       ",
            "      CCC      ",
            "     CCCCC     ",
            "       C       ",
        ]),
        new("ff5044", new(7, 7),
        [
            "       C       ",
            "       C       ",
            "    CCCCCCC    ",
            "   C   C   C   ",
            "  C         C  ",
            "  C         C  ",
            "  C         C  ",
            "CCCC   W   CCCC",
            "  C         C  ",
            "  C         C  ",
            "  C         C  ",
            "   C   C   C   ",
            "    CCCCCCC    ",
            "       C       ",
            "       C       ",
        ]),
        new("5cc0ff", new(7, 7), Beside(Turns, [" W ", "WW ", " W ", " W ", "WWW"])),
        new("5cc0ff", new(7, 7), Beside(Turns, ["WW ", "  W", " W ", "W  ", "WWW"])),
        new("ffe04a", new(7, 7),
        [
            "CCCC       CCCC",
            "C             C",
            "C             C",
            "C      C      C",
            "      CCC      ",
            "     CCCCC     ",
            "    CCCCCCC    ",
            "    CCCWCCC    ",
            "    CCCCCCC    ",
            "     CCCCC     ",
            "      CCC      ",
            "C      C      C",
            "C             C",
            "C             C",
            "CCCC       CCCC",
        ]),
        new("c890ff", new(7, 7),
        [
            "       C       ",
            "       C       ",
            "      CWC      ",
            "   C  CWC  C   ",
            "    C     C    ",
            "               ",
            "  CC       CC  ",
            "CCWW   W   WWCC",
            "  CC       CC  ",
            "               ",
            "    C     C    ",
            "   C  CWC  C   ",
            "      CWC      ",
            "       C       ",
            "       C       ",
        ]),
        new("7dff9a", new(7, 7),
        [
            "CCCC       CCCC",
            "C             C",
            "C             C",
            "C     CCC     C",
            "      CCC      ",
            "      CCC      ",
            "   CCCCCCCCC   ",
            "   CCCCWCCCC   ",
            "   CCCCCCCCC   ",
            "      CCC      ",
            "      CCC      ",
            "C     CCC     C",
            "C             C",
            "C             C",
            "CCCC       CCCC",
        ]),
        new("ffa04a", new(7, 7),
        [
            "CCCCC     CCCCC",
            "CCCCC     CCCCC",
            "CC           CC",
            "CC           CC",
            "CC           CC",
            "               ",
            "               ",
            "       W       ",
            "               ",
            "               ",
            "CC           CC",
            "CC           CC",
            "CC           CC",
            "CCCCC     CCCCC",
            "CCCCC     CCCCC",
        ]),
        new("6ff0e0", new(7, 8),
        [
            "      CCC      ",
            "      CCC      ",
            "      CCC      ",
            "      CCC      ",
            "   CCCCCCCCC   ",
            "    CCCCCCC    ",
            "     CCCCC     ",
            "      CCC      ",
            "       W       ",
            "               ",
            "CC           CC",
            "CC           CC",
            "CCCCCCCCCCCCCCC",
        ]),
        new("5fe07a", new(1, 14),
        [
            "WWCCCC     ",
            "WWCCCCCCC  ",
            "WWCCCCCCCCC",
            "WWCCCCCCCCC",
            "WWCCCCCCCCC",
            "WWCCCCCCC  ",
            "WWCCCC     ",
            "WW         ",
            "WW         ",
            "WW         ",
            "WW         ",
            "WW         ",
            "WW         ",
            "WW         ",
            "WW         ",
        ]),
        new("ffc53d", new(7, 7),
        [
            "       C       ",
            "      CCC      ",
            "     CCCCC     ",
            "       W       ",
            "       W       ",
            "  C    W    C  ",
            " CC    W    CC ",
            "CCCWWWWWWWWWCCC",
            " CC    W    CC ",
            "  C    W    C  ",
            "       W       ",
            "       W       ",
            "     CCCCC     ",
            "      CCC      ",
            "       C       ",
        ]),
        new("ffc53d", new(2, 5), ["WW WW", "  W  ", "  W  ", "  W  ", "  W  ", "  W  ", "  W  ", "  W  ", "  W  ", "  W  ", "WW WW"]),
    ];

    /// <summary>A number to the right of the picture, halfway down.</summary>
    private static string[] Beside(string[] rows, string[] number) => [.. rows.Select((r, y) => r + (y - 5 is >= 0 and < 5 and var i ? "  " + number[i] : "     "))];

    /// <summary>A pixel of the picture is this many pixels of the screen, as in the rest of the interface.</summary>
    private static int _pixel;

    /// <summary>Call it again whenever the window has changed its size.</summary>
    public static void Fit(Window window)
    {
        if (DisplayServer.GetName() == "headless" || PixelView.ScaleFor(window.Size.Y) is var pixel && pixel == _pixel) return;
        _pixel = pixel;
        foreach (Pointer p in Enum.GetValues<Pointer>()) Put(p, ShapeOf(p));
        Put(Pointer.Arrow, Control.CursorShape.PointingHand);

        void Put(Pointer p, Control.CursorShape shape) => Input.SetCustomMouseCursor(ImageTexture.CreateFromImage(Draw(p, pixel)), (Input.CursorShape)(int)shape, (All[(int)p].Spot + Vector2I.One) * pixel + Vector2I.One * (pixel / 2));
    }

    /// <summary>One pixel wider on every side than its rows, because of the edge.</summary>
    public static Image Draw(Pointer p, int pixel)
    {
        Art a = All[(int)p];
        int w = a.Rows[0].Length, h = a.Rows.Length;
        Image image = Image.CreateEmpty(w + 2, h + 2, false, Image.Format.Rgba8);
        char At(int x, int y) => x >= 0 && y >= 0 && x < w && y < h ? a.Rows[y][x] : ' ';
        for (int y = -1; y <= h; y++)
            for (int x = -1; x <= w; x++)
            {
                char c = At(x, y);
                bool edge = c == ' ' && Enumerable.Range(0, 9).Any(i => At(x + i % 3 - 1, y + i / 3 - 1) != ' ');
                if (c != ' ' || edge) image.SetPixel(x + 1, y + 1, edge ? Ui.Ink : c == 'W' ? Colors.White : new Color(a.Color));
            }
        image.Resize((w + 2) * pixel, (h + 2) * pixel, Image.Interpolation.Nearest);
        return image;
    }
}
