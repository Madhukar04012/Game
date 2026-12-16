# Apex Coast Phase 3 | New Zealand showcase route | 0.4.0

Act as the Unity engineer implementing Phase 3 in C:\Game Project\ApexCoast. Read NEXT_MILESTONES.md and PHASE_2_REPORT.md if present. Inspect current changes and verify dependencies against the live project. If evidence is missing, establish a baseline and identify gaps. Implement only this phase, in order. Preserve unrelated edits, vehicle art, previous APKs and player data. No 2 GB project cap applies.

## 1. Lock comparison views

Read WORLD_GRAPHICS_PLAN.md and WORLD_IMPLEMENTATION_REPORT.md as background. Inspect the current scenes, materials and generators first. Reuse Assets/Editor/LandscapeReview.cs and WorldShaderAudit.cs where suitable. Pick a continuous downtown-to-waterfront drive and a separate Lake Pukaki benchmark. Save coordinates, camera settings, seed, car, quality, time and weather. Capture baseline frames and a moving pass to reveal streaming transitions.

## 2. Implement in this order

1. Roads and city. Inspect Roads, TileStreamer, Places and CityMaker. Add asphalt aggregate at real-world scale, subtle wear and patched seams, faded markings and drainage. Break repeated facades with recessed entrances, varied rooflines and restrained window lighting. Preserve lane contrast, junction visibility and collision boundaries.
2. Alpine scenery. Inspect IslandBaker, IslandThings and FoliageMaker. Refine rock layering, elevation and slope-based snow, ground cover, varied canopy silhouettes and atmospheric depth. Protect roads, waterlines and settlements. Test a small area and check baked data before considering wider regeneration. Keep this phase scoped to the showcase locations.
3. Lighting and activity. Coordinate DayNight, Weather, CarFx, CarAudio, CoastLife and Traffic. Match cloud and shadow contrast, road wetness, spray and road noise to weather. Make existing boats, birds and traffic visible at driving speed without blocking races. Check for duplicate spawns and pooling leaks after a return trip.
4. Scale by quality tier. Reuse materials and meshes, batch by tile, fade small props before distant geometry and provide mobile shader fallbacks. Preserve existing car designs and handling. Use original or properly licensed assets and document new asset origins.

## 3. Review in motion

Capture both locations at noon, sunset and rainy night from matched gameplay cameras. Compare Auto and Ultra. Check lane readability, seams, abrupt appearances, floating props, shader errors and wet-road glare. Separate editor captures from device results. Compare GPU frame time and peak memory against Phase 1 and the immediate baseline on matching hardware. Document unavailable counters. Pass when routes remain drivable with consistent lighting, no visible streaming seams or distracting pop-in, and measured performance costs are reported. Defer island-wide expansion until Phase 5.

## Build and handoff

Use the project's Unity version and Assets/Editor/ApexBuild.cs BuildEmulator entry point. Keep the package identity, test certificate, ARM64 and OpenGL ES compatibility. Use the proposed version if available or a documented newer one. Increment the Android version code over the current build. Synchronize build paths, version checks and Test-MuMu.ps1. Verify the manifest and signature before an in-place MuMu update. Never uninstall, clear data, downgrade or publish.

Run the relevant tests against the final build. Fix reproducible regressions within scope and rerun affected checks. Keep actual screenshots, logs and measurements in a new versioned review folder. Write PHASE_3_REPORT.md at the project root with source revision or input hashes, changes, APK path and SHA-256, test conditions, expected and actual results, known issues and evidence links. Mark each criterion pass, fail or untested. Finish independent work if blocked. Return a concise summary and stop after Phase 3.

