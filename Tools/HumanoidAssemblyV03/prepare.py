"""Register cutouts in pixels relative to V01 joints. Pillow, Python 3.10+."""
from pathlib import Path
import hashlib
import io
import json
from PIL import Image, ImageChops, ImageDraw, ImageFilter

TOOLS = Path(__file__).resolve().parent
ROOT = TOOLS.parents[1]
SOURCE = ROOT / "ArtSource/Characters/Humanoid/Generated/V03"
ART = ROOT / "Assets/_ScrapNation/Art"
OUT = ART / "HumanoidAssemblyV03"
rig = json.loads((TOOLS.parent / "HumanoidAssemblyV01/layout.json").read_text())
previous = json.loads((TOOLS.parent / "HumanoidAssemblyV02/layout.json").read_text())["parts"]
baseline = {p["name"]: p for p in previous}
files = {}
slots = []
L = Image.Resampling.LANCZOS

def digest(data):
    return hashlib.sha256(data).hexdigest()

def png(image):
    out = io.BytesIO()
    image.save(out, format="PNG")
    return out.getvalue()

def old(name):
    p = baseline[name]
    return ART / ("HumanoidAssemblyV01" if p.get("shared") else "HumanoidAssemblyV02") / (name+".png")

def cut(path, region):
    im = Image.open(path).convert("RGBA").crop(region)
    a = im.getchannel("A")
    solid = a.point(lambda v: 255 if v >= 82 else 0)
    # Retain the original antialiasing immediately around the painted silhouette.
    im.putalpha(ImageChops.multiply(a,solid.filter(ImageFilter.MaxFilter(7))))
    return im.crop(im.getbbox())

def slot(name, parent, order, box, variants, equipment="body"):
    rec = dict(name=name, joint=parent, order=order, equipment=equipment,
               side=parent.rsplit("_",1)[1] if "_" in parent else "Common",
               box=box, offsetX=(box[0]+box[2])/2, offsetY=-(box[1]+box[3])/2, variants=[])
    for pose,image,source in variants:
        path = OUT/(name+"_"+pose+".png")
        files[path] = png(image)
        rec["variants"].append(dict(pose=pose,path=path.relative_to(ROOT).as_posix(),
            source=source.relative_to(ROOT).as_posix(), sourceSHA256=digest(source.read_bytes()),
            sha256=digest(files[path]), size=image.size))
    rec["fallback"] = rec["variants"][0]["pose"]
    slots.append(rec)

def blank(box):
    return Image.new("RGBA",(box[2]-box[0],box[3]-box[1]))
def paste(canvas, im, at, size):
    canvas.alpha_composite(im.resize(size,L),at)
def registered(box,im,at,size):
    canvas = blank(box)
    paste(canvas,im,(at[0]-box[0],at[1]-box[1]),size)
    return canvas

head = SOURCE/"Head.png"
expression = SOURCE/"Expression.png"
facebox=(-74,-131,87,6)
# Facial landmarks and wig fit in the original 161 x 137 head view.
face=Image.new("RGBA",(161,137))
rect=(38,22,141,136)
def face_tile(path,region):
    return cut(path,region).resize((rect[2]-rect[0],rect[3]-rect[1]),L)
neutral=face_tile(head,(60,100,600,680))
face.alpha_composite(neutral,rect[:2])
variants=[("neutral",face.copy(),head)]
for pose,region in [("blink",(200,0,850,700)),("effort",(1230,0,1930,700))]:
    changed=face_tile(expression,region)
    mask=Image.new("L",neutral.size)
    draw=ImageDraw.Draw(mask)
    draw.ellipse((51,37,106,71),fill=255)
    if pose=="effort": draw.ellipse((63,80,101,98),fill=255)
    mask=ImageChops.multiply(mask.filter(ImageFilter.GaussianBlur(1)),neutral.getchannel("A"))
    result=face.copy()
    result.paste(Image.composite(changed,neutral,mask),rect[:2])
    variants.append((pose,result,expression))
slot("Face","Head",52,facebox,variants)
for name,region,at,size,order in [
    ("Hair",(620,0,1490,717),(0,0),(156,110),53),
    ("Goggles",(1492,110,2150,570),(35,17),(116,70),54)]:
    im=blank(facebox);paste(im,cut(head,region),at,size)
    slot(name,"Head",order,facebox,[("default",im,head)],name)
for side in ("Near","Far"):
    near=side=="Near"
    hand="Hand_"+side
    box=(-29,-14,57,73)
    p=baseline[hand]
    source=old(hand)
    org=Image.open(source).convert("RGBA")
    at=(round(p["offsetX"]-org.width/2),round(-p["offsetY"]-org.height/2))
    relaxed=registered(box,org,at,org.size)
    grip=SOURCE/"Grips.png"
    region=(280,220,710,830) if near else (1025,220,1470,835)
    # Trim the spare forearm at the wrist overlap, before fitting the knuckles.
    im=cut(grip,region)
    gripped=registered(box,im,(-12,-9) if near else (-18,-9),(39,55) if near else (37,51))
    alpha=gripped.getchannel("A")
    for yy in range(gripped.height):
        for xx in range(gripped.width):
            # Recess the cuff edge into the forearm around the wrist, preserving knuckles.
            dx=abs(xx-(29 if near else 30))
            edge=max(0,min(1,(yy-4-max(0,dx-7)*.9)/8))
            alpha.putpixel((xx,yy),round(alpha.getpixel((xx,yy))*edge))
    gripped.putalpha(alpha)
    slot(hand,hand,47 if near else p["order"],box,[("relaxed",relaxed,source),("grip",gripped,grip)])
    for name in ("Boot","Foot"):
        part=name+"_"+side
        source=old(part);p=baseline[part];org=Image.open(source).convert("RGBA")
        box=(-42,-44,88,82)
        width=round(org.width*((.83 if near else .73) if name=="Boot" else .90))
        sole=72 if near else 73
        # Size from ankle, place each support sole on the same ground line.
        x=round((p["offsetX"]-org.width/2)*width/org.width)
        at=(x,sole-org.height)
        stance=registered(box,org,at,(width,org.height))
        if name=="Foot":
            # Smooth the skin junction across the upper edge instead of a cut-off dark socket.
            px=stance.load()
            for yy in range(0,49):
                for xx in range(stance.width):
                    red,green,blue,a=px[xx,yy]
                    px[xx,yy]=(red,green,blue,round(a*max(0,min(1,(yy-32)/16))))
        src=SOURCE/"Swing.png"
        region=((0,25,610,580) if near else (660,40,1215,590)) if name=="Boot" else ((40,627,590,1140) if near else (670,640,1200,1160))
        im=cut(src,region)
        h=org.height if name=="Boot" else 79
        swing=registered(box,im,(x,sole-h+1),(width,h))
        slot(part,"Foot_"+side,p["order"],box,[("support",stance,source),("swing",swing,src)],name)
    arm="UpperArm_"+side;p=baseline[arm];src=old(arm);skin=Image.open(src).convert("RGBA")
    l=round(p["offsetX"]-skin.width/2);t=round(-p["offsetY"]-skin.height/2)
    sleeved=skin.copy();alpha=sleeved.getchannel("A")
    for yy in range(skin.height):
        for xx in range(skin.width):
            progress=(yy+t)*.88 + (xx+l)*(-.47 if near else .35)
            alpha.putpixel((xx,yy),round(alpha.getpixel((xx,yy))*max(0,min(1,(progress-39)/14))))
    sleeved.putalpha(alpha)
    slot(arm,arm,p["order"],(l,t,l+skin.width,t+skin.height),[("bare",skin,src),("sleeved",sleeved,src)])
    thigh="Thigh_"+side; p=baseline[thigh];src=old(thigh)
    im=Image.open(src).convert("RGBA");l=round(p["offsetX"]-im.width/2);t=round(-p["offsetY"]-im.height/2)
    joints={b["name"]:b for b in rig["bones"]}
    knee=joints["Shin_"+side];hip=joints[thigh];kx=knee["x"]-hip["x"]-l;ky=knee["y"]-hip["y"]-t
    for y in range(im.height):
        for x in range(im.width):
            if y < ky-16:continue
            wt=max(0,min(1,(ky+7-y)/8))*max(0,min(1,(21-abs(x-kx))/6+(ky-y)/22))
            col=im.getpixel((x,y));im.putpixel((x,y),(*col[:3],round(col[3]*wt)))
    slot(thigh,thigh,p["order"],(l,t,l+im.width,t+im.height),[("default",im,src)])
# Existing wrench in an opaque archive illustration, contour traced in source pixels.
tool=ROOT/"ArtSource/Archive/Characters/SN_Concept_CharacterEquipment_01.png"
outline=[(1093,856),(1099,853),(1100,870),(1117,870),(1121,852),(1129,858),(1136,872),(1135,883),(1125,892),(1118,899),(1110,962),(1108,977),(1103,984),(1093,986),(1085,981),(1082,974),(1085,957),(1095,899),(1093,890),(1087,883),(1087,870)]
im=Image.open(tool).convert("RGBA");mask=Image.new("L",im.size);ImageDraw.Draw(mask).polygon(outline,fill=255);im.putalpha(mask);im=im.crop(im.getbbox())
box=(-15,-64,42,49)
wrench=registered(box,im,(-5,-59),(37,106))
slot("Wrench","Hand_Near",46,box,[("default",wrench,tool)],"tool")
# Same named anchor is authored in rig space for both the tool and the fingers.
slots[-1]["gripPx"]=[7,23]
next(s for s in slots if s["name"]=="Hand_Near")["gripPx"]=[7,23]
for p in previous:
    if p["name"] not in {s["name"] for s in slots}:
        path=old(p["name"]); im=Image.open(path)
        slots.append(dict(name=p["name"],joint=p["joint"],order=p["order"],shared=True,
            offsetX=p["offsetX"],offsetY=p["offsetY"],source=path.relative_to(ROOT).as_posix(),
            sha256=digest(path.read_bytes()),size=im.size))
for s in slots:
    if s.get("shared"):
        w,h=s["size"];l=s["offsetX"]-w/2;t=-s["offsetY"]-h/2
        s["box"]=[l,t,l+w,t+h];s["side"]=s["joint"].split("_")[-1] if "_" in s["joint"] else "Common"
        s["fallback"]="combined reference" if s["name"]=="Head" else "default"
    s["anatomicalAnchorInSpritePx"]=[-s["box"][0],-s["box"][1]]
    s["viewScale"]=[1,1]
    if s["name"].startswith(("Foot_","Boot_")):
        s["supportSoleYFromAnklePx"]=72 if s["side"]=="Near" else 73
    if s["name"]=="Wrench":s["jawPx"]=[17,-51]
layout=dict(canvas=[543,724],ppu=360,pivot="center",bones=rig["bones"],slots=slots)
manifest=TOOLS/"layout.json"
data=(json.dumps(layout,indent=2)+"\n").encode()
# Preflight every output. A locally edited derivative is never silently replaced.
existing=json.loads(manifest.read_bytes()) if manifest.exists() else {"slots":[]}
owned={v["path"]:v["sha256"] for s in existing["slots"] for v in s.get("variants",[])}
for path,content in files.items():
    if path.exists() and path.read_bytes()!=content and digest(path.read_bytes())!=owned.get(path.relative_to(ROOT).as_posix()):
        raise RuntimeError(f"Unrecognised output: {path}")
OUT.mkdir(parents=True,exist_ok=True)
for path,content in {**files,manifest:data}.items():
    if not path.exists() or path.read_bytes()!=content:path.write_bytes(content)
print(f"{len(files)} derivatives; {len(slots)} registered slots; {len(rig['bones'])} joints")
