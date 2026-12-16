# -*- coding: utf-8 -*-
"""Writes site/index.html (car design book) from cars.json, lineup.json, blueprints/ and renders/."""

import html, json, os, shutil



HERE = os.path.dirname(os.path.abspath(__file__))

SITE = os.path.join(HERE, "site")

E = html.escape



cars = json.load(open(os.path.join(HERE, "cars_full.json")))["cars"]

lineup = json.load(open(os.path.join(HERE, "lineup.json")))

os.makedirs(SITE, exist_ok=True)

for sub in ("blueprints", "renders"):

    if os.path.isdir(os.path.join(HERE, sub)):

        shutil.copytree(os.path.join(HERE, sub), os.path.join(SITE, sub), dirs_exist_ok=True)





def has(p):

    return os.path.exists(os.path.join(SITE, p))





def spec_rows(c):

    rows = [("Class", c["class"]), ("Length × width × height", f'{c["length"]:.2f} × {c["width"]:.2f} × {c["height"]:.2f} m'),

            ("Wheelbase / track", f'{c["wheelbase"]:.2f} m / {c["track"]:.2f} m'), ("Mass", f'{c["massKg"]:,} kg'),

            ("Engine", c["engine"]), ("Power / torque", f'{c["powerKw"]} kW ({round(c["powerKw"] * 1.341)} hp) / {c["torqueNm"]} Nm'),

            ("Drivetrain", f'{c["drivetrain"]}, {round(c["frontWeight"] * 100)}/{round(100 - c["frontWeight"] * 100)} weight front/rear'),

            ("Gearbox", c["gearbox"]), ("0–100 km/h / top speed", f'{c["zeroTo100"]} s / {c["topSpeedKmh"]} km/h'), ("Tyres", c["tyres"])]

    return "".join(f"<tr><th>{E(k)}</th><td>{E(v)}</td></tr>" for k, v in rows)





def game_rows(c):

    return " Â· ".join(f"{k} {v}" for k, v in c["game"].items())





m1 = {n for g in lineup for n, d, m in g["cars"] if m}

by_name = {c["name"]: c for c in cars}



car_html = ""

for c in (by_name[n] for n in by_name if n in m1):

    shots = "".join(f'<img src="renders/{c["id"]}_{t}.png" alt="{E(c["name"])} 3D model, {t} three-quarter view" loading="lazy">'

                    for t in ("front", "rear") if has(f'renders/{c["id"]}_{t}.png'))

    car_html += f'''<section class="car" id="{c["id"].lower()}">

<div class="head"><span class="dot" style="background:{c["paint"]}"></span><h2>{E(c["name"])}</h2><span class="cls">{E(c["class"])}</span><span class="m1tag">Milestone 1</span></div>

<p class="tag">{E(c["tagline"])}</p>

<img class="bp" src="blueprints/{c["id"]}.svg" alt="{E(c["name"])} blueprint: side, top, front and rear views with dimensions">

<div class="two"><table>{spec_rows(c)}</table>

<div><h3>How it drives</h3><p>{E(c["handling"])}</p><h3>Unity values (CarSpec)</h3><p class="mono">{E(game_rows(c))}</p></div></div>

<div class="shots">{shots}</div></section>'''





def card(c):

    return f'''<article class="card"><img src="renders/{c["id"]}_front.png" alt="{E(c["name"])} 3D model" loading="lazy">

<div class="cb"><h4><span class="dot sm" style="background:{c["paint"]}"></span>{E(c["name"])}</h4>

<p class="key">{c["powerKw"]} kW · {c["massKg"]:,} kg · {E(c["drivetrain"])} · 0–100 {c["zeroTo100"]} s · {c["topSpeedKmh"]} km/h</p>

<p>{E(c["handling"])}</p>

<details><summary>Blueprint and full specs</summary><img class="bp" src="blueprints/{c["id"]}.svg" alt="{E(c["name"])} blueprint" loading="lazy">

<table>{spec_rows(c)}</table><p class="mono">{E(game_rows(c))}</p></details></div></article>'''





total = sum(len(g["cars"]) for g in lineup)

line_html = "".join(

    f'''<div class="cls-block" id="{E(g["cls"].lower().replace(" ", "-"))}"><div class="cls-name"><h3>{E(g["cls"])}</h3><p>{E(g["feel"])}</p><p class="ref">Sized from: {E(g["ref"])}</p></div>

<div class="cards">{"".join(card(by_name[n]) for n, d, m in g["cars"])}</div></div>'''

    for g in lineup)



page = f'''<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">

<title>Apex Coast car designs</title>

<meta name="claude:search" content="Car design book for Apex Coast, a mobile open-world racing game. Shows blueprint sheets with side, top, front and rear views, spec sheets and 3D model renders for the first three cars, and the planned 60-car lineup in eight classes. Styled like a technical blueprint.">

<link rel="preconnect" href="https://fonts.googleapis.com"><link href="https://fonts.googleapis.com/css2?family=Barlow+Condensed:wght@600;700&family=Inter:wght@400;600&display=swap" rel="stylesheet">

<style>

:root{{color-scheme:light dark;--bg:light-dark(#f3f7fb,#0b1d30);--ink:light-dark(#10243a,#e6f0fb);--soft:light-dark(#4b6077,#9fb6cd);--line:light-dark(#cfdbe7,#1f3a57);--card:light-dark(#fff,#10263d);--blue:#0f3a63;--acc:#ffb020}}

:root[data-theme=light]{{color-scheme:light}}:root[data-theme=dark]{{color-scheme:dark}}

*{{box-sizing:border-box;min-width:0}}body{{margin:0;background:var(--bg);color:var(--ink);font:16px/1.55 Inter,system-ui,sans-serif;overflow-x:clip}}

h1,h2,h3{{font-family:"Barlow Condensed",Inter,sans-serif;line-height:1.05;margin:0}}

.hero{{background:var(--blue);color:#e8f1ff;padding:28px 16px 32px}}.wrap{{max-width:1240px;margin:0 auto;padding:0 16px}}

.hero h1{{font-size:clamp(34px,6vw,52px);color:#fff}}.hero p{{max-width:68ch;color:#cfe0f5}}.hero img{{width:100%;margin-top:18px;border:1px solid #3e6d99;border-radius:6px}}

nav{{display:flex;gap:10px;flex-wrap:wrap;margin-top:14px}}nav a{{color:#0f3a63;background:var(--acc);padding:10px 14px;border-radius:6px;font-weight:600;text-decoration:none}}

.note{{background:#123f6b;border-left:4px solid var(--acc);padding:10px 14px;border-radius:4px;color:#e8f1ff;max-width:80ch}}

.car{{padding:34px 0;border-bottom:1px solid var(--line)}}.head{{display:flex;align-items:center;gap:12px;flex-wrap:wrap}}.head h2{{font-size:clamp(30px,5vw,44px)}}

.dot{{width:22px;height:22px;border-radius:50%;border:2px solid var(--ink)}}.cls{{background:var(--acc);color:#10243a;font-weight:600;padding:3px 10px;border-radius:4px}}

.tag{{color:var(--soft);font-size:17px}}.bp{{width:100%;border-radius:6px;display:block}}

.two{{display:grid;grid-template-columns:minmax(0,1.1fr) minmax(0,1fr);gap:28px;margin-top:18px}}@media(max-width:760px){{.two{{grid-template-columns:minmax(0,1fr)}}}}

table{{border-collapse:collapse;width:100%;background:var(--card)}}th,td{{text-align:left;padding:7px 10px;border-bottom:1px solid var(--line);vertical-align:top}}th{{color:var(--soft);font-weight:600;width:42%}}

h3{{font-size:24px;margin:4px 0 6px}}.mono{{font:14px/1.6 ui-monospace,Consolas,monospace;color:var(--soft)}}

.shots{{display:grid;grid-template-columns:repeat(auto-fit,minmax(260px,1fr));gap:12px;margin-top:16px}}.shots img{{width:100%;border-radius:6px;border:1px solid var(--line)}}

.cards{{display:grid;grid-template-columns:repeat(auto-fill,minmax(270px,1fr));gap:14px}}.card{{background:var(--card);border:1px solid var(--line);border-radius:8px;overflow:hidden}}

.card>img{{width:100%;display:block;aspect-ratio:16/9;object-fit:cover}}.cb{{padding:10px 14px 14px}}.cb p{{margin:6px 0;font-size:15px}}h4{{font:700 22px "Barlow Condensed",Inter,sans-serif;margin:0;display:flex;align-items:center;gap:8px}}

.dot.sm{{width:14px;height:14px;border-width:1px}}.key{{color:var(--soft);font-size:14px!important}}summary{{cursor:pointer;font-weight:600;padding:8px 0;min-height:44px}}

.m1tag{{border:2px solid var(--acc);padding:2px 8px;border-radius:4px;font-weight:600}}.cls-block{{padding:22px 0;border-top:1px solid var(--line)}}.cls-name{{margin-bottom:12px}}.cls-name h3{{font-size:30px}}

.lineup h2{{font-size:clamp(30px,5vw,44px);margin:34px 0 6px}}.cls-row{{display:grid;grid-template-columns:minmax(0,240px) minmax(0,1fr);gap:20px;padding:18px 0;border-top:1px solid var(--line)}}

@media(max-width:700px){{.cls-row{{grid-template-columns:minmax(0,1fr)}}}}.cls-name p{{margin:2px 0;color:var(--soft)}}.ref{{font-size:14px}}

ul{{list-style:none;margin:0;padding:0;display:grid;grid-template-columns:repeat(auto-fill,minmax(220px,1fr));gap:8px}}

li{{background:var(--card);border:1px solid var(--line);border-radius:6px;padding:9px 12px}}li b{{display:block}}li span{{color:var(--soft);font-size:14px}}

li.m1{{border:2px solid var(--acc)}}li em{{display:block;font-style:normal;font-size:13px;color:#b5740a;font-weight:600}}

footer{{padding:30px 0 50px;color:var(--soft);font-size:14px}}footer a{{color:inherit}}

</style></head><body>

<header class="hero"><div class="wrap"><h1>Apex Coast car designs</h1>

<p>Blueprints, spec sheets and game-ready low-poly models for all {total} cars in eight classes, starting with the three Milestone 1 cars. All names and shapes are our own; sizes and weights follow the published figures of each real-world car type.</p>

<p class="note">Why not traced real blueprints: no blueprint source online lets you reuse its drawings, and carmakers protect their car shapes and badges. So every car here uses real-world proportions with our own body, grille, lights and name.</p>

<nav>{"".join(f'<a href="#{c["id"].lower()}">{E(c["name"])}</a>' for c in cars if c["name"] in m1)}{"".join(f'<a href="#{E(g["cls"].lower().replace(" ", "-"))}">{E(g["cls"])}</a>' for g in lineup)}</nav>

<img src="blueprints/{cars[-1]["id"]}.svg" alt="Blueprint sheet of the {E(cars[-1]["name"])}"></div></header>

<main class="wrap">{car_html}

<section class="lineup" id="lineup"><h2>The {total}-car lineup</h2><p>Every car has a blueprint, a spec sheet and a low-poly 3D model with three levels of detail in the Unity project. Open "Blueprint and full specs" on any card.</p>{line_html}</section></main>

<footer class="wrap">Size references: Wikipedia pages for typical cars of each class (hot hatch, sports coupe, 1960s muscle car, mid-engine supercar, hypercar, off-road truck, Group C and Le Mans Hypercar rules). Mobile budget: Android geometry guide (halve triangles at each LOD).

Model files: Assets/Cars in the Unity project, made by CarDesign/make_cars.py.</footer>

</body></html>'''

open(os.path.join(SITE, "index.html"), "w", encoding="utf-8").write(page)

print("wrote", os.path.join(SITE, "index.html"))

