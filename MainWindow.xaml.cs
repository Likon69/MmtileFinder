using System.IO;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using static MmtileFinder.MmtileMath;

namespace MmtileFinder;

public partial class MainWindow : Window
{
    private List<TileRecord> _current = new();

    public MainWindow()
    {
        InitializeComponent();

        // Pre-fill with the user's known mmaps directory if it exists.
        var defaultPath = @"C:\Users\Texy6\Desktop\newhcb\CopilotBuddy\bin\Debug\net10.0-windows7.0\mmaps";
        if (Directory.Exists(defaultPath))
            FolderBox.Text = defaultPath;
    }

    private int GetDefaultMapId() =>
        (MapBox.SelectedItem as MapItem)?.Id
        ?? (MapBox.ItemsSource as IEnumerable<MapItem>)?.FirstOrDefault()?.Id
        ?? 1;

    // -- Events --------------------------------------------------------------

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        // Use OpenFolderDialog (built into .NET 8+ / WPF).
        var dlg = new OpenFolderDialog
        {
            Title = "Select the mmaps directory",
            InitialDirectory = Directory.Exists(FolderBox.Text) ? FolderBox.Text : null,
        };
        if (dlg.ShowDialog(this) == true)
            FolderBox.Text = dlg.FolderName;
    }

    private void FolderBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        RefreshMapList();
    }

    /// <summary>
    /// Scans the folder, finds every distinct mapId present in the .mmtile filenames,
    /// and repopulates the map combobox. Keeps the previous selection when possible.
    /// </summary>
    private void RefreshMapList()
    {
        var prev = (MapBox.SelectedItem as MapItem)?.Id;

        if (!Directory.Exists(FolderBox.Text))
        {
            StatusText.Text = "Folder does not exist.";
            return;
        }

        var files = LoadMmtiles(FolderBox.Text);

        // Extract distinct map IDs from filenames like "0013339.mmtile" -> mapId=1.
        var mapIds = files
            .Select(f =>
            {
                var stem = f.EndsWith(".mmtile", StringComparison.OrdinalIgnoreCase) ? f[..^7] : f;
                return (stem.Length == 7 && stem.All(char.IsDigit) && int.TryParse(stem.AsSpan(0, 3), out var m)) ? m : -1;
            })
            .Where(m => m >= 0)
            .Distinct()
            .OrderBy(m => m)
            .ToList();

        MapBox.ItemsSource = mapIds
            .Select(m => new MapItem(m, MmtileFinder.MmtileMath.GetMapName(m)))
            .ToList();

        // Restore previous selection, else pick the first entry.
        if (prev is int p && mapIds.Contains(p))
            MapBox.SelectedValue = p;
        else
            MapBox.SelectedIndex = 0;

        var totalTiles = files.Count;
        var mapsLabel = mapIds.Count == 1 ? "map" : "maps";
        StatusText.Text = $"Folder OK — {totalTiles} mmtile file(s) across {mapIds.Count} {mapsLabel}.";
    }

    public record MapItem(int Id, string? Name)
    {
        public string Display => Name is null ? $"Map {Id}" : $"{Name} ({Id})";
        public override string ToString() => Display;
    }

    private void QueryBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Find_Click(sender, e);
    }

    private void Find_Click(object sender, RoutedEventArgs e)
    {
        var folder = FolderBox.Text;
        if (!Directory.Exists(folder))
        {
            MessageBox.Show(this, "Pick a valid mmaps folder first.", "Mmtile Finder",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var query = QueryBox.Text.Trim();
        if (string.IsNullOrEmpty(query))
        {
            MessageBox.Show(this, "Type a search query (e.g. 'Kalimdor_40_33' or '-571 -4236').",
                "Mmtile Finder", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var defaultMap = GetDefaultMapId();
        if (!TryParse(query, defaultMap, out var tile, out var note))
        {
            StatusText.Text = $"Could not parse '{query}'.";
            MessageBox.Show(this, $"Could not parse '{query}'.\n\n" +
                "Examples:\n  Kalimdor_40_33\n  1_33_40\n  0013340.mmtile\n  -571 -4236",
                "Mmtile Finder", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var all = LoadMmtiles(folder);
        var present = all.Any(f => string.Equals(f, tile.FileName, StringComparison.OrdinalIgnoreCase));

        // Always show the requested tile first, then a few neighbours.
        var record = new TileRecord(tile, present ? "FOUND" : "MISSING",
            present ? "in folder" : "not in folder");
        var neighbors = NeighborsOf(tile).Select(t => new TileRecord(t,
            all.Any(f => string.Equals(f, t.FileName, StringComparison.OrdinalIgnoreCase))
                ? "FOUND" : "MISSING",
            "neighbour")).ToList();

        _current = new List<TileRecord> { record };
        _current.AddRange(neighbors);
        ResultsView.ItemsSource = _current;
        ResultsView.SelectedIndex = 0;
        UpdateDetail(record);

        StatusText.Text = $"{note}  →  {tile.FileName}  ({(present ? "present" : "absent")})";
    }

    private void ListAll_Click(object sender, RoutedEventArgs e)
    {
        var folder = FolderBox.Text;
        if (!Directory.Exists(folder))
        {
            MessageBox.Show(this, "Pick a valid mmaps folder first.", "Mmtile Finder",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var files = LoadMmtiles(folder);
        _current = files
            .Select(f => BuildRecordFromFileName(f, "FOUND", "in folder"))
            .OrderBy(r => r.Tile.MapId).ThenBy(r => r.Tile.TileX).ThenBy(r => r.Tile.TileY)
            .ToList();

        ResultsView.ItemsSource = _current;
        StatusText.Text = $"{_current.Count} mmtile file(s) listed.";
        DetailText.Text = "Use search to filter.";
    }

    private void ResultsView_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (ResultsView.SelectedItem is TileRecord r) UpdateDetail(r);
    }

    private void ResultsView_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ResultsView.SelectedItem is TileRecord r && r.Status == "FOUND" && Directory.Exists(FolderBox.Text))
        {
            var path = Path.Combine(FolderBox.Text, r.FileName);
            if (File.Exists(path))
            {
                System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{path}\"");
            }
        }
    }

    // -- Helpers -------------------------------------------------------------

    private static List<string> LoadMmtiles(string folder) =>
        Directory.EnumerateFiles(folder, "*.mmtile")
                .Select(Path.GetFileName)
                .Where(n => n is not null)
                .Cast<string>()
                .ToList();

    private static TileRecord BuildRecordFromFileName(string fileName, string status, string note)
    {
        var stem = fileName.EndsWith(".mmtile", StringComparison.OrdinalIgnoreCase)
            ? fileName[..^7] : fileName;
        if (stem.Length == 7 && stem.All(char.IsDigit) &&
            int.TryParse(stem[..3], out var map) &&
            int.TryParse(stem.Substring(3, 2), out var tx) &&
            int.TryParse(stem.Substring(5, 2), out var ty))
        {
            return new TileRecord(new TileCoord(map, tx, ty), status, note);
        }
        // Unknown filename, surface it raw.
        return new TileRecord(new TileCoord(0, 0, 0), status, note) { RawName = fileName };
    }

    private static IEnumerable<TileCoord> NeighborsOf(TileCoord c)
    {
        for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
                if (dx != 0 || dy != 0)
                {
                    var nx = c.TileX + dx;
                    var ny = c.TileY + dy;
                    if (nx >= 0 && nx < MaxTiles && ny >= 0 && ny < MaxTiles)
                        yield return new TileCoord(c.MapId, nx, ny);
                }
    }

    private void UpdateDetail(TileRecord r)
    {
        var bounds = GetWorldBounds(r.Tile);
        var path = Directory.Exists(FolderBox.Text)
            ? Path.Combine(FolderBox.Text, r.FileName)
            : "(no folder)";

        DetailText.Text =
            $"mmtile file : {r.FileName}\n" +
            $"MaNGOS name : {r.MangosName}\n" +
            $"World X     : [{bounds.MinX}, {bounds.MaxX})  ({(bounds.MaxX - bounds.MinX)} yards)\n" +
            $"World Y     : [{bounds.MinY}, {bounds.MaxY})  ({(bounds.MaxY - bounds.MinY)} yards)\n" +
            $"Status      : {r.Status}  ({r.Note})\n" +
            $"Full path   : {path}";
    }
}

public class TileRecord
{
    public TileCoord Tile { get; }
    public string Status { get; set; }
    public string Note   { get; set; }
    public string? RawName { get; set; }

    public TileRecord(TileCoord tile, string status, string note)
    {
        Tile = tile; Status = status; Note = note;
    }

    public string FileName   => RawName ?? Tile.FileName;
    public string MangosName => RawName ?? Tile.MangosStyleName;
    public string BoundsText
    {
        get
        {
            if (RawName != null) return "?";
            var b = GetWorldBounds(Tile);
            return $"X[{b.MinX},{b.MaxX})  Y[{b.MinY},{b.MaxY})";
        }
    }
}
