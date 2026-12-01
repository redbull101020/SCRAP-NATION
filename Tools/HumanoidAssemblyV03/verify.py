"""Verify provenance, registration, camera output, contacts and Unity test evidence."""
import argparse
import csv
import json
import math
import xml.etree.ElementTree as ET
from PIL import Image, ImageChops, ImageStat
from prepare import ART, HERE, REGISTERED, REPORT, ROOT, digest

def verify(frames,edit,play):
    layout=json.loads((HERE/"layout.json").read_text())
    for source in layout["sources"].values():
        assert digest((ROOT/source["path"]).read_bytes())==source["sha256"],source["path"]
    for path,expected in json.loads((HERE/"outputs.json").read_text()).items():
        assert digest((ROOT/path).read_bytes())==expected,path
    atlas=Image.open(ART/"AssemblyAtlas.png")
    for s in layout["slices"]:
        x,y,w,h=s["x"],atlas.height-s["y"]-s["h"],s["w"],s["h"]
        piece=Image.open(REGISTERED/(s["name"]+".png"))
        assert atlas.crop((x,y,x+w,y+h)).tobytes()==piece.tobytes(),s["name"]
    neutral=Image.new("RGBA",tuple(layout["canvas"]))
    for s in sorted(layout["slots"],key=lambda row:row["order"]):
        name=s["name"]
        for v in s["variants"]:
            piece=Image.open(REGISTERED/v["file"])
            assert piece.mode=="RGBA" and piece.size==(s["width"],s["height"]),v["file"]
        if name.startswith(("UpperArm","Ankle")) or name in ("Portrait","Spanner"):
            continue
        variant="boot" if name.startswith("Foot") else "base"
        image=Image.open(REGISTERED/next(v["file"] for v in s["variants"] if v["variant"]==variant))
        neutral.alpha_composite(image,(s["left"],s["top"]))
    observed=Image.open(frames/"Idle_Shop_R/000.png").convert("RGBA")
    # Actual capture camera is centred at world (0,.97), ortho half-height 1.05.
    px=observed.height/2.1
    factor=px/layout["ppu"]
    expected=Image.new("RGBA",observed.size)
    resized=neutral.resize(tuple(round(n*factor) for n in neutral.size),Image.Resampling.LANCZOS)
    expected.alpha_composite(resized,(round(observed.width/2-271*factor),
                                      round(observed.height/2+.97*px-705*factor)))
    area=expected.getchannel("A").point(lambda v:255 if v>180 else 0)
    rgb_error=ImageStat.Stat(ImageChops.difference(expected.convert("RGB"),observed.convert("RGB")),area).mean
    assert max(rgb_error)<35,("Unexpected camera texture or registration",rgb_error)
    with (frames/"contacts.csv").open() as stream:
        rows=list(csv.DictReader(stream))
    checks={}
    for left in ("True","False"):
        dist=lambda r:float(r["phase"])*176*(-1 if left=="True" else 1)
        for side in ("near","far"):
            sel=[r for r in rows if r["action"]=="Walk" and r["kit"]=="Shop" and r["left"]==left
                 and (float(r["phase"])<.5)==(side=="near")]
            xs=[360*float(r[side+"X"])+dist(r) for r in sel]
            ys=[360*float(r[side+"Y"]) for r in sel]
            residual=max(max(xs)-min(xs),max(ys)-min(ys))
            assert residual<1,("Plant drift",side,left,residual)
            checks["walk_"+side+"_left"+left]=round(residual,4)
        sel=[r for r in rows if r["action"]=="Work" and r["kit"]=="Shop" and r["left"]==left and .30<=float(r["phase"])<=.63]
        points=[(float(r["jawX"])*360,float(r["jawY"])*360) for r in sel]
        drift=max(math.dist(a,b) for a in points for b in points)
        assert drift<1,("Jaw drift",left,drift)
        checks["work_jaw_left"+left]=round(drift,4)
    results={}
    for mode,path in (("EditMode",edit),("PlayMode",play)):
        run=ET.parse(path).getroot()
        cases={case.attrib["name"]:case.attrib["result"] for case in run.iter("test-case")}
        assert run.attrib["result"]=="Passed" and cases and set(cases.values())=={"Passed"},cases
        results[mode]=cases
    evidence=dict(cameraFrames=len(list(frames.rglob("*.png"))),videoFrames=216,
                  neutralMeanRgbError=[round(e,2) for e in rgb_error],contactDriftCanvasPx=checks,tests=results)
    (REPORT/"checks.json").write_text(json.dumps(evidence,indent=2)+"\n",encoding="utf-8")
    print(json.dumps(evidence,indent=2))

if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--frames",type=type(ROOT),default=ROOT/"Library/HumanoidV03Frames")
    parser.add_argument("--edit",type=type(ROOT),required=True)
    parser.add_argument("--play",type=type(ROOT),required=True)
    args=parser.parse_args()
    verify(args.frames,args.edit,args.play)
