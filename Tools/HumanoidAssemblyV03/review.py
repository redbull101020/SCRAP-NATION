"""Build review boards from Unity renders. Pillow and NumPy; ffmpeg for the MP4."""
import csv
import json
import math
from pathlib import Path
import subprocess
import numpy as np
from PIL import Image, ImageDraw, ImageFont

tools=Path(__file__).resolve().parent
root=tools.parents[1]
frames=root/"Library/HumanoidFramesV03"
movie=root/"Library/HumanoidMovieV03"
out=root/"Docs/Development/Benchmarks/HumanoidAssemblyV03"
out.mkdir(parents=True,exist_ok=True)
layout=json.loads((tools/"layout.json").read_bytes())
font=ImageFont.load_default(size=14)
small=ImageFont.load_default(size=11)
dark=(36,32,29); ink=(237,227,200);paper=(191,183,165)
def label(im,x,y,msg,font=font):
    ImageDraw.Draw(im).text((x,y),msg,font=font,fill=ink)
def keyed(path):
    rgb=np.asarray(Image.open(path).convert("RGB")).astype(float)
    r,g,b=rgb.transpose(2,0,1)
    spill=np.maximum(0,g-np.maximum(r,b))
    alpha=np.clip(1-spill/255,0,1)
    rgba=np.dstack((r,np.maximum(0,g-spill),b))/np.maximum(alpha[:,:,None],.001)
    return Image.fromarray(np.dstack((np.clip(rgba,0,255),alpha*255)).astype("uint8"))
def actor(v,action,kit,direction,index):
    return keyed(frames/f"{v}-{action}-{kit}-{direction}-{index:02d}.png")
def paste(im,part,xy,size=None):
    if size:part=part.resize(size,Image.Resampling.LANCZOS)
    im.paste(part,xy,part)
def save(im,name):
    im.convert("RGB").save(out/(name+".jpg"),quality=93,subsampling=0)
def plate(w,h,title):
    im=Image.new("RGB",(w,h),dark);label(im,12,7,title);return im
def cell(im,x,y,w,h,src,bg=paper):
    ImageDraw.Draw(im).rectangle((x,y,x+w-1,y+h-1),fill=bg)
    scale=min(w/src.width,h/src.height)
    size=(round(src.width*scale),round(src.height*scale))
    paste(im,src,(x+(w-size[0])//2,y+(h-size[1])//2),size)

actions=("Idle","Walk","Work")
for act in actions:
    for kit in range(2):
        for face in range(2):
            im=plate(8*130,34+6*158,f"{act}   /   {'Work clothes' if kit else 'Base clothes'}   /   {'left' if face else 'right'}   /   48 samples per cycle")
            for i in range(48):
                x=i%8*130;y=34+i//8*158
                cell(im,x,y,130,140,actor("V03",act,kit,face,i))
                label(im,x+4,y+141,str(i).zfill(2),small)
            save(im,f"{act}-{kit}-{face}")
im=plate(6*215,520,"V02 above  /  V03 below    |    same camera and scale")
samples=[("Idle",0,0),("Walk",0,6),("Walk",0,30),("Walk",1,36),("Work",1,12),("Work",1,30)]
for i,(action,kit,phase) in enumerate(samples):
    x=i*215;label(im,x+8,35,f"{action}  {phase}/48")
    for row,v in enumerate(("V02","V03")):
        cell(im,x,58+row*230,215,230,actor(v,action,kit,0,phase))
save(im,"comparison")
im=plate(4*240,198,"Head registration    /    independent hair and goggles")
for mask in range(4):
    f=keyed(frames/f"Head-{mask}.png").crop((119,16,240,107))
    cell(im,240*mask,30,238,137,f)
    label(im,mask*240+8,172,("Bare","Hair","Goggles","Both")[mask])
save(im,"head")
world=Image.open(root/"ArtSource/References/Approved/World/SN_Concept_Scene_01.png").convert("RGB")
neutral=actor("V03","Idle",0,0,0)
box=neutral.getchannel("A").point(lambda n:255 if n>180 else 0).getbbox()
refh=box[3]-box[1];baseline=box[3]
im=plate(3*3*134,34+3*198,"Gameplay heights from one neutral figure    /    V02, V03 base, V03 work clothes")
for row,height in enumerate((64,96,160)):
    k=height/refh
    for bg in range(3):
        for n,(v,kit) in enumerate([("V02",0),("V03",0),("V03",1)]):
            x=(3*bg+n)*134;y=34+row*198
            tile=(world.crop((442,554,576,734)) if bg==2 else Image.new("RGB",(134,180),paper if bg==0 else (51,50,47)))
            a=actor(v,"Work",kit,0,24)
            paste(tile,a,(round(67-180*k),round(174-baseline*k)),(round(a.width*k),round(a.height*k)))
            im.paste(tile,(x,y));label(im,x+3,y+180,f"{height}px  {v}",small)
save(im,"scales")
# Before and after every discrete animation key, fixed crop and camera.
pairs=sorted(frames.glob("Edge-*-pre.png"))
im=plate(6*181,34+math.ceil(len(pairs)/3)*213,"Immediate key boundaries    /    left before, right after")
for i,path in enumerate(pairs):
    x=(i%3)*362;y=34+i//3*213
    for j,suffix in enumerate(("pre","post")):
        cell(im,x+181*j,y,181,190,keyed(path.with_name(path.name.replace("pre.png",suffix+".png"))))
    label(im,x+4,y+191,path.stem.removeprefix("Edge-").removesuffix("-pre"),small)
save(im,"boundaries")
# Actual source pivots from the same layout consumed by the baker.
im=plate(650,785,"V03   /   anatomy anchors in source pixels   /   360 PPU")
bones={b["name"]:b for b in layout["bones"]}
draw=ImageDraw.Draw(im)
for name,b in bones.items():
    x,y=b["x"],b["y"]+34
    if b["parent"]:
        parent=bones[b["parent"]];draw.line((x,y,parent["x"],parent["y"]+34),fill=(159,144,124),width=3)
    draw.ellipse((x-4,y-4,x+4,y+4),fill=(222,144,84))
    dx=9 if name.endswith("Far") or "_" not in name else -115
    label(im,x+dx,y-8,name,small)
hand=bones["Hand_Near"];label(im,12,746,f"Wrench grip: Hand_Near + (7, 23) px, y down.  Jaw: (+17, -51) px.")
for label_text,bone,offset in [
    ("face / hair / goggles", "Head", (74,-60)),("sleeve", "UpperArm_Far", (50,15)),
    ("grip / wrench", "Hand_Near", (7,23)),("far grip", "Hand_Far", (6,20)),
    ("support sole", "Foot_Near", (0,72)),("support sole", "Foot_Far", (0,73))]:
    b=bones[bone];x,y=b["x"],b["y"]+34;ex,ey=x+offset[0],y+offset[1]
    draw.line((x,y,ex,ey),fill=(103,175,163),width=2)
    draw.rectangle((ex-3,ey-3,ex+3,ey+3),fill=(103,175,163));label(im,ex+7,ey+2,label_text,small)
save(im,"rig")
if (movie/"frames.csv").exists():
    rows=list(csv.DictReader((movie/"frames.csv").open()))
    if len(rows)!=288:raise ValueError("Finish the 288-frame Unity Play Mode capture first")
    cmd=["ffmpeg","-y","-hide_banner","-loglevel","error","-f","rawvideo","-pix_fmt","rgb24","-s","960x540","-r","24","-i","-","-an","-c:v","libx264","-pix_fmt","yuv420p","-crf","17","-movflags","+faststart",str(out/"comparison.mp4")]
    with subprocess.Popen(cmd,stdin=subprocess.PIPE) as encoder:
        for row in rows:
            im=Image.open(movie/(row["frame"].zfill(4)+".jpg")).convert("RGB")
            draw=ImageDraw.Draw(im);draw.rectangle((0,0,960,38),fill=dark)
            for x,title in zip((159,427,694),("V02","V03  A","V03  B")):label(im,x,9,title)
            label(im,800,9,row["action"]+"  /  "+("left" if row["left"]=="True" else "right"))
            encoder.stdin.write(im.tobytes())
        encoder.stdin.close()
        if encoder.wait():raise RuntimeError("ffmpeg failed")
print(f"{len(list(frames.glob('*.png')))} Unity source frames; neutral height {refh}px; {len(pairs)} boundary pairs")
