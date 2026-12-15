"""All ten wheel designs on one sheet: wheels.py <outdir>."""
import sys, os; from core import *; import bl, detail
bl.studio((1600, 760), 64); i = 0
for st in detail.STYLE:
    spin, fix = detail.wheel(st, offroad=st == 'offroad', rim='rim' if i % 2 == 0 else 'silver'); x, z = (i % 5-2)*.76, .36+(i < 5)*.74
    for p in spin+fix: c, me, sm, _ = detail.FIN[p['mat']]; o = bl.add('w', p['V'], p['F'], p['N'], bl.mat(p['mat'], c, max(.03, (1-sm)**1.3), me), loc=(-x, 0, z))
    print(st, sum(len(p['F']) for p in spin+fix)); i += 1
bl.shoot(os.path.join(sys.argv[1], 'wheels.png'), ((.9, 5.2, .95), (0, 0, .72), 40))
