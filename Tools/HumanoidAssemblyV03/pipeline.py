"""Rebuild the hero, run Unity assertions, then publish verified camera evidence."""
import argparse
import subprocess
import time
from datetime import datetime, timezone

from cargo_review import make_videos
from ensemble_art import prepare as prepare_ensemble
from ensemble_review import export as export_ensemble
from prepare import ROOT, prepare
from review import draw_review
from verify import verify


def run(unity_cli="unity"):
    stamp = datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%S%fZ")
    output = ROOT / "Library" / "HumanoidV03Runs" / stamp
    output.mkdir(parents=True)
    frames = ROOT / "Library/HumanoidV03Frames"
    movie = ROOT / "Library/HumanoidV03Movie"
    start = time.time()
    prepare()
    prepare_ensemble()

    def unity(*args):
        subprocess.run([unity_cli, *map(str, args)], check=True, cwd=ROOT)

    for label, method in (("bake", "HumanoidBakerV03.Build"),
                          ("rebake", "HumanoidBakerV03.Build"),
                          ("ensemble", "EnsembleBaker.Build"),
                          ("capture", "HumanoidCaptureV03.Run")):
        unity("run", ".", "--timeout", "480", "--log-file", output / (label + ".log"),
              "--no-tail", "--", "-executeMethod", "ScrapNation.EditorArt." + method)
    for mode in ("EditMode", "PlayMode"):
        options = ["--", "-snV03Record"] if mode == "PlayMode" else []
        unity("test", ".", "--mode", mode, "--filter", "ScrapNation.Tests",
              "--timeout", "500", "--output", output / (mode + ".xml"), *options)
    cargo = ROOT / "Library/HumanoidCargoFrames"
    for directory in (frames, movie, cargo, ROOT / "Library/EnsembleFrames"):
        for path in directory.rglob("*.png"):
            if path.stat().st_mtime < start - 1:
                raise RuntimeError(f"Previous capture found in current evidence: {path}")
    legacy = output / "IdleWalkWork"
    verify(frames, output / "EditMode.xml", output / "PlayMode.xml", movie, ROOT, legacy)
    draw_review(frames, movie, legacy)
    make_videos(cargo, output / "Cargo")
    export_ensemble(ROOT / "Library/EnsembleFrames", output / "Ensemble")
    print(f"Unity logs and XML: {output.relative_to(ROOT)}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--unity", default="unity", help="Path to the Unity CLI")
    run(parser.parse_args().unity)
