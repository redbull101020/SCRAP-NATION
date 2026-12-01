"""Publish fixed-scale review plates and a clip-sampled movie from Unity camera PNGs."""
import argparse
from io import BytesIO
import json
import math
import subprocess
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
from prepare import HERE, ROOT, REPORT, SOURCES, REGISTERED
from verify_rig import HISTORICAL

FPS = 24
COUNTS = {"Idle":48,"Walk":24,"Work":36}
INK = "#e9e4d6"
BG = "#252a2a"
MUTED = "#c1ab8a"

def font(size):
    for family in ("segoeui.ttf","DejaVuSans.ttf"):
        try:
            return ImageFont.truetype(family,size)
        except OSError:
            pass
    return ImageFont.load_default(size=size)

def label(im,xy,text,size=16,color=INK):
    ImageDraw.Draw(im).text(xy,text,font=font(size),fill=color)

def paste(im,layer,x,y):
    im.paste(layer,(int(x),int(y)),layer)

def scaled(im,factor):
    return im.resize((round(im.width*factor),round(im.height*factor)),Image.Resampling.LANCZOS)

def draw_review(frames,movie,report=REPORT):
    report.mkdir(parents=True,exist_ok=True)
    def frame(action="Idle",kit="Shop",direction="R",i=0):
        return Image.open(frames/f"{action}_{kit}_{direction}/{i:03}.png").convert("RGBA")
    neutral=frame()
    bb=neutral.getchannel("A").point(lambda a: 255 if a>100 else 0).getbbox()
    if not bb or bb==(0,0,*neutral.size):
        raise ValueError("Camera did not produce an isolated neutral figure")
    height=bb[3]-bb[1]
    def hero(im,sprite,x,ground,h):
        factor=h/height
        obj=scaled(sprite,factor)
        paste(im,obj,x-obj.width/2,ground-bb[3]*factor)
    for act,count in COUNTS.items():
        for kit in ("Shop","Yard"):
            for side in ("L","R"):
                sheet=Image.new("RGB",(8*118,52+math.ceil(count/8)*160),BG)
                label(sheet,(14,10),f"{act}   /   {kit}   /   {side}     ·     24 fps",21)
                for i in range(count):
                    x,y=i%8*118,i//8*160+52
                    hero(sheet,frame(act,kit,side,i),x+59,y+134,126)
                    label(sheet,(x+8,y+139),f"{i:02}  ·  {i/count:.2f}",11,MUTED)
                sheet.save(report/f"{act}-{kit}-{side}.jpg",quality=92)
        edges={"Idle":[.68,.75],"Walk":[.05,.44,.55,.94],"Work":[.29,.71]}[act]
        sheet=Image.new("RGB",(len(edges)*238,436),BG)
        label(sheet,(12,8),act+"   ·   key −0.001 / +0.001",18)
        for n,e in enumerate(edges):
            for j,kit in enumerate(("Shop","Yard")):
                for k in (0,1):
                    x,y=n*238+k*116,38+j*198
                    hero(sheet,frame(act,kit,"R",count+n*2+k),x+58,y+164,155)
                    label(sheet,(x+6,y+169),f"{kit}   {e+(.001 if k else -.001):.3f}",11)
        sheet.save(report/f"{act}-edges.jpg",quality=94)
    world=Image.open(SOURCES["world"]).convert("RGB")
    sizes=Image.new("RGB",(900,674),BG)
    label(sizes,(20,10),"Camera readability   /   one neutral scale",23)
    for row,background in enumerate(("light","dark","world")):
        y=48+row*206
        panel=Image.new("RGB",(900,206),("#e6e1d8","#292d30","#292d30")[row])
        if row==2:
            fragment=world.crop((666,551,966,757))
            for col in range(3):
                panel.paste(fragment,(300*col,0))
        for col,h in enumerate((64,96,160)):
            for k,(act,kit) in enumerate((("Idle","Shop"),("Walk","Yard"),("Work","Shop"))):
                hero(panel,frame(act,kit,"R",COUNTS[act]//3),col*300+48+100*k,178,h)
            label(panel,(col*300+12,183),f"{h} px",13,"#483c34" if row==0 else INK)
        sizes.paste(panel,(0,y))
    sizes.save(report/"readability.png")
    compare=Image.new("RGB",(1040,490),BG)
    label(compare,(20,12),"SCRAP NATION    /    Humanoid assembly V03",26)
    ref=Image.open(REGISTERED/"ReferenceV01.png")
    ref=scaled(ref,350/(ref.getbbox()[3]-ref.getbbox()[1]))
    paste(compare,ref,100-ref.width//2,421-ref.getbbox()[3])
    for col,(act,kit,idx) in enumerate([("Idle","Shop",0),("Walk","Shop",15),("Work","Shop",18),("Walk","Yard",9)],1):
        hero(compare,frame(act,kit,"R",idx),col*208+104,421,350)
    for i,title in enumerate(["V01 · approved art","V03 · neutral","Walk · transfer","Work · torque","Yard · stance"]):
        label(compare,(14+208*i,440),title,16)
    compare.save(report/"comparison.png")
    previous=Image.open(REPORT.parent/"HumanoidAssemblyV03/comparison.png")
    revision=Image.new("RGB",(832,884),BG)
    for row,(material,caption) in enumerate(((previous,"V03  /  4621c25"),(compare,"V03  /  revised"))):
        y=row*442
        label(revision,(12,y+4),caption,18)
        revision.paste(material.crop((208,48,1040,438)),(0,y+28))
        for col,caption in enumerate(("Idle  0.000","Walk  0.625","Work  0.500","Yard walk  0.375")):
            label(revision,(col*208+12,y+417),caption,14)
    revision.save(report/"revision.png")
    # Archived V02 tiles used one neutral scale: 160 px scaled from 150 to 104 px wide.
    legacy=Image.new("RGB",(600,362),BG)
    for col,(action,phase) in enumerate((("Idle",0),("Walk",.625),("Work",.5))):
        path=f"Docs/Development/Benchmarks/HumanoidAssemblyV02/{action.lower()}-phases.jpg"
        data=subprocess.check_output(["git","show",HISTORICAL+":"+path],cwd=ROOT)
        source=Image.open(BytesIO(data))
        i=round(phase*48)
        x,y=i%12*104,i//12*131
        legacy.paste(source.crop((x,y,x+104,y+131)),(col*200+48,48))
        hero(legacy,frame(action,"Shop","R",round(phase*COUNTS[action])),col*200+100,323,111)
        label(legacy,(col*200+42,335),f"{action}   {phase:.3f}",14)
    label(legacy,(12,8),"V02  /  archived phase sheets",20)
    label(legacy,(12,184),"V03  /  revised camera",20)
    legacy.save(report/"v02-v03.png")
    heads=Image.new("RGB",(1000,270),"#56534c")
    for i in range(5):
        img=Image.open(frames/(f"Head{i}.png" if i<4 else "Portrait.png"))
        # Common camera crop, including neck registration.
        head=img.crop((112,8,242,115)).resize((194,171),Image.Resampling.LANCZOS)
        paste(heads,head,i*200,45)
        label(heads,(i*200+8,225),["Face","Hair","Goggles","Both","V01 fallback"][i])
    heads.save(report/"head.png")
    layout=json.loads((HERE/"layout.json").read_text())
    rig=Image.new("RGB",(900,776),BG)
    author=Image.open(REGISTERED/"ReferenceV01.png")
    faded=Image.new("RGBA",author.size,(0,0,0,0))
    faded.paste(author); faded.putalpha(author.getchannel("A").point(lambda a:a//3))
    paste(rig,faded,0,45)
    draw=ImageDraw.Draw(rig)
    label(rig,(16,10),"Rig   /   543 × 724 px   /   360 PPU",23)
    joints={j["name"]:j for j in layout["joints"]}
    for j in joints.values():
        x,y=j["x"],j["y"]+45
        if j["parent"]:
            p=joints[j["parent"]]
            draw.line((p["x"],p["y"]+45,x,y),fill="#c78358" if "Far" in j["name"] else "#85cfbf",width=3)
        draw.ellipse((x-3,y-3,x+3,y+3),fill="white")
    for i,j in enumerate(joints.values()):
        label(rig,(500,64+i*32),f"{j['name']}  ({j['x']}, {j['y']})",17)
    label(rig,(500,610),"Near wrist → glove + spanner"); label(rig,(500,642),"Ankle → bare / boot × plant / lift")
    rig.save(report/"rig.png")
    # Only the labels are composited. The scene, movement and switches below
    # were recorded on the same two instances during a PlayMode run.
    output=report/"assembly.mp4"
    cmd=["ffmpeg","-v","error","-y","-f","rawvideo","-pixel_format","rgb24","-video_size","896x480","-framerate","24","-i","-","-c:v","libx264","-crf","18","-pix_fmt","yuv420p","-movflags","+faststart",str(output)]
    with subprocess.Popen(cmd,stdin=subprocess.PIPE) as proc:
        cues={0:"Idle",48:"Walk   /   travel",72:"Walk   /   mirror",96:"Work   /   spanner",
              125:"Work   /   remove jacket, scarf, goggles",144:"Work   /   remove boots",
              168:"Idle   /   return",192:"Idle   /   workshop outfit"}
        for i in range(216):
            with Image.open(movie/f"{i:03}.png") as captured:
                im=captured.convert("RGB")
            label(im,(20,12),"SCRAP NATION   /   V03",20)
            label(im,(480,12),cues[max(n for n in cues if n<=i)],17,MUTED)
            label(im,(137,444),"V01 reference",15); label(im,(447,444),"V03 A",15); label(im,(649,444),"V03 B",15)
            proc.stdin.write(im.tobytes())
        proc.stdin.close()
        if proc.wait(): raise RuntimeError("ffmpeg failed")
    print(f"Neutral silhouette: {height} camera pixels. Rendered {len(list(frames.rglob('*.png')))} frames.")

if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--frames",type=Path,default=ROOT/"Library/HumanoidV03Frames")
    parser.add_argument("--movie",type=Path,default=ROOT/"Library/HumanoidV03Movie")
    args=parser.parse_args()
    draw_review(args.frames,args.movie)
