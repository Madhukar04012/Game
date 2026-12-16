# Apex Coast Phase 5 | Android performance and release candidate | test candidate after 0.5.0

Act as the Unity engineer implementing Phase 5 in C:\Game Project\ApexCoast. Read NEXT_MILESTONES.md and PHASE_4_REPORT.md if present. Inspect current changes and verify dependencies against the live project. If evidence is missing, establish a baseline and identify gaps. Implement only this phase, in order. Preserve unrelated edits, vehicle art, previous APKs and player data. No 2 GB project cap applies.

## 1. Define the test matrix

Read all available phase reports. Inspect QualityTiers.cs, TileStreamer.cs, Traffic.cs, World.cs, AutoTest.cs and FrameProbe, ApexBuild.cs and Test-MuMu.ps1. Select and document an unused candidate version above the installed test version. Keep test signing separate from production.

Use MuMu plus a baseline Android phone and a higher-performance phone where available. Record model, Android version, RAM, GPU, graphics API, resolution, actual tier, frame cap and build hash. Do not treat an emulator as a substitute for either phone. Finish available tests and mark missing devices as unverified.

## 2. Profile before tuning

Repeat the Phase 3 drive for 20 minutes per target. Include downtown, waterfront, the alpine benchmark, rain, garage changes, background/resume and repeat visits to streamed tiles. Measure startup, frame-time distribution, CPU and GPU time where available, peak and steady memory, thermal behavior, loading stalls and errors. Separate intentional pauses and loading from active driving. Compare early and late runs at equivalent checkpoints. Keep raw data and explain how percentiles were calculated.

## 3. Fix measured bottlenecks

Change one setting at a time. Investigate shadow distance, reflection updates, per-frame allocations, pooling, LOD, shader variants and streaming. Recheck matched images and frame times after each change. Keep lanes readable and handling unchanged. Preserve manual quality selection and sensible automatic fallback. Remove diagnostic overhead from the candidate and repeat final measurements on the delivered build.

## 4. Decide readiness

Target active-driving p95 frame time at or below 33.3 ms on the baseline phone and 16.7 ms on capable phones. Check for crashes, freezes, continuing memory growth, thermal decline and save loss. Repeat cold launch, menu, braking, wet route, event completion and upgrade persistence checks. Record the supported tier per device. Missing baseline evidence means readiness is unverified.

Provide a versioned test APK, certificate verification, SHA-256 checksum, measured APK and installed sizes, device matrix, matched screenshots, raw results and known issues. Give a clear pass, fail or unverified verdict for each target and a prioritized fix list. Do not publish, sign for production or expand the map.

## Build and handoff

Use the project's Unity version and Assets/Editor/ApexBuild.cs BuildEmulator entry point. Keep the package identity, test certificate, ARM64 and OpenGL ES compatibility. Use the proposed version if available or a documented newer one. Increment the Android version code over the current build. Synchronize build paths, version checks and Test-MuMu.ps1. Verify the manifest and signature before an in-place MuMu update. Never uninstall, clear data, downgrade or publish.

Run the relevant tests against the final build. Fix reproducible regressions within scope and rerun affected checks. Keep actual screenshots, logs and measurements in a new versioned review folder. Write PHASE_5_REPORT.md at the project root with source revision or input hashes, changes, APK path and SHA-256, test conditions, expected and actual results, known issues and evidence links. Mark each criterion pass, fail or untested. Finish independent work if blocked. Return a concise summary and stop after Phase 5.

