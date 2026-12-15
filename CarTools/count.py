import importlib, sys, detail
car = importlib.import_module(sys.argv[1]); o = (detail.Build.region, detail.Build.gap)
def wrap(fn, n):
    def g(s, *a, **k): x = len(s.k.F); fn(s, *a, **k); print(n, a[1] if isinstance(a[1], str) else '', x, '->', len(s.k.F)) if len(s.k.F)-x > 600 else 0
    return g
detail.Build.region, detail.Build.gap = wrap(o[0], 'region'), wrap(o[1], 'gap'); b = detail.Build(car, 0); car.build(b)
