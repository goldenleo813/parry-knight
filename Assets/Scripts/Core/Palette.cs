using UnityEngine;

namespace ParryKnight
{
    // Art bible — "Moonlit Keep"
    // Style:   Flat silhouette duel on a castle rampart: every gameplay shape carries a dark outline,
    //          the only warm color on screen is the parry spark.
    // Palette: (below) one dusk-violet family, gold for "you can parry this", red for "you can't".
    // Mood:    A cold moon behind the keep; cool violet shadows, gold sparks are the light source.
    //
    // Every color in the project reads from here — sprites, particles, UI, text.
    public static class Palette
    {
        public static readonly Color SkyTop        = Hex("#1B1B33"); // dusk indigo
        public static readonly Color SkyBottom     = Hex("#4A3A63"); // horizon violet
        public static readonly Color KeepFar       = Hex("#2A2442"); // distant towers
        public static readonly Color KeepNear      = Hex("#221C36"); // near towers
        public static readonly Color Floor         = Hex("#2B2438"); // rampart stone
        public static readonly Color FloorEdge     = Hex("#5A4A6E"); // stone lip
        public static readonly Color Moon          = Hex("#E9E2F5"); // cold moon
        public static readonly Color KnightPrimary = Hex("#E8DCC2"); // bone-white armor
        public static readonly Color KnightCape    = Hex("#6C8EBF"); // steel-blue cape
        public static readonly Color BossPrimary   = Hex("#7A2E3B"); // oxblood plate
        public static readonly Color BossSecondary = Hex("#C9A46A"); // tarnished gold trim
        public static readonly Color Shadow        = Hex("#120F1E"); // outline / scrim
        public static readonly Color Accent        = Hex("#FFD45A"); // parry spark gold
        public static readonly Color Danger        = Hex("#FF5A4E"); // unblockable red
        public static readonly Color TextLight     = Hex("#F2E9D8"); // UI text
        public static readonly Color PanelDark     = Hex("#1A1529"); // UI panels

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}
