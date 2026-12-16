# Apex Coast | New Zealand landscape review

These images are 1440 x 810 renders of the Unity project with Ultra settings, fixed cameras and the HUD hidden. The map retains its compressed New Zealand geography. Each view uses the real game materials and world generator.

## Changes

- A daylight panorama blended with cloud layers, moving shadows on terrain, roads and plants, and humidity that varies with location, elevation and time of day.
- More detail on snow and exposed rock, denser pine branches across three levels of detail, contour-following farm fences and shore foam.
- A new observation tower, louvred garage frontage, updated rural houses, and baked shop displays with weather-responsive light.
- Ultra SMAA and Medium FXAA. The fixed 2 GB project budget was retired. Hardware tiers and adaptive scaling remain in place.

## Verification and limitations

The player scripts compiled and Unity reported zero shader errors for 56 requested pass compilations. The Unity editor logged an indexing exception in SearchDatabase during startup. The batch review finished successfully and produced all nine images. The captures do not measure sustained performance. No Android build, mobile GPU profiling or gameplay run was performed in this pass. The earlier executables predate these changes. Vegetation silhouettes, repeated structures and mountain profiles still show procedural construction.

To repeat, run the Unity editor in batch mode with graphics enabled, using the ApexCoast project and the execute method LandscapeReview.Run. Omit the quit switch because the capture routine exits after rendering. The original files go to Logs/Landscape.

## Alpine Pacific Highway

![Alpine Pacific Highway](<Alpine Pacific Highway.png>)

## Pukaki

![Pukaki](<Pukaki.png>)

## Glacier Highway

![Glacier Highway](<Glacier Highway.png>)

## CityRain

![CityRain](<CityRain.png>)

## Harbour

![Harbour](<Harbour.png>)

## HQ

![HQ](<HQ.png>)

## Milford Road

![Milford Road](<Milford Road.png>)

## Milford

![Milford](<Milford.png>)

## Aoraki

![Aoraki](<Aoraki.png>)
