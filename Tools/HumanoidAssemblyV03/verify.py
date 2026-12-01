"""Verify provenance, registration, camera output, contacts and Unity test evidence."""
import argparse
import csv
import json
import math
import xml.etree.ElementTree as ET
from PIL import Image, ImageChops, ImageStat
from verify_rig import verify_rig, PREFAB
from prepare import ART, HERE, REGISTERED, REPORT, ROOT, digest

def verify(frames,edit,play,movie,project,report=REPORT):
    rig = verify_rig(project / PREFAB)
    receipt=(project/"Tools/HumanoidAssemblyV03/baked.sha256").read_text().splitlines()
    assert len(receipt)==8, "Expected prefab, scene, controller and five clips"
    for line in receipt:
        fingerprint,path=line.split(" ",1)
        assert digest((project/path).read_text(encoding="utf-8-sig").encode("utf-8"))==fingerprint,path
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
    cargo=layout["cargo"]
    with Image.open(REGISTERED/(cargo["file"]+".png")) as lamp:
        alpha=lamp.getchannel("A")
        assert list(lamp.size)==cargo["size"] and alpha.getpixel(tuple(cargo["grip"]))>127, "Handle marker outside lantern"
        assert alpha.point(lambda v:255 if v>127 else 0).getbbox()[3]==cargo["soleY"], "Lantern ground registration"
    order={s["name"]:s["order"] for s in layout["slots"]}
    assert cargo["order"] not in order.values() and order["SleeveNear"] < cargo["order"] < order["HandNear"]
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
    expected.alpha_composite(resized,(round(observed.width/2-layout["ground"][0]*factor),
                                      round(observed.height/2+.97*px-layout["ground"][1]*factor)))
    area=expected.getchannel("A").point(lambda v:255 if v>180 else 0)
    rgb_error=ImageStat.Stat(ImageChops.difference(expected.convert("RGB"),observed.convert("RGB")),area).mean
    assert max(rgb_error)<35,("Unexpected camera texture or registration",rgb_error)
    with (frames/"contacts.csv").open() as stream:
        rows=list(csv.DictReader(stream))
    checks={}
    for left in ("True","False"):
        for kit in ("Shop","Yard"):
            group=[r for r in rows if r["kit"]==kit and r["left"]==left]
            for side in ("near","far"):
                planted=[r for r in group if r["action"]=="Walk" and
                         (float(r["phase"])%1<.5)==(side=="near") and float(r["phase"])<1]
                xs=[360*float(r[side+"X"]) for r in planted]
                ys=[360*float(r[side+"Y"]) for r in planted]
                drift=max(max(xs)-min(xs),max(ys)-min(ys))
                assert drift<1 and max(map(abs,ys))<4,("Sole contact",kit,side,left,drift,ys)
                checks[f"sole_{kit}_{side}_left{left}"]=round(drift,4)
                checks[f"ground_{kit}_{side}_left{left}"]=round(max(map(abs,ys)),4)
            work=[r for r in group if r["action"]=="Work"]
            for field,tolerance in (("gripPx",1),("axisDeg",2),("targetPx",1)):
                sel=work if field!="targetPx" else [r for r in work if .30<=float(r["phase"])<=.63]
                error=max(float(r[field]) for r in sel)
                assert error<tolerance,(field,kit,left,error)
                checks[f"{field}_{kit}_left{left}"]=round(error,6)
    for action,count in (("Idle",48+6+2),("Walk",24+12+2),("Work",36+6+2)):
        for kit in ("Shop","Yard"):
            for direction in ("L","R"):
                directory=frames/f"{action}_{kit}_{direction}"
                assert {p.name for p in directory.glob("*.png")}=={f"{i:03}.png" for i in range(count)},directory
    video_files=list(movie.glob("*.png"))
    assert {p.name for p in video_files}=={f"{i:03}.png" for i in range(216)},movie
    results={}
    for mode,path in (("EditMode",edit),("PlayMode",play)):
        run=ET.parse(path).getroot()
        cases={case.attrib["name"]:case.attrib["result"] for case in run.iter("test-case")}
        assert run.attrib["result"]=="Passed" and cases and set(cases.values())=={"Passed"},cases
        expected = ({"AllBindingsResolveAndClipsOwnOnlyPose", "MissingMandatoryGripHidesWholeActorAndRecovers",
                     "TwoConsecutivePlaySessions"} if mode=="EditMode" else
                    {"DiscreteCutDuringBlendAndRedress", "SceneSwitchesAndRecordsWhenRequested",
                     "EquipMirrorResumeAndIndependentInstances", "SeekInterruptionAndPausedOutfit",
                     "CargoContactAndPlantedSoles","PickupFlowsIntoCarryAndRecordsWhenRequested",
                     "ThreeActorsCrossWithOneLantern","LocalControlsAndReplay","IsolatedExcursionFailsPickupWindow",
                     "SceneTravelMatchesCarryPhaseAtHandoffAndTrackBoundary","CargoSilhouetteAtContactAndPassingPoses"})
        assert expected <= cases.keys(),(mode,expected-cases.keys())
        results[mode]=cases
    evidence=dict(cameraFrames=len(list(frames.rglob("*.png"))),videoFrames=len(video_files),legacyRig=rig,
                  neutralMeanRgbError=[round(e,2) for e in rgb_error],contacts=checks,tests=results)
    report.mkdir(parents=True,exist_ok=True)
    (report/"contacts.csv").write_bytes((frames/"contacts.csv").read_bytes())
    (report/"checks.json").write_text(json.dumps(evidence,indent=2)+"\n",encoding="utf-8")
    print(json.dumps(evidence,indent=2))

if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--frames",type=type(ROOT),default=ROOT/"Library/HumanoidV03Frames")
    parser.add_argument("--edit",type=type(ROOT),required=True)
    parser.add_argument("--play",type=type(ROOT),required=True)
    parser.add_argument("--movie",type=type(ROOT),default=ROOT/"Library/HumanoidV03Movie")
    parser.add_argument("--project",type=type(ROOT),default=ROOT)
    args=parser.parse_args()
    verify(args.frames,args.edit,args.play,args.movie,args.project)
