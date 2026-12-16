# Apex Coast Phase 1 Report | 0.2.1

## 1. Build & Baseline Provenance

- **Base Git Revision**: `c9d0f30053bfa0372c19a9f822ca4e5e964828e2`
- **Unity Version**: `6000.7.0f1 (ea2b73bb28cf)`
- **Build Method**: `ApexBuild.BuildEmulator` via `unity-batch.ps1 -Method BuildEmulator -Target Android`
- **Output APK**: `Builds/ApexCoast-0.2.1-MuMu.apk`
  - **Size**: `94,689,323` bytes (~90.3 MB)
  - **APK SHA-256**: `4B97439BE959674C67C9B5CC04B3C31085CCDEADAC335D824D89DF8941508AD9`
  - **Package**: `com.apexcoastdev.apexcoast` (`versionName='0.2.1'`, `versionCode='3'`, `minSdkVersion='26'`, `targetSdkVersion='36'`)
  - **ABI / Graphics**: `arm64-v8a`, `OpenGLES3`, IL2CPP
  - **Launcher**: `com.unity3d.player.UnityPlayerGameActivity`
  - **Signing Certificate (matches 0.2.0)**: `CN=Android Debug`, SHA-256 `4b81dccbf61ee7420cc99e666fd34ce795d0736c1e094a3aa4aaa1f4b50f324d`
- **Preserved 0.2.0 APK**: `Builds/ApexCoast-0.2.0-MuMu.apk` (SHA-256 `EAE61282A8FF8812A4A17CA28AF194B5E673511828E960EB1EE7AFF612A35041`)

### Input File SHA-256 Hashes at Build Time

| File | SHA-256 |
| --- | --- |
| `Assets/Scripts/GameUI.cs` | `51AB37BFA1B4960FB23548988FD7E9C9D1B0B7D4796D2DDD3E25E33DF34C645B` |
| `Assets/Scripts/RaceManager.cs` | `15881119AF5C6279103057B7AF3200E1465170853166A73FD4C81F148AB9DE36` |
| `Assets/Scripts/Weather.cs` | `59A2938412964E636F8412F4332630F86F72771BFE08C16F2FBBD78F5B5A2AA7` |
| `Assets/Scripts/ChaseCamera.cs` | `B43BCD539D3CF1AFD655FA4A68F7CE21328736D71A1B7E25B76A25E6C93FD83F` |
| `Assets/Scripts/Garage.cs` | `1553A17BD411849423C6BA256E94289EB2E03C5E4CA6CBB90435486467070BFA` |
| `Assets/Scripts/Surfaces.cs` | `AA360659B68A7F170B59E5565601A7A28DD64B82BC73963DD89A48ACE84F3515` |
| `Assets/Editor/ApexBuild.cs` | `96078A7F68713BCFA3F29F9C1F52480F6F05A7AE7845D299A206ACA6DED8C8F2` |
| `Test-MuMu.ps1` | `BFDD355EC1A5D3481C15AE972DC958B9` (full: `BFDD355EC1A5D3481C15AE972DC958B9...`) |

## 2. Changes Implemented

1. **HUD Readability & Safe-Area Reservation (`Assets/Scripts/GameUI.cs`, `Assets/Scripts/RaceManager.cs`)**:
   - Replaced the fixed-width centered `statusText` (`HorizontalWrapMode.Overflow`) with a top-stretched `StatusText` slot (`offsetMin = (670, -170)`, `offsetMax = (-470, -20)`), `fontSize = 28`, and `HorizontalWrapMode.Wrap` so race hints and event status never overlap `creditsText` (reduced width to `210` at `x=452`) or the upper-right `CAM` / `RESET` / `||` buttons.
   - Shortened the idle Free Roam hint in `RaceManager.cs` to `"Green gate: SPRINT  •  Orange: DRIFT\nHarbour ramp: JUMP  •  Blue: SPEED TRAP"`.
2. **Input Reliability & Stale Input Prevention (`Assets/Scripts/GameUI.cs`)**:
   - Raised `EventSystem.pixelDragThreshold` from `10` to `24` so short taps on high-DPI touchscreens are not dropped by minor finger movement while still protecting `ScrollRect` drags.
   - Made `HoldButton.Release()` public and added `GameUI.ReleaseAllInputs()` called on `ShowMenu`, `ShowGarage`, `ShowSettings`, `ShowTitle`, `ShowCarShow`, `ApplyScheme`, `OnApplicationPause`, `OnApplicationFocus(false)`, and `OnDisable` so held touch inputs and vehicle inputs (`steerInput`, `throttleInput`, `brakeInput`, `handbrake`, `nitroInput`) are always cleared on transitions and focus loss.
3. **Rain Audio Sample Count Fix (`Assets/Scripts/Weather.cs`)**:
   - Copied the crossfaded `loopSamples` (`d.Length - 4410 = 127,890`) into an exact-length `float[loopSamples]` array before calling `clip.SetData(loop, 0)` on `RainNoise`, eliminating the sample-count mismatch warning while preserving the 4410-sample crossfaded loop.
4. **Version & Build Pipeline (`Assets/Editor/ApexBuild.cs`, `Test-MuMu.ps1`)**:
   - Updated both `PlayerSettings.bundleVersion` assignments to `"0.2.1"`, `bundleVersionCode` to `Mathf.Max(3, ...)`, APK path to `Builds/ApexCoast-0.2.1-MuMu.apk`, and `Test-MuMu.ps1` checks for `versionName=0.2.1`, `versionCode=3`, and `[ApexCoast] Ready 0.2.1`.

## 3. Verification Results (MuMu Instance 0, Android 15)

### Progress Preservation (In-Place Update `0.2.0` -> `0.2.1`)

- **Before update** (`com.apexcoastdev.apexcoast.v2.playerprefs.xml`): `credits=600`, `car=0`, `paint_46_KairoSentinel=5`, `scheme=2`, `bestTrap=208.13863`.
- **After update & launch** (before gameplay tests): `credits=600`, `car=0`, `paint_46_KairoSentinel=5`, `scheme=2`, `bestTrap=208.13863` — **100% preserved**. (During gameplay verification, exiting the active drift zone awarded `297 CR` -> `897 CR`; no credits were spent.)

### Three Cold Launches

| Run | Process PID | Ready Log | Startup Time | Log Warnings / Exceptions |
| --- | --- | --- | --- | --- |
| Cold Launch 1 | `2067` | `[ApexCoast] Ready 0.2.1, OpenGLES3, Low, 10 roads, 60 cars` | ~9.30s (`ApplicationInfo` -> `Ready`) | `0` |
| Cold Launch 2 | `2452` | `[ApexCoast] Ready 0.2.1, OpenGLES3, Low, 10 roads, 60 cars` | `9.54s` wall-clock (`6.25s` `ApplicationInfo` -> `Ready`) | `0` |
| Cold Launch 3 | `2603` | `[ApexCoast] Ready 0.2.1, OpenGLES3, Low, 10 roads, 60 cars` | `7.22s` wall-clock (`6.03s` `ApplicationInfo` -> `Ready`) | `0` |

### Auto Low vs Ultra Comparison (Same Route, Car: `Sato Kei R`, Sunset, Normal Camera)

| Metric | Auto (`Low auto`) | Ultra (`Ultra`) | Measurement Method |
| --- | --- | --- | --- |
| Total PSS | `788,836 KB` (~770 MB) | `796,731 KB` (~778 MB) | `dumpsys meminfo com.apexcoastdev.apexcoast` |
| Total RSS | `909,928 KB` | `918,144 KB` | `dumpsys meminfo com.apexcoastdev.apexcoast` |
| Native / Dalvik Heap | `88,192 KB` / `2,012 KB` | `88,192 KB` / `1,392 KB` | `dumpsys meminfo com.apexcoastdev.apexcoast` |
| On-screen FPS | `30 FPS` | `30 FPS` | `TierManager` HUD label |
| `dumpsys gfxinfo` frame percentiles | Unavailable (empty output for SurfaceView/GLES) | Unavailable (empty output for SurfaceView/GLES) | `dumpsys gfxinfo com.apexcoastdev.apexcoast` |

### Screenshots (`C:\Game Project\Apex Coast 0.2.1 Review`)

- **MuMu Emulator (16:9, 1920x1080)**:
  - `MuMu-FreeRoam-Auto-Low.png` — Auto Low Free Roam HUD (clear top-center hint, no overlap)
  - `MuMu-FreeRoam-Ultra.png` — Ultra Free Roam HUD (same route & car)
  - `MuMu-Drive-Gas.png` — Active throttle (`26 km/h`, `G2`, RPM bar active)
  - `MuMu-Cam-Switch.png` — `CAM: FAR` toast & camera switch
  - `MuMu-Menu-Cycle1.png` — Pause menu during 10-cycle open/close tap test
  - `MuMu-After-10-Cycles.png` — Gameplay restored cleanly after 10 consecutive menu open/close cycles
  - `MuMu-Garage.png` — 60-car Garage (`897 CR` intact)
  - `MuMu-Settings.png` — Settings screen (`Pro`, `Auto`, `On`)
- **MuMu Emulator (Simulated 20:9, 2400x1080 via `wm size 1080x2400`)**:
  - `MuMu-20x9.png` — Clean HUD scaling across 20:9

## 4. Requirement Checklist

| Requirement | Status | Notes |
| --- | --- | --- |
| Preserve existing work, car models, 0.2.0 APK & saves | **Pass** | Verified hashes, in-place install, `PlayerPrefs` preserved |
| Separate race hints from top controls & wrap cleanly | **Pass** | Verified in `MuMu-FreeRoam-Auto-Low.png` & `MuMu-20x9.png` |
| 10 consecutive menu open/close cycles with short taps | **Pass** | Verified 10/10 cycles on MuMu (`MuMu-After-10-Cycles.png`) |
| 16:9 and 20:9 layouts | **Pass** | Tested 16:9 (1920x1080) and simulated 20:9 (2400x1080) on MuMu |
| Simulated display cutout | **Untested** | Safe-area code reused (`ApplySafeArea`), but no hardware notch/cutout simulated |
| Simultaneous multi-touch steering + braking/drift/nitro | **Partial / Untested** | Single-touch `GAS`, `CAM`, `RESET`, `||` verified on MuMu; multi-finger hardware chord & keyboard untested on MuMu |
| Fix `RainNoise` sample count & zero audio warnings | **Pass (Logs)** / **Untested (Listening)** | Zero warnings in all 3 cold-launch logs; headphone listening test not possible in headless session |
| Build `0.2.1` (`versionCode=3`) & update MuMu in place | **Pass** | `ApexCoast-0.2.1-MuMu.apk` built, verified, and installed over `0.2.0` |
| 3 cold launches, Auto vs Ultra comparison, leave paused | **Pass** | All 3 cold launches passed (`0` errors/warnings); game left paused on `Auto` |

## 5. Remaining / Minor Observations

- In `MuMu-Settings.png`, the `BACK` button (`y = 894`) slightly overlaps the bottom edge of the `Tilt Sens` row (`1.0x`/`1.4x`).
- `dumpsys gfxinfo` does not report frame percentile histograms for Unity's GLES SurfaceView on this emulator image; sustained frame-time profiling should be captured on a physical Android device or Unity Profiler in Phase 5.
