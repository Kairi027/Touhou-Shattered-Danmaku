# 组合雾之湖的地图方案与预览，提供地图导出工具复用的绘制函数。
from PIL import Image,ImageDraw,ImageFont,ImageFilter,ImageEnhance
import math, random, json
from pathlib import Path
ROOT=Path(__file__).resolve().parent
ART=Path.cwd()/'Assets/Resources/WorldArt'
W,H=1400,1050
FONT='C:/Windows/Fonts/msyh.ttc'
SCHEMES={
 'A':dict(name='溪谷青森',sub='分汊溪流 · 林间空地 · 花草平原',seed=51,grass=(94,141,65),dark=(49,95,54),water=(48,129,153),bank=(167,176,109),rock=(137,145,136),tint=(1.05,1.03,.88)),
 'B':dict(name='古木幽林',sub='古木盘根 · 苔石幽潭 · 月色冰湖',seed=147,grass=(63,113,91),dark=(29,65,68),water=(42,93,123),bank=(116,153,125),rock=(111,130,139),tint=(.69,.9,1.0)),
 'C':dict(name='高原晴岚',sub='松林草甸 · 层叠山台 · 宽江晴冰',seed=229,grass=(144,157,88),dark=(74,113,65),water=(61,133,168),bank=(190,185,132),rock=(165,161,140),tint=(1.03,1.03,.9))}
def clamp(v):return max(0,min(255,int(v)))
def color(c,delta):return tuple(clamp(v+delta) for v in c)
def font(sz):return ImageFont.truetype(FONT,sz)
def pathline(d,pts,fill,width):
 d.line(pts,fill=fill,width=width,joint='curve')
 r=width//2
 for x,y in pts:d.ellipse((x-r,y-r,x+r,y+r),fill=fill)
def distance(p,points):
 best=1e9
 for a,b in zip(points,points[1:]):
  dx=b[0]-a[0];dy=b[1]-a[1];t=max(0,min(1,((p[0]-a[0])*dx+(p[1]-a[1])*dy)/(dx*dx+dy*dy or 1)))
  best=min(best,math.hypot(p[0]-a[0]-t*dx,p[1]-a[1]-t*dy))
 return best
def blob(cx,cy,rx,ry,seed,n=22):
 rr=random.Random(seed)
 return [(int(cx+math.cos(i*math.tau/n)*rx*rr.uniform(.88,1.1)),int(cy+math.sin(i*math.tau/n)*ry*rr.uniform(.88,1.1))) for i in range(n)]
def tint(im,fac):
 r,g,b,a=im.split();return Image.merge('RGBA',(r.point(lambda v:clamp(v*fac[0])),g.point(lambda v:clamp(v*fac[1])),b.point(lambda v:clamp(v*fac[2])),a))
def sprite(name,size,fac=(1,1,1)):
 im=Image.open(ART/(name+'.png')).convert('RGBA');im=im.resize(size,Image.Resampling.NEAREST)
 return tint(im,fac)
def stamp(im,sp,x,y):im.alpha_composite(sp,(int(x-sp.width/2),int(y-sp.height*.85)))
def build(code):
 cfg=SCHEMES[code];r=random.Random(cfg['seed']);im=Image.new('RGBA',(W,H),cfg['grass']);d=ImageDraw.Draw(im)
 # Terrain variation is a low-frequency mosaic, with small grass strokes layered later.
 for y in range(0,H,5):
  for x in range(0,W,5):
   v=int(4*math.sin(x/71)+3*math.cos(y/67)+r.uniform(-3,3));d.rectangle((x,y,x+4,y+4),fill=color(cfg['grass'],v))
 route=[(172,927),(172,813),(270,727),(370,655),(466,581),(573,529),(752,565),(846,600),(941,514),(845,423),(713,332),(877,321),(1004,315),(1071,294),(1092,244),(1146,224)]
 if code=='B':
  route=[(172,927),(172,813),(268,732),(377,681),(467,592),(579,539),(752,578),(849,619),(942,529),(855,426),(715,332),(890,321),(1004,315),(1071,294),(1092,244),(1146,224)]
 if code=='C':
  route=[(172,927),(172,813),(278,737),(390,664),(485,602),(587,534),(756,568),(866,594),(957,512),(851,420),(715,332),(890,321),(1004,315),(1071,294),(1092,244),(1146,224)]
 # Woodland mass uses scalloped grass boundaries, not rectangular terrain.
 forestmask=Image.new('L',(W,H));fd=ImageDraw.Draw(forestmask)
 for cx,cy,rx,ry in [(220,678,208,222),(393,522,230,192),(557,455,165,158)]:fd.polygon(blob(cx,cy,rx,ry,cx+cfg['seed']),fill=255)
 woodland=Image.new('RGBA',(W,H),cfg['dark']);im=Image.composite(woodland,im,forestmask);d=ImageDraw.Draw(im)
 # Under-canopy patches and warm combat glades, each has its own irregular contour.
 nodes=route[2:9]+[route[10]]
 for idx,(cx,cy) in enumerate(nodes):
  if idx<4:
   d.polygon(blob(cx,cy,70 if code!='B' else 63,51,idx+cfg['seed']),fill=color(cfg['grass'],8))
 # River flowing around the east island, with continuous banks and ripple highlights.
 river=[(1036,-30),(1020,91),(1040,181),(1024,274),(1035,359),(1076,450),(1120,560),(1165,667),(1188,833),(1150,1080)]
 if code=='B':river=[(1058,-30),(1072,91),(1048,181),(1024,274),(1035,359),(1100,470),(1090,600),(1175,740),(1205,900),(1150,1080)]
 rw=91 if code!='C' else 126
 pathline(d,river,cfg['bank'],rw+17);pathline(d,river,color(cfg['water'],17),rw+6);pathline(d,river,cfg['water'],rw)
 lake=blob(1191,205,185,177,cfg['seed']+91,36);d.polygon(lake,fill=cfg['bank']);d.polygon(blob(1191,205,177,169,cfg['seed']+91,36),fill=cfg['water'])
 # Forest streams skirt, rather than interrupt, the main route.
 streams=[[(80,388),(165,432),(236,465),(289,520),(334,548)],[(334,548),(397,479),(457,433),(531,403),(631,418)]]
 if code=='A':streams.append([(165,432),(183,515),(231,570),(276,588),(334,548)])
 if code=='B':
  for x,y,rx,ry in [(160,548,55,37),(374,462,53,31),(575,411,47,25)]:d.polygon(blob(x,y,rx,ry,x),fill=cfg['bank']);d.polygon(blob(x,y,rx-5,ry-4,x),fill=cfg['water'])
 if code=='B':streams += [[(50,615),(115,620),(137,662),(210,685)],[(392,389),(470,341),(570,357),(615,407)]]
 for st in streams:pathline(d,st,cfg['bank'],27);pathline(d,st,cfg['water'],18)
 watermask=Image.new('L',(W,H));wd=ImageDraw.Draw(watermask);pathline(wd,river,255,rw);wd.polygon(lake,fill=255)
 for st in streams:pathline(wd,st,255,18)
 # Fine ripples are grouped into moving-looking horizontal stacks.
 for _ in range(2200):
  x=r.randrange(W);y=r.randrange(H)
  if watermask.getpixel((x,y)):
   c=color(cfg['water'],r.choice([13,26,40]));d.line((x,y,x+r.randrange(3,15),y),fill=c,width=1)
 # Canyon: exposed south-facing walls, tiered rims and actual dark voids.
 mountains=[blob(783,468,123,91,4+cfg['seed']),blob(885,665,151,102,9+cfg['seed']),blob(966,430,100,93,2+cfg['seed'])]
 if code=='C':mountains += [blob(632,203,154,83,24),blob(380,235,102,56,26)]
 for mi,poly in enumerate(mountains):
  shadow=[(x-30,y+55) for x,y in poly];d.polygon(shadow,fill=color(cfg['grass'],-34))
  wall=[(x,y+30) for x,y in poly];d.polygon(wall,fill=color(cfg['rock'],-48))
  for j in range(len(poly)):
   a=poly[j];b=poly[(j+1)%len(poly)]
   if b[0]<a[0]:d.polygon([a,b,(b[0],b[1]+30),(a[0],a[1]+30)],fill=color(cfg['rock'],-34-(j%3)*7))
  d.polygon(poly,fill=cfg['rock']);d.line(poly+[poly[0]],fill=color(cfg['rock'],30),width=3)
  # Stratified stone faces and narrow fissures.
  for j in range(0,len(poly),2):
   x,y=poly[j];d.line((x,y+6,x+12,y+7),fill=color(cfg['rock'],-23));d.line((x+3,y+14,x+11,y+14),fill=color(cfg['rock'],-28))
  for _ in range(45):
   x=int(sum(p[0] for p in poly)/len(poly)+r.uniform(-60,60));y=int(sum(p[1] for p in poly)/len(poly)+r.uniform(-27,27));d.line((x,y,x+r.randint(2,9),y),fill=color(cfg['rock'],r.choice([-20,15,25])))
 chasms=[blob(797,626,80,24,4),blob(967,578,61,25,6)]
 for poly in chasms:
  d.polygon([(x,y+5) for x,y in poly],fill=color(cfg['rock'],20));d.polygon(poly,fill=(26,36,48));d.line(poly[:len(poly)//2],fill=(60,69,76),width=3)
 # Paths and battle clearings. Earth narrows through canyon and widens in meadow.
 for i,(a,b) in enumerate(zip(route,route[1:])):
  if i>=12:continue
  width=22 if 5<=i<=8 else 19
  pathline(d,[a,b],color(cfg['bank'],-15),width+8);pathline(d,[a,b],(172,155,104) if code!='B' else (136,145,113),width)
 for idx,(cx,cy) in enumerate(nodes):
  fill=(160,158,116) if 4<=idx<7 else color(cfg['grass'],12)
  d.polygon(blob(cx,cy,61 if idx<4 else 57,42,idx+34),fill=fill)
 # Light path wear makes the glades connected but not barren disks.
 for _ in range(15000):
  x=r.randrange(W);y=r.randrange(H)
  if watermask.getpixel((x,y)):continue
  near=distance((x,y),route[:13]);isforest=bool(forestmask.getpixel((x,y)))
  if near<10:
   if r.random()<.35:d.point((x,y),fill=(190,174,119))
  else:
   c=color(cfg['grass'],-14 if isforest else r.choice([-13,13,24]));d.line((x,y,x+1,y-2),fill=c)
 # Wooden bridge spans all river banks and connects to stable bank approach + temporary ice.
 bx0,bx1,by=978,1090,315
 d.rectangle((bx0,by-18,bx1,by+19),fill=(54,55,52))
 for x in range(bx0,bx1,6):
  d.rectangle((x,by-16,x+4,by+16),fill=(163+(x%4)*4,114,66));d.line((x,by-12,x+3,by-12),fill=(197,146,80))
 for y in [by-21,by+21]:
  d.line((bx0-2,y,bx1+2,y),fill=(88,64,43),width=3)
  for x in range(bx0,bx1+1,24):d.rectangle((x-2,y-4,x+2,y+5),fill=(116,83,47));d.point((x,y-4),fill=(211,178,107))
 # Ice shelf shape and shallow white contour.
 icepoly=blob(1197,188,119,100,cfg['seed']+5,32)
 d.polygon([(x,y+5) for x,y in icepoly],fill=(41,103,144));d.polygon(icepoly,fill=(145,213,222));d.line(icepoly+[icepoly[0]],fill=(223,246,235),width=4)
 d.polygon(blob(1197,188,107,88,cfg['seed']+5,32),fill=(169,224,229))
 for _ in range(140):
  x=r.randrange(1092,1300);y=r.randrange(112,266)
  if ((x-1197)/103)**2+((y-188)/83)**2<1:d.line((x,y,x+r.randrange(3,11),y),fill=r.choice([(195,237,237),(139,205,221),(220,245,240)]))
 for x,y in [(1100,309),(1112,291),(1126,275),(1142,260),(1155,245)]:
  poly=blob(x,y,15,12,x+y,8);d.polygon([(a,b+3) for a,b in poly],fill=(48,130,154));d.polygon(poly,fill=(213,237,230));d.line(poly+[poly[0]],fill=(242,252,245),width=2);d.line((x-9,y+1,x-1,y-2,x+4,y+5),fill=(107,164,186),width=1)
 # Stone surfacing: flecked strata and broken facets, clipped to actual mountain polygons.
 stoneMask=Image.new('L',(W,H));sd=ImageDraw.Draw(stoneMask)
 for poly in mountains:sd.polygon(poly,fill=255)
 for poly in chasms:sd.polygon(poly,fill=0)
 for _ in range(5200):
  x=r.randrange(500,1030);y=r.randrange(130,800)
  if not stoneMask.getpixel((x,y)) or distance((x,y),route)<36:continue
  tone=r.choice([-26,-17,-10,12,19,29]);c=color(cfg['rock'],tone)
  ww=r.randrange(3,15);hh=r.randrange(1,4)
  d.line((x,y,x+ww,y),fill=c,width=hh)
  if r.random()<.22:
   d.line((x,y,x-3,y+3,x+ww//2,y+4),fill=color(cfg['rock'],-35),width=1)
 # South faces get long, staggered strata and vertical cracks.
 for poly in mountains:
  for a,b in zip(poly,poly[1:]+poly[:1]):
   if b[0]>=a[0]:continue
   dx=b[0]-a[0];dy=b[1]-a[1]
   for k in range(1,5):
    yy=k*6;d.line((a[0],a[1]+yy,b[0],b[1]+yy),fill=color(cfg['rock'],-25-k*5),width=1)
   for k in range(1,max(2,int(abs(dx)/12))):
    t=k/max(2,int(abs(dx)/12));x=a[0]+dx*t;y=a[1]+dy*t
    d.line((x,y+3,x-2,y+11,x+1,y+22),fill=color(cfg['rock'],-56),width=1)
 # Black cliff interiors stay bare; a narrow face exposes the drop.
 for poly in chasms:
  d.polygon(poly,fill=(24,31,43));d.line(poly+[poly[0]],fill=(88,91,91),width=2)
  for x,y in poly[::2]:d.line((x,y,x+3,y+7),fill=(55,64,73),width=2)
 # Vegetation in little shoreline clumps, with reeds reflected beside the bank.
 for st in streams:
  for a,b in zip(st,st[1:]):
   for k in range(3):
    t=(k+.3)/3;x=int(a[0]+(b[0]-a[0])*t);y=int(a[1]+(b[1]-a[1])*t)
    for j in range(4):d.line((x+j*2,y+15,x+j*2-2,y+8-r.randrange(4)),fill=color(cfg['grass'],-16),width=1)
 # Tree group composition: clearings, shorelines and combat surfaces remain open.
 objects=[];trees=[]
 for _ in range(2350 if code=='B' else 1800 if code=='A' else 1250):
  x=r.randrange(25,970);y=r.randrange(80,1020)
  if watermask.getpixel((x,y)) or distance((x,y),route)<48:continue
  if any(math.hypot((x-cx)*.8,(y-cy)*1.15)<70 for cx,cy in nodes):continue
  forest=bool(forestmask.getpixel((x,y)))
  meadow=(470<x<935 and 200<y<400)
  if not forest and r.random()>(.06 if meadow else .15):continue
  if (x>640 and 380<y<770) or (code=='C' and y<300):continue
  minspace=19 if code=='B' else 23 if code=='A' else 29
  if any((x-a)**2+(y-b)**2<minspace**2 for a,b in trees):continue
  trees.append((x,y));name='pine' if code=='C' or r.random()<.25 else 'oak'
  size=r.uniform(.87,1.13)*(1.2 if code=='B' else 1)
  sp=sprite(name,(int(48*size),int((72 if name=='pine' else 64)*size)),cfg['tint']);objects.append((y,'tree',sp,x,y))
 # Ground detail clusters, not a homogeneous repeated grid.
 for _ in range(2300):
  x=r.randrange(15,W-15);y=r.randrange(60,H-10)
  if watermask.getpixel((x,y)) or x>1030 or distance((x,y),route)<18:continue
  if x>650 and 390<y<760:continue
  if r.random()<.25:
   for j in range(r.randrange(3,9)):
    xx=x+r.randrange(-8,9);yy=y+r.randrange(-5,6);c=r.choice([(218,219,143),(241,218,169),(202,155,167),(184,212,165)]);d.rectangle((xx,yy,xx+1,yy+1),fill=c)
  elif r.random()<.35:objects.append((y,'grass',sprite('tuft',(12,12),cfg['tint']),x,y))
 for x,y in [(561,310),(610,353),(771,275),(792,357),(640,274),(805,418),(938,676),(690,631),(300,819),(102,666)]:
  objects.append((y,'rock',sprite('rock',(r.randint(20,38),r.randint(20,34)),cfg['tint']),x,y))
 # Fallen logs / roots near forest edges help it read as a habitat.
 for x,y in [(288,596),(455,480),(552,621),(203,754)]:
  d.line((x-20,y+3,x+21,y-4),fill=(56,61,45),width=10);d.line((x-20,y,x+21,y-7),fill=(115,89,55),width=7);d.ellipse((x+16,y-10,x+25,y-1),fill=(173,141,86));d.line((x-14,y-4,x+10,y-8),fill=(155,114,63),width=2)
 if code=='B':
  for x,y in trees[::6]:
   d.line((x,y-7,x+13,y+6,x+21,y+8),fill=(89,91,62),width=3);d.line((x,y-4,x-15,y+8),fill=(83,86,61),width=3)
 # Birth camp, fairy, hero and ice boss. Actual project character sprites establish realistic scale.
 camp=sprite('tent',(45,45),cfg['tint']);objects.append((957,'camp',camp,128,957))
 for x,y,name in [(172,927,'reimu'),(172,813,'lily_white'),(1197,188,'cirno'),(856,579,'reimu')]:
  sheet=Image.open(Path.cwd()/f'Assets/Resources/Characters/Rev/{name}.png').convert('RGBA');sp=sheet.crop((32,0,64,32)).resize((27,27),Image.Resampling.NEAREST);objects.append((y,'char',sp,x,y))
 for y,kind,sp,x,y in sorted(objects,key=lambda q:q[0]):stamp(im,sp,x,y)
 # NPC landmark, warm lanterns and a tiny campfire.
 d=ImageDraw.Draw(im)
 for x,y in [(151,824),(194,824),(146,934)]:
  d.line((x,y,x,y-11),fill=(81,64,42),width=2);d.rectangle((x-2,y-14,x+2,y-10),fill=(246,204,102))
 # Restrained forest light pools for B, neutral enough to keep bullet visibility.
 if code=='B':
  light=Image.new('RGBA',(W,H));ld=ImageDraw.Draw(light)
  for cx,cy in nodes[:4]:ld.ellipse((cx-65,cy-90,cx+45,cy+45),fill=(240,231,159,23))
  light=light.filter(ImageFilter.GaussianBlur(15));im=Image.alpha_composite(im,light)
 return im,route,nodes

def crop_view(im,center,code,region):
 # 16:9 crop from the SAME master, preserving all placement relationships.
 cw,ch=416,234;x=max(0,min(W-cw,int(center[0]-cw/2)));y=max(0,min(H-ch,int(center[1]-ch/2)))
 cr=im.crop((x,y,x+cw,y+ch)).resize((1664,936),Image.Resampling.NEAREST).convert('RGB');cr.save(ROOT/f'{code}-{region}.png')
 return (x,y,cw,ch)
def label(d,xy,text,fill,sz=20):
 ft=font(sz);bbox=d.textbbox(xy,text,font=ft);d.rounded_rectangle((bbox[0]-8,bbox[1]-5,bbox[2]+8,bbox[3]+5),6,fill=(15,29,39,225));d.text(xy,text,font=ft,fill=fill)
for code,cfg in SCHEMES.items():
 im,route,nodes=build(code)
 im.resize((W*2,H*2),Image.Resampling.NEAREST).convert('RGB').save(ROOT/f'{code}-overview.png')
 regions={k:crop_view(im,p,code,k) for k,p in [('forest',(220,800)),('canyon',(863,556)),('ice',(1172,243))]}
 annotated=im.resize((W*2,H*2),Image.Resampling.NEAREST).convert('RGBA');lay=Image.new('RGBA',annotated.size);d=ImageDraw.Draw(lay)
 points=[(x*2,y*2) for x,y in route];d.line(points,fill=(255,218,100,230),width=5,joint='curve')
 for a,b in zip(points,points[1:]):
  x=(a[0]+b[0])/2;y=(a[1]+b[1])/2;ang=math.atan2(b[1]-a[1],b[0]-a[0]);d.polygon([(x+13*math.cos(ang),y+13*math.sin(ang)),(x+10*math.cos(ang+2.5),y+10*math.sin(ang+2.5)),(x+10*math.cos(ang-2.5),y+10*math.sin(ang-2.5))],fill=(255,229,119))
 for i,(x,y) in enumerate(nodes):
  x*=2;y*=2;d.ellipse((x-20,y-20,x+20,y+20),fill=(36,43,58),outline=(255,212,117),width=3);d.text((x-6,y-15),str(i+1),font=font(24),fill=(255,229,156))
 for p,t in [(route[0],'起点'),(route[1],'NPC · 按 E 对话'),((485,753),'森林：第 1—4 波'),((818,730),'山谷：第 5—7 波'),((613,226),'平原：第 8 波'),((1004,350),'木桥'),((1103,340),'融冰通道 →'),((1170,84),'琪露诺 · 稳定冰面'),((951,636),'悬崖 · 坠落危险')]:label(d,(p[0]*2,p[1]*2),t,(255,235,190),24)
 label(d,(45,38),f'{code} · {cfg["name"]} ｜路线标注概念稿',(240,245,235),38);label(d,(45,100),'北 ↑   1—4 森林  /  5—7 山谷  /  8 平原  /  冰湖 Boss',(213,230,228),24)
 annotated=Image.alpha_composite(annotated,lay);annotated.convert('RGB').save(ROOT/f'{code}-route.png')
 # Individual option board with overview and same-map camera crops.
 board=Image.new('RGB',(1800,1840),(14,25,32));bd=ImageDraw.Draw(board);bd.text((45,28),f'{code}  {cfg["name"]}',font=font(46),fill=(233,238,219));bd.text((47,91),cfg['sub']+'   |   素材拼绘概念稿 · 非游戏截图',font=font(21),fill=(155,184,181))
 ov=im.convert('RGB').resize((1680,1260),Image.Resampling.NEAREST);board.paste(ov,(60,140))
 for i,(region,title) in enumerate([('forest','森林入口 · 游戏镜头'),('canyon','山谷 · 高差与阴影'),('ice','江桥 → 融冰 → 大冰湖')]):
  cr=Image.open(ROOT/f'{code}-{region}.png').resize((548,308),Image.Resampling.NEAREST);x=60+i*566;board.paste(cr,(x,1450));bd.text((x,1770),title,font=font(20),fill=(221,232,219))
 board.save(ROOT/f'{code}-board.jpg',quality=94)
 print('Saved',code,cfg['name'],flush=True)
# Quick comparison that links naturally into full-resolution boards.
compare=Image.new('RGB',(2100,1200),(14,25,32));cd=ImageDraw.Draw(compare);cd.text((48,28),'第一关地图 · 三种方向',font=font(46),fill=(235,239,222));cd.text((50,92),'实际像素素材拼绘 / 三套均保持 4 + 3 + 1 波与江桥融冰路线 / 未修改游戏',font=font(23),fill=(152,183,182))
for i,(code,cfg) in enumerate(SCHEMES.items()):
 board=Image.open(ROOT/f'{code}-board.jpg');board=board.resize((660,675),Image.Resampling.LANCZOS);x=35+i*695;compare.paste(board,(x,160))
 cr=Image.open(ROOT/f'{code}-forest.png').resize((660,371),Image.Resampling.NEAREST);compare.paste(cr,(x,825))
compare.save(ROOT/'三方案对比.jpg',quality=95)
