# Living Waters

By **catalystwyrm**.

Animal Crossing-inspired fishing for **STORY OF SEASONS: Grand Bazaar** on PC.
Fish shadows swim around each pool before you cast, approach your bobber,
and nibble before the game's fishing minigame begins.

- Finite schools sized to each pool, using the game's fish eligibility rules.
- Catch the fish you target; empty casts wait until you reel them in.
- Fish turn toward the bobber and approach headfirst before nibbling.
- Nearby fish scatter from hooks, running footsteps, and jumping into water.
- Swimming includes body bending, gradual turning, and acceleration.
- Caught fish recover slowly so you can gradually drain a pond.

## Bites and misses

Watch for the game's reel cue. Each targeted cast rolls one to four splashes
with equal odds, including the final bite. A fish can take the hook immediately.
The shadow uses the rod's timer, backs off after each test splash and hands
over to the native fishing animation on the final bite.

If the reel window expires, the cast ends. Missed and cancelled fish swim away
for 1.45 seconds and then become available again. Only landed catches use
the two-minute recovery timer.

Under `[BiteBehavior]`, set `MinimumBites` and `MaximumBites` from 1 to 4.
Set both to 1 for an immediate take on the first splash. These replace
`MinimumFakeNibbles` and `MaximumFakeNibbles`. `NibbleCycleSeconds` adjusts
shadow movement. The game controls splash spacing and reel timing.
`EscapeSeconds` controls how long a fleeing fish is unavailable.

## Catch celebrations

Roaming schools, catch scaling and celebrations share one plugin and one config.
The filename and plugin ID stay the same for upgrades. Close the game and
move any old ReadableFishShadows or LivingWaters.CatchReveals DLLs outside
BepInEx/plugins before installing. The optional 360 Fishing Input plugin is independent.

Set `Mode` under `[Catch]` and restart. The game keeps first discoveries and
largest records in every mode.

| Mode | Extra celebrations |
|---|---|
| EveryCatch (default) | Every repeat fish, including ties |
| Records | Only a new smallest size for that species this session |
| Vanilla | None |

The first fish of each species establishes a session baseline. Loading a save
or restarting clears the lows. Set `EnglishText = false` for the game's native
wording without the session-low caption. Set `ScaleBySizeAndRarity = false`
to keep the original catch scale. These settings leave the pool sizes and
two-minute recovery interval alone.

On the inspected PC build the plugin requests the game's original hold-up
sequence by overriding one presentation lookup before the history update.
An unknown GameAssembly build disables extra reveals. Other mods that alter
win handling or fishing history may conflict.

## Install

1. Install and initialize **BepInEx 6 Unity IL2CPP x64** for the game.
   The old `6.0.0-pre.1` release is unsuitable.
2. Close the game and back up your config. Download [RoamingFishPreviews-v0.18.1.zip](https://github.com/victorfeight/sosgb-roaming-fish-previews/releases/download/v0.18.1/RoamingFishPreviews-v0.18.1.zip).
3. Extract it into the game directory and merge the `BepInEx` folder.

Upgrading from 0.18.0? Replace just `RoamingFishPreviews.dll` to keep your
settings. BepInEx adds the new option on launch. Keep existing meshes.
The startup log should show `Living Waters 0.18.1 loaded`.
Settings are in `BepInEx/config/com.vic.sosgb.roamingfishpreviews.cfg`.
The preset uses 2-4 fish per pool, up to 6 loaded visuals, and recovery
of one missing fish per nearby pool every 120 seconds. Replace the old preset
or update the Population section to get these values on an existing install.
The new load and unload distances are 16 and 23 metres.

In 0.18.1, `GuardGameCleanup` under `[Compatibility]` is enabled on the
inspected game build. It avoids setting velocities when the player body is
kinematic, checks the rod animator and skips releasing a
buoy through a destroyed resource manager. The player freeze fix applies
during map changes and other kinematic freezes. To restore the stock behavior,
set this option to false and restart.

**Known issue.** Unity may still log `Invalid Layer Index '7'` in
`PlayerActionFishingRod.EndAction` after fishing. The warning appeared in
playtesting without an accompanying exception. Initial fish setup can still
cause a brief hitch.

Enable `PerformanceLog` under `[Diagnostics]` for one summary per minute in
`LogOutput.log`. The main population timer reports mean, maximum and the
number of ticks above 16 ms. Each stage also has a peak in milliseconds.
Peaks may occur on different frames. Cast setup and native prefab callbacks
can happen outside the main tick. These timings exclude rendering.
Use `VerboseTrace` only for per-event debugging.

To uninstall, remove `BepInEx/plugins/RoamingFishPreviews` and its config.
The mod does not write saves or change original game assets.

## Optional mesh flex

Some native meshes cannot be edited directly. To enable bending for all five
fish shadow classes, generate writable meshes from your own game installation:

```powershell
python -m pip install -r tools/requirements-extraction.txt
python tools/extract_writable_fish_meshes.py --game "C:\Program Files (x86)\Steam\steamapps\common\STORY OF SEASONS Grand Bazaar" --output "C:\Program Files (x86)\Steam\steamapps\common\STORY OF SEASONS Grand Bazaar\BepInEx\plugins\RoamingFishPreviews\meshes"
```

Extracted game meshes are excluded from the repository and release ZIP.

## Build

Requires .NET 6 and the interop assemblies generated by BepInEx:

```powershell
dotnet build src/RoamingFishPreviews/RoamingFishPreviews.csproj -c Release -p:GameDirectory="C:\Program Files (x86)\Steam\steamapps\common\STORY OF SEASONS Grand Bazaar"
powershell -ExecutionPolicy Bypass -File scripts/package-release.ps1
```

[Technical notes](docs/FISH_SHADOW_FINDINGS.md) explain the fishing integration.
Unofficial fan mod; not affiliated with Marvelous. See [code license](LICENSE-CODE)
and [credits](CREDITS.md).

## Offline checks

Run `dotnet run -c Release --project tests/Cleanup` for simulated player, rod and teardown states.
Run `dotnet run -c Release --project tests/Bites` for simulated rod timing and misses.
Run `dotnet run -c Release --project tests/Catches` for modes, records and scaling.
Run `dotnet run -c Release --project tests/Performance` with .NET 6 installed.
To test the five local meshes, append `-- "path/to/meshes"`. This checks the
population curve, recovery schedule and swim equations. The microbenchmark
measures only the wave calculation. In-game performance requires a game run.
