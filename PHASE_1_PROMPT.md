# Apex Coast Phase 1 | Stability and controls | 0.2.1

You are the Unity engineer responsible for implementing and verifying Phase 1 of NEXT_MILESTONES.md in C:\Game Project\ApexCoast. Work directly in the project. Complete the steps in order, fix failures you can reproduce, and deliver a working Android test APK and evidence. A plan alone is insufficient.

## 1. Establish the baseline

Read the roadmap and inspect the current workspace, including uncommitted edits. Preserve existing work, car assets, saves, and Builds/ApexCoast-0.2.0-MuMu.apk. Record the source revision and hashes of changed inputs at build time. Compare the current GameUI, ChaseCamera, Garage, RaceManager and Surfaces scripts with the 0.2.0 behavior. Some edits landed during the previous build. Verify what is already fixed before changing it. Keep physics retuning, scenery work and car redesign outside this phase.

## 2. Make the HUD readable and controls reliable

Use the 0.2.0 screenshots in the sibling Apex Coast 0.2 Review folder as evidence. Race hints overlapped MENU and one tap appeared unresponsive. Reproduce both issues independently. Inspect GameUI.cs, RaceManager.cs, HoldButton, the Input System event module and raycast targets. Trace the actual cause before patching.

- Reuse the existing safe-area handling. Reserve space for speed, race messages and the upper-right buttons. Wrap or shorten hints and prevent decorative overlays from intercepting touches. Keep active race instructions visible.
- Verify landscape 16:9 and 20:9 layouts, including a simulated cutout. Check menu, settings, garage, camera and reset. Test ten consecutive menu open/close cycles with short taps.
- Check simultaneous steering and braking, drift, nitro, auto throttle and manual gas. Release held inputs on cancellation, pause, focus loss and menu transitions. Verify resume cannot leave the vehicle receiving stale input. Preserve keyboard support and existing control preferences.

## 3. Fix audio and protect progress

Inspect Weather.cs around line 93. RainNoise currently allocates d.Length - 4410 samples and writes the entire array. Understand the intended loop overlap, then write exactly the intended sample count. Check dry-to-rain transitions, repeated loops and pause/resume for clicks or warnings. Distinguish log checks from listening tests.

Record existing credits, selected vehicle, upgrades and control settings before updating. Compare after update and relaunch. Use disposable test data for purchase tests. Never clear user data, uninstall the app or spend the player's credits.

## 4. Build and install

Use the project Unity version and ApexBuild.BuildEmulator in Assets/Editor/ApexBuild.cs. Update both version assignments, the APK path, Test-MuMu.ps1 defaults and all installed-version and Ready checks together. Use 0.2.1 with version code 3 if the installed code is 2. Avoid downgrades or overwriting a newer build. Preserve com.apexcoastdev.apexcoast, ARM64, OpenGL ES 3, signing identity and existing Android compatibility. Retain the shadow and collider startup fixes.

Build Builds/ApexCoast-0.2.1-MuMu.apk. Verify the manifest, launcher, certificate and APK SHA-256. Update MuMu instance 0 in place using the existing manager workflow. If signing differs, preserve the installation and report the blocker. Do not publish.

## 5. Prove the result

- Perform three cold launches by stopping only the game between runs. For each, verify a fresh process, the matching Unity Ready message, visible driving world and responsive input. Check current-process logs for exceptions, crashes and audio warnings.
- Compare Auto and Ultra on the same route with the same car, weather, camera and time. Save actual screenshots in a new 0.2.1 review folder. Label emulator, editor and simulated layouts separately. Record startup time, memory and frame times with measurement methods. Mark unavailable measurements explicitly.
- Repeat affected checks after fixes. Leave the verified game paused if practical. Write PHASE_1_REPORT.md with changes, exact artifact paths, hashes, test results, remaining issues and any blocked checks. Report pass, fail or untested for each requirement. Do not claim a successful test from a build log alone.

Stop after Phase 1. Return a concise summary with links to the APK, report and screenshots. If a tool or device is unavailable, finish all independent work and state precisely what remains unverified.
