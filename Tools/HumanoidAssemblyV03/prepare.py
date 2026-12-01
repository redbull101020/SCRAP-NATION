"""Register V01 artwork and selected V03 candidates. Run from any directory."""
from pathlib import Path
from hashlib import sha256
from io import BytesIO
import json
import math
from PIL import Image, ImageDraw, ImageChops

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
ART = ROOT / "Assets/_ScrapNation/Art/HumanoidAssemblyV03"
SRC = ROOT / "ArtSource"
GEN = SRC / "Characters/Humanoid/Generated"
REGISTERED = GEN / "V03/Registered"
REPORT = ROOT / "Docs/Development/Benchmarks/HumanoidAssemblyV03Revision"
SOURCES = {
    "core": GEN / "SN_Humanoid_Core_V01.png", "arms": GEN / "SN_Humanoid_Arms_V01.png",
    "legs": GEN / "SN_Humanoid_Legs_V01.png",
    "hero": SRC / "References/Approved/Characters/SN_Hero_Base_V01.png",
    "anatomy": SRC / "References/Approved/Characters/SN_Humanoid_Anatomy_V01.png",
    "world": SRC / "References/Approved/World/SN_Concept_Scene_01.png",
    "head": GEN / "V03/Head.png",
    "gloves": SRC / "Archive/Characters/SN_Concept_ArmsCatalog_02.png",
    "tools": SRC / "Archive/Characters/SN_Concept_CharacterEquipment_01.png",
}
# Frozen compatibility geometry from 43b7a44, Tools/HumanoidAssemblyV01/layout.json.
RIG=json.loads((HERE/"rig-v01.json").read_text())
BONES={j["name"]: (j["parent"],j["x"],j["y"]) for j in RIG["bones"]}
def joint(slot):
    for side in ("Near","Far"):
        if slot.endswith(side):
            return slot[:-len(side)]+"_"+side
    return slot

def trim(image):
    box = image.getchannel("A").point(lambda a:255 if a>8 else 0).getbbox()
    if box is None:
        raise ValueError("Empty source region")
    l,t,r,b=box
    return image.crop((max(0,l-1),max(0,t-1),min(image.width,r+1),min(image.height,b+1)))

def encode(image):
    stream = BytesIO()
    image.save(stream, format="PNG")
    return stream.getvalue()

def digest(data):
    return sha256(data).hexdigest()

def blend_ankle_outline(image, top, bottom):
    # Two overlapping source cuts have different widths at their join. Interpolate
    # their silhouettes across the join while retaining the painted edge and skin.
    alpha = image.getchannel("A").point(lambda a: 255 if a > 127 else 0)
    def bounds(y):
        left, _, right, _ = alpha.crop((0,y,image.width,y+1)).getbbox()
        return left, right
    start, end = bounds(top), bounds(bottom)
    for y in range(top+1,bottom):
        t = (y-top)/(bottom-top)
        left, right = bounds(y)
        x0, x1 = (round(a+(b-a)*t) for a,b in zip(start,end))
        row = image.crop((left-2,y,right+2,y+1))
        row = row.resize((x1-x0+4,1),Image.Resampling.LANCZOS)
        image.paste((0,0,0,0),(0,y,image.width,y+1))
        image.paste(row,(x0-2,y))

def serialize(value):
    return (json.dumps(value, indent=2, ensure_ascii=False) + "\n").encode()

def prepare():
    images = {k: Image.open(p).convert("RGBA") for k,p in SOURCES.items()}
    # Remove only the weak residual matte of the experimental sheets.
    for key in ("core","arms","legs"):
        a = images[key].getchannel("A")
        images[key].putalpha(a.point(lambda v: min(255, max(0, (v-8)*255/244))))
    entries = []
    def part(slot,bone,order,variant,source,region,rect,polygon=None,correction="register"):
        im = images[source]
        if polygon:
            mask = Image.new("L",im.size)
            ImageDraw.Draw(mask).polygon(polygon,fill=255)
            im = im.copy()
            im.putalpha(ImageChops.multiply(im.getchannel("A"),mask))
        cut = trim(im.crop(region))
        x,y,w,h = rect
        spr = cut.resize((w,h),Image.Resampling.LANCZOS)
        if slot.startswith(("Shin","Thigh")):
            side="Near" if slot.endswith("Near") else "Far"
            _,kx,ky=BONES["Shin_"+side]
            _,hx,hy=BONES[("Foot" if slot.startswith("Shin") else "Thigh")+"_"+side]
            dx,dy=hx-kx,hy-ky
            length=math.hypot(dx,dy)
            radius=24 if side=="Near" else 25
            cap=Image.new("L",(w,h))
            alpha=[]
            for iy in range(h):
                for ix in range(w):
                    rx,ry=x+ix+.5-kx,y+iy+.5-ky
                    along=(rx*dx+ry*dy)/length
                    lateral=(rx*dy-ry*dx)/length
                    distance=math.hypot(lateral,min(0,along))
                    coverage=radius+max(0,along)*.65-distance+.5
                    alpha.append(round(255*min(1,max(0,coverage))))
            cap.putdata(alpha)
            spr.putalpha(ImageChops.multiply(spr.getchannel("A"),cap))
            correction="round knee cap about registered joint"
        if slot.startswith("Foot") and variant=="bare":
            # Blend skin into the overlapping shin, keeping the sole edge intact.
            blend=Image.new("L",(1,h))
            blend.putdata([min(255,round(255*i/11)) for i in range(h)])
            spr.putalpha(ImageChops.multiply(spr.getchannel("A"),blend.resize(spr.size)))
        canvas = Image.new("RGBA",(543,724))
        canvas.alpha_composite(spr,(x,y))
        entries.append((dict(slot=slot,bone=joint(bone),order=order,variant=variant,source=source,
                             region=region,mask=polygon,rect=rect,scale=[w/cut.width,h/cut.height],
                             correction=correction),canvas))
    def poly(slot,bone,order,points,rect,source="hero",variant="base"):
        xs,ys = zip(*points)
        part(slot,bone,order,variant,source,(min(xs),min(ys),max(xs)+1,max(ys)+1),rect,points)
    part("Face","Head",33,"base","head",(0,0,630,578),(231,40,101,128))
    part("Face","Head",33,"blink","head",(630,0,1263,578),(231,40,101,128))
    part("Hair","Head",34,"base","head",(0,590,690,1246),(195,8,151,139))
    poly("HairBack","Head",30,[(175,815),(266,773),(348,776),(381,821),(358,940),(309,1049),(237,1069),(194,1018),(164,935)],(217,63,56,66),"head")
    part("Goggles","Head",35,"base","head",(690,590,1263,1246),(219,35,127,79))
    part("Goggles","Head",35,"bald","head",(690,590,1263,1246),(229,40,108,70))
    poly("Portrait","Head",36,[(367,0),(750,0),(728,281),(667,292),(603,305),(565,299),(528,282),(490,263),(382,263)],(196,8,160,139))
    part("Scarf","Neck",32,"base","core",(1198,280,1360,447),(211,137,125,88))
    poly("NeckSkin","Neck",15,[(505,267),(568,273),(582,306),(609,334),(605,359),(546,364),(462,327),(497,307)],(235,133,72,50),"anatomy")
    poly("Shirt","Spine",17,[(478,319),(509,321),(576,342),(599,336),(629,329),(648,347),(663,402),(652,464),(633,496),(642,620),(650,660),(466,669),(457,634),(474,527),(453,476),(454,404),(434,359)],(211,158,121,177),"anatomy")
    # Sleeveless panel cut inside the sleeve seam. Base shirt fills its armhole.
    poly("Jacket","Spine",18,[(547,445),(687,446),(700,730),(484,740),(513,632),(548,586),(554,533),(531,491)],(212,160,130,176),"core")
    poly("Belt","Pelvis",16,[(392,661),(442,650),(489,651),(593,641),(669,635),(696,650),(699,772),(674,807),(540,823),(488,812),(466,788),(398,805)],(195,320,155,92))
    # Rounded overlapping trouser segments cut from the approved neutral figure.
    poly("ThighNear","ThighNear",12,[(423,744),(551,744),(563,819),(525,956),(505,994),(470,1010),(414,1014),(380,999),(367,978),(369,944)],(186,347,104,130))
    poly("ShinNear","ShinNear",13,[(377,961),(411,949),(451,946),(493,953),(514,969),(484,1051),(490,1098),(477,1187),(347,1194),(331,1155),(349,1084)],(177,443,88,146))
    poly("ThighFar","ThighFar",3,[(552,760),(687,752),(718,866),(721,932),(704,982),(680,1005),(616,1007),(566,984),(554,935)],(263,346,87,134))
    poly("ShinFar","ShinFar",4,[(569,950),(599,940),(661,940),(705,951),(722,972),(690,1089),(709,1119),(695,1181),(563,1184),(550,1161),(568,1099)],(270,445,80,141))
    for near in (False,True):
        side = "Near" if near else "Far"
        arm,fore,hand = ("UpperArm"+side,"Forearm"+side,"Hand"+side)
        foot = "Foot"+side
        lo = 0 if near else 510
        part(arm,arm,23 if near else 6,"base","arms",(80,lo,460,lo+498),
             (178,175,54,114) if near else (310,179,49,105))
        # Near forearm in the reference slopes left. Use the approved anatomy cut.
        if near:
            poly(fore,fore,24,[(354,538),(416,535),(423,565),(377,716),(361,739),(305,738),(306,701)],(151,262,60,105),"anatomy")
        else:
            part(fore,fore,7,"base","arms",(584,lo,910,lo+480),(327,258,56,102))
        sleeve = "Sleeve"+side
        if near:
            poly(sleeve,arm,25,[(353,439),(391,387),(409,364),(450,359),(473,400),(469,467),(430,551),(410,581),(343,592),(318,563),(322,524)],(159,175,80,122))
        else:
            poly(sleeve,arm,8,[(670,407),(703,411),(720,449),(727,504),(745,552),(734,580),(695,605),(676,581),(681,546),(656,502)],(308,175,52,121))
        if near:
            poly(hand,hand,28,[(303,677),(340,662),(383,675),(386,699),(400,806),(401,872),(290,875),(281,813),(290,721)],(143,336,57,81))
            glove=[(1362,672),(1368,655),(1383,636),(1396,633),(1414,641),(1423,650),(1429,670),(1427,685),(1418,693),(1406,700),(1386,701),(1371,692)]
        else:
            poly(hand,hand,9,[(714,685),(750,665),(783,675),(809,816),(793,876),(714,875),(710,806),(720,780)],(346,336,48,76))
            glove=[(1452,673),(1458,654),(1476,637),(1487,634),(1508,639),(1517,652),(1520,672),(1516,684),(1506,692),(1496,701),(1484,705),(1466,699)]
        poly(hand,hand,28 if near else 9,glove,(145,341,49,54) if near else (350,341,46,50),"gloves","grip")
        # Boot/skin share ankle and sole landmarks. More distant foot is narrower.
        for variant,box,rect in [
            ("boot",(1100,256 if near else 773,1460,lo+495),(166,637,80,66) if near else (286,636,70,67)),
            ("bare",(765,290 if near else 786,1064,lo+490),(169,642,77,61) if near else (285,639,73,64))]:
            part(foot,foot,11 if near else 2,variant,"legs",box,rect)
            x,y,w,h=rect
            # Toe flexes about the ball; heel and ankle stay registered.
            row,img=entries[-1]
            deformed=Image.new("RGBA",img.size)
            for col in range(x,x+w):
                t=max(0,(col-(x+w*.55))/(w*.45))
                dy=round(9*math.sin(t*1.3))
                deformed.paste(img.crop((col,y,col+1,y+h)),(col,y-dy))
            entries.append((dict(row,variant=variant+"Lift",correction="toe flex about ball; heel fixed"),deformed))
        part("Ankle"+side,"Shin"+side,10 if near else 1,"base","legs",(463,lo,659,lo+495),
             (174,567,44,98) if near else (289,562,40,101))
        part("BootShaft"+side,"Shin"+side,5 if near else 0,"base","legs",
             (1134,120,1350,310) if near else (1144,633,1336,806),
             (172,568,48,90) if near else (287,565,42,92))
        # The lower shaft follows the foot. When it followed the shin past the
        # ankle, its distant edge stuck out from the heel during swing.
        for shaft,prefix in (("BootShaft"+side,"boot"),("Ankle"+side,"bare")):
            recipe,full=next(e for e in entries if e[0]["slot"]==shaft)
            _,ax,ay=BONES[joint(foot)]
            line=Image.new("L",(1,724))
            line.putdata([min(255,max(0,round((ay+8-y)*255/6))) for y in range(724)])
            upper=ImageChops.multiply(full.getchannel("A"),line.resize(full.size))
            line.putdata([min(255,max(0,round((y-ay+13)*255/6))) for y in range(724)])
            lower=full.copy()
            lower.putalpha(ImageChops.multiply(full.getchannel("A"),line.resize(full.size)))
            full.putalpha(upper)
            recipe["correction"]="upper section follows shin to ankle"
            for foot_recipe,foot_image in entries:
                if foot_recipe["slot"]==foot and foot_recipe["variant"].startswith(prefix):
                    joined=Image.alpha_composite(lower,foot_image)
                    if prefix=="bare":
                        blend_ankle_outline(joined,632,667)
                        foot_recipe["outlineBlendRows"]=[632,667]
                    foot_image.paste(joined)
                    foot_recipe["lowerSection"]=dict(source=recipe["source"],region=recipe["region"],
                        rect=recipe["rect"],startY=ay-13,fadePx=6,attachment=joint(foot))
    part("Spanner","HandNear",27,"base","tools",(1080,848,1138,994),(156,290,38,120))
    slots=[]
    outputs={}
    for name in dict.fromkeys(e[0]["slot"] for e in entries):
        family=[e for e in entries if e[0]["slot"]==name]
        row=family[0][0]
        _,jx,jy=BONES[row["bone"]]
        boxes=[im.getbbox() for _,im in family]+[(jx,jy,jx+1,jy+1)]
        x=min(b[0] for b in boxes)-2
        y=min(b[1] for b in boxes)-2
        r=max(b[2] for b in boxes)+2
        b=max(b[3] for b in boxes)+2
        variants=[]
        for data,im in family:
            file=name+"_"+data["variant"]+".png"
            outputs[REGISTERED/file]=encode(im.crop((x,y,r,b)))
            # Landmarks use top-left sprite coordinates, independent of the bone.
            landmarks={}
            if name in ("FootNear","FootFar"):
                bounds=im.getchannel("A").point(lambda a:255 if a>127 else 0).getbbox()
                for key,fraction in (("heel",.22),("sole",.54),("toe",.88)):
                    cx=round(bounds[0]+fraction*(bounds[2]-bounds[0]))
                    column=im.getchannel("A").crop((cx,0,cx+1,724)).point(lambda a:255 if a>127 else 0).getbbox()
                    landmarks[key]=[cx-x,column[3]-y]
            if name=="Spanner" or (name=="HandNear" and data["variant"]=="grip"):
                landmarks["grip"]=[172-x,372-y]
                landmarks["axis"]=[175-x,353-y]
            if name=="Spanner":
                landmarks["jaw"]=[177-x,297-y]
            variants.append(dict(data,file=file,markers=landmarks))
        side="Near" if name.endswith("Near") else "Far" if name.endswith("Far") else "Center"
        equipment="boots" if name.startswith("BootShaft") else "jacket" if name.startswith(("Sleeve","Jacket")) else "undershirt" if name.startswith("UpperArm") else (
            "unshod" if name.startswith("Ankle") else "boots or bare" if name.startswith("Foot") else
            "selected tool in Work" if name=="Spanner" else "comparison only" if name=="Portrait" else
            "hair" if name.startswith("Hair") else name.lower() if name in ("Scarf","Goggles") else "both kits")
        slots.append(dict(name=name,bone=row["bone"],side=side,equipment=equipment,order=row["order"],
                          left=x,top=y,width=r-x,height=b-y,jointPx=[jx,jy],
                          pivotPx=[jx-x,b-jy],importPivot=[.5,.5],
                          viewOffsetPx=[x+(r-x)/2-jx,jy-y-(b-y)/2],
                          fallback=None,
                          variants=variants))
    layout=dict(canvas=[543,724],ppu=RIG["ppu"],ground=RIG["origin"],rigId=RIG["rigId"],rigVersion=RIG["version"],
                joints=[dict(name=k,parent=v[0],x=v[1],y=v[2]) for k,v in BONES.items()],
                slots=slots,
                sources={k:dict(path=str(p.relative_to(ROOT).as_posix()),sha256=digest(p.read_bytes())) for k,p in SOURCES.items()})
    outputs[REGISTERED/"ReferenceV01.png"]=encode(images["hero"].resize((543,724),Image.Resampling.LANCZOS))
    floor=Image.new("RGBA",(1800,9))
    ruler=ImageDraw.Draw(floor)
    ruler.line((0,0,1799,0),fill=(167,160,142,255),width=2)
    for x in range(0,1800,44):
        ruler.line((x,0,x,8),fill=(167,160,142,255),width=2)
    outputs[REGISTERED/"GroundScale.png"]=encode(floor)
    nut=Image.new("RGBA",(32,32))
    pen=ImageDraw.Draw(nut)
    # Flange sits behind the wrench. Only the central hex enters its jaws.
    pen.rounded_rectangle((1,7,30,24),radius=5,fill="#67594a",outline="#342b27",width=2)
    pen.line((4,9,27,9),fill="#a58d73",width=1)
    pen.regular_polygon((16,16,5),6,rotation=30,fill="#c29359",outline="#352a20",width=1)
    pen.ellipse((15,15,17,17),fill="#56483d")
    outputs[REGISTERED/"ReviewNut.png"]=encode(nut)
    region=[1323,836,1410,1003]
    lantern=images["tools"].crop(region)
    outline=[(17,13),(30,9),(50,9),(62,12),(68,19),(71,48),(68,54),(73,58),
             (83,64),(84,74),(81,79),(81,118),(77,128),(68,134),(70,149),
             (63,154),(46,157),(24,153),(19,149),(19,134),(12,128),(9,121),
             (8,79),(4,76),(5,65),(12,60),(20,54),(17,50)]
    mask=Image.new("L",lantern.size)
    pen=ImageDraw.Draw(mask)
    pen.polygon(outline,fill=255)
    pen.polygon([(31,26),(53,26),(55,38),(45,36),(39,37),(29,43)],fill=0)
    lantern.putalpha(ImageChops.multiply(lantern.getchannel("A"),mask))
    lantern=lantern.resize((102,196),Image.Resampling.LANCZOS)
    outputs[REGISTERED/"SalvagedLantern.png"]=encode(lantern)
    base=lantern.getchannel("A").point(lambda a:255 if a>127 else 0).getbbox()[3]
    layout["cargo"]=dict(file="SalvagedLantern",source="tools",region=region,outline=outline,
                         size=[102,196],grip=[50,21],soleY=base,order=26)
    # A single texture also avoids per-renderer texture aliasing observed in URP 2D.
    pieces=[(path.stem,Image.open(BytesIO(data))) for path,data in outputs.items()]
    atlas=Image.new("RGBA",(2048,2048))
    x=y=4
    row_height=0
    slices=[]
    for name,piece in sorted(pieces,key=lambda pair:(-pair[1].height,pair[0])):
        if x+piece.width+4>atlas.width:
            x,y=4,y+row_height+8
            row_height=0
        if y+piece.height+4>atlas.height:
            raise ValueError("Atlas overflow")
        atlas.paste(piece,(x,y))
        slices.append(dict(name=name,x=x,y=y,w=piece.width,h=piece.height))
        x+=piece.width+8
        row_height=max(row_height,piece.height)
    bottom=y+row_height+4
    atlas=atlas.crop((0,0,atlas.width,bottom))
    for item in slices:
        item["y"]=bottom-item["y"]-item["h"]
    layout["slices"]=slices
    outputs[ART/"AssemblyAtlas.png"]=encode(atlas)
    outputs[HERE/"layout.json"]=serialize(layout)
    # Validate all destinations before writing. Only replace previously generated bytes.
    receipt=HERE/"outputs.json"
    old=json.loads(receipt.read_text()) if receipt.exists() else {}
    for path,data in outputs.items():
        key=path.relative_to(ROOT).as_posix()
        if path.exists() and digest(path.read_bytes()) not in (digest(data),old.get(key)):
            raise RuntimeError("Unrecognized or hand-edited output: "+key)
    for path,data in outputs.items():
        path.parent.mkdir(parents=True,exist_ok=True)
        if not path.exists() or path.read_bytes()!=data:
            temp=path.with_suffix(path.suffix+".tmp")
            temp.write_bytes(data)
            temp.replace(path)
    receipt.write_bytes(serialize({p.relative_to(ROOT).as_posix():digest(d) for p,d in outputs.items()}))
    return layout

if __name__=="__main__":
    prepare()
