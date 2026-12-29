using Godot;
using Redline.Sim;

namespace Redline.Game;

public partial class WorldView
{
    private void DrawClimb()
    {
        var w = World;
        void Rail(int x, int y, int tiles, Color accent)
        {
            DrawRect(new Rect2(x * 16, y * 16, tiles * 16, 8), PixelArt.Outline);
            DrawRect(new Rect2(x * 16, y * 16, tiles * 16, 2), accent);
            for (int i = 0; i < tiles * 2; i++)
                DrawRect(new Rect2(x * 16 + 2 + i * 8, y * 16 + 3, 4, 3), accent);
        }

        if (w.Level.At(72, 23) == Tile.Solid) Rail(64, 23, 14, PixelArt.Hazard);
        if (w.WavesLocked) Rail(72, 42, 6, PixelArt.Hazard);
        if (w.Level.At(72, 19) == Tile.Solid) Rail(72, 19, 5, PixelArt.Hazard);
        if (w.PileTile != 0) Rail(w.PileTile - 1, 17, 3, PixelArt.SteelLight);

        // Mark both lips and show the costly pitch's actual catch and return direction.
        Rail(68, 53, 2, PixelArt.Hazard);
        Rail(76, 53, 3, PixelArt.VisorGlint);
        Rail(68, 91, 2, PixelArt.Hazard);
        if (w.Room is 4 or 5 or 8 && w.Player.X >= 60 * Fx.Tile)
        {
            // Keep the warning off the launch lip and the flight path.
            int x = Camera.X + 36, y = Camera.Y + 270;
            DrawRect(new Rect2(x, y, 138, 47), PixelArt.Outline);
            PixelArt.DrawText(this, "DROP TO CATCH", new Vector2I(x + 6, y + 5), PixelArt.Hazard, 2);
            PixelArt.DrawText(this, $"< CAMP   {(Climb.CampFloor * Fx.Tile - w.Player.Y) / Fx.Tile}M", new Vector2I(x + 6, y + 22), PixelArt.VisorGlint, 2);
            DrawRect(new Rect2(x + 4, y + 38, 130, 3), PixelArt.SteelLight);
            for (int i = 0; i < 3; i++)
                PixelArt.DrawText(this, "V", new Vector2I(x + 120, y + 4 + i * 10), PixelArt.Hazard);
        }

        if (w.Room != 7 || w.Boss == null) return;
        var b = w.Boss;
        if (b.Telegraphing)
        {
            string action = b.State switch
            {
                Boss.RamWindup => "PLOW - JUMP",
                Boss.HopWindup => "SLAM - DASH",
                _ => "CAR - MOVE",
            };
            PixelArt.DrawText(this, action, new Vector2I(960 - PixelArt.TextWidth(action, 2) / 2, 144), PixelArt.Hazard, 2);
        }
        if (b.State == Boss.VolleyWindup || w.CarY > 0)
        {
            int x = (w.CarY > 0 ? w.CarX : b.HopTargetX) >> Fx.Shift;
            DrawRect(new Rect2(x - 23, 40, 46, 264), new Color(1, 0.2f, 0, 0.22f));
            DrawRect(new Rect2(x - 23, 300, 46, 4), PixelArt.Hazard);
            int y = w.CarY > 0 ? w.CarY >> Fx.Shift : 50;
            DrawRect(new Rect2(x - 23, y - 8, 46, 16), PixelArt.Outline);
            DrawRect(new Rect2(x - 21, y - 6, 42, 11), PixelArt.SpikeRed);
            DrawRect(new Rect2(x - 12, y - 13, 24, 7), PixelArt.SteelLight);
            foreach (int offset in new[] { -15, 9 })
                DrawRect(new Rect2(x + offset, y + 4, 7, 7), PixelArt.Outline);
        }
        if (w.BossDefeats == 0) return;
        Rail(44, 14, 18, PixelArt.VisorGlint);
        if (!w.ScrapBroken)
            for (int row = 10; row < 14; row++)
            {
                DrawRect(new Rect2(800, row * 16, 16, 16), PixelArt.Outline);
                DrawRect(new Rect2(802, row * 16 + 2, 12, 12), PixelArt.Orange);
                PixelArt.DrawText(this, "<", new Vector2I(804, row * 16 + 3), PixelArt.Outline, 2);
            }
        DrawRect(new Rect2(728, 180, 4, 44), PixelArt.SteelLight);
        DrawRect(new Rect2(722, 174, 16, 10), w.Finished ? PixelArt.VisorGlint : PixelArt.Hazard);
    }
}
