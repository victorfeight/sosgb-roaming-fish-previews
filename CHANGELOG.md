# Changelog

## 0.18.1

- Read water cells in bulk and split initial pool setup across frames.
- Reuse mesh data and stationary distance checks. Stagger fish updates after a hitch.
- Add per-stage peak timings and a count of population updates over 16 ms.
- Add checks for kinematic player freezes, rod cleanup and late buoy release on the inspected build. Set `GuardGameCleanup = false` and restart to opt out.
- Known issue. Unity may still log `Invalid Layer Index '7'` at the end of a fishing action.

## 0.18.0

- The shadow follows the rod timer through one to four splashes per targeted cast, including the reel cue.
- Missing the reel window ends the cast. Missed or cancelled fish flee through connected water and become available again after 1.45 seconds.
- Only a landed catch starts the 120-second recovery timer. The reel window and catch celebrations are unchanged.

## 0.17.0

- Combined roaming fish, readable catch scaling and catch celebrations in Living Waters.
- Added EveryCatch, Records and Vanilla modes with per-species session lows.
- Kept the 0.16.0 population settings and 120-second staggered recovery.

## 0.16.0

- Reduced the preset to 2–4 fish per pool, six loaded shadows and 120-second recovery.
- Cached pool cells and water heights, and stopped rescanning confirmed dry fields.
- Staggered visual creation and idle movement while keeping bite timing at frame rate.
- Precomputed swim coefficients, reused mesh buffers and skipped hidden backup geometry.
- Added optional population update timings and moved routine logs behind VerboseTrace.

## 0.15.2

- Jumping or falling into water scatters fish within 6 metres of the splash
- Water-height filtering prevents reactions in ponds above or below the landing
- Added SplashScatterEnabled and SplashScatterRadius settings

## 0.15.1

- Fish turn toward the bobber before advancing and swim along their facing direction
- Approach slows near the bobber; nibbles start from the aligned position without a backward jump
- Fixed reel input after a valid bite by allowing the native timer to run after the final nibble

## 0.15.0

- Fixed off-target casts entering a phantom catch animation with no visible bite
- Parked the rod's native bite timer until a finite fish completes its final nibble
- Preserved the valid internal lottery row and native cancel/reel-in lifecycle

## 0.14.0

- Added finite, connected-pool fish populations with staggered recovery
- Added location- and condition-accurate native lottery integration
- Added visible bobber pursuit, test nibbles, and synchronized catches
- Added hook reactions and running-footstep shoreline scatter
- Added independent native shadow prefabs with normalized water placement
- Added head-anchored, speed- and turn-responsive curved-spine deformation
- Added optional local writable-mesh extraction for all five real-fish classes
