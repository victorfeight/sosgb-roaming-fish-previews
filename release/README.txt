Living Waters 0.18.1 by catalystwyrm

For STORY OF SEASONS Grand Bazaar on Steam with BepInEx 6 Unity IL2CPP x64.
Close the game and back up your config. Move old ReadableFishShadows.dll
and LivingWaters.CatchReveals.dll out of plugins if present. Merge the
included BepInEx folder into the game folder. Keep existing meshes.
Upgrading from 0.18.0? Replace just RoamingFishPreviews.dll to keep your
settings. BepInEx adds the new option on launch. No game assets are included.

Edit BepInEx/config/com.vic.sosgb.roamingfishpreviews.cfg and restart.
[Catch] Mode defaults to EveryCatch. Records adds session lows only.
Vanilla keeps the original reveals. All modes retain discoveries and largest
records. A session low requires a previous catch of that species since loading.
EnglishText toggles English repeat captions, including session-low text.
ScaleBySizeAndRarity toggles the former Readable Fish Shadows preset.

[BiteBehavior] MinimumBites and MaximumBites count the last splash too.
Wait for the reel cue on splash 1-4. A miss ends the cast. Target the same
fish again after it swims away for 1.45 seconds.

2-4 fish per school, 6 visible, one fish recovered per pool every 120 seconds.
Extra reveals require the inspected game build.
[Compatibility] GuardGameCleanup is enabled on the inspected build.
It checks player freezes, rod cleanup and late buoy release. Set it to false
and restart to use the game's original routines.

KNOWN ISSUES
Unity may still log "Invalid Layer Index '7'" when a fishing action ends.
Initial fish setup can cause a brief hitch.

To uninstall, remove BepInEx/plugins/RoamingFishPreviews and its config.
