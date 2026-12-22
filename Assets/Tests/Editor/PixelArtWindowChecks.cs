#if UNITY_EDITOR
using System;
using DesktopWindowPrototype;
using UnityEditor;
using UnityEngine;

public static class PixelArtWindowChecks
{
    [MenuItem("Tools/Transparent Window/Run Pixel Art Layout Checks")]
    public static void RunChecks()
    {
        ValidateLayout();
        UnityEngine.Debug.Log("Pixel art window layout checks passed: scales 1-3, square monitor limits, odd sizes and cropped art.");
    }

    // Kept free of Editor/native calls so the same checks can run outside Unity.
    public static void ValidateLayout()
    {
        var art = new Vector2Int(512, 512);
        for (int scale = 1; scale <= 3; scale++)
            Expect(art, 1.5f, scale, new Vector2Int(8192, 8192), new Vector2Int(768 * scale, 768 * scale));
        Expect(art, 1f, 2, new Vector2Int(8192, 8192), new Vector2Int(1024, 1024));
        Expect(art, 1.5f, 2, new Vector2Int(1920, 1080), new Vector2Int(1080, 1080));
        Expect(art, 1.5f, 3, new Vector2Int(1920, 1080), new Vector2Int(1080, 1080));
        Expect(art, 1.5f, 3, new Vector2Int(1080, 1920), new Vector2Int(1080, 1080));
        Expect(art, 1.5f, 3, new Vector2Int(2560, 1440), new Vector2Int(1440, 1440));
        Expect(art, 1.5f, 2, new Vector2Int(1920, 1039), new Vector2Int(1039, 1039));
        Expect(art, 1.5f, 1, new Vector2Int(1366, 728), new Vector2Int(728, 728));
        Expect(art, 1.5f, 1, new Vector2Int(320, 240), new Vector2Int(240, 240));
        Expect(new Vector2Int(320, 180), 1.5f, 2, new Vector2Int(2560, 1440), new Vector2Int(960, 960));

        // The window is always square and never extends beyond the monitor.
        // Full art remains visible whenever the limiting monitor side allows it.
        for (int scale = 1; scale <= 3; scale++)
            for (int extraWidth = 0; extraWidth <= 620; extraWidth += 31)
                for (int extraHeight = 0; extraHeight <= 620; extraHeight += 37)
                {
                    var available = new Vector2Int(512 * scale + extraWidth, 512 * scale + extraHeight);
                    Vector2Int size = PixelArtWindowController.CalculateWindowSize(art, 1.5f, scale, available);
                    Require(size.x == size.y, "The window is not square.");
                    Require(size.x <= available.x && size.y <= available.y, "Window exceeds the monitor.");
                    Require(size.x >= 512 * scale && size.y >= 512 * scale, "The art canvas was clipped to preserve VFX padding.");
                    Require(size.x <= 768 * scale && size.y <= 768 * scale, "Padding exceeded its requested size.");
                    if (size.x < 768 * scale)
                        Require(size.x == Mathf.Min(available.x, available.y), "Capped window does not use the shorter monitor side.");
                }
    }

    private static void Expect(Vector2Int art, float padding, int scale, Vector2Int available, Vector2Int expected)
    {
        Vector2Int actual = PixelArtWindowController.CalculateWindowSize(art, padding, scale, available);
        Require(actual == expected, "Expected " + expected.x + "x" + expected.y + ", got " + actual.x + "x" + actual.y + ".");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
#endif
