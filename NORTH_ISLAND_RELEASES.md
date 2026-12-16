# Apex Coast | North Island rollout

![Three release regions](NORTH_ISLAND_RELEASES.svg)

Use three cumulative releases. Each update opens more roads and keeps every previously accessible route and player reward. The map follows the supplied view with Northland on the left. Boundaries are creative proposals, not surveyed borders. The earlier 150 km² suggestion is not a measured area.

## 01 · Launch — Auckland and Northland

Start in Auckland. Open the northern coast through Warkworth, Mangawhai, Whangārei and Kerikeri, plus the southern leg to Hamilton, Te Awamutu and Waihi. Give players a complete circuit with a city sprint, coastal race and gravel return. Check Twin Coast Highway and Northland Trail as starting points. Place future exits beyond Hamilton and Waihi, with signed turnarounds and working route guidance.

## 02 · Update 1 — Central, east and west

Connect Hamilton to Rotorua and Waihi to Tauranga. Open Whakatāne, Gisborne, Napier, Hastings, Taupō, Tongariro and the Taranaki loop through New Plymouth, Stratford and Hāwera. Use the Thermal Explorer Highway, Desert Road and Surf Highway as candidates. Feature a dry-to-wet mountain run and a coastal endurance loop. Leave southern exits after Hāwera, Tongariro and Hastings for the final update.

## 03 · Update 2 — Lower North Island

Connect Hāwera to Whanganui, Tongariro to the Palmerston North corridor and Hastings to Waipukurau. Continue through Masterton, Carterton, Greytown, Martinborough, the Hutt Valley and Porirua to Wellington. Finish with an Auckland–Wellington endurance event and a separate harbour hill climb.

## Integration checks for future implementation

- Treat these as content releases independent of the five engineering phases. Keep South Island benchmarks and existing developer access intact. Avoid removing content from existing player saves.
- Inspect Assets/Editor/NzMap.cs and RoadFinder.cs. The terrain uses compressed coordinates and local scaling. Match each proposed crossing to actual baked road segments and check connections in both directions. Named towns and routes are design goals, not claims of existing playable content.
- Assign stable region and segment IDs. Split crossing roads at safe junctions. Use one availability list for navigation, traffic, races, respawns, free roam and minimap. Ensure every event finishes inside available terrain. Provide a safe fallback for old save positions without deleting progress.
- For each update test fresh install and in-place upgrade, prior records and purchases, every border crossing, a full route drive, streaming frame times and installed size. Check that updating directly from launch to Update 2 opens all three regions.
