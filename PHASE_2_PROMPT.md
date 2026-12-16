# Apex Coast Phase 2 | Driving physics and chase camera | 0.3.0

Act as the Unity engineer implementing Phase 2 in C:\Game Project\ApexCoast. Read NEXT_MILESTONES.md and PHASE_1_REPORT.md if present. Inspect current changes and verify dependencies against the live project. If evidence is missing, establish a baseline and identify gaps. Implement only this phase, in order. Preserve unrelated edits, vehicle art, previous APKs and player data. No 2 GB project cap applies.

## 1. Record a repeatable drive

Read Assets/Scripts/CarController.cs, Surfaces.cs, ChaseCamera.cs, CarSpec.cs, GameUI.cs, Weather.cs and AutoTest.cs. Trace how input becomes tyre forces and camera motion. Identify which variables already model grip and suspension. Preserve touch control behavior from Phase 1.

Extend the opt-in test harness where useful. Record spawn position, direction, car, tyre and upgrade state, weather, route, fixed timestep and input per physics step. Keep replay and telemetry disabled in normal play. Save baseline measurements before tuning.

## 2. Tune one behavior at a time

1. On a flat straight, brake from 100 km/h to below 1 km/h. Record stopping distance and elapsed time. Repeat on dry asphalt, wet asphalt and gravel with equivalent geometry. Ensure auto throttle does not fight braking.
2. Test a constant-radius bend, lane change and drift exit. Tune steering response with speed, combined braking and cornering grip, weight transfer and gradual surface transitions. Preserve differences between car classes. Check keyboard and touch.
3. Drive over a crest and landing. Tune compression, damping and rebound only where measurements show a problem. Check for bottoming, wheel jitter and repeated bounce. Avoid applying the same force twice.
4. Test camera follow through a hairpin, near a wall, under an obstruction and after reset. Keep the vehicle visible, smooth the return from obstruction and avoid camera lag that hides steering feedback.

## 3. Prove consistency

Run at least three trials per surface at actual 30 and 60 FPS where supported. Keep physics timing fixed. Compare median distances using 100 × abs(D60 − D30) / D30. Report actual frame rates and raw trials. Pass requires less than 5% difference per surface, longer wet than dry stopping distances, stable drift recovery and no clipping on the test route. Check a second car class for regressions. Supply the replay inputs, measured results and before/after tuning values.

## Build and handoff

Use the project's Unity version and Assets/Editor/ApexBuild.cs BuildEmulator entry point. Keep the package identity, test certificate, ARM64 and OpenGL ES compatibility. Use the proposed version if available or a documented newer one. Increment the Android version code over the current build. Synchronize build paths, version checks and Test-MuMu.ps1. Verify the manifest and signature before an in-place MuMu update. Never uninstall, clear data, downgrade or publish.

Run the relevant tests against the final build. Fix reproducible regressions within scope and rerun affected checks. Keep actual screenshots, logs and measurements in a new versioned review folder. Write PHASE_2_REPORT.md at the project root with source revision or input hashes, changes, APK path and SHA-256, test conditions, expected and actual results, known issues and evidence links. Mark each criterion pass, fail or untested. Finish independent work if blocked. Return a concise summary and stop after Phase 2.

