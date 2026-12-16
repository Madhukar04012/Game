# Apex Coast Phase 4 | First race, rewards and progression | 0.5.0

Act as the Unity engineer implementing Phase 4 in C:\Game Project\ApexCoast. Read NEXT_MILESTONES.md and PHASE_3_REPORT.md if present. Inspect current changes and verify dependencies against the live project. If evidence is missing, establish a baseline and identify gaps. Implement only this phase, in order. Preserve unrelated edits, vehicle art, previous APKs and player data. No 2 GB project cap applies.

## 1. Trace the existing loop

Inspect RaceManager.cs, SkillEvents.cs, GameUI.cs, MiniMap.cs, Garage.cs, World.cs and AutoTest.cs. Map current event entry, completion, restart, abort, credits, upgrades and save keys. Reuse existing events and balances. Test with an isolated profile. Never spend the player's credits or replace their progress.

## 2. Implement an optional first drive

1. Give a new player one clear route to the existing sprint. Show one objective at a time with a readable map marker, a dismiss option and an easy return to free roam. Respect returning players and the Phase 1 layout.
2. Route event entry through existing race logic. On finish show time, previous personal best, improvement and earned credits. Handle the first result gracefully. Offer retry, garage and free roam. Keep personal bests separate for different routes and scoring modes.
3. Show an affordable upgrade and its cost and effect. Verify the first successful sprint makes a meaningful purchase possible. Check Garage.Cost and the current reward schedule before changing either. Explain any economy changes.
4. Suggest an optional coastal drift challenge. Verify its location is reachable and its score is explained. Never force an event or purchase.

## 3. Protect progress

Use a single award path per completed attempt. Exercise repeated finish triggers, double taps, abort, restart, app interruption during settlement, insufficient funds and max-level upgrades. A legitimate new completed attempt can earn its intended reward. Reopening results cannot award it twice. Preserve existing save keys or implement a tested migration.

## 4. Validate the player journey

Record opening balance, awards, purchases and balance after relaunch. Verify selected car, upgrades and best scores persist. Test the full loop with automation and separately record whether a first-time tester can enter the sprint within two minutes without coaching. If no tester is available, mark that criterion unverified. Pass requires the timed entry, successful finish, correct purchase and restored balance, no duplicate payout and uninterrupted access to free roam.

## Build and handoff

Use the project's Unity version and Assets/Editor/ApexBuild.cs BuildEmulator entry point. Keep the package identity, test certificate, ARM64 and OpenGL ES compatibility. Use the proposed version if available or a documented newer one. Increment the Android version code over the current build. Synchronize build paths, version checks and Test-MuMu.ps1. Verify the manifest and signature before an in-place MuMu update. Never uninstall, clear data, downgrade or publish.

Run the relevant tests against the final build. Fix reproducible regressions within scope and rerun affected checks. Keep actual screenshots, logs and measurements in a new versioned review folder. Write PHASE_4_REPORT.md at the project root with source revision or input hashes, changes, APK path and SHA-256, test conditions, expected and actual results, known issues and evidence links. Mark each criterion pass, fail or untested. Finish independent work if blocked. Return a concise summary and stop after Phase 4.

