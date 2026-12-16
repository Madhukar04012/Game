# Apex Coast Mobile (web version)

A small 3D arcade racer for phone browsers, made from the Apex Coast design files.
It runs in any modern browser with no install: open `index.html` from a web server.

## What's in it

- One 2.5 km coastal circuit: beach and sea on one side, hills, houses and a city with a tall tower on the other,
  red-flowering coastal trees, Norfolk-style pines, sail boats and a volcanic island offshore.
- Three cars to pick, styled after the Apex Coast showcase cars:
  - **Vexa GT** (red front-engine coupe): balanced.
  - **Orin Stradale** (orange mid-engine supercar): fastest, slides more.
  - **Taiga Trekker** (green 4x4): slower, grippy, loses less speed on grass.
- Five computer rivals (easy, normal or hard), 1, 3 or 5 laps.
- Countdown, positions, lap counter, race clock, last and best lap, results table.
- Best lap and best race time are saved on the device.
- Drift (fills the nitro bar) and nitro boost.
- Engine, tyre, wind and wave sounds made in the browser, with a sound switch.
- A minimap, three camera views, a reset button for when you get stuck, pause.

## Controls

| Phone | Keyboard | Action |
|---|---|---|
| ◀ ▶ (bottom left) | Arrow keys or A / D | Steer |
| GAS | Up arrow or W | Accelerate |
| BRAKE | Down arrow or S | Brake, then reverse |
| DRIFT | Space | Drift through a bend |
| NITRO | Shift or N | Boost |
| CAM / RESET / ‖ | C / R / P or Esc | Camera, back onto the road, pause |

"Auto gas" in the menu holds the throttle for you, so one thumb can just steer and brake.
Landscape works best on a phone; portrait works too.

## Run it locally

```
cd mobile-web
python3 -m http.server 8000
```

Then open `http://<your computer's IP>:8000` on your phone (same Wi-Fi), or `http://localhost:8000` on the computer.

## Files

- `index.html`: page, styles, menus, HUD and touch buttons.
- `sim.js`: track, car physics, rivals and race rules. No graphics, so Node can test it.
- `game.js`: 3D world, car models, camera, controls, sound and game flow.
- `three.min.js`: three.js r149 (MIT licence, copyright three.js authors).
- `test/sim-test.js`: checks the track and runs full computer races on every difficulty (`node test/sim-test.js`).
- `test/game-smoke.js`: runs the whole game in Node with a stand-in browser and plays a race from menu to results
  (`node test/game-smoke.js`). It can't check how things look, only that nothing breaks.

Everything here is original: the car names and shapes come from this project's own design files,
and no artwork, logos or sounds from other games are used.
