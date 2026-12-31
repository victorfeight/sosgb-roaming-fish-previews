# Living Waters v0.18.0

Roaming Fish Previews is now **Living Waters** by catalystwyrm. The plugin filename and config path stay the same.

## What changed since v0.15.2

- Watch the bobber. Each targeted cast has one to four splashes, including the final reel cue. The fish follows the rod timer and backs off after each test splash.
- Miss the reel window and the fish swims away. You can cast near it again after 1.45 seconds. Only landed fish start the two-minute recovery timer.
- The new preset uses 2–4 fish per pool and draws up to six shadows at once. The plugin caches water locations and updates distant fish less often.
- One plugin handles roaming schools, catch scaling and catch celebrations. Choose `EveryCatch` (default), `Records` or `Vanilla`. The game keeps its first catches and largest records. Smallest records last for the current session.

## Install or upgrade

1. Install BepInEx 6 Unity IL2CPP x64 for **STORY OF SEASONS: Grand Bazaar** on Steam and launch the game once.
2. Close the game. Back up your config and move any standalone `ReadableFishShadows.dll` and `LivingWaters.CatchReveals.dll` files out of the plugins folder.
3. Extract **RoamingFishPreviews-v0.18.0.zip** into the folder containing `SOSGrandBazaar.exe`. Merge the BepInEx folder and replace the old DLL and config to use the new defaults.
4. Keep existing meshes. The ZIP contains no game assets. The [settings and optional mesh instructions](https://github.com/victorfeight/sosgb-roaming-fish-previews/blob/v0.18.0/README.md) cover custom setups.

The new bite timing passed 10,000 simulated casts. In-game timing still needs verification. Extra catch celebrations turn off automatically on unrecognized game builds.

# Living Waters v0.17.0

Choose how often fish are held up after a catch. The plugin uses the game's raised
icons and preserves native first and largest messages. New smallest records are
measured within the current session only. The integrated size and rarity scaling
uses the old balanced preset. See the archive README for upgrades and settings.

# Roaming Fish Previews v0.16.0

This performance update uses 2–4 fish per pool and up to six visible fish.
Nearby pools recover one fish every 120 seconds while the player is out of a
cast. Approaching, nibbling, scattering and escaping still run at frame rate.
Idle movement and body flex now use separate, distance-based update rates.

Close the game, back up existing settings and merge the BepInEx directory
into the game folder. Replace the old config to apply the new preset.
The separate BepInEx 6 Unity IL2CPP x64 installation is still required.
Existing extracted meshes remain compatible. Game geometry is excluded.

# Roaming Fish Previews v0.15.2

Fish approach and bite correctness update for the Animal Crossing-inspired fishing
overhaul for STORY OF SEASONS: Grand Bazaar.

Highlights:

- Jumping or falling into water scatters fish within 6 metres of the splash
- Fish turn toward the bobber, approach headfirst, and align before nibbling
- Preserves normal reel input once the final visible nibble is ready
- Finite, location-accurate schools derived from connected fishing-water cells
- Native eligibility lottery and synchronized visible-fish catches
- Bobber pursuit with visible test nibbles before the final bite
- No phantom catch animation when no visible fish owns the bobber
- Slow per-pool population recovery after catches
- Hook reactions and running-footstep shoreline scatter
- Natural head-anchored spine flex driven by swimming speed and turning
- Clean BepInEx ZIP installation and complete source/reverse-engineering notes

The native rod's caller continued its bite animation even when `DecideFish`
was suppressed. Version 0.15.0 gates the caller's bite timer instead, releasing
it only when the visible fish finishes its final nibble. Empty casts remain
waiting and can still be canceled or reeled in normally.

Extract the ZIP into the Grand Bazaar game directory and merge its `BepInEx`
folder. A current BepInEx 6 Unity IL2CPP x64 build is required.

Extracted game geometry is intentionally excluded. The repository includes an
optional local extraction tool for owners who want flex enabled on the one
native shadow mesh whose Unity Read/Write flag is disabled.
