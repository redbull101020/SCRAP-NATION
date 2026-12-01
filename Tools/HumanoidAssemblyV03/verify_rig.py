"""Compare frozen V01/V02 joint transforms and clip bindings with the shipped prefab."""
import json
import math
import re
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
HISTORICAL = "43b7a44e143d47ad9a7db26a0c427e6ca3b6d8e5"
EXPERIMENTS = "Assets/_ScrapNation/Experiments/"
PREFAB = Path(EXPERIMENTS + "HumanoidAssemblyV03/SN_Humanoid_V03.prefab")


def historical(path):
    return subprocess.check_output(["git", "show", f"{HISTORICAL}:{EXPERIMENTS}{path}"],
                                   cwd=ROOT, encoding="utf-8")


def transforms(yaml):
    names, nodes = {}, {}
    for kind, file_id, body in re.findall(r"^--- !u!(\d+) &(\d+)\n(.*?)(?=^--- |\Z)", yaml, re.M | re.S):
        if kind == "1":
            names[file_id] = re.search(r"^  m_Name: (.+)$", body, re.M)[1]
        if kind == "4":
            def reference(key):
                return re.search(r"^  " + key + r": \{fileID: (\d+)\}", body, re.M)[1]
            def vector(key):
                fields = re.search(r"^  " + key + r": \{(.+?)\}", body, re.M)[1]
                return tuple(float(entry.split(":")[1]) for entry in fields.split(","))
            nodes[file_id] = (reference("m_GameObject"), reference("m_Father"),
                              vector("m_LocalPosition") + vector("m_LocalRotation") + vector("m_LocalScale"))
    def path(node):
        obj, parent, _ = nodes[node]
        return (path(parent) + "/" + names[obj]).strip("/") if parent != "0" else ""
    return {path(node): data[-1] for node, data in nodes.items()}


def verify_rig(prefab):
    baseline = transforms(historical("HumanoidAssemblyV02/SN_Humanoid_V02.prefab"))
    current = transforms(prefab.read_text(encoding="utf-8"))
    fixture = json.loads(Path(__file__).with_name("rig-v01.json").read_text())
    names = {joint["name"] for joint in fixture["bones"]}
    bones = {p: coords for p, coords in baseline.items() if p.split("/")[-1] in names}
    assert len(bones) == 16, bones.keys()
    for path, coords in bones.items():
        assert path in current and all(math.isclose(a, b, abs_tol=1e-6)
                                       for a, b in zip(current[path], coords)), path
    counts = {}
    for action in ("Idle", "Walk", "Work"):
        clip = historical(f"HumanoidAssemblyV01/{action}.anim")
        paths = set(re.findall(r"^    path: (.+)$", clip, re.M))
        assert paths and paths <= current.keys(), paths - current.keys()
        counts[action] = len(paths)
    return {"revision": HISTORICAL, "restTransforms": len(bones), "legacyClipPaths": counts}


if __name__ == "__main__":
    print(json.dumps(verify_rig(ROOT / PREFAB), indent=2))
