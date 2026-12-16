# Apex Coast 0.2.4 | Final repair checks

The [first repair report](REPAIR_0.2.3.md) covers the terrain, jump, map markers, car switching and controls. This build includes those fixes plus radius-based AI braking, finish-line stopping, lobby ride height, garage spacing, pause handling and Android Back input.

## Repeated Windows tests

The [first](Logs/DriveD/report.txt) and [second](Logs/DriveE/report.txt) accelerated sprints finished in 202.0 and 201.9 seconds. The AI-driven player stayed within 3.7 and 3.6 metres of the centreline respectively, versus 20.6 metres before the braking change. No player resets occurred. One rival recovered automatically in each run in different locations. Rival collisions and recovery remain a limitation.

Both runs passed the 113,380-point road scan, garage tuning, paint, 77 m jump, 147 km/h speed trap and trunk impact checks. The scan excludes city interiors and overlapping junctions. These runs used the accelerated race subset, not a full 60-car sweep. Audio was muted.

## Android

[MuMu test APK](Builds/ApexCoast-0.2.4-MuMu.apk) is ARM64, OpenGL ES, version code 6, Android debug signed. SHA-256 is 459966F330C2C7773F3FAB504B329E2CCFDD04D2ED7C99F37AE8D0C9ED90D544.

Updated in place on MuMu Android 15. Ready reported 123 roads and 60 cars. Garage to lobby via Android Back, free roam acceleration, local reset and pause were exercised. The displayed 897 credits and 2973 drift record remained present. The sprint launch was tested in 0.2.3 on MuMu and full sprints in 0.2.4 on Windows. No physical phone or sustained thermal tests were run. The emulator HUD showed 30 FPS on Low at reset.

[Emulator screenshots and logs](<../Apex Coast 0.2.4 Review/>)
