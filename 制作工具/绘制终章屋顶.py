# 绘制终章露台背景、独立血月精灵与通行蒙版。
from pathlib import Path
import math
import random
from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parents[1] / 'Assets/Resources/关卡地图'
rng = random.Random(144)
# Work at half resolution to match the game's pixel-art character sprites.
W, H = 450, 360
im = Image.new('RGB', (W,H))
d = ImageDraw.Draw(im)
for y in range(H):
 for x in range(W):
  glow = max(0, 1-math.hypot((x-225)/178,(y-72)/142))**2
  d.point((x,y),(int(13+53*glow),int(13+10*glow),int(27+24*glow)))
for _ in range(240):
 x,y=rng.randrange(W),rng.randrange(H)
 d.point((x,y),rng.choice(['#55506d','#807087','#a67d89','#2c2a47']))
for side in (-1,1):
 for i in range(13):
  x=225+side*(142+i*11)
  y=102+i*16+rng.randrange(-11,12)
  d.polygon([(x-13,y+51),(x-13,y+22),(x-7,y+22),(x,y-13),(x+7,y+22),(x+13,y+22),(x+13,y+51)],fill='#222039')
  d.line((x-12,y+22,x,y-13,x+12,y+22),fill='#52405b')
  d.line((x,y+29,x,y+33),fill='#a36d6c')

# Open octagonal terrace and a narrow entrance bridge.
outline=[(107,49),(343,49),(397,88),(397,282),(345,320),(259,320),(259,346),(191,346),(191,320),(105,320),(52,282),(52,83)]
d.polygon([(x,y+8) for x,y in outline],fill='#120e20',outline='#725464',width=2)
d.polygon(outline,fill='#332c47',outline='#806273')
mask=Image.new('1',im.size)
ImageDraw.Draw(mask).polygon(outline,fill=1)
tiles=Image.new('RGB',im.size,'#282236')
td=ImageDraw.Draw(tiles)
for row,y in enumerate(range(0,H,11)):
 for x in range(-31+(row%2)*15,W,31):
  shade=rng.randrange(-4,5)
  td.rectangle((x,y,x+29,y+9),fill=(54+shade,47+shade,68+shade))
  td.line((x+1,y+1,x+28,y+1),fill=(66+shade,56+shade,78+shade))
im.paste(tiles,mask=mask)
d=ImageDraw.Draw(im)
d.line(outline+[outline[0]],fill='#96727d',width=3)
rim=[(110,55),(340,55),(391,91),(391,279),(343,313),(253,313),(253,340),(197,340),(197,313),(107,313),(58,279),(58,87)]
d.line(rim+[rim[0]],fill='#b18a75',width=1)

# Ceremonial path and bronze inlay. The central arena stays visually quiet for bullets.
runner=[(198,339),(252,339),(252,265),(248,211),(248,108),(202,108),(202,211),(198,265)]
d.polygon(runner,fill='#512333',outline='#af775e')
d.line([(204,333),(204,266),(208,207),(208,114)],fill='#78505b',width=2)
d.line([(246,333),(246,266),(242,207),(242,114)],fill='#78505b',width=2)
for y in range(220,337,17):
 d.line((213,y,225,y-5,237,y),fill='#82515c')
for r,c,w in [(104,'#c19476',2),(100,'#977067',1),(92,'#9b6d63',1),(87,'#55415b',1)]:
 d.ellipse((225-r,186-r,225+r,186+r),fill='#382c47' if r==104 else None,outline=c,width=w)
for n in range(48):
 a=n*math.tau/48
 p=lambda r:(int(225+r*math.cos(a)),int(186+r*math.sin(a)))
 d.line((p(93),p(97)),fill='#987061')
for n in range(8):
 a=n*math.tau/8
 def q(r,offset=0):
  return (round(225+r*math.cos(a+offset)),round(186+r*math.sin(a+offset)))
 d.polygon((q(86),q(68,.10),q(61),q(68,-.10)),fill='#68485d',outline='#9b7568')
# Heraldic bat set into the stone.
wing=[(225,184),(217,176),(200,165),(173,161),(153,148),(157,171),(169,190),(185,183),(194,199),(209,193),(225,216)]
d.polygon(wing+[(450-x,y) for x,y in reversed(wing[:-1])],fill='#53374e',outline='#896466')
d.polygon([(218,180),(216,168),(223,173),(227,173),(234,168),(232,180),(225,199)],fill='#997161')
d.ellipse((221,176,222,177),fill='#d0a389');d.ellipse((228,176,229,177),fill='#d0a389')

# Northern dais and crenellations keep the silhouette architectural.
for y,inset in [(109,0),(103,5),(97,10)]:
 d.rounded_rectangle((173+inset,y-12,277-inset,y+4),radius=4,fill='#574052',outline='#a17b71')
for x in (87,363):
 for y in (124,177,230,273):
  d.rectangle((x-7,y+2,x+7,y+8),fill='#282139',outline='#8f6771')
  d.polygon([(x-5,y+3),(x+5,y+3),(x+6,y-12),(x-6,y-12)],fill='#564453',outline='#ac826e')
  d.ellipse((x-9,y-23,x+9,y-7),fill='#603347')
  d.polygon([(x-4,y-12),(x-5,y-17),(x,y-25),(x+4,y-17),(x+3,y-12)],fill='#e08b5e')
  d.line((x,y-21,x-1,y-14),fill='#f6c686')
for x in list(range(116,351,18))+[65,385]:
 y=50 if 116<=x<=350 else 94
 d.rectangle((x-6,y-4,x+6,y+4),fill='#584452',outline='#9f7880')
for x in (119,331):
 d.rectangle((x-9,53,x+9,90),fill='#632d43',outline='#ab7768')
 d.polygon([(x-9,89),(x,99),(x+9,89)],fill='#632d43',outline='#ab7768')
 d.polygon([(x,62),(x+5,73),(x,82),(x-5,73)],outline='#c79578')

im.resize((900,720),Image.Resampling.NEAREST).save(OUT/'roof.png')
# The moon is an editable sprite, with its lower edge masked by the terrace
# silhouette. Its center is at map pixel (450, 24).
moon = Image.new('RGBA', (280, 280))
occlusion = mask.copy()
od = ImageDraw.Draw(occlusion)
od.line(outline + [outline[0]], fill=1, width=3)
for x in range(116, 351, 18):
 od.rectangle((x-6, 46, x+6, 54), fill=1)
for y in range(280):
 for x in range(280):
  dx, dy = x-140, y-140
  sky_x, sky_y = 225+dx, 12+dy
  if 0<=sky_x<W and 0<=sky_y<H and occlusion.getpixel((sky_x,sky_y)):
   continue
  distance=math.hypot(dx,dy)
  if distance<=112:
   texture=9*math.sin(x*.12+y*.08)+6*math.sin(y*.23)+4*math.sin(x*.34-y*.19)
   shade=(dy+112)*.20
   moon.putpixel((x,y),(int(218+texture-shade),int(62+texture*.55-shade*.44),int(71+texture*.52-shade*.27),255))
  elif distance<138:
   moon.putpixel((x,y),(197,49,72,int(85*(1-(distance-112)/26)**2)))
moon.resize((560,560),Image.Resampling.NEAREST).save(OUT/'地图物件贴图/roof-004.png')

walk=Image.new('L',(900,720))
ImageDraw.Draw(walk).polygon([(x*2,y*2) for x,y in rim],fill=255)
walk.convert('RGB').save(OUT/'roof-walk.png')
