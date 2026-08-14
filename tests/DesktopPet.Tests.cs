using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

namespace DesktopPetFriends
{
    public static class PetLog
    {
        public static void WriteException(string context, Exception exception) { }
    }
}

internal static class DesktopPetTests
{
    private const int FrameWidth = 192;
    private const int FrameHeight = 208;
    private static int assertions;

    private static void Assert(bool condition, string message)
    {
        assertions++;
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static void TestDpiDragging()
    {
        int[] dpis = new int[] { 96, 120, 144, 192 };
        foreach (int dpi in dpis)
        {
            double dip = 137.25;
            double pixels = DesktopPetFriends.PetDragMath.DipToPixels(dip, dpi);
            double roundTrip = DesktopPetFriends.PetDragMath.PixelsToDip(pixels, dpi);
            Assert(Math.Abs(roundTrip - dip) < 0.0001,
                "DPI round trip failed at " + dpi);
        }

        DesktopPetFriends.PixelPoint grab = new DesktopPetFriends.PixelPoint(73, 119);
        DesktopPetFriends.PixelPoint cursor = new DesktopPetFriends.PixelPoint(2401, 901);
        DesktopPetFriends.PixelPoint target =
            DesktopPetFriends.PetDragMath.TargetWindowPixels(cursor, grab);
        Assert(target.X + grab.X == cursor.X && target.Y + grab.Y == cursor.Y,
            "Physical-pixel dragging separated cursor and pet");
    }

    private static void TestDisplayGuard()
    {
        DesktopPetFriends.PetScreenPosition result =
            DesktopPetFriends.PetDisplayGuard.Clamp(
                9000, -8000, 192, 208, -1920, 0, 5760, 2160, 64);
        Assert(result.Left <= 3840 - 64 && result.Top >= 0,
            "Off-screen recovery failed");

        DesktopPetFriends.PetScreenPosition bubbleWindow =
            DesktopPetFriends.PetDisplayGuard.ClampContent(
                100, -120, 300, 500,
                54, 120, 192, 208,
                0, 0, 1920, 1080, 64);
        Assert(Math.Abs(bubbleWindow.Top + 120) < 0.001,
            "Visible character cannot reach the screen top");
    }

    private static void TestSongMatching()
    {
        string expected = DesktopPetFriends.PetSongMatcher.Normalize("《半句再见》", "孙燕姿");
        Assert(expected == DesktopPetFriends.PetSongMatcher.Normalize(
            "01 孙燕姿-半句再见.flac", "孙燕姿"), "FLAC title match failed");
        Assert(expected == DesktopPetFriends.PetSongMatcher.Normalize(
            "孙燕姿 - 半句再见", "孙燕姿"), "tag title match failed");
        Assert(expected != DesktopPetFriends.PetSongMatcher.Normalize(
            "半句再见现场版", "孙燕姿"), "ambiguous title normalized as exact match");
    }

    private static int[] AlphaBounds(Bitmap bitmap, int frameIndex)
    {
        int originX = frameIndex % 8 * FrameWidth;
        int originY = frameIndex / 8 * FrameHeight;
        int minX = FrameWidth, minY = FrameHeight, maxX = -1, maxY = -1;
        for (int y = 0; y < FrameHeight; y++)
        for (int x = 0; x < FrameWidth; x++)
        {
            if (bitmap.GetPixel(originX + x, originY + y).A <= 8)
                continue;
            minX = Math.Min(minX, x); minY = Math.Min(minY, y);
            maxX = Math.Max(maxX, x); maxY = Math.Max(maxY, y);
        }
        return new int[] { minX, minY, maxX, maxY };
    }

    private static void TestSpriteSheet(string path)
    {
        using (Bitmap sheet = new Bitmap(path))
        {
            Assert(sheet.Width == 1536 && sheet.Height == 2288,
                "Unexpected sprite sheet dimensions: " + path);
            List<int[]> bounds = new List<int[]>();
            int nonEmpty = 0;
            for (int frame = 0; frame < 88; frame++)
            {
                int[] box = AlphaBounds(sheet, frame);
                bounds.Add(box);
                if (box[2] >= 0) nonEmpty++;
            }
            Assert(nonEmpty == 73, "Expected 73 populated frames, found " + nonEmpty);

            int neutralBottom = bounds[0][3];
            int[] actionAnchors = new int[]
            {
                0, 5, 24, 27, 32, 36, 40, 47, 48, 53,
                56, 61, 64, 69, 72, 79, 80, 87
            };
            foreach (int frame in actionAnchors)
            {
                Assert(bounds[frame][2] >= 0, "Missing action anchor frame " + frame);
                Assert(Math.Abs(bounds[frame][3] - neutralBottom) <= 8,
                    "Vertical action anchor drift at frame " + frame);
            }
        }
    }

    public static int Main(string[] args)
    {
        try
        {
            string root = args.Length == 0 ? Directory.GetCurrentDirectory() : args[0];
            TestDpiDragging();
            TestDisplayGuard();
            TestSongMatching();
            TestSpriteSheet(Path.Combine(root, "assets", "pet-spritesheet.png"));
            string haerinClassic = Path.Combine(
                root, "Haerin", "assets", "haerin-spritesheet.png");
            string haerinNightwalker = Path.Combine(
                root, "Haerin", "assets", "haerin-nightwalker-spritesheet.png");
            if (File.Exists(haerinClassic))
                TestSpriteSheet(haerinClassic);
            if (File.Exists(haerinNightwalker))
                TestSpriteSheet(haerinNightwalker);
            Console.WriteLine("PASS: " + assertions + " assertions");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine("FAIL: " + exception.Message);
            return 1;
        }
    }
}
