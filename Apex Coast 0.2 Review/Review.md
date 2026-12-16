# Apex Coast 0.2.0 | New Zealand scenery review

## World changes

1. Mountain ridges and erosion channels now vary with elevation. The bake protects roads, shorelines and settlements. It changed 1,049,550 elevation samples across the two islands.
2. Slope and clustering now shape the distribution of trees, undergrowth and rocks. The new bake contains 82,588 placements, up from 60,178.
3. Building variations include balconies, roof caps, facade fins and setbacks.
4. Animated gull flocks and a moving harbour launch add activity along the coast.

## Android startup

The previous build failed while creating a vehicle shadow because the Android player had stripped a collider dependency. The new shadow uses a shared disc mesh without a collider. The build also preserves primitive collider types and guards against missing colliders.

## Unity desktop previews

These are 1440 x 810 Ultra captures from the editor before the final balcony trim and vehicle shadow changes. The scenery is procedural and inspired by New Zealand. These views do not measure Android performance.

### Alpine Pacific Highway

![Alpine Pacific Highway](<Alpine Pacific Highway.png>)

### Aoraki

![Aoraki](<Aoraki.png>)

### CityRain

![CityRain](<CityRain.png>)

### Downtown

![Downtown](<Downtown.png>)

### Glacier Highway

![Glacier Highway](<Glacier Highway.png>)

### Harbour

![Harbour](<Harbour.png>)

### HQ

![HQ](<HQ.png>)

### Launch

![Launch](<Launch.png>)

### Milford Road

![Milford Road](<Milford Road.png>)

### Milford

![Milford](<Milford.png>)

### Pukaki

![Pukaki](<Pukaki.png>)

## Android 15 | MuMu API 35

The debug-signed ARM64 OpenGL ES build installed over 0.1.0. The launch log confirmed 10 roads and 60 cars. The observed frame counters are snapshots, not sustained performance measurements. The overlay text overlaps the menu in this build. The rain audio clip logged a sample length warning. The editor logged a search indexing error during preview capture. Neither blocked the run. Later concurrent edits to GameUI, ChaseCamera, Garage, RaceManager and Surfaces are outside this build.

### City | Auto Low

![City](MuMu-Gameplay.png)

### Beach | Auto Low

![Beach](MuMu-Beach.png)

### Waterfront | Ultra

![Ultra](MuMu-Ultra.png)
