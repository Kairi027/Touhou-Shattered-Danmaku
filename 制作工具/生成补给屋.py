# 生成地图商店和存档点共用的像素建筑，输出到 Unity 世界素材目录。
from pathlib import Path
from PIL import Image,ImageDraw
out=Path('Assets/Resources/世界美术')
for kind in ['shop','save']:
 im=Image.new('RGBA',(64,72));d=ImageDraw.Draw(im)
 roof=(136,70,50) if kind=='shop' else (63,91,114);lit=(193,116,69) if kind=='shop' else (98,138,154)
 d.ellipse((4,59,61,71),fill=(20,26,29,80));d.rectangle((9,28,55,61),fill=(79,59,48));d.rectangle((12,30,52,59),fill=(194,169,126))
 for y in range(33,58,5):d.line((13,y,51,y),fill=(165,141,108))
 for x in [11,32,52]:d.rectangle((x,30,x+2,60),fill=(101,75,53))
 d.polygon([(3,31),(13,11),(47,11),(61,31),(61,37),(3,37)],fill=(52,43,42))
 d.polygon([(5,30),(15,12),(46,12),(59,30)],fill=roof)
 for y in range(15,31,4):
  left=15-(y-12)//2;right=46+(y-12)//2;d.line((left,y,right,y),fill=lit)
  for x in range(left+(4 if y%8 else 0),right,8):d.line((x,y-3,x,y),fill=(69,57,54))
 d.rectangle((2,32,61,35),fill=(105,77,56));d.line((3,32,60,32),fill=(204,169,105))
 d.rectangle((44,5,51,17),fill=(106,100,91));d.rectangle((43,4,52,6),fill=(175,153,119));d.line((46,8,50,8),fill=(62,61,60))
 d.rectangle((26,40,39,62),fill=(66,45,38));d.rectangle((28,43,37,60),fill=(111,75,45));d.line((31,44,31,60),fill=(77,53,39));d.point((35,53),fill=(242,204,95));d.rectangle((24,62,41,65),fill=(148,139,124));d.line((24,62,41,62),fill=(215,193,154))
 for x in [15,43]:
  d.rectangle((x-2,41,x+7,51),fill=(94,69,49));d.rectangle((x,43,x+5,49),fill=(245,191,97));d.line((x+2,42,x+2,50),fill=(113,85,55));d.line((x,46,x+5,46),fill=(113,85,55))
 # 共用屋身和窗户，以遮阳棚或发光徽记区分服务类型。
 if kind=='shop':
  d.rectangle((8,35,55,39),fill=(226,193,125))
  for x in range(9,55,10):d.rectangle((x,35,x+4,39),fill=(161,66,46))
  d.rectangle((43,53,62,63),fill=(82,55,34));d.rectangle((44,54,61,61),fill=(193,146,74));d.ellipse((50,54,56,60),fill=(249,212,107));d.rectangle((52,56,54,58),fill=(130,84,40))
 else:
  d.polygon([(32,17),(37,23),(32,29),(27,23)],fill=(51,71,91));d.polygon([(32,18),(35,23),(32,27),(29,23)],fill=(135,232,236));d.line((32,19,32,25),fill=(234,255,240))
 im.save(out/('service-'+kind+'-house.png'))
print('Service houses created')
