"""Package actual Unity renders and Player telemetry; hash text with canonical LF."""
import argparse
import csv
import hashlib
import json
import shutil
import subprocess
import xml.etree.ElementTree as ET
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
BASE = "05fbadbe335468dfb6112c331594a527030f86e5"
BINARY = {".png", ".jpg", ".mp4", ".dll", ".exe"}


def digest(path, data):
    if path.suffix.lower() not in BINARY and b"\0" not in data:
        data = data.replace(b"\r\n", b"\n").replace(b"\r", b"\n")
    return hashlib.sha256(data).hexdigest()


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT)


def tests(xml):
    root = ET.parse(xml).getroot()
    assert root.attrib["result"] == "Passed"
    return {case.attrib["name"]: case.attrib["result"] for case in root.iter("test-case")}


def color_check(frames, out):
    images = [Image.open(frames / folder / "027.png").convert("RGB") for folder in ("original", "movie", "full")]
    board = Image.new("RGB", (images[0].width, (images[0].height + 22) * 3), "#222222")
    pen = ImageDraw.Draw(board)
    for i, im in enumerate(images):
        y = i * (im.height + 22)
        board.paste(im, (0, y+22))
        pen.text((8, y+4), f"Ground intensity {i/2:.1f}  |  Play Mode frame 27", fill="white")
    board.save(out / "intensity.png")
    def linear(im):
        c = np.asarray(im, dtype=np.float64) / 255
        return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
    a, middle, b = map(linear, images)
    selected = np.max(abs(a-b), axis=2) > .025
    assert selected.sum() > 1000
    errors = np.max(abs((a+b)*.5-middle), axis=2)[selected]
    p95 = float(np.percentile(errors, 95))
    assert p95 < .015, p95
    return {"changedPixels": int(selected.sum()), "linearRGB_p95_absolute_error": p95}


def main(revision, out, spike, baseline):
    out.mkdir(parents=True, exist_ok=True)
    work = ROOT / "Library"
    smoke = work / "P0Smoke"
    verified = git("rev-parse", revision).decode().strip()
    names = git("diff", "--name-only", BASE, verified, "--", "Assets", "Tools/P0Spike", "Packages", "ProjectSettings").decode().splitlines()
    files = {}
    for name in names:
        p = ROOT / name
        expected = digest(p, git("show", verified + ":" + name))
        if digest(p, p.read_bytes()) != expected:
            raise ValueError("Working source differs from tested revision: " + name)
        files[name] = expected
    color = color_check(work / "EnsembleFrames", out)
    if baseline:
        endpoints = {}
        for current, previous in (("original", "original"), ("full", "movie")):
            current_file = work / "EnsembleFrames" / current / "027.png"
            previous_file = baseline / previous / "027.png"
            with Image.open(current_file) as a, Image.open(previous_file) as b:
                endpoints[current] = {"identicalRGB": ImageChops.difference(a.convert("RGB"), b.convert("RGB")).getbbox() is None,
                                      "baselineSHA256": digest(previous_file, previous_file.read_bytes())}
        color["originalBench005Endpoints"] = endpoints
    shutil.copyfile(work / "EnsembleFrames/movie/215.png", out / "ensemble-stop.png")
    with (work / "EnsembleFrames/playback.csv").open() as f:
        end = list(csv.DictReader(f))[-2:]
    assert end[0]["carrierX"] == end[1]["carrierX"] and end[0]["carrierPhase"] == end[1]["carrierPhase"]
    assert abs(2*float(end[1]["carrierPhase"]) - round(2*float(end[1]["carrierPhase"]))) < .001
    for name in ("arrival.png", "complete.png", "restart.png", "ledger.csv"):
        shutil.copyfile(smoke / name, out / name)
    with (out / "ledger.csv").open() as f:
        rows = list(csv.DictReader(f))
    assert all(sum(int(r[k]) for k in ("pile","cargo1","cargo2","stock")) == 12 for r in rows)
    shared_carry = [abs(float(r["collector1WorldPx"]) - float(r["collector2WorldPx"])) for r in rows
                    if r["task1"] == r["task2"] == "Carry"]
    assert shared_carry and min(shared_carry) >= 180, "Loaded silhouettes overlap on the same route"
    assert int(rows[-1]["stock"]) == 12
    assert "RestartPile=12" in (smoke / "success.txt").read_text()
    frames = sorted((smoke / "movie").glob("*.png"))
    assert [p.name for p in frames] == [f"{i:04}.png" for i in range(312)]
    previews = set()
    for path in frames + [out / name for name in ("arrival.png", "complete.png", "restart.png")]:
        with Image.open(path) as image:
            sample = np.asarray(image.convert("L").resize((64,36)))
            if image.size != (960,540) or sample.std() < 8:
                raise ValueError("Empty or unexpected Player framebuffer: " + str(path))
            previews.add(sample.tobytes())
    if len(previews) < 100:
        raise ValueError("Insufficient motion in the Player recording")
    subprocess.run(["ffmpeg","-y","-loglevel","error","-framerate","24","-i",str(smoke/"movie/%04d.png"),
                    "-frames:v","312","-c:v","libx264","-crf","17","-pix_fmt","yuv420p","-movflags","+faststart",
                    str(out/"delivery.mp4")],check=True)
    if spike:
        shutil.copyfile(spike, out/"spike.csv")
    table = {p.name:digest(p,p.read_bytes()) for p in sorted(out.iterdir()) if p.is_file() and p.name != "qa.json"}
    qa = {"revision":verified, "base":BASE, "hashFormat":"SHA-256. Text, including CSV: CRLF/CR to LF, no other transformation. Images, video and executables: exact bytes.",
          "sourceSHA256":files, "evidenceSHA256":table, "color":color,"ensembleStop":end, "unity":(ROOT/"ProjectSettings/ProjectVersion.txt").read_text().strip(),
          "testCases":{m:tests(work/("P0"+m+".xml")) for m in ("Edit","Play")},
          "domainReload":False,"simulationHz":20,"initialPile":12,"capacity":1,"collectors":2,
          "player":"Windows x64 Development","playerSHA256":digest(Path("ScrapNation.exe"),(ROOT/"Builds/P0Windows/ScrapNation.exe").read_bytes()),
          "smoke":(smoke/"success.txt").read_text(),"video":{"frames":312,"fps":24,"source":"Development Player framebuffer after HUD, consecutive frames from start"},
          "finish":rows[-1],"firstEmpty":next(r for r in rows if r["pile"]=="0"),"firstDeposit":next(r for r in rows if int(r["stock"])>0)}
    qa["minConcurrentCarrySeparationAuthoredPx"] = min(shared_carry)
    player_dir = ROOT / "Builds/P0Windows/ScrapNation_Data/Managed"
    qa["playerAssembliesSHA256"] = {p.name: digest(p, p.read_bytes()) for p in sorted(player_dir.glob("ScrapNation*.dll"))}
    assert qa["playerAssembliesSHA256"], "Expected managed game assemblies"
    qa["firstOwnership"] = next(r for r in rows if int(r["cargo1"]) + int(r["cargo2"]) > 0)
    qa["qaToolSHA256"] = digest(Path(__file__), Path(__file__).read_bytes())
    qa["distinctFramePreviewsIncludingStills"] = len(previews)
    lock = json.loads((ROOT/"Packages/packages-lock.json").read_text())["dependencies"]
    qa["packageVersions"] = {name: lock[name]["version"] for name in (
        "com.unity.render-pipelines.universal", "com.unity.2d.animation", "com.unity.inputsystem", "com.unity.test-framework")}
    qa["settingsAtVerification"] = {}
    for name in git("ls-tree", "-r", "--name-only", verified, "ProjectSettings", "Packages", "Assets/Settings").decode().splitlines():
        p = ROOT / name
        committed = digest(p, git("show", verified + ":" + name))
        current = digest(p, p.read_bytes())
        if current != committed:
            qa["settingsAtVerification"][name] = {"committed": committed, "afterUnity": current}
    (out/"qa.json").write_text(json.dumps(qa,indent=2)+"\n",encoding="utf-8",newline="\n")


if __name__ == "__main__":
    arg = argparse.ArgumentParser(description=__doc__)
    arg.add_argument("revision")
    arg.add_argument("out",type=Path)
    arg.add_argument("--spike",type=Path)
    arg.add_argument("--baseline-frames",type=Path)
    args=arg.parse_args()
    main(args.revision,args.out,args.spike,args.baseline_frames)
