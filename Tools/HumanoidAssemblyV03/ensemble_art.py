"""Cut the diagnostic plate and its registered foreground from the approved source."""
from pathlib import Path
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "ArtSource/References/Approved/World/SN_Concept_Scene_01.png"
OUT = ROOT / "Assets/_ScrapNation/Art/HumanoidAssemblyV03"
PLATE = (450, 345, 1650, 935)
BIN = (1083, 601, 1235, 719)
# Silhouette on the source crop beginning at (1030, 520), in source pixels.
RIM = [(54,117),(63,111),(73,105),(81,101),(88,100),(96,86),(104,84),
       (119,90),(132,81),(143,90),(158,96),(170,95),(183,104),(194,109),
       (196,116),(203,117),(202,129),(198,131),(193,194),(184,197),(183,190),
       (101,190),(99,197),(91,197),(87,130),(55,128)]


def prepare():
    with Image.open(SOURCE) as source:
        assert source.size == (1672, 941)
        source.crop(PLATE).convert("RGB").save(OUT / "EnsemblePlate.png")
        bin_image = source.crop(BIN).convert("RGBA")
    for name, width in (("PileAssembly", 210), ("IntakeAssembly", 288)):
        with Image.open(ROOT / "ArtSource/QA/Environment/EnsembleV03" / (name + ".png")) as original:
            module = original.crop(original.getbbox())
            height = round(module.height * width / module.width)
            module.resize((width, height), Image.Resampling.LANCZOS).save(OUT / (name + ".png"))
    mask = Image.new("L", bin_image.size)
    ImageDraw.Draw(mask).polygon([(1030+x-BIN[0], 520+y-BIN[1]) for x, y in RIM], fill=255)
    bin_image.putalpha(mask)
    bin_image.save(OUT / "EnsembleBin.png")


if __name__ == "__main__":
    prepare()
