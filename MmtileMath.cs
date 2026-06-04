using System.Globalization;
using System.Text.RegularExpressions;

namespace MmtileFinder;

/// <summary>
/// Pure math + parsing logic for MaNGOS/Recast mmtile files.
/// All coordinates are in yards (WoW world space, X/Z horizontal, Y vertical).
/// Tile size is 533.333 yards (exactly 1600/3).
/// </summary>
public static class MmtileMath
{
    public const double TileSize = 533.3333333;
    public const double Origin = 32.0;     // tile (32,32) is centered on (0,0)
    public const int    MaxTiles = 64;     // 0..63

    // Well-known continent map IDs (WotLK 3.3.5a).
    private static readonly Dictionary<string, int> s_knownMaps = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Azeroth"]         = 0,
        ["EasternKingdoms"] = 0,
        ["EK"]              = 0,
        ["Kalimdor"]        = 1,
        ["KAL"]             = 1,
        ["Outland"]         = 530,
        ["Northrend"]       = 571,
        ["NR"]              = 571,
        ["EbonHold"]        = 609,
    };

    private static readonly Dictionary<int, string> s_mapNames = new()
    {
        [0]   = "Eastern Kingdoms",
        [1]   = "Kalimdor",
        [530] = "Outland",
        [571] = "Northrend",
        [609] = "Ebon Hold",
    };

    public static string? GetMapName(int mapId) =>
        s_mapNames.TryGetValue(mapId, out var n) ? n : null;

    public static int? GetMapId(string name) =>
        s_knownMaps.TryGetValue(name, out var id) ? id : null;

    public record struct TileCoord(int MapId, int TileX, int TileY)
    {
        public string FileName => $"{MapId:D3}{TileX:D2}{TileY:D2}.mmtile";

        public string MangosStyleName
        {
            get
            {
                var name = GetMapName(MapId) ?? $"Map{MapId}";
                return $"{name}_{TileY:D2}_{TileX:D2}";
            }
        }
    }

    public record struct WorldTile(int MapId, int MinX, int MinY, int MaxX, int MaxY)
    {
        public int SizeX => MaxX - MinX;
        public int SizeY => MaxY - MinY;
    }

    // -- Core conversions -----------------------------------------------------

    public static int XToTileX(double x) => (int)Math.Floor(Origin - x / TileSize);
    public static int YToTileY(double y) => (int)Math.Floor(Origin - y / TileSize);
    public static double TileXToX(int tx) => (Origin - tx) * TileSize;
    public static double TileYToY(int ty) => (Origin - ty) * TileSize;

    public static TileCoord FromWorld(double x, double y, int mapId) =>
        new(mapId, XToTileX(x), YToTileY(y));

    public static WorldTile GetWorldBounds(TileCoord c) => new(
        c.MapId,
        MinX: (int)Math.Floor(TileXToX(c.TileX + 1)),   // tileX=33 covers x in [-533, 0)
        MinY: (int)Math.Floor(TileYToY(c.TileY + 1)),
        MaxX: (int)Math.Ceiling(TileXToX(c.TileX)),
        MaxY: (int)Math.Ceiling(TileYToY(c.TileY)));

    // -- Parsing -------------------------------------------------------------

    /// <summary>
    /// Tries to parse any of the supported user inputs.
    /// Supported:
    ///   - "Kalimdor_40_33"          (MaNGOS extractor convention, Y then X)
    ///   - "Kalimdor 40 33"
    ///   - "1_33_40" or "1 33 40"    (numeric map, X then Y)
    ///   - "0013340" or "0013340.mmtile"   (raw mmtile name, X then Y)
    ///   - "-571 -4236"  /  "x=-571, y=-4236, map=1"   (world coords)
    /// </summary>
    public static bool TryParse(string raw, int defaultMapId, out TileCoord tile, out string note)
    {
        tile = default;
        note = "";
        if (string.IsNullOrWhiteSpace(raw)) return false;

        var input = raw.Trim();

        // Raw mmtile filename (with or without extension)
        if (TryParseFileName(input, out tile))
        {
            note = "Parsed as mmtile filename.";
            return true;
        }

        // World coordinates: "x y" or "x,y" or "x=..., y=..., map=..."
        if (TryParseWorldCoords(input, out var x, out var y, out var mapHint))
        {
            var mapId = mapHint ?? defaultMapId;
            tile = FromWorld(x, y, mapId);
            note = $"World coords (X={x:0.##}, Y={y:0.##}) → tile (X={tile.TileX}, Y={tile.TileY}).";
            return true;
        }

        // Tokenized: "Name a b"  or  "Map a b"
        var parts = Regex.Split(input, @"[_\s,]+")
                         .Where(p => p.Length > 0).ToArray();
        if (parts.Length == 0) return false;

        int a, b;
        if (parts.Length == 2 && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out a)
                             && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out b))
        {
            // "map tileX tileY" -> only 2 parts? treat as "name a b" but ambiguous;
            // fall through to next branch.
        }

        if (parts.Length >= 3)
        {
            // First token: map identifier (name or number)
            int mapId;
            if (int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out mapId))
            {
                // numeric
            }
            else if (GetMapId(parts[0]) is int known)
            {
                mapId = known;
            }
            else
            {
                return false;
            }

            if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out a) ||
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out b))
                return false;

            // Disambiguate order: in MaNGOS extractor output the name is "Name_tileY_tileX"
            // (Y first, then X), but a numeric prefix is "map_tileX_tileY" (X first, then Y).
            if (int.TryParse(parts[0], out _))
            {
                tile = new TileCoord(mapId, a, b);
                note = "Numeric map: order is tileX then tileY.";
            }
            else
            {
                tile = new TileCoord(mapId, b, a); // MaNGOS name: _Y_X
                note = "Continent name: order is tileY then tileX (MaNGOS convention).";
            }
            return true;
        }

        if (parts.Length == 2 &&
            int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out a) &&
            int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out b))
        {
            tile = new TileCoord(defaultMapId, a, b);
            note = "Two numbers: assumed tileX, tileY on the current map.";
            return true;
        }

        return false;
    }

    private static bool TryParseFileName(string s, out TileCoord tile)
    {
        tile = default;
        var stem = s.EndsWith(".mmtile", StringComparison.OrdinalIgnoreCase)
            ? s[..^7]
            : s;

        // Expect 7 digits: 3 for map, 2 for tileX, 2 for tileY.
        if (stem.Length != 7) return false;
        if (!stem.All(char.IsDigit)) return false;

        if (!int.TryParse(stem[..3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var map)) return false;
        if (!int.TryParse(stem.Substring(3, 2), NumberStyles.Integer, CultureInfo.InvariantCulture, out var tx)) return false;
        if (!int.TryParse(stem.Substring(5, 2), NumberStyles.Integer, CultureInfo.InvariantCulture, out var ty)) return false;

        tile = new TileCoord(map, tx, ty);
        return true;
    }

    private static bool TryParseWorldCoords(string s, out double x, out double y, out int? mapId)
    {
        x = 0; y = 0; mapId = null;

        // "x=.., y=.., map=.."
        var labeled = Regex.Match(s, @"(?ix)
            x\s*=\s*(-?\d+(?:\.\d+)?)\s*,
            \s*y\s*=\s*(-?\d+(?:\.\d+)?)\s*
            (?:,\s*map\s*=\s*(\d+))?",
            RegexOptions.IgnorePatternWhitespace);
        if (labeled.Success)
        {
            x = double.Parse(labeled.Groups[1].Value, CultureInfo.InvariantCulture);
            y = double.Parse(labeled.Groups[2].Value, CultureInfo.InvariantCulture);
            if (labeled.Groups[3].Success)
                mapId = int.Parse(labeled.Groups[3].Value, CultureInfo.InvariantCulture);
            return true;
        }

        // Bare "x y" with optional ",map"
        var bare = Regex.Match(s, @"^\s*(-?\d+(?:\.\d+)?)\s*[,\s]\s*(-?\d+(?:\.\d+)?)\s*$");
        if (bare.Success)
        {
            x = double.Parse(bare.Groups[1].Value, CultureInfo.InvariantCulture);
            y = double.Parse(bare.Groups[2].Value, CultureInfo.InvariantCulture);
            return true;
        }
        return false;
    }
}
