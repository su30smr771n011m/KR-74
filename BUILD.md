# Building the KR-74

You need the .NET SDK 8 or later and an installed Nuclear Option with BepInEx 5.

```
dotnet build KR74.csproj -c Release -p:GameDir="path to the Nuclear Option folder"
```

The result is `bin/KR74.dll`. It goes next to the other files of the release, in one folder inside `BepInEx/plugins`. The game's own libraries are only referenced, never copied. The DLL in the release was compiled with the C# compiler directly, from the same files with the same settings.

## Where things are

| File | Purpose |
|---|---|
| `Plugin.cs` | Start, id and version, settings, where the jet is offered |
| `Jet.cs`, `Graft.cs` | Turn a copy of the KR-67's prefab into the KR-74 with the lists of `KR74.json` |
| `Kitchen.cs` | First start: reads the KR-67's models and sheets back from the running game, keeps the results in `BepInEx/cache` |
| `Recipe.cs` | Builds the KR-74's models from the KR-67's with `KR74.recipe` |
| `Livery.cs` | Writes the livery kit when a player asks for it: model, sheets, layered file and map, from the game on that PC |
| `Paint.cs`, `Jpeg.cs`, `Pack.cs` | Mix the paint from `KR74.paint` and the KR-67's sheets, and pack it for the graphics card |
| `Files.cs` | Reads the files of this mod |
| `Arms.cs`, `Rack.cs` | Cannon and its belts, wing tip units, pods, launchers, racks and joined bays |
| `Show.cs` | Liveries, icons, status picture, radar picture |
| `RadarFaces.cs`, `Irst.cs`, `Eots.cs` | Three radar faces, infrared ball, sensor window under the nose |
| `EngineMap.cs`, `Spool.cs`, `EngineVoice.cs` | Thrust over speed and height, how fast the engines follow the throttle, their sound |
| `BigFlare.cs`, `FlareTubes.cs` | Large flares, and the tubes that go empty one by one |
| `CanopySeat.cs`, `CanopySheen.cs`, `TipLamp.cs`, `FollowRenderer.cs` | Canopy movement and sheen, lights and doors of the wing tips |
| `Aam30/` | The AAM-30 |

## How the parts of the game are used

No model or texture of the game is in this repository or in the release. `Plugin.Make` runs when the game has loaded its aircraft:

1. `Kitchen.Meshes` looks up the KR-67's models by name and reads them back from the graphics card. Numbers of points and triangles and a check sum of every model have to match, or the KR-74 is not added and a message says why.
2. `Recipe.Cook` takes the points and triangles named in `KR74.recipe`, moves them by our differences and adds our own shapes.
3. `Kitchen.Step` reads the KR-67's five sheets and the emblems of the two factions, one per frame. A few threads of low priority lay our paint over their panel detail while the main menu is open. Until a sheet is ready the jet wears a plain colour.
4. Models and sheets are kept in `BepInEx/cache/com.rvaleworks.kr74` with their size and a check sum. They are made again when the mod, its files or the version of the game changes, or when one of them is damaged.
5. `Jet` puts the aircraft together from a copy of the KR-67 in memory.

## File formats

Little endian throughout.

- **`KR74.recipe`**: `KR7R`, version, then packed with deflate: the game models it needs (object path, name, points, triangles, check sum), then our models. A point that comes from the KR-67 is the number of the game's point and the difference to it, a triangle is the number of the game's triangle. What is ours is written out. Lists of numbers are stored byte by byte, all lowest bytes first.
- **`KR74.paint`**: `KR7P`, version, an id, a list of names with place and length, then the blocks: where every piece of the hull lies on the KR-67's sheets, our paint in small pictures of 64 rows, plain where the KR-67's own sheet shows, and the corrections for dirt that is baked into the game's sheets. The blocks `kit/…` belong to the livery kit: a list of faces, three masks, the names on the map, the how-to and the Blender script.
- **`*.tex`**: `VTEX`, uint16 width, height, number of sizes and Unity's texture format, then the raw data for the graphics card, lowest row first. Sheets that are ours alone.
- **`KR74.sound`**: `KRSN`, version, number of loops, then for each its name, samples per second, number of samples, loudness and the 16 bit samples.
- **`KR74.json`**: objects with place and material, changed values, new components, weapon stations, loadouts.
