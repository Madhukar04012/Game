# Apex Coast world and handling plan

## Working limits

Keep the entire installed Android game below 2,000 MB. Budget 1,650 MB before contingency, including 370 MB for the separate vehicle project. Count shared dependencies once. Use actual installed sizes and build reports. Track runtime memory independently. Keep car art, catalogue generation, wheel pivots and saved IDs with the vehicle artist.

## First pass implemented in source

| Area | Files | Gameplay check |
| --- | --- | --- |
| Crew HQ | Assets/Scripts/Level.cs | Drive north from spawn. Check the service bays, exit chevrons and lane lines for flicker. No new colliders. |
| Asphalt | Assets/Shaders/Road.shader | Compare dirt, concrete and highway. Two worn paths per lane should fade by 95 m. Check grazing reflections at sunset in rain. |
| Atmosphere | Assets/Shaders/Sky.shader and Assets/Scripts/DayNight.cs | Check sunrise, dusk and overcast headlights. Lite and Low skip a second cloud noise evaluation. |
| Camera | Assets/Scripts/ChaseCamera.cs | Test all three views, heavy braking, drifts, nitro, pause and teleport. Look for horizon movement and steering lag. |
| Handling | Assets/Scripts/CarController.cs | Verify paired suspension load transfer, one wheel airborne, asymmetric bumps and slow combined braking. Repeat with AI. |

No texture packs added. Changes use the existing URP pipeline and material library. The Windows build already running during edits is not a valid benchmark of this revision.

## Next production passes in order

1. **Capture a baseline.** Use a fresh build and separate dated capture directories. Compare identical camera, weather, map position, quality and time. Cover harbour, downtown, highway, forest, gravel and drift pad at midday, sunset and wet night. Keep the current car fixed for comparisons.
2. **Give districts distinct street detail.** Extend TileStreamer and CityMaker using seeded shopfront palettes, recessed entrances, rooftop silhouettes, drainage grates and clusters of street furniture. Keep crossing sightlines clear. Batch by tile and material. Keep distant skyline geometry while removing small props before building transitions.
3. **Break up terrain repetition.** In FoliageMaker and IslandBaker vary tree age, canopy shape, rock clusters and grass density by slope and surface. Keep plants clear of roads. Test on one coastal segment and a forest bend before a full terrain bake. Avoid editing the catalogue during world generation.
4. **Tune depth and reflections.** Compare sun-facing haze, water colour, wet pavement and dark intersections. Evaluate local reflection probes at the marina and downtown against the existing reflection system. Retain only changes that improve moving footage within GPU budget. Avoid per-frame cubemap capture.
5. **Calibrate driving.** Record acceleration, 100-to-zero braking distance, steady cornering, drift recovery, ramp landing and wet gravel behaviour. Compare FWD, RWD and AWD with assists on and off. Only then tune rebound damping, gear ratios and tyre slip. Preserve the mobile steering response.
6. **Qualify Android.** Test low, middle and high performance phones for 30 minutes each. Record CPU and GPU times, 95th percentile frame time, peak memory, streaming stalls, thermal slowdown and installed size. Aim for 33.3 ms at 30 FPS and 16.7 ms at 60 FPS. Reduce shadow distance, reflection cost and vegetation density before removing road readability or changing physics frequency.

## Evidence so far

Unity's C# compiler accepted the player scripts using the existing Windows player response file. One existing RaceManager serialization warning remains. A standalone numeric simulation checked paired axle loads over 100,000 cases. Direct3D compiled the isolated sky fragment and road wear calculation for plain, default and fine variants. Full Unity shader import, gameplay captures, GPU profiling and Android testing remain open.
