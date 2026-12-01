"""Prepare an isolated Unity project. The game manifest stays independent of Entities."""
import argparse
import json
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent


def stage(target):
    target = target.resolve()
    if (target / "Assets/_ScrapNation").exists() or target == ROOT:
        raise ValueError("Choose a separate spike project")
    for name in ("Assets/Editor", "Packages", "ProjectSettings"):
        (target / name).mkdir(exist_ok=True, parents=True)
    for folder in ("Core", "Simulation"):
        for path in (ROOT / "Assets/_ScrapNation/Scripts" / folder).glob("*.cs"):
            shutil.copyfile(path, target / "Assets" / path.name)
    for name in ("YardSystems.cs", "SpikeRunner.cs", "SpikeBuild.cs"):
        output = target / ("Assets/Editor" if name == "SpikeBuild.cs" else "Assets")
        shutil.copyfile(HERE / name, output / name)
    shutil.copyfile(ROOT / "ProjectSettings/ProjectVersion.txt", target / "ProjectSettings/ProjectVersion.txt")
    manifest = {"dependencies": {"com.unity.entities": "1.4.3"}}
    (target / "Packages/manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("project", type=Path)
    stage(parser.parse_args().project)
