# Apex Coast 0.2.3 | Driving and map repairs

## What changed

- Matched the Northland terrain to the harbour plaza, moved the garage building and danger ramp out of motorway corridors and opened the container yard crossing. Smoothed the SH12 crossing and constrained the approach grades. RoadClearance runs on new bakes and has been applied to the current world. Original terrain assets and route data were backed up in Logs/BeforeRoadFix.
- Made the minimap point toward the next sprint gate. Edge markers keep their direction. In free roam a new recovery point is recorded after 55 m when the car is moving forward, stable on all four wheels and on asphalt or dirt. Events retain their own reset points.
- Cleared stale driving state on respawn. Braking takes priority over simultaneous throttle. Car changes preserve height and reconnect rival tracking. Sprint starts clear previous results.
- Kept the lobby and showroom paused while the orbit camera uses unscaled time. Restored the previous panel on Back, routed garage driving through first-time controls and allowed Back to cancel the control picker.

## Windows checks

The final accelerated test used the Windows player with -autotest and -fastdrive. See [test log](Logs/DriveC/report.txt). Earlier failures included 297 covered road samples, four height discontinuities and a zero-distance jump.

| Check | Result |
| --- | --- |
| Road scan | 113,380 samples, zero covered, zero excessive height changes |
| Jump and speed trap | 77 m and 147 km/h |
| Garage tuning and paint | Passed, three paint slots |
| Tree collision | Actual collision detected, closest approach 2.2 m before the trunk centre |
| Automated sprint | Finished first of four in 204.0 seconds, no player or rival resets |

The road test skips city interiors and overlapping junctions. The tree fixture now selects a clear approach and checks the actual collision callback. Audio was muted. The AI reached 20.6 m from the centreline around sample 379. This remains a cornering issue. The accelerated test does not establish device frame rates or coverage of all vehicles. Other project edits were happening during the repair, including checkpoint and weather changes.
