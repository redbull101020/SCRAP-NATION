"""Package the Unity camera renders at their native resolution."""
import csv
import shutil
import subprocess
from pathlib import Path

from PIL import Image, ImageDraw


def export(frames, output):
    output.mkdir(parents=True, exist_ok=True)
    with (frames / "playback.csv").open(encoding="utf-8-sig") as stream:
        rows = list(csv.DictReader(stream))
    assert [int(row["frame"]) for row in rows] == list(range(216))
    assert sorted(p.name for p in (frames / "movie").glob("*.png")) == [f"{i:03}.png" for i in range(216)]
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", "24",
                    "-i", str(frames / "movie/%03d.png"), "-frames:v", "216",
                    "-c:v", "libx264", "-crf", "17", "-pix_fmt", "yuv420p",
                    "-movflags", "+faststart", str(output / "ensemble.mp4")], check=True)
    comparison = Image.new("RGB", (1280, 3*314), "#222222")
    labels = ImageDraw.Draw(comparison)
    for row, frame in enumerate((27, 114, 145)):
        for col, mode in enumerate(("original", "movie")):
            filename = frames / mode / f"{frame:03}.png"
            with Image.open(filename) as im:
                comparison.paste(im, (col*640, row*314+26))
            labels.text((col*640+8, row*314+6),
                        f"{'Original' if col == 0 else 'Environment tint'}  |  {frame}/24 s  |  {rows[frame]['carrierState']} {rows[frame]['carrierPhase']}",
                        fill="white")
    comparison.save(output / "comparison.jpg", quality=95)
    # Crops around the carrier, without resampling. Phase and framing stay fixed across backgrounds.
    sheet = Image.new("RGB", (3*315, 2*(100+145+225)), "#222222")
    labels = ImageDraw.Draw(sheet)
    y = 0
    for frame in (27, 145):
        for height, pixels, cell in ((192,64,100), (288,96,145), (480,160,225)):
            for col, bg in enumerate(("light","dark","world")):
                with Image.open(frames / (bg+str(height)) / f"{frame:03}.png") as im:
                    scale = height / 5.79
                    center = round(im.width / 2 + float(rows[frame]["carrierX"])*scale)
                    bottom = round(height/2 + 1.20*scale)
                    crop = im.crop((center-150, bottom-cell+21, center+150, bottom))
                    sheet.paste(crop, (315*col, y+20))
                labels.text((315*col+6,y+4), f"{pixels} px | {bg} | frame {frame}",fill="white")
            y += cell
    sheet.save(output / "sizes.png")
    shutil.copyfile(frames / "playback.csv", output / "playback.csv")


if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("frames", type=Path)
    parser.add_argument("out", type=Path)
    args = parser.parse_args()
    export(args.frames, args.out)
