# Apex Coast | Roadmap after 0.2.0

The next playable milestone is one polished New Zealand drive from the city to the waterfront, with an alpine benchmark at Pukaki. Use the existing roads and events. Keep the car model fixed for comparisons and coordinate vehicle art separately. There is no 2 GB project cap. Track installed size, peak memory and frame time independently.

Work in order. Record each phase's result before continuing. Keep the tested 0.2.0 APK and screenshots for rollback and comparison. Version numbers and performance targets below are proposals.

## 1. Restore a reliable baseline | 0.2.1

- Review GameUI, ChaseCamera, Garage, RaceManager and Surfaces changes made during the previous build. Record the exact source revision or file hashes used for each build.
- Reproduce menu input on MuMu. Separate event hints from the top controls and test safe areas at 16:9 and 20:9. Verify simultaneous steering and braking, auto throttle, manual gas, reset and pause/resume.
- In Weather.cs line 93 align the RainNoise clip length with the samples written while preserving the intended loop. Check transitions with headphones.
- Update the Android version and Test-MuMu.ps1 version checks together. Keep package and signing identity. Install over 0.2.0 without clearing saves.

Pass when three cold launches reach driving, settings and garage progress survive the update, menu taps work repeatedly, hints stay clear and rain produces no sample warnings. Capture the same drive on Auto and Ultra. Record startup time, memory and frame times.

## 2. Make driving predictable | 0.3

- Measure braking from 100 km/h, cornering, drift recovery and landing on a fixed route. Repeat on dry asphalt, wet asphalt and gravel with the same tyres and upgrades.
- Tune CarController and Surfaces one variable at a time. Prioritize steering response, grip transitions, suspension rebound and controllable oversteer. Test ChaseCamera over crests and next to walls.
- Repeat at 30 and 60 FPS on capable hardware. Use recorded inputs and fixed physics steps.

Pass when wet braking takes longer than dry, the car recovers without oscillating, camera clipping is absent on the route and repeated stopping distances differ by less than 5% between frame caps on the same surface.

## 3. Finish one showcase route | 0.4

- Downtown and waterfront first. Add road aggregate, patched seams, faded markings, drains, recessed storefronts, distinct roof shapes and subtle window variation. Keep junctions readable.
- At Pukaki refine rock strata, snow boundaries, near-road ground cover and distant haze. Vary foliage silhouettes with elevation. Check sightlines and road clearance before rebaking both islands.
- Match cloud cover, shadow contrast, wet reflections, spray and engine/road audio. Place traffic, boats and birds where visible from the driving camera. Use pooled instances and distance tiers.

Pass when matched gameplay captures at noon, sunset and rainy night show readable lanes, consistent lighting and no obvious tile seams or sudden object appearances. Compare GPU time and memory to phase 1 before expanding the treatment.

## 4. Give the player a reason to return | 0.5

- Guide the player to an existing sprint, show one objective at a time, then offer retry, a personal best comparison and a garage upgrade. Make a coastal drift event the next optional goal.
- Validate rewards, purchase persistence, restart and interruptions. Keep free roam available.

Pass when a new tester can enter an event within two minutes without coaching, finish, spend a reward and return after relaunch with the correct balance. Confirm retries cannot duplicate rewards.

## 5. Validate the Android candidate

- Run the route for 20 minutes on MuMu and physical Android devices across two performance tiers. Include background/resume, garage swaps and rain. Log crashes, memory growth, thermal slowdown and 95th percentile frame time.
- Aim for 33.3 ms at 30 FPS on the baseline phone and 16.7 ms at 60 FPS on capable phones. Profile before reducing detail. Tune shadows, reflection frequency and streaming independently.
- Supply a versioned test APK, checksum, device results, matching screenshots and known issues. Keep store signing and publication separate.

Pass when the baseline phone sustains the 30 FPS target without crashes or continuing memory growth. Record unsupported tiers honestly. Expand to more districts only after this check.
