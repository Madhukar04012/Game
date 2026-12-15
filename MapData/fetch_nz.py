import math,urllib.request,os,sys,json,concurrent.futures as cf
out=sys.argv[1]
def t(lat,lon,z):
    n=2**z; r=math.radians(lat)
    return (lon+180)/360*n,(1-math.asinh(math.tan(r))/math.pi)/2*n
jobs=set()
x0,y0=t(-34.2,166.0,7); x1,y1=t(-47.5,179.0,7)
for x in range(int(x0),int(x1)+1):
    for y in range(int(y0),int(y1)+1): jobs.add((7,x,y))
# lat, lon, half-window km (real)
L=dict(auckland=(-36.85,174.78,14),rotorua=(-38.12,176.30,13),taupo=(-38.80,175.90,22),tongariro=(-39.20,175.60,16),taranaki=(-39.297,174.063,15),
 wellington=(-41.29,174.79,13),cook=(-43.62,170.17,19),queenstown=(-45.05,168.66,17),milford=(-44.64,167.90,14))
for k,(la,lo,w) in L.items():
    dla=w/111.2; dlo=w/(111.2*math.cos(math.radians(la)))
    a=t(la+dla,lo-dlo,11); b=t(la-dla,lo+dlo,11)
    for x in range(int(a[0]),int(b[0])+1):
        for y in range(int(a[1]),int(b[1])+1): jobs.add((11,x,y))
def get(j):
    z,x,y=j; p=f'{out}/{z}_{x}_{y}.png'
    if not os.path.exists(p):
        u=f'https://s3.amazonaws.com/elevation-tiles-prod/terrarium/{z}/{x}/{y}.png'
        d=urllib.request.urlopen(urllib.request.Request(u,headers={'User-Agent':'terrain-fetch/1.0'}),timeout=60).read()
        assert d[:4]==b'\x89PNG'; open(p,'wb').write(d)
    return os.path.getsize(p)
with cf.ThreadPoolExecutor(8) as e: s=list(e.map(get,sorted(jobs)))
print(len(s),'tiles',round(sum(s)/1e6,1),'MB')
# Highway routes (OSM data through the public OSRM router)
R=dict(
 north=[(-36.86,174.77),(-37.79,175.28),(-38.14,176.25),(-38.69,176.08),(-38.99,175.81),(-39.47,175.68),(-40.35,175.61),(-41.28,174.78)],
 taranaki=[(-38.99,175.81),(-38.88,175.26),(-39.06,174.08),(-39.59,174.28),(-39.93,175.05),(-40.35,175.61)],
 south=[(-41.29,174.00),(-42.40,173.68),(-43.53,172.63),(-44.00,170.48),(-43.73,170.10)],
 lakes=[(-43.73,170.10),(-44.26,170.10),(-44.70,169.15),(-45.03,168.66),(-45.41,167.72),(-44.67,167.93)],
 west=[(-45.03,168.66),(-44.70,169.14),(-43.88,169.04),(-43.39,170.18),(-42.45,171.21),(-42.94,171.56),(-43.53,172.63)])
res={}
for k,p in R.items():
    u='https://router.project-osrm.org/route/v1/driving/'+';'.join(f'{b},{a}' for a,b in p)+'?overview=simplified&geometries=geojson'
    try:
        d=json.load(urllib.request.urlopen(urllib.request.Request(u,headers={'User-Agent':'route-fetch/1.0'}),timeout=90)); c=d['routes'][0]['geometry']['coordinates']; res[k]=c
        print(k,len(c),'points',round(d['routes'][0]['distance']/1000),'km')
    except Exception as e: print(k,repr(e))
json.dump(res,open(out+'/routes.json','w'))
