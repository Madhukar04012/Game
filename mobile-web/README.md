# Apex Coast (browser version)

A 3D racer that runs in a laptop or desktop browser with no install, made from the Apex Coast design files.
Open it from a web server (see below). It aims for a realistic look: physically based car paint, glass and
wheels, sky reflections, sun shadows, a dense coastal world and film-style post effects.

## What's in it

- One 2.5 km coastal circuit: beach, sea with reflections, hills and mountains, a town with a tower,
  grandstand with a crowd, trees, palms, pines, flowers, grass, rocks and sail boats.
- Three cars (Vexa GT, Orin Stradale, Taiga Trekker) and five rivals, each with its own paint and wheels.
  All six use one realistic concept-car body (see credits).
- Turning brake lights, steering front wheels, nitro flames, tyre smoke, skid marks and dust off the road.
- Chase, far chase and bonnet cameras with speed-based field of view, shake and motion blur.
- 1, 3 or 5 laps, easy, normal or hard rivals, best laps saved in the browser.
- Engine, tyre, wind and wave sounds made in the browser.

## Graphics presets

The menu has Graphics: Auto, Low, Medium, High and Ultra, plus Brightness.

| Preset | Meant for | What it turns on |
|---|---|---|
| Low | Integrated graphics | No shadows or post effects, light car model |
| Medium | Older or entry GPUs | 2048 shadows, SMAA, bloom, some grass |
| High | RTX 3050 to 3070 class laptops | 4096 shadows, 4x MSAA, water reflections, dense grass |
| Ultra | RTX 4080/4090/5080/5090 class | 8192 shadows, 8x MSAA, ambient occlusion (GTAO), 4x trees, 220k grass clumps, finest terrain, up to 2x render resolution |

Auto picks a preset from the graphics card the browser reports, steps down one level if the menu runs
under about 38 FPS, and adjusts render resolution during the race to hold frame rate.

What a browser can't do: this uses WebGL 2, not WebGPU, so there's no ray tracing, no screen-space
reflections and no hardware upscaling. Car reflections come from the sky and the sea, not the whole world.
It will not look like a console racer built on a full game engine.

## Controls

| Keyboard | Gamepad | Action |
|---|---|---|
| W / Up | RT | Accelerate |
| S / Down | LT | Brake, then reverse |
| A D / Left Right | Left stick or d-pad | Steer |
| Space | A | Drift |
| Shift or N | B, X or RB | Nitro |
| C | Y | Camera |
| R | Back | Back onto the road |
| Esc or P | Start | Pause |
| Enter | A or Start | Start race, race again |
| M | | Sound on or off |

Touch buttons still appear on phones and tablets.

## Run it locally

```
cd mobile-web
python3 -m http.server 8000
```

Then open `http://localhost:8000` in Chrome, Edge or Firefox.

## Files

- `index.html`: page, menus, HUD, touch buttons and import map.
- `sim.js`: track, car physics, rivals and race rules. No graphics, so Node can test it.
- `game.js`: renderer, presets, controls, camera, sound and game flow.
- `world.js`: sky, lighting, terrain, sea, road, buildings, plants and crowd.
- `cars.js`: loads the car model, paints each car, wheels, lights and flames.
- `fx.js`: tyre smoke, skid marks and post effects.
- `textures.js`: road, grass, sand, rock and other textures, all generated in code.
- `assets/car.json`, `assets/car_lod.json`: the car model (full and lighter version) as GLB bytes in base64.
  The page host serves .json but not .glb and blocks data: and blob: URLs, so `cars.js` decodes them in memory
  (no WebAssembly). If the detailed model fails to download, the game races with the lighter one.
- `lib/`: three.js 0.170 and the add-ons used.
- `test/sim-test.js`: checks the track and runs full computer races (`node test/sim-test.js`).
- `test/game-smoke.mjs`: runs the whole game in Node with a stand-in browser, plays races with keyboard and
  gamepad, and switches every preset (`node --import ./test/register.mjs test/game-smoke.mjs`,
  optional arguments: a preset name, a GPU name such as "NVIDIA GeForce RTX 5090"; `FAIL_FULL=1` tests the
  lighter-model fallback). Its stand-in browser blocks what the game page blocks (data: and blob: URLs,
  WebAssembly), checks the car textures load, and, when `glslangValidator` is installed
  (`apt install glslang-tools`), compiles and links every shader the game generates. It can't show pictures.
- `test/prepcar.mjs`, `test/glb2json.mjs`: how the car model was prepared (logos removed, textures compressed,
  geometry quantized, wrapped as JSON).
- `lib/addons/postprocessing/SMAAPass.js` is changed from three.js to decode its lookup images from bytes.

## Credits and licences

- Car model: [Car Concept](https://github.com/KhronosGroup/glTF-Sample-Assets/tree/main/Models/CarConcept)
  by Eric Chadwick, © 2024 Darmstadt Graphics Group GmbH, [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/),
  based on Free Concept Car 004 by Unity Fan (CC0). Changed for this game: logos, plate and emblem removed,
  textures resized and compressed, paint and wheels recoloured.
- three.js: MIT licence, © three.js authors.

The car names, track and everything else are this project's own. No real car brands, logos or artwork from
other games are used.
