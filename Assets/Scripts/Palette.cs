using UnityEngine;

// ART BIBLE — "Midnight Arcade"
// Style:   Flat-shaded neon pinball cabinet: glossy ink-black playfield, every rail and bumper a
//          glowing tube; if it scores, it lights.
// Palette: the fields below. Every color in the game reads from here — never a literal Color.
// Mood:    No sun. A dim cool overhead key; emissive rails, bumpers and the ball carry the frame.
public static class Palette
{
    public static readonly Color Playfield = Hex("#10142B");   // deep ink — table surface
    public static readonly Color Rails     = Hex("#2B2F66");   // indigo — walls, cabinet body
    public static readonly Color Primary   = Hex("#22E0FF");   // electric cyan — pop bumpers, rail glow
    public static readonly Color Secondary = Hex("#FF3D9A");   // hot pink — slingshots, flippers
    public static readonly Color Props     = Hex("#8C5BFF");   // violet — posts, lane guides
    public static readonly Color Shadow    = Hex("#070912");   // abyss — background, scrims
    public static readonly Color Accent    = Hex("#FFD84A");   // gold — score, ball glow, milestones
    public static readonly Color Light     = Hex("#D9E2F2");   // steel white — ball chrome, body text

    public static readonly Color KeyLight  = Hex("#CFE6FF");   // cool dim key
    public static readonly Color AmbientSky    = Hex("#2A3A73");
    public static readonly Color AmbientEquator = Hex("#1A1E3D");
    public static readonly Color AmbientGround = Hex("#140C1C");

    public static Color WithAlpha(Color c, float a) { c.a = a; return c; }

    static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out var c);
        return c;
    }
}
