# 将选定的地图概念稿导出为背景、通行蒙版、独立景物和布局 JSON。
from pathlib import Path
from PIL import Image,ImageDraw,ImageFilter,ImageChops
import json,math
ROOT=Path.cwd();OUT=ROOT/'Assets/Resources/关卡地图';OUT.mkdir(exist_ok=True)
props=[]
asset_dir=OUT/'地图物件贴图'
asset_dir.mkdir(exist_ok=True)
# 保存可独立编辑的景物，并在布局数据中记录脚点、碰撞、图层和出口标记。
def prop(name, sprite, x, y, pivot=.15, solid=(0,0), layer=-3, exit_point=False):
 if not sprite.getbbox(): return
 key=f'{export_key}-{len(props):03d}'
 sprite.save(asset_dir/(key+'.png'))
 props.append(dict(art=key,label=name,x=x,y=y,pivot=pivot,solidWidth=solid[0],solidHeight=solid[1],layer=layer,exitPoint=exit_point))

# 用绘制前后的像素差提取景物，再把这片背景恢复为绘制前的内容。
def extract(im, before, name, solid=(0,0), layer=-3, exit_at=None):
 diff=ImageChops.difference(im.convert('RGB'),before.convert('RGB'))
 channels=diff.split()
 alpha=ImageChops.lighter(ImageChops.lighter(*channels[:2]),channels[2]).point(lambda x:255 if x else 0)
 box=alpha.getbbox()
 if not box:return
 part=im.crop(box);part.putalpha(alpha.crop(box))
 prop(name,part,(box[0]+box[2])/2,(box[1]+box[3])/2,.5,solid,layer)
 if exit_at:
  props[-1].update(exitPoint=True,exitX=exit_at[0],exitY=exit_at[1])
 im.paste(before.crop(box),box)

# 在概念稿的绘制代码周围插入快照和提取步骤。
def capture(s,start,end,indent,statement):
 a=s.index(start);b=s.index(end,a)
 return s[:a]+indent+'before=im.copy()\n'+s[a:b]+indent+statement+'\n'+s[b:]

export_key='lake'
def load(path,stop):
 s=path.read_text(encoding='utf-8').split(stop)[0];ns={'__file__':str(path)};exec(s,ns);return ns
# 输出一张地图的资源，并清空景物记录供下一张地图使用。
def export(name,im,mask,path,extra=None):
 im.convert('RGB').save(OUT/(name+'.png'));mask.convert('RGB').save(OUT/(name+'-walk.png'))
 data=dict(width=im.width,height=im.height,pixelsPerUnit=8 if name=='lake' else 12,path=[dict(x=x,y=y) for x,y in path]);data.update(extra or {});data['props']=list(props);props.clear();(OUT/(name+'.json')).write_text(json.dumps(data),encoding='utf-8')
# Run the editable concept sources without their preview batch or baked actors.
p=ROOT/'地图设计资料/生成素材/stage1-concepts/compose_concepts.py';s=p.read_text(encoding='utf-8').split("for code,cfg in SCHEMES.items():")[0]
s=s.replace("for y,kind,sp,x,y in sorted(objects,key=lambda q:q[0]):stamp(im,sp,x,y)","for y,kind,sp,x,y in sorted(objects,key=lambda q:q[0]):\n  if kind not in ['char','camp']:stamp(im,sp,x,y)")
s=s.replace('width=22 if 5<=i<=8 else 19','width=48 if 5<=i<=8 else 52').replace('if i>=12:continue','if i>=12:continue').replace('distance((x,y),route)<48','distance((x,y),route)<79').replace('70 for cx,cy in nodes','86 for cx,cy in nodes').replace('61 if idx<4 else 57','83 if idx<4 else 78').replace('42,idx+34','62,idx+34')
s=s.replace("if kind not in ['char','camp']","if kind not in ['char','camp','tree','rock','grass']")
s=capture(s,' # Wooden bridge',' # Ice shelf',' ',"extract(im,before,'木桥',solid=(140,32),layer=-5)")
s=s.replace('bx0,bx1,by=978,1090,315','bx0,bx1,by=952,1090,315')
s=s.replace('return im,route,nodes','return im,route,locals()');n={'__file__':str(p),'extract':extract};exec(s,n);im,path,local=n['build']('C');mask=Image.new('L',im.size);d=ImageDraw.Draw(mask)
# Open clearings surround the route; water and cliff geometry use the same design source.
for i,(a,b) in enumerate(zip(path,path[1:])):
 if i>=12:break
 n['pathline'](d,[a,b],255,190 if i<5 or i>=9 else 150)
mask=ImageChops.subtract(mask,local['watermask']);d=ImageDraw.Draw(mask)

# Continuous stepping ice follows the drawn ice blocks.
icepath=[(1090,315),(1100,309),(1112,291),(1126,275),(1142,260),(1155,245),(1197,215)]
n['pathline'](d,icepath,255,25);d.polygon(local['icepoly'],fill=255)
fatal=Image.new('L',im.size);fd=ImageDraw.Draw(fatal)
for poly in local['chasms']:fd.polygon(poly,fill=255);d.polygon(poly,fill=255)
for y,kind,sp,x,yy in sorted(local['objects'],key=lambda q:q[0]):
 if kind=='tree':
  sp=sp.resize((int(sp.width*1.15),int(sp.height*1.15)),Image.Resampling.NEAREST)
  prop('松树',sp,x,yy,solid=(24,14),layer=1000)
 elif kind in ('grass','rock'):
  prop('岩石' if kind=='rock' else '草丛',sp,x,yy,layer=1000 if kind=='rock' else -4)
# Mossy woodland continues beneath the runtime groves and along both stream banks.
pixels=im.load()
for y in range(365,1005):
 for x in range(35,670):
  r,g,b=pixels[x,y][:3]
  if 100<r<170 and 110<g<185 and 50<b<118 and g>r+3 and r>b+35:
   strength=max(0,min(1,(670-x)/95,(1005-y)/65,(y-365)/65))*.58
   pixels[x,y]=(int(r*(1-strength)+71*strength),int(g*(1-strength)+112*strength),int(b*(1-strength)+65*strength),255)
export('lake',im,mask,path[:13]+icepath[1:]+[(1197,188)],{'waves':[dict(x=x,y=y) for x,y in local['nodes']]});fatal.convert('RGB').save(OUT/'lake-fatal.png')
# Export selected stage two and three. Keep the original 3B stairwell; only the first-floor entrance is revised.
p=ROOT/'地图设计资料/生成素材/stage23-concepts/selected-v3/create_revised.py';s=p.read_text(encoding='utf-8').split('ST2=[]')[0];s=s.replace('(445,790)','(510,790)');s=s.replace('fountain(im,511,850)','fountain(im,370,855)');s=s.replace('return dark,path,rooms','return dark,path,locals()');n={'__file__':str(p)};exec(s,n);n['hero']=lambda *a,**k:None;n['save']=lambda *a,**k:None;n['crop']=lambda *a,**k:None;n['route_overlay']=lambda im,*a:im
# Lift drawn fixtures from the canvas before later terrain passes.
s=capture(s,"  d=ImageDraw.Draw(im)\n  d.rectangle((ex-29", " else:put(im,sprite('stairs'", '  ',"extract(im,before,'一层出口楼梯',exit_at=(ex,ey))")
for start,end in [(' for x,y0,y1 in [(170,559',' # Landing red carpet'),(' for x,y0,y1 in [(225,485',' lights=[]')]:
 a=s.index(start);b=s.index(end,a);lines=s[a:b].splitlines()
 s=s[:a]+lines[0]+'\n  before=im.copy()\n'+'\n'.join(lines[1:])+"\n  extract(im,before,'楼梯梯段',exit_at=(x,y0) if x in (760,656) else None)\n"+s[b:]
a=s.index('  pp=blob(x,y,rx,ry');b=s.index(' moon=sprite',a)
s=s[:a]+'  before=im.copy()\n'+s[a:b]+"  extract(im,before,'浅水池 · 血月倒影',layer=-6)\n"+s[b:]
a=s.index(' for x in range(483,541,5)');b=s.index(' im.alpha_composite(moat_layer',a)
s=s[:a]+""" bridge=Image.new('RGBA',im.size);d=ImageDraw.Draw(bridge)
"""+s[a:b]+""" add_bridge(bridge,moat_shift)
"""+s[b:]
def add_bridge(bridge,shift):
 box=bridge.getbbox()
 prop('护城河吊桥',bridge.crop(box),511,(box[1]+box[3])/2+shift,.5,(58,113),-5)
 props[-1]['offsetY']=(box[1]+box[3])/2-531
n={'__file__':str(p),'extract':extract,'add_bridge':add_bridge};exec(s,n)
n['hero']=lambda *a,**k:None
n['save']=lambda *a,**k:None
n['crop']=lambda *a,**k:None
n['route_overlay']=lambda im,*a:im
original_sprite=n['sprite']
def named_sprite(name,size,fac=(1,1,1)):
 sp=original_sprite(name,size,fac);sp.info['asset']=name;return sp
n['sprite']=named_sprite
def object_put(im,sp,x,y,feet=True):
 name=sp.info.get('asset','装饰')
 labels={'pine':'松树','rock':'岩石','mansion-window':'窗户','castle-facade':'城堡外墙','bookshelf':'书架','table':'桌子','gate':'庭院大门','stairs':'楼梯','column':'柱子','flowers':'花丛','tuft':'草丛','rug':'地毯','blood-moon':'血月'}
 prop(labels.get(name,name),sp,x,y,.15 if feet else .5,(24,14) if name=='pine' else (0,0),1000 if name in ('pine','rock','bookshelf','table','column') else -3)
 if name=='stairs' and export_key=='floor2':
  props[-1].update(exitPoint=True,exitX=x,exitY=y)
n['put']=object_put
for function,label in [('fountain','庭院喷泉'),('hedge','绿篱花坛'),('cactus','仙人掌'),('candle','蜡烛')]:
 original=n[function]
 def extract_fixture(im,*args,base=original,title=label,**kwargs):
  # These fixtures draw only a small part of the background.
  before=im.copy()
  base(im,*args,**kwargs)
  solid=(78,50) if title=='庭院喷泉' else (136,102) if title=='绿篱花坛' else (0,0)
  extract(im,before,title,solid=solid)
  if title=='绿篱花坛':
   x0,y0,x1,y1=args[0]
   item=props[-1]
   item['offsetX']=(x0+x1)/2-item['x']
   item['offsetY']=item['y']-(y0+y1)/2
 n[function]=extract_fixture
export_key='gate'
saved_sprite=n['sprite'];n['sprite']=lambda name,size,fac=(1,1,1):Image.new('RGBA',size) if name=='castle-door' else saved_sprite(name,size,fac)
im,path,_=n['stage2']('A');gd=ImageDraw.Draw(im);gd.rounded_rectangle((484,274,538,341),24,fill=(29,24,37));gd.rectangle((484,302,538,341),fill=(29,24,37));mask=Image.new('L',im.size);d=ImageDraw.Draw(mask);n['line'](d,path,255,108)
d.rectangle((170,780,850,993),fill=255);d.rectangle((200,390,820,668),fill=255);d.rectangle((483,665,541,777),fill=255);d.rectangle((0,0,999,389),fill=0);d.rectangle((483,240,541,410),fill=255)
# Enforce single bridge across the moat, including the broad main path.
d.rectangle((0,671,999,770),fill=0)
export('gate',im,mask,path)
for floor in [1,2]:
 export_key='floor'+str(floor)
 im,path,local=n['floorplan']('B',floor);export('floor'+str(floor),im,local['mask'],path)
# Capture actual stairwell masks, not an independently guessed collision plan.
a=s.index(' cold=Image.new',s.index('def stairs_scene'))
s=s[:a]+s[s.index(' return im,path',a):]
# The selected original stairwell is a continuous path with an expanded boss landing.
for flash,key in [(False,'stairs-dark')]:
 export_key=key
 im,path=n['stairs_scene']('B',flash);mask=Image.new('L',im.size);d=ImageDraw.Draw(mask);n['line'](d,path,255,66);d.rounded_rectangle((250,245,650,448),35,fill=255);export(key,im,mask,path)
export_key='stairs'
im,path=n['stairs_scene']('B',True);im=n['ImageEnhance'].Brightness(im.convert('RGB')).enhance(.70).convert('RGBA');lights=[(202,618),(290,493),(661,210),(728,114),(284,281),(616,281),(283,430),(615,430)]
for x,y in lights:n['candle'](im,x,y,True)
im=n['glow'](im,[(x,y-15) for x,y in lights],52,80);export('stairs',im,mask,path)
export_key='roofstairs'
im,path=n['roof_stairs']('B');mask=Image.new('L',im.size);n['line'](ImageDraw.Draw(mask),path,255,70);export('roofstairs',im,mask,path)
# The finale has its own authored terrace, walk mask and moon sprite.
import paint_finale_roof
print('Selected maps exported')
