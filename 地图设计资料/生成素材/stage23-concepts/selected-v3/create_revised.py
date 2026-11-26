# 绘制红魔馆选稿第三版，供地图导出工具提取背景、路线和场景物件。
from PIL import Image,ImageDraw,ImageFont,ImageEnhance,ImageFilter,ImageChops
from pathlib import Path
import random,math,json,zipfile
ROOT=Path(__file__).resolve().parent
ART=Path.cwd()/'Assets/Resources/WorldArt'
FONT='C:/Windows/Fonts/msyh.ttc'
def font(n):return ImageFont.truetype(FONT,n)
def col(c,n):return tuple(max(0,min(255,int(v+n))) for v in c)
def blob(x,y,rx,ry,seed,n=22):
 r=random.Random(seed);return [(int(x+math.cos(i*math.tau/n)*rx*r.uniform(.88,1.1)),int(y+math.sin(i*math.tau/n)*ry*r.uniform(.88,1.1))) for i in range(n)]
def line(d,pts,c,w):
 d.line(pts,fill=c,width=w,joint='curve');a=w//2
 for x,y in pts:d.ellipse((x-a,y-a,x+a,y+a),fill=c)
def dist(p,pts):
 b=1e9
 for a,z in zip(pts,pts[1:]):
  dx=z[0]-a[0];dy=z[1]-a[1];t=max(0,min(1,((p[0]-a[0])*dx+(p[1]-a[1])*dy)/(dx*dx+dy*dy or 1)));b=min(b,math.hypot(p[0]-a[0]-t*dx,p[1]-a[1]-t*dy))
 return b
def sprite(n,size,fac=(1,1,1)):
 im=Image.open(ART/(n+'.png')).convert('RGBA').resize(size,Image.Resampling.NEAREST);channels=im.split();return Image.merge('RGBA',tuple(channels[i].point(lambda v: min(255,int(v*fac[i]))) for i in range(3))+(channels[3],))
def put(im,s,x,y,feet=True):im.alpha_composite(s,(int(x-s.width/2),int(y-s.height*(.85 if feet else .5))))
def hero(im,x,y,name='reimu',sz=26):
 sh=Image.open(Path.cwd()/f'Assets/Resources/Characters/Rev/{name}.png').convert('RGBA');put(im,sh.crop((32,0,64,32)).resize((sz,sz),Image.Resampling.NEAREST),x,y)
def candle(im,x,y,lit=True):
 d=ImageDraw.Draw(im);d.line((x,y,x,y-10),fill=(148,114,70),width=2);d.rectangle((x-3,y-13,x+3,y-10),fill=(174,153,117))
 if lit:d.ellipse((x-2,y-21,x+2,y-13),fill=(249,165,63));d.point((x,y-18),fill=(255,245,184))
def glow(im,points,rad=42,strength=75):
 light=Image.new('RGBA',im.size);d=ImageDraw.Draw(light)
 for x,y in points:
  for a in range(rad,0,-4):d.ellipse((x-a,y-a,x+a,y+a),fill=(255,154,62,int(strength*(1-a/rad)**2)))
 return Image.alpha_composite(im,light)
def save(im,name,scale=2):
 im=im.convert('RGB');im.resize((im.width*scale,im.height*scale),Image.Resampling.NEAREST).save(ROOT/(name+'.png'))
def crop(im,xy,name):
 w,h=416,234;x=max(0,min(im.width-w,int(xy[0]-w/2)));y=max(0,min(im.height-h,int(xy[1]-h/2)));cr=im.crop((x,y,x+w,y+h));save(cr,name,4)
def text(d,xy,s,n=22,c=(238,228,196)):
 f=font(n);b=d.textbbox(xy,s,font=f);d.rounded_rectangle((b[0]-6,b[1]-4,b[2]+6,b[3]+4),5,fill=(15,23,32,238));d.text(xy,s,font=f,fill=c)
def samplepath(path,t):
 lengths=[math.dist(a,b) for a,b in zip(path,path[1:])];target=t*sum(lengths)
 for a,b,length in zip(path,path[1:],lengths):
  if target<=length:
   tt=target/length if length else 0;return (int(a[0]+(b[0]-a[0])*tt),int(a[1]+(b[1]-a[1])*tt))
  target-=length
 return path[-1]
def route_overlay(im,pts,spots,code,title):
 lay=Image.new('RGBA',im.size);d=ImageDraw.Draw(lay);d.line(pts,fill=(250,209,116,240),width=3,joint='curve')
 for a,b in zip(pts,pts[1:]):
  x=(a[0]+b[0])/2;y=(a[1]+b[1])/2;t=math.atan2(b[1]-a[1],b[0]-a[0]);d.polygon([(x+9*math.cos(t),y+9*math.sin(t)),(x+7*math.cos(t+2.5),y+7*math.sin(t+2.5)),(x+7*math.cos(t-2.5),y+7*math.sin(t-2.5))],fill=(255,220,136))
 for pos,label in spots:text(d,pos,label,18)
 text(d,(24,22),code+' · '+title,30)
 return Image.alpha_composite(im,lay)
def cactus(im,x,y,r):
 d=ImageDraw.Draw(im);s=r.uniform(.8,1.4);hh=int(31*s);ww=int(7*s);d.ellipse((x-10,y-2,x+15,y+6),fill=(123,87,65));d.rounded_rectangle((x-ww//2,y-hh,x+ww//2,y),3,fill=(61,113,83));d.line((x-2,y-hh+4,x-2,y-2),fill=(125,157,92),width=2)
 for side in [-1,1]:
  yy=y-int(hh*(.45 if side<0 else .65));d.line((x,yy,x+side*11,yy,x+side*11,yy-10),fill=(61,113,83),width=5);d.point((x+side*11,yy-10),fill=(147,171,105))
 if r.random()<.3:d.ellipse((x-2,y-hh-3,x+2,y-hh+1),fill=(211,133,123))
def fountain(im,x,y):
 d=ImageDraw.Draw(im)
 for rx,ry,c in [(62,35,(63,64,71)),(58,30,(167,156,141)),(49,23,(61,108,139)),(34,17,(123,148,160))]:d.ellipse((x-rx,y-ry,x+rx,y+ry),fill=c)
 d.rectangle((x-5,y-24,x+5,y),fill=(170,163,142));d.ellipse((x-25,y-31,x+25,y-20),fill=(187,174,152));d.ellipse((x-21,y-29,x+21,y-22),fill=(90,146,168))
 for dx in [-15,-6,6,15]:d.line((x,y-31,x+dx,y-13,x+dx,y+10),fill=(149,188,190),width=1)
def hedge(im,rect,r,flowers=False):
 d=ImageDraw.Draw(im);x0,y0,x1,y1=map(int,rect);d.rounded_rectangle((x0+2,y0+5,x1+4,y1+6),8,fill=(46,49,51));d.rounded_rectangle((x0,y0,x1,y1),8,fill=(37,76,62))
 for _ in range(max(15,(x1-x0)*(y1-y0)//8)):
  x=r.randrange(x0+2,x1-1);y=r.randrange(y0+2,y1-1);d.line((x,y,x+3,y),fill=r.choice([(55,97,68),(75,113,72),(86,120,79),(29,65,56)]))
  if flowers and r.random()<.2:d.rectangle((x,y,x+1,y+1),fill=r.choice([(182,83,107),(226,131,130),(198,105,139)]))
def stage2(code):
 idx='ABC'.index(code);r=random.Random(430+idx);W,H=1000,1700
 palettes=[((178,125,83),(117,83,70)),((192,148,99),(128,94,78)),((170,118,88),(101,81,78))];sand,shadow=palettes[idx]
 im=Image.new('RGBA',(W,H),sand);d=ImageDraw.Draw(im)
 for y in range(0,H,5):
  for x in range(0,W,5):d.rectangle((x,y,x+4,y+4),fill=col(sand,r.randrange(-5,6)))
 paths=[[(485,1610),(455,1485),(525,1360),(570,1230),(510,1100),(510,1000),(510,890),(445,790),(510,680),(510,565),(510,450),(510,345),(510,258)],[(485,1610),(535,1480),(420,1360),(465,1230),(515,1100),(515,1000),(515,890),(590,775),(515,675),(515,565),(515,450),(515,345),(515,258)],[(485,1610),(410,1495),(480,1365),(580,1240),(515,1100),(515,1000),(515,890),(415,785),(515,680),(515,565),(515,450),(515,345),(515,258)]]
 path=paths[idx]
 # Hills have visible tiered fronts and long dusk shadows.
 hills=[(245,1480,135,77),(745,1440,150,93),(240,1240,160,80),(790,1160,120,80),(150,1030,123,67)]
 if idx==1:hills=[(220,1480,140,110),(780,1370,168,68),(210,1160,132,72)]
 if idx==2:hills=[(240,1530,170,66),(760,1430,160,110),(265,1250,170,110),(795,1130,146,90)]
 for j,(x,y,rx,ry) in enumerate(hills):
  poly=blob(x,y,rx,ry,j+33,22);d.polygon([(a-48,b+49) for a,b in poly],fill=shadow)
  for h in range(28,0,-7):d.polygon([(a,b+h) for a,b in poly],fill=col(sand,-38+h//3))
  d.polygon(poly,fill=col(sand,19));d.line(poly+[poly[0]],fill=col(sand,41),width=2)
  for _ in range(240):
   xx=x+r.randrange(-rx,rx);yy=y+r.randrange(-ry,ry)
   if ((xx-x)/rx)**2+((yy-y)/ry)**2<.7:d.line((xx,yy,xx+r.randrange(2,12),yy),fill=col(sand,r.choice([2,8,31,-9])))
 # Theme-specific terrain, kept outside the route.
 if idx==1:
  for j in range(10):
   x=70+j*105;y=1350+(j%3)*54
   if dist((x,y),path)<90:continue
   for k in range(5):d.arc((x-60-k*5,y-20-k*3,x+75+k*5,y+60+k*3),195,345,fill=col(sand,26-k*3),width=2)
 if idx==2:
  dry=[(900,1600),(750,1510),(830,1370),(730,1280),(760,1110)];line(d,dry,(99,91,83),47);line(d,dry,(142,134,113),31)
  for _ in range(60):
   x=r.randrange(705,900);y=r.randrange(1110,1600)
   if dist((x,y),dry)<25:put(im,sprite('rock',(10,9),(.8,.7,.65)),x,y)
 # First estate wall and garden lawn.
 d.rectangle((60,255,940,1010),fill=(83,96,70))
 for _ in range(6500):
  x=r.randrange(62,940);y=r.randrange(258,1010);d.line((x,y,x+2,y-1),fill=r.choice([(89,109,76),(100,114,78),(68,92,69)]))
 line(d,path[:6],col(sand,18),48);line(d,path[5:],(145,134,115),44)
 # Outer gate remains distinct from castle door.
 for x0,x1 in [(64,449),(573,937)]:
  d.rectangle((x0,1002,x1,1024),fill=(85,79,78))
  for yy in range(1005,1024,7):
   d.line((x0,yy,x1,yy),fill=(132,119,102),width=1)
   for xx in range(x0+(yy%2)*8,x1,18):d.line((xx,yy,xx,yy+6),fill=(64,66,68))
 put(im,sprite('gate',(124,124),(.92,.81,.81)),511,1024)
 for x in [447,575]:put(im,sprite('column',(18,55),(.85,.76,.73)),x,1025)
 # Court geometry changes beyond merely recoloring.
 if idx==0:
  for xx in [260,710]:
   for yy in [805,920]:hedge(im,(xx-65,yy-48,xx+65,yy+48),r,True)
  fountain(im,511,850)
 elif idx==1:
  for xx in [260,750]:
   for yy in [680,870]:
    d.ellipse((xx-72,yy-45,xx+72,yy+45),fill=(132,126,102));d.ellipse((xx-64,yy-37,xx+64,yy+37),fill=(53,92,101))
    for a in range(0,360,60):put(im,sprite('flowers',(17,17),(.9,.75,.8)),xx+int(80*math.cos(math.radians(a))),yy+int(49*math.sin(math.radians(a))))
  hedge(im,(370,740,435,860),r,True);hedge(im,(610,740,675,860),r,True)
 else:
  for xx in [220,760]:
   for yy in [680,790,900]:
    hedge(im,(xx-65,yy-27,xx+65,yy+27),r,True)
    put(im,sprite('column',(18,55),(.9,.8,.72)),xx+82,yy+12)
  fountain(im,515,800)
 if idx==0:
  d.rectangle((200,390,820,668),fill=(133,127,119))
  for yy in range(394,668,18):
   d.line((204,yy,816,yy),fill=(115,112,108))
   for xx in range(204+(9 if yy%36 else 0),816,32):d.line((xx,yy,xx,yy+17),fill=(121,117,111))
  for xx in [200,816]:d.rectangle((xx,390,xx+4,668),fill=(184,161,124))
 moat_shift=190 if idx==0 else 0
 moat_layer=Image.new('RGBA',im.size);d=ImageDraw.Draw(moat_layer)
 # Moat extends from side to side, only drawbridge is passable.
 d.rectangle((65,486,935,575),fill=(60,74,88));d.rectangle((72,494,928,567),fill=(56,91,117))
 for y in [483,575]:d.line((65,y,935,y),fill=(165,151,126),width=5)
 for _ in range(450):
  x=r.randrange(75,925);y=r.randrange(497,566);d.line((x,y,x+r.randrange(3,15),y),fill=r.choice([(74,115,139),(91,124,144),(123,137,146)]))
 for x in range(483,541,5):d.rectangle((x,478,x+3,583),fill=(142,104+(x%4)*3,71))
 d.line((479,477,479,585),fill=(190,154,96),width=3);d.line((544,477,544,585),fill=(190,154,96),width=3)
 for x in [478,547]:d.line((x,479,x-14,450),fill=(69,66,66),width=2)
 im.alpha_composite(moat_layer,(0,moat_shift));d=ImageDraw.Draw(im)
 # Full castle facade grounded on its stair baseline.
 for y in range(350,386,5):d.rectangle((426,y,599,y+3),fill=(139+(y%3)*5,129,117))
 put(im,sprite('castle-facade',(850,372),(.91,.76,.77)),510,337)
 put(im,sprite('castle-door',(58,65),(.85,.75,.76)),511,330)
 for x in [412,611]:put(im,sprite('column',(24,72),(.85,.76,.74)),x,371)
 hero(im,511,466 if idx==0 else 405,'meiling',32)
 # Desert and lawn decorative clumps, leave encounter pads clean.
 for _ in range(180):
  x=r.randrange(85,920);y=r.randrange(1050,1650)
  if dist((x,y),path)<48:continue
  if r.random()<(.7 if idx==1 else .4):cactus(im,x,y,r)
  else:put(im,sprite('rock',(r.randrange(12,29),r.randrange(12,24)),(1,.78,.65)),x,y)
 for _ in range(460):
  x=r.randrange(85,920);y=r.randrange(605,975)
  if dist((x,y),path)<63 or (420<x<600) or (idx==0 and y<785):continue
  put(im,sprite('flowers' if r.random()<.28 else 'tuft',(13,13),(.9,.8,.72)),x,y)
 for x in [112,885]:
  for y in ([820,930] if idx==0 else [660,780,900]):put(im,sprite('pine',(52,78),(.83,.77,.84)),x,y)
 for y in [1155,1090,960,690,600,455]:
  for x in ([215,805] if idx==0 and y<800 else [path[0][0]-57,path[0][0]+58]):candle(im,x,y,True)
 hero(im,485,1610);hero(im,474,1536,'lily_white');hero(im,468,942,'lily_white')
 # Dusk direction: warm light from the west, violet shadows to the east, not an overall orange filter.
 overlay=Image.new('RGBA',im.size);od=ImageDraw.Draw(overlay)
 for y in range(H):
  for x in range(0,W,8):
   alpha=int(12+18*x/W);od.line((x,y,x+7,y),fill=(45,31,73,alpha))
 im=Image.alpha_composite(im,overlay)
 names=['落日赤丘','金砂绿洲','断岩古道'];full=f'2-{code}';save(im,full+'-overview')
 for region,pos in [('hills',path[2]),('garden',(510,805)),('castle',(510,540 if idx==0 else 422))]:crop(im,pos,full+'-'+region)
 # Fixed forward route: numbered sites on both sides as necessary.
 sites=[];n=0
 for section,count in [(path[:5],5 if idx==1 else 4),(path[5:10],4 if idx==2 else 3),(path[9:12],2)]:
  for j in range(count):
   n+=1;sites.append((samplepath(section,(j+1)/(count+1)),str(n)))
 spots=[((p[0]+22,p[1]),'守卫 '+n) for p,n in sites]+[((610,1028),'庄园大门'),((610,725 if idx==0 else 535),'护城河 / 吊桥'),((558,466 if idx==0 else 414),'美铃 · 城堡门前'),((355,1570),'NPC / 出发'),((355,950),'庭园向导')]
 annotated=route_overlay(im,path,spots,'2-'+code,names[idx]+' · 黄昏行进路线');save(annotated,full+'-route')
 return im,path,names[idx]

def tiled(name,size,fac=(1,1,1)):
 tile=sprite(name,(32,32),fac);out=Image.new('RGBA',size)
 for y in range(0,size[1],32):
  for x in range(0,size[0],32):out.alpha_composite(tile,(x,y))
 return out

def clockface(im,x,y,rad=24):
 d=ImageDraw.Draw(im);d.ellipse((x-rad,y-rad,x+rad,y+rad),fill=(106,88,56),outline=(197,171,111),width=3);d.ellipse((x-rad+5,y-rad+5,x+rad-5,y+rad-5),fill=(35,40,50));d.line((x,y,x+9,y-10),fill=(215,204,162),width=2);d.line((x,y,x-10,y-4),fill=(215,204,162),width=2)
 for i in range(12):a=i*math.tau/12;xx=x+int(math.sin(a)*(rad-7));yy=y+int(math.cos(a)*(rad-7));d.point((xx,yy),fill=(220,199,142))
def room_texture(im,mask):
 # Original wood grain and red runner reuse project tiles; walls follow exactly the same floor mask.
 wood=tiled('route-floor',im.size,(.57,.56,.62));return Image.composite(wood,im,mask)
def floorplan(code,floor):
 idx='ABC'.index(code);r=random.Random(700+idx*14+floor);W,H=900,720
 im=Image.new('RGBA',(W,H),(19,24,34));d=ImageDraw.Draw(im)
 paths=[[(100,656),(100,530),(306,530),(306,388),(154,388),(154,210),(460,210),(460,353),(681,353),(681,137),(790,137),(790,72)],[(100,656),(100,552),(350,552),(350,418),(170,418),(170,260),(410,260),(410,126),(666,126),(666,300),(790,300),(790,72)],[(100,656),(100,480),(265,480),(265,616),(440,616),(440,392),(244,392),(244,187),(555,187),(555,360),(790,360),(790,72)]]
 path=paths[(idx+floor-1)%3]
 if floor==2:path=[(W-x,H-y) for x,y in path[::-1]]
 mask=Image.new('L',im.size);md=ImageDraw.Draw(mask);line(md,path,255,62)
 # Rooms hang off the corridor; each is optional, without creating a mainline shortcut.
 rooms=[]
 candidates=[(70,100),(345,85),(545,85),(750,470),(590,540),(135,300),(520,540),(80,100),(740,545),(385,340),(480,80),(740,520)]
 # Single-door optional rooms connect to one closest corridor segment, not arbitrary diagonal junctions.
 for cx,cy in candidates:
  rect=(cx-48,cy-36,cx+48,cy+36)
  if rect[0]<16 or rect[1]<16 or rect[2]>W-16 or rect[3]>H-16:continue
  if any(dist(q,path)<44 for q in [(rect[0],rect[1]),(rect[2],rect[1]),(rect[0],rect[3]),(rect[2],rect[3]),(cx,cy)]):continue
  if not 70<dist((cx,cy),path)<155:continue
  if any(not(rect[2]+12<a or rect[0]-12>c or rect[3]+12<b or rect[1]-12>e) for a,b,c,e in rooms):continue
  rooms.append(rect)
  if len(rooms)>=5:break
 
 for rect in rooms:md.rectangle(rect,fill=255)
 # Place each side room next to nearest route point with a single connection.
 for a,b,c,e in rooms:
  center=((a+c)//2,(b+e)//2);best=1e9;near=path[0]
  for aa,bb in zip(path,path[1:]):
   dx=bb[0]-aa[0];dy=bb[1]-aa[1];tt=max(0,min(1,((center[0]-aa[0])*dx+(center[1]-aa[1])*dy)/(dx*dx+dy*dy or 1)));q=(int(aa[0]+dx*tt),int(aa[1]+dy*tt));dd=math.dist(center,q)
   if dd<best:best=dd;near=q
  line(md,[center,near],255,28)
 expanded=mask.filter(ImageFilter.MaxFilter(19));wall=Image.new('RGBA',im.size,(70,72,86));im=Image.composite(wall,im,expanded)
 im=room_texture(im,mask);d=ImageDraw.Draw(im)
 # Decorative masonry outline: every floor cell border is a wall; clipped tile bands.
 wallmask=ImageChops.subtract(expanded,mask)
 for y in range(0,H,8):
  for x in range((y//8%2)*8,W,16):
   if wallmask.getpixel((x,y))>0:d.line((x,y,x+12,y),fill=(116,109,112),width=1)
 carpet=Image.new('RGBA',im.size);cd=ImageDraw.Draw(carpet);line(cd,path,(160,126,78),27);line(cd,path,(112,36,51),23);line(cd,path,(136,45,60),17);im=Image.alpha_composite(im,carpet);d=ImageDraw.Draw(im)
 for a,b in zip(path,path[1:]):
  length=math.dist(a,b)
  for k in range(12,int(length),18):
   t=k/length;x=a[0]+(b[0]-a[0])*t;y=a[1]+(b[1]-a[1])*t;d.polygon([(x,y-2),(x+2,y),(x,y+2),(x-2,y)],fill=(175,117,80))
 lights=[]
 for j,p in enumerate(path[1:-1]):
  x,y=p;xx=x+25;yy=y-13;lights.append((xx,yy-16));candle(im,xx,yy,True)
  if j%2==0:put(im,sprite('column',(12,35),(.55,.53,.6)),x-26,y+11)
 # Rich functional rooms with theme-specific furnishings.
 for ri,(a,b,c,e) in enumerate(rooms):
  put(im,sprite('rug',(min(c-a-8,75),min(e-b-6,68)),(.64,.5,.55)),(a+c)//2,(b+e)//2+20)
  if idx==0:
   put(im,sprite('sofa',(57,42),(.7,.65,.7)),a+40,e-12);put(im,sprite('table',(36,24),(.8,.72,.7)),c-36,e-24)
   for xx in range(a+20,c-8,34):
    d.rectangle((xx-9,b+5,xx+9,b+28),fill=(145,113,69));d.rectangle((xx-6,b+8,xx+6,b+25),fill=(43,41,62));d.ellipse((xx-3,b+11,xx+3,b+18),fill=(136,114,114));d.rectangle((xx-5,b+18,xx+5,b+24),fill=(100,57,74))
  elif idx==1:
   for xx in range(a+20,c-13,33):put(im,sprite('bookshelf',(29,36),(.75,.65,.7)),xx,b+42)
   put(im,sprite('table',(42,28),(.65,.65,.7)),(a+c)//2,e-20)
  else:
   clockface(im,(a+c)//2,b+29,19);put(im,sprite('bookshelf',(29,36),(.6,.6,.65)),a+25,e-15);put(im,sprite('table',(45,29),(.8,.72,.65)),c-35,e-16)
  for xx in [a+9,c-9]:candle(im,xx,b+40,True);lights.append((xx,b+24))
 # Windows sit just outside hallway edges rather than consuming its width.
 for x,y in path[2:-2:3]:put(im,sprite('mansion-window',(26,24),(.5,.57,.7)),x-33,y-23)
 hero(im,*path[0]);hero(im,path[1][0]-14,path[1][1],'lily_white',24)
 # Stairs at the forward end.
 ex,ey=path[-1]
 if code=='B' and floor==1:
  # Replace the tangled stair sprite with a coherent northbound masonry flight.
  d=ImageDraw.Draw(im)
  d.rectangle((ex-29,ey-26,ex+29,ey+78),fill=(63,59,64))
  for yy in range(ey-22,ey+66,11):
   d.rectangle((ex-25,yy,ex+25,yy+6),fill=(153,139,133))
   d.rectangle((ex-25,yy+7,ex+25,yy+10),fill=(63,53,61))
   d.line((ex-25,yy,ex+25,yy),fill=(211,187,154))
   d.rectangle((ex-10,yy,ex+10,yy+6),fill=(126,34,52))
   d.line((ex-10,yy,ex+10,yy),fill=(189,83,93))
  for xx in [ex-29,ex+29]:
   d.line((xx,ey-22,xx,ey+70),fill=(173,142,94),width=2)
   for yy in [ey-20,ey+13,ey+46,ey+70]:d.rectangle((xx-2,yy-3,xx+2,yy+2),fill=(198,164,107))
  d.rectangle((ex-25,ey+71,ex+25,ey+83),fill=(102,87,81))
  d.rectangle((ex-10,ey+71,ex+10,ey+83),fill=(116,32,49))
 else:put(im,sprite('stairs',(55,28),(.6,.5,.55)),ex,ey)
 dark=ImageEnhance.Brightness(im.convert('RGB')).enhance(.66).convert('RGBA');dark=glow(dark,lights,39,55)
 return dark,path,rooms

def clear_stairs(flash=False):
 im=Image.new('RGBA',(900,720),(12,16,25));mask=Image.new('L',im.size);m=ImageDraw.Draw(mask)
 m.rectangle((195,250,705,470),fill=255);m.rectangle((385,42,515,680),fill=255)
 im=Image.composite(Image.new('RGBA',im.size,(72,69,78)),im,mask.filter(ImageFilter.MaxFilter(25)));im=room_texture(im,mask);d=ImageDraw.Draw(im)
 d.rectangle((214,266,686,455),fill=(144,112,75));d.rectangle((220,272,680,449),fill=(102,27,47))
 for x in range(230,674,18):
  for y in [278,438]:d.rectangle((x,y,x+4,y+3),fill=(180,124,81))
 for y0,y1 in [(52,246),(478,674)]:
  for y in range(y0,y1,13):
   d.rectangle((389,y,511,y+8),fill=(117,105,105));d.rectangle((389,y+9,511,y+12),fill=(50,44,54));d.line((390,y,510,y),fill=(190,169,147),width=2)
   d.rectangle((433,y,467,y+8),fill=(130,36,54));d.line((433,y,467,y),fill=(193,94,95))
  for x in [378,522]:
   d.line((x,y0,x,y1),fill=(164,135,85),width=4)
   for y in range(y0,y1,39):d.rectangle((x-3,y-5,x+3,y+4),fill=(191,159,101))
 windows=[(188,365),(712,365)]
 for x,y in windows:put(im,sprite('mansion-window',(57,94),(.65,.72,.98)),x,y)
 for x,y in STAIR_LIGHTS:candle(im,x,y,False)
 hero(im,450,433);hero(im,450,335,'sakuya',30)
 im=ImageEnhance.Brightness(im.convert('RGB')).enhance(.50 if not flash else 1.0).convert('RGBA');light=Image.new('RGBA',im.size);ld=ImageDraw.Draw(light)
 for x,y in windows:
  ld.polygon([(x,y-70),(x,y-12),(450,y+80),(450,y-80)],fill=(113,157,222,24 if not flash else 65))
  if flash:ld.line((x-8,y-72,x+7,y-55,x-3,y-39,x+9,y-20),fill=(235,246,255),width=3)
 return Image.alpha_composite(im,light),[(450,680),(450,478),(450,430),(450,335),(450,250),(450,42)]

STAIR_LIGHTS=[(357,610),(543,610),(357,120),(543,120),(230,285),(670,285),(230,451),(670,451)]

def stairs_scene(code,flash=False):
 idx='ABC'.index(code);W,H=900,720;r=random.Random(800+idx)
 im=Image.new('RGBA',(W,H),(13,18,28));d=ImageDraw.Draw(im)
 # Entrance -> lower flight -> spacious boss landing -> upper flight -> second floor.
 path=[(170,666),(170,552),(322,552),(322,419),(450,419),(450,304),(629,304),(629,157),(760,157),(760,65)]
 mask=Image.new('L',(W,H));md=ImageDraw.Draw(mask);line(md,path,255,66)
 landing=(250,245,650,448)
 if idx==1:md.rounded_rectangle(landing,35,fill=255)
 elif idx==2:md.polygon([(250,270),(300,230),(605,230),(650,270),(650,418),(600,458),(300,458),(250,418)],fill=255)
 else:md.rectangle(landing,fill=255)
 expanded=mask.filter(ImageFilter.MaxFilter(23));im=Image.composite(Image.new('RGBA',im.size,(60,65,79)),im,expanded);im=room_texture(im,mask);d=ImageDraw.Draw(im)
 line(d,path,(136,104,72),24);line(d,path,(117,32,48),20)
 # Real stair treads alternate floor landings, with rails on both sides.
 for x,y0,y1 in [(170,559,665),(322,454,551),(629,159,244),(760,65,154)]:
  for y in range(y0,y1,7):d.rectangle((x-28,y,x+28,y+4),fill=(90,80,83));d.line((x-27,y,x+27,y),fill=(143,123,116),width=1);d.line((x-12,y,x+12,y),fill=(131,40,55),width=2)
  for xx in [x-32,x+32]:d.line((xx,y0,xx,y1),fill=(134,116,82),width=2)
 # Landing red carpet leaves broad spaces to dodge.
 d.rounded_rectangle((299,274,602,415),8,fill=(133,105,70));d.rounded_rectangle((303,278,598,411),8,fill=(104,29,49))
 for x in range(311,595,18):d.rectangle((x,282,x+3,285),fill=(159,103,77));d.rectangle((x,403,x+3,406),fill=(159,103,77))
 windows=[(244,323),(656,323)]
 for x,y in windows:put(im,sprite('mansion-window',(57,60),(.6,.67,.95)),x,y)
 if idx==0:
  for x in [280,620]:put(im,sprite('column',(18,51),(.64,.63,.72)),x,430)
 elif idx==1:
  for x in [293,597]:put(im,sprite('bookshelf',(32,40),(.55,.53,.65)),x,268)
 else:clockface(im,450,259,20)
 for x,y in [(202,618),(290,493),(661,210),(728,114),(284,281),(616,281),(283,430),(615,430)]:candle(im,x,y,False)
 hero(im,440,393);hero(im,450,319,'sakuya',30)
 # Readable darkness: candle flames are absent, cold side-window spill outlines silhouettes.
 im=ImageEnhance.Brightness(im.convert('RGB')).enhance(.35 if not flash else .92).convert('RGBA')
 cold=Image.new('RGBA',im.size);ld=ImageDraw.Draw(cold)
 for x,y in windows:
  poly=[(x,y-56),(x,y-9),(450,y+105),(450,y-10)];ld.polygon(poly,fill=(116,157,218,27 if not flash else 69))
 if flash:
  for x,y in windows:
   ld.line((x-7,y-75,x+6,y-60,x-2,y-45,x+9,y-27),fill=(220,240,255),width=3)
 im=Image.alpha_composite(im,cold)
 return im,path

def roof_stairs(code):
 W,H=900,720;idx='ABC'.index(code);im=Image.new('RGBA',(W,H),(13,18,28));path=[(225,650),(225,472),(441,472),(441,298),(656,298),(656,90)];mask=Image.new('L',im.size);md=ImageDraw.Draw(mask);line(md,path,255,70);expanded=mask.filter(ImageFilter.MaxFilter(21));im=Image.composite(Image.new('RGBA',im.size,(60,65,79)),im,expanded);im=room_texture(im,mask);d=ImageDraw.Draw(im);line(d,path,(131,97,68),26);line(d,path,(114,34,50),21)
 for x,y0,y1 in [(225,485,648),(441,308,461),(656,95,285)]:
  for y in range(y0,y1,7):d.rectangle((x-30,y,x+30,y+4),fill=(90,80,84));d.line((x-28,y,x+28,y),fill=(148,128,119));d.line((x-11,y,x+11,y),fill=(131,40,55),width=2)
  for xx in [x-34,x+34]:d.line((xx,y0,xx,y1),fill=(132,111,76),width=2)
 lights=[]
 for x,y in [(191,575),(265,484),(406,393),(483,308),(620,193),(692,103)]:candle(im,x,y);lights.append((x,y-16))
 put(im,sprite('mansion-window',(42,40),(.42,.5,.7)),704,175)
 hero(im,225,625);im=ImageEnhance.Brightness(im.convert('RGB')).enhance(.58).convert('RGBA');return glow(im,lights,43,62),path

def roof_scene(code):
 idx='ABC'.index(code);r=random.Random(990+idx);W,H=900,720
 im=Image.new('RGBA',(W,H),(20,25,43));d=ImageDraw.Draw(im)
 # Open roof, no enclosing ceiling. Spires and parapet establish the height.
 if idx==0:poly=[(110,126),(780,126),(805,590),(740,638),(160,638),(95,590)]
 elif idx==1:poly=[(120,160),(220,100),(665,100),(790,170),(790,590),(680,638),(215,638),(105,570)]
 else:poly=[(170,95),(710,95),(805,200),(805,540),(710,644),(170,644),(75,540),(75,200)]
 mask=Image.new('L',im.size);md=ImageDraw.Draw(mask);md.polygon(poly,fill=255)
 floor=tiled('route-stone',im.size,(.43,.43,.56));im=Image.composite(floor,im,mask);d=ImageDraw.Draw(im)
 d.line(poly+[poly[0]],fill=(124,113,130),width=8)
 for a,b in zip(poly,poly[1:]+poly[:1]):
  length=math.dist(a,b)
  for k in range(0,int(length),38):t=k/length;x=int(a[0]+(b[0]-a[0])*t);y=int(a[1]+(b[1]-a[1])*t);d.rectangle((x-4,y-5,x+4,y+4),fill=(146,132,145))
 for _ in range(110):
  x=r.randrange(120,780);y=r.randrange(135,610)
  if mask.getpixel((x,y)):
   d.line((x,y,x+8,y+5,x+4,y+13,x+10,y+21),fill=(43,43,62),width=1)
 # Irregular shallow puddles, including the open route; do not imply collision.
 puddles=[(270,260,90,43),(600,245,107,41),(428,450,105,38),(680,520,65,37),(210,545,57,28)]
 if idx==1:puddles=[(300,260,97,42),(595,345,90,49),(390,520,120,39),(668,551,59,29)]
 if idx==2:puddles=[(280,260,95,40),(620,270,105,37),(620,500,93,36),(285,520,99,40)]
 for k,(x,y,rx,ry) in enumerate(puddles):
  pp=blob(x,y,rx,ry,idx*20+k,23);d.polygon(pp,fill=(80,78,105));d.line(pp+[pp[0]],fill=(125,112,134),width=1)
  for yy in range(-16,17,4):
   ww=int(math.sqrt(max(0,1-(yy/22)**2))*rx*.35);d.line((x-ww,y+yy,x+ww,y+yy),fill=(162,82+(yy%3)*6,116),width=2)
  for rr in [ry//2,ry-4]:d.arc((x-rr*2,y-rr,x+rr*2,y+rr),15,155,fill=(135,117,145),width=1)
 moon=sprite('blood-moon',(95,95));put(im,moon,450,66,False)
 put(im,sprite('stairs',(74,37),(.53,.47,.62)),450,630)
 for x in [110,790]:put(im,sprite('column',(24,72),(.55,.52,.65)),x,230)
 hero(im,450,590);hero(im,450,310,'remilia',32)
 path=[(450,645),(450,565),(420,480),(450,388),(450,310)]
 return im,path

ST2=[];ST3=[]
for code in 'ABC':
 im,path,name=stage2(code);ST2.append((code,name));print('stage2',code,'saved',flush=True)
 f1,p1,_=floorplan(code,1);f2,p2,_=floorplan(code,2);st,ps=stairs_scene(code);fl,_=stairs_scene(code,True);roof,pr=roof_scene(code);up,pu=roof_stairs(code)
 for key,img in [('floor1',f1),('stairs-dark',st),('stairs-flash',fl),('floor2',f2),('roof',roof),('roof-stairs',up)]:save(img,'3-'+code+'-'+key)
 # Establish the candle-lit walk to the boss BEFORE extinguishing.
 warm=ImageEnhance.Brightness(st.convert('RGB')).enhance(1.35).convert('RGBA')
 lights= [(202,618),(290,493),(661,210),(728,114),(284,281),(616,281),(283,430),(615,430)]
 for x,y in lights:candle(warm,x,y,True)
 warm=glow(warm,[(x,y-15) for x,y in lights],52,80);save(warm,'3-'+code+'-stairs-lit')
 # Complete stage is a region atlas, intentionally not pretending these floors share a single plane.
 atlas=Image.new('RGBA',(1880,2340),(12,19,28));ad=ImageDraw.Draw(atlas)
 names=['绯毯画廊','夜藏书馆','暮钟回廊'];name=names['ABC'.index(code)]
 ad.text((36,20),'第三关 '+code+' · '+name,font=font(38),fill=(235,222,198));ad.text((38,77),'1 一层曲廊 → 2 楼梯 / 咲夜平台 → 3 二层曲廊 → 4 顶层楼梯 → 5 露天血月顶层',font=font(23),fill=(167,189,195))
 for img,x,y,title in [(f1,25,145,'① 一层 · 烛光红毯与侧室'),(st,955,145,'② 楼梯间 · 熄烛咲夜平台'),(f2,25,900,'③ 二层 · 曲廊尽头再上楼'),(up,955,900,'④ 顶层楼梯 · 烛光引向室外'),(roof,25,1650,'⑤ 露天顶层 · 蕾米莉亚'),(fl,955,1650,'咲夜平台 · 闪电照亮状态')]:
  if y>=900:target=img.resize((900,650),Image.Resampling.NEAREST)
  else:target=img
  atlas.alpha_composite(target,(x,y));ad.text((x+12,y-33),title,font=font(22),fill=(221,213,196))
 save(atlas,'3-'+code+'-overview',1)
 labelled=atlas.copy();ld=ImageDraw.Draw(labelled)
 # Label all transitions and optional rooms; no ambiguous invisible staircase jump.
 for pts,ox,oy in [(p1,25,145),(ps,955,145),(p2,25,900),(pu,955,900),(pr,25,1650)]:
  for a,b in zip(pts,pts[1:]):
   yy=.903 if oy>=900 else 1
   ld.line((a[0]+ox,a[1]*yy+oy,b[0]+ox,b[1]*yy+oy),fill=(239,200,114),width=3)
 n1=[6,7,6]['ABC'.index(code)];n2=[5,6,7]['ABC'.index(code)]
 for pi,pp,ox,oy,n in [(1,p1,25,145,n1),(2,p2,25,900,n2)]:
  for k in range(n):
   xx,yy=samplepath(pp,(k+1)/(n+1));yy=int(yy*(.903 if pi==2 else 1));ld.ellipse((xx+ox-10,yy+oy-10,xx+ox+10,yy+oy+10),fill=(33,38,50),outline=(238,200,112),width=2);ld.text((xx+ox-5,yy+oy-9),str(k+1),font=font(13),fill=(255,219,149))
 text(ld,(78,824),f'入口 NPC → 一层 {n1} 波 → 楼梯',19)
 text(ld,(1220,780),'下段楼梯 → 咲夜 → 上段楼梯',19)
 text(ld,(74,1509),f'二层 {n2} 波 → 最后一段楼梯',19)
 text(ld,(1260,1509),'二层终点 → 踏阶 → 室外',19)
 text(ld,(200,2260),'短引导路 → 蕾米莉亚封场',19)
 text(ld,(1110,2260),'雷声触发间隔 8—12 秒 / 亮场约 5 秒',19)
 for x,y,t in [(300,450,'侧室 / 补给'),(1260,520,'咲夜 · 平台封场'),(1640,420,'侧窗 · 闪电采光'),(410,1958,'浅水 / 血月倒影')]:text(ld,(x,y),t,17)
 save(labelled,'3-'+code+'-route',1)
 # Gameplay-scale views come from their own region master.
 crop(f1,(320,430),'3-'+code+'-hall-close');crop(warm,(330,510),'3-'+code+'-stair-close');crop(roof,(450,385),'3-'+code+'-roof-close')
 # Thunder preview has an 8/10/12-second dark interval and about five seconds of illumination.
 a=st.convert('RGB').resize((675,540),Image.Resampling.NEAREST);b=fl.convert('RGB').resize((675,540),Image.Resampling.NEAREST)
 a.save(ROOT/('3-'+code+'-lightning.gif'),save_all=True,append_images=[b],duration=[3000+2000*'ABC'.index(code),5000],loop=0)
 ST3.append((code,name));print('stage3',code,'saved',flush=True)

def contact(stage,entries):
 out=Image.new('RGB',(2100,1480),(13,23,31));d=ImageDraw.Draw(out);d.text((36,25),('第二关 · 黄昏庄园' if stage==2 else '第三关 · 暗色红魔馆')+' / 三套初稿',font=font(42),fill=(236,229,205));d.text((38,86),'像素素材拼绘概念稿 · 北方朝上 · 未改动游戏',font=font(22),fill=(157,183,184))
 for i,(code,name) in enumerate(entries):
  x=25+i*695;d.text((x+8,133),code+' · '+name,font=font(29),fill=(230,211,175))
  ov=Image.open(ROOT/f'{stage}-{code}-overview.png');ov.thumbnail((665,580 if stage==3 else 870),Image.Resampling.LANCZOS);out.paste(ov,(x+(665-ov.width)//2,188))
  if stage==3:
   dark=Image.open(ROOT/f'3-{code}-stairs-dark.png').resize((325,260),Image.Resampling.NEAREST);flash=Image.open(ROOT/f'3-{code}-stairs-flash.png').resize((325,260),Image.Resampling.NEAREST)
   out.paste(dark,(x,790));out.paste(flash,(x+338,790));d.text((x,1053),'熄烛暗场                 闪电亮场',font=font(17),fill=(189,204,208))
  path=ROOT/(f'2-{code}-garden.png' if stage==2 else f'3-{code}-hall-close.png');cr=Image.open(path).resize((665,374),Image.Resampling.NEAREST);out.paste(cr,(x,1090))
 out.save(ROOT/f'第{stage}关三方案.jpg',quality=95)
contact(2,ST2);contact(3,ST3)
(ROOT/'方案元数据.json').write_text(json.dumps({'stage2':ST2,'stage3':ST3},ensure_ascii=False,indent=2),encoding='utf-8')
print('All previews saved',flush=True)
