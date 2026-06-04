<p align="center">
  <img src="image.webp" alt="MmtileFinder screenshot" width="900"/>
</p>

# MmtileFinder

Small WPF tool to find a `.mmtile` file (MaNGOS / Recast) without
reaching for the calculator every time.

Pick your `mmaps` folder, type something like `Kalimdor_40_33` or
`-571 -4236`, and the tool tells you which file to open.

## Run

```bash
dotnet run
```

That's it. No setup, no exotic dependencies.

## What you can type in the search box

| Input                     | Meaning                                                   |
|---------------------------|-----------------------------------------------------------|
| `Kalimdor_40_33`          | continent name, **Y_X** order (MaNGOS extractor style)   |
| `1_33_40`                 | numeric map, **X_Y** order                                |
| `0013340.mmtile`          | raw filename                                              |
| `-571 -4236`              | world coordinates (uses the selected map)                 |
| `x=-571, y=-4236, map=1`  | same, with explicit map                                   |

Each search shows the requested tile + its 8 neighbours, with for
each: present / missing in the folder, X/Y bounds in yards, full
path. Double-click a row to open Windows Explorer on the file.

Maps present in the folder are auto-detected and listed in the
dropdown.

## Notes

- `SIZE = 533.333 yards` (1600/3). Tile (32, 32) is centered on (0, 0).
- mmtile filename format: `MAP(3 digits) + tileX(2) + tileY(2) + ".mmtile"`.
- Example: `Kalimdor_40_33` (Y_X) → `0013340.mmtile`.

## License

MIT, do whatever you want with it.
