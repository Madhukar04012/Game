# Apex Coast car design and implementation brief for Claude

Act as the automotive art director, 3D vehicle artist and Unity technical artist for Apex Coast. Read this entire brief before editing. With local project access, inspect the assets, implement the three showcase cars, integrate them and verify the results. A recommendations document alone is insufficient. If you only received this attachment, ask for access to the two project folders. Never claim to have viewed, edited or tested files you cannot access.

## 1. Scope and success criteria

Work from the project root `C:\Game Project`. The Unity 6 URP game is in `ApexCoast`. Vehicle generation and catalogue sources are in `CarDesign`. Paths beginning with Assets below are relative to ApexCoast.

Aim for the cinematic automotive finish of Forza Horizon 5 and 6 with original Apex Coast silhouettes, fictional manufacturers, badges and lighting signatures. Do not copy production cars or proprietary game assets. Judge quality first from the rear chase camera on a phone, then from close garage views. Body shape, wheel stance and highlights matter more than adding polygons.

- Upgrade exactly three existing vehicles first. Keep the other 57 intact until the user reviews the renders. Preserve names, IDs, saved progress and existing mechanical specifications.
- Work only on car visuals, supporting tools, preview scenes, optimisation and integration. Leave driving physics, world, roads, general UI, multiplayer and monetisation unchanged. Do not publish.
- No fixed install-size or fleet storage cap. Prioritise visual fidelity while keeping memory, loading and frame time suitable for Android. Measure packaged contributions separately from source sizes and installed size.
- Target sustained 30 FPS on supported budget Android devices and 60 FPS on capable devices. These are goals pending measurements. Select detail by measured performance and screen coverage as well as hardware.

## 2. Audit and preserve the baseline

Inspect the current files and follow their references. Record missing or renamed files. Start with these paths.

- `CarDesign/make_cars.py`, `expand.py`, `cars.json`, `cars_full.json`, `cars_more.json`, `lineup.json`, blueprints, renders and export scripts.
- `Assets/Cars/Editor/CarPrefabBuilder.cs` and `CarPreviewShot.cs`, generated models, materials, prefabs and `Assets/Resources/Cars`.
- `Assets/Scripts/CarSpec.cs`, `CarController.cs`, `CarFx.cs`, `Garage.cs`, `World.cs`, `QualityTiers.cs`, AI and traffic integration.
- Check `ApexCoast/Logs/autotest/High_spawn.png` and other current screenshots. Confirm whether gameplay displays the generated prefab or a fallback mesh before diagnosing the model.

Trace one vehicle from catalogue through generation, import, prefab, paint, spawn and wheel animation. Identify why the current appearance is simplified. Check dimensions, axes, units, pivot positions, material slots, normals, panel topology, lighting, LODs and startup dependencies. Check whether loading the full CarSpec catalogue pulls detailed prefabs and textures into memory.

Record existing changes. Use a recoverable backup or version control before replacing anything. Preserve Unity .meta files and GUIDs. Capture matching before views, mesh statistics and performance baselines. Use a three-ID allowlist for generation and import. Stage new outputs separately if existing scripts regenerate the full catalogue. Avoid changing shared materials used by the other cars. Confirm with a file comparison.

## 3. Select three existing showcase vehicles

Record the actual catalogue ID and name for each. Choose the nearest mechanically compatible entries. Explain any mismatch rather than changing wheelbase, drivetrain or physics to fit a sketch.

| Showcase | Art direction | Rear-view signature |
| --- | --- | --- |
| Front-engine sports coupe | Deep metallic racing red, long sculpted bonnet, low sweeping cabin, muscular rear shoulders, forged wheels and visible performance brakes | Precisely shaped deck edge, distinctive segmented lamps, diffuser and dual or quad exhaust |
| Mid-engine exotic | Liquid volcanic orange, exposed carbon accents, forward cabin, deep side channels, cooling ducts and lightweight wheels | Vented engine cover, layered three-dimensional lights, dramatic aero tunnels and diffuser |
| Performance off-road SUV | Satin forest green, dark metallic trim, upright cabin, rugged arches, reinforced lower bumpers, roof fittings, skid plates and all-terrain tyres | Substantial tailgate, strong vertical or wraparound lighting and protected lower corners |

Complete the coupe through a working Unity preview first. Use its results to refine the pipeline before building the other two. Give each car its own silhouette, panel layout and lamp design. Do not scale one body to produce all three.

## 4. Proportions and body construction

Use one Unity unit per metre. Preserve valid catalogue dimensions, track, wheel radius, axle centres, steering clearance, ground contact and suspension travel. Reference ranges guide visual judgement only.

| Class | Length m | Width m | Height m | Wheelbase m | Rim inches |
| --- | --- | --- | --- | --- | --- |
| Hatchback | 3.6-4.3 | 1.65-1.85 | 1.40-1.60 | 2.35-2.70 | 15-19 |
| Sports coupe | 4.1-4.8 | 1.75-2.00 | 1.20-1.45 | 2.40-2.90 | 18-21 |
| Supercar | 4.3-4.9 | 1.90-2.10 | 1.05-1.30 | 2.55-2.95 | 19-22 |
| Hypercar | 4.4-5.1 | 1.95-2.15 | 1.00-1.25 | 2.60-3.10 | 19-22 |
| Sports sedan | 4.4-5.2 | 1.80-2.05 | 1.35-1.55 | 2.60-3.15 | 17-22 |
| Off-road SUV | 4.2-5.3 | 1.85-2.15 | 1.65-2.00 | 2.50-3.20 | 17-22 |
| Muscle car | 4.6-5.2 | 1.85-2.05 | 1.30-1.50 | 2.65-3.10 | 18-22 |

Block out side, front, rear and top silhouettes against the axle positions. Establish overhangs, beltline, cabin volume, windshield rake, A/B/C pillars, roof crown and shoulder line. Review the untextured body in a neutral material before detailing.

Use controlled spline sections, lofts or subdivision surfaces. Improve the Python generator or use a compatible Blender pipeline if available. Run a highlight sweep over bonnet, roof, doors and quarter panels to expose pinching, faceting or discontinuities. Fix curves before increasing tessellation. Use small bevels to catch light, intentional creases, continuous normals and thickness at openings.

Keep clean topology, winding, tangents, UVs, bounds, origins and scale. Remove hidden geometry, duplicate faces, unintended overlaps, floating trim, broken triangles, visible seams and Z-fighting. Spend geometry on silhouettes and deep recesses. Bake shallow detail into shared maps.

## 5. Exterior detail pass

**Rear first.** Sculpt quarter panels, rear glass, deck or hatch, lamp recesses, bumper layers, registration recess, model lettering, reflectors, parking sensors and diffuser. Integrate a spoiler or wing only where appropriate. Add genuine depth to exhaust outlets using dark interiors and metal lips. Omit exhausts on EVs. Keep key shapes legible at normal chase-camera size.

**Front.** Shape bonnet creases, grille mesh, cooling openings, brake ducts, lower splitter, bumper joins, plate recess, tow cover and fictional emblem. Match vents to vehicle purpose. Use three-dimensional lamp housings with dark surrounds, projector optics, reflectors, light guides and lenses.

**Sides.** Define door cuts, handles, mirror supports and reflective inserts, seals, window trim, rocker panels, arch liners, side indicators and fuel or charging door. Add appropriate skirts, protective cladding or fender vents. Keep panel gaps narrow and consistent. Use decals and normal maps for small details.

**Future fleet direction.** Hatchbacks should look compact and agile, muscle cars broad and powerful, luxury sedans elegant and restrained, hypercars aerodynamically sculpted, rally cars reinforced with practical arches and mud flaps, and EVs streamlined with purposeful cooling. Document these directions for future production only.

## 6. Wheels and brakes

Develop reusable five-spoke, split-spoke, multi-spoke, Y-spoke, deep-dish, mesh, aero, track, reinforced off-road and classic muscle designs. Prioritise three sets that fit the showcase cars. Clearly identify variants deferred to later production.

Model barrel depth, bevelled lips, spoke thickness, offsets, lug nuts and centre caps. Use rounded tyre shoulders, correct sidewall ratios, tread and subtle fictional sidewall markings. Distinguish performance rubber from off-road tread. Include rotor faces, ventilated edges, drilled or slotted detail and class-appropriate calipers.

Tyre, rim and rotor spin together. Calipers follow steering and suspension while remaining outside the spin transform. Check full steering lock, compression, rebound and ground contact. Preserve existing physics pivots.

## 7. Shared automotive materials

Build a mobile URP paint shader or extend compatible existing materials. Support base colour, metallic and smoothness controls, clear-coat highlights, Fresnel response, subtle flakes, pearl tint, reflection probes and normal detail. Keep flakes stable in motion. Provide a cheaper fallback that preserves colour and highlight shape. Allow optional masks for future dirt, rain and scratches without implementing a weather system.

Support gloss, metallic, pearl, matte, satin, brushed metal, polished aluminium, woven and forged carbon. Use paint parameters for Glacier White, Obsidian Black, Graphite Grey, Liquid Silver, Midnight Blue, Racing Red, Volcano Orange, Solar Yellow, Emerald Green, Deep Burgundy, Electric Cyan, Royal Purple, Champagne Gold, Satin Titanium, Pearl White and dark racing green. Preserve existing garage selection and saved paint indices.

Use shared materials and measure batching. Compare material variants with MaterialPropertyBlocks where appropriate. Avoid accidental per-car instances and shader variant explosion. Check that garage recolouring affects only intended panels.

Create tinted automotive glass with controlled reflection, edge darkening, rubber seals and visible interiors. Add rear heating lines and optional roof glass where justified. Limit transparent layers, sorting errors and overdraw. Use simpler reflective tinted glass for distant cars.

## 8. Lighting and interiors

Separate daytime running lights, low/high beams, rear running lamps, brake segments, high-mounted brake light, reverse lamps and indicators. Prepare hazard controls. Connect available signals to existing game state and document any missing inputs. Test daylight, dusk, darkness, braking and reversing. Use emissive elements for distant traffic. Limit projected lights to cases supported by the existing quality budget. Avoid shadow-casting lights on every vehicle.

Make the interior visible through glass. Include a dashboard, steering wheel, seats, headrests, instrument cluster, centre console, display, vents, door cards, gear selector and mirror. Add belts and pedals where visible. Reuse modular economy, sport, luxury, racing, off-road and electric components. Prioritise exterior and garage views. Keep a path to a future cockpit camera.

## 9. Prefab integration and future customisation

Adapt this conceptual structure to the existing script contracts. Preserve required names, transforms, references and colliders.

    VehicleRoot
      PhysicsRoot
      VisualRoot
        Body, Hood, Bumpers, Skirts, Roof, Spoiler, Diffuser
        Exhaust, Mirrors, Badges, Glass, Interior
        Lights (separate left, right and centre elements)
        Wheels
          EachCorner
            SteeringAndSuspensionPivot
              SpinPivot (rim, tyre, rotor)
              Caliper
        CustomisationSockets
        LODGroup

Prepare sockets or replaceable components for bumpers, splitters, skirts, diffusers, wings, bonnets, roof accessories, mirrors, wheels, exhaust tips, widebody fenders and plates. Plan material masks or UVs for decals, wraps, caliper colours and tint. Allow future ride-height previews without changing physics. No new customisation menu in this phase.

## 10. Mobile LOD and memory targets

Count the entire rendered vehicle, including wheels, lights, interior and accessories.

| LOD | Triangles | Use |
| --- | --- | --- |
| 0 | 45,000-75,000 | Hero car, garage, cinematic or photo views on capable devices |
| 1 | 20,000-35,000 | Nearby rivals or lighter player model, reduced accessories |
| 2 | 8,000-15,000 | Mid-distance, simplified wheels, glass and lamps |
| 3 | 1,500-4,000 | Distant cars, simplified silhouette and emissive lighting |
| 4 | 300-800 | Very distant traffic, minimal materials and wheel forms |

Set Unity LODGroup thresholds by screen coverage. Inspect transitions during approach, overtaking and retreat. Prevent wheel popping, missing lights and abrupt silhouette changes. Confirm that only the intended renderers are active at each level.

Use up to 2048 square for justified hero detail, 512-1024 for shared materials and 256-512 for small parts. Use packed masks, atlases, mipmaps, ASTC with compatible fallbacks, measured mesh compression and instancing where beneficial. Avoid individual 4K sets. Share paint, glass, wheels and interiors.

Check startup dependencies. If detailed prefabs load with all catalogue entries, separate lightweight metadata from on-demand visuals while preserving existing IDs and spawning. Verify unloading during repeated garage switches. Estimate fleet storage using shared assets once plus unique per-car contributions. Report uncertainty separately from measured build size.

## 11. Review renders and acceptance tests

Create a reusable neutral studio preview with soft directional illumination, broad reflection highlights, grey floor, contact shadows, fixed exposure and matched camera settings. Save paired before/after renders of actual Unity assets. Keep the normal gameplay view as the first comparison. Concept images are not implementation evidence.

For each car capture front, rear, side, top, both three-quarter angles, low cinematic view, wheel, headlight, taillight, interior, chase camera, night and wet conditions where available. Include both side profiles. Check the same views at phone size. Record missing captures and reasons.

Automate checks where practical. For each showcase car record pass, fail or untested for these items.

- Unity compilation, asset import, missing shaders, broken references, UVs, normals, bounds and LOD completeness.
- Dimensions, wheel alignment, steering, spinning, suspension, braking, grounding and clearance.
- Garage selection, paint persistence, upgrades, saved car identity, AI spawning, traffic and chase camera.
- Day/night lamps, brake and reverse states, reflection stability, glass sorting and LOD transitions.
- Triangle and vertex count by LOD, submeshes, material count, draw calls, texture memory, loading time and installed contribution.
- Runtime frame times, peak memory and repeated vehicle switching. Identify hardware, resolution, quality and test duration. Keep editor results separate from real Android results.
- Verify the other 57 vehicles and unrelated systems remain unchanged. Run available build and validation tools safely. Do not run a bulk regeneration command that overwrites the catalogue.

If a tool or device is unavailable, continue independent work and identify exactly what remains unverified. Fix issues found and rerun affected checks.

## 12. Handoff and stopping point

Return a concise audit, reasons for the original visual problems, selected IDs, pipeline changes, actual asset paths, repeatable generation and preview commands, before/after renders, validation results, size projections, performance measurements, changed-file list and remaining limitations. Include a plan to scale the proven pipeline to the remaining 57 cars.

Stop after the three showcase vehicles and supporting tools are ready for review. Do not expand production to the rest of the fleet without the user's review.
