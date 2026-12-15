Real map data the island is shaped from (read by Assets/Editor/NzMap.cs when baking, not shipped in the game).
- NZ/*.png: elevation, "terrarium" format, {zoom}_{x}_{y}. Terrain Tiles by Mapzen on AWS Open Data.
  Sources include LINZ (New Zealand), SRTM, GMTED2010 and ETOPO1. https://registry.opendata.aws/terrain-tiles/
- NZ/routes.json: state highway lines, (c) OpenStreetMap contributors (ODbL), through the public OSRM router.
- fetch_nz.py downloads all of it again: python fetch_nz.py NZ
