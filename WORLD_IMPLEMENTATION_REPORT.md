# Apex Coast world and handling implementation report

The six development passes are in the Unity project. No gameplay run or new distributable was made for this revision. The earlier Windows executable and Android APK predate these changes.

| Pass | Delivered | Main files under Assets |
| --- | --- | --- |
| 1. Foundation | Golden hour and cloud lighting, weather headlights, harbour pit markings, highway wear, acceleration camera, paired axle load transfer and combined brake limit | Scripts/Level.cs, DayNight.cs, ChaseCamera.cs, CarController.cs and Shaders/Sky.shader, Road.shader |
| 2. City | Four district colours, entrance frames, doors, lit awnings and benches. Nearby blocks use the existing combined mesh. Lite omits storefront geometry and Low skips fine trim. | Scripts/TileStreamer.cs |
| 3. Nature | Grove colour, leaf shading, cliff strata and variation in tree height and rock size. Processed 34,504 and 25,674 existing terrain instances on the two islands. Positions and city scales were retained. | Editor/IslandThings.cs, World/Island0.asset, World/Island1.asset, Shaders/Foliage.shader, Ground.shader |
| 4. Water and lights | Wind and rain affect surface movement, sun glints and reflection strength. Ultra reflections fade with distance. Wet streetlamp pools stretch toward the viewer. Corrected a low-tier road sampler error in the older build log. | Shaders/Water.shader, LightPool.shader, Road.shader |
| 5. Handling | Five simulated automatic gears with distinct shift thresholds, torque dip and coordinated engine pitch. Progressive bump stops, rebound damping, engine braking, terrain brake bias and delayed tyre response on loose ground. | Scripts/CarController.cs, CarAudio.cs |
| 6. Mobile performance | Cache city tile selection, skip empty tiles, reuse removal storage, measure 95th percentile frame time. Automatic mode tries a reversible 0.08 render scale reduction before lowering quality. The tour now records frame time and sampled Unity allocations. | Scripts/TileStreamer.cs, QualityTiers.cs, AutoTest.cs |

## Verification

- Windows player and editor C# compilation passed. Existing warnings include static lifecycle annotations and the jagged gate renderer array.
- Unity batch editor exited successfully. The editor audit requested 56 pass compilations across six shaders and four keyword sets on Direct3D 11. Zero shader errors were reported. This does not cover every build variant or Android GPU backend.
- Repeat the check through Apex Coast > Check world shaders. Logs/GroveRefresh.log contains the terrain and shader results. Logs/GroveBaseline holds copies of both pre-change terrain assets.
- The changes use the existing textures. No vehicle models, catalogue entries or garage assets were edited in these passes.

## Gameplay verification deferred

Use a fresh build after the separate car work is integrated. Prioritise harbour and downtown visibility, tyre response during braking and drifts, jumps, AI race times, low-tier road rendering and rain at night. Check all five quality tiers. On Android measure installed size including required data, peak memory, thermal stability and frame pacing over 30 minutes. Goals remain below 2,000 MB installed and sustained 30 or 60 FPS according to hardware. These targets are unverified. The editor audit and desktop timing tools cannot establish phone performance.

The gearbox is a speed-based automatic model shared by all current vehicles. Tuning, visual review and device qualification remain open. The existing reflection system is reused without installing new local probes.
