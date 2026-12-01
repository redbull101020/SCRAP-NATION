"""Encode the actual Play Mode camera frames for the two salvage actions."""
import argparse
import csv
import shutil
import subprocess
from pathlib import Path
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter, ImageFont, ImageSequence
from prepare import ROOT, SOURCES

DEST = ROOT / "Docs/Development/Benchmarks/HumanoidCargo"
FPS = 24
SIZE = (768, 448)
FLOOR = 409  # y=0 for the fixed orthographic camera at y=.96, half-height=1.16


def backdrop():
    with Image.open(SOURCES["world"]) as world:
        sky = world.crop((680, 0, 1448, FLOOR)).convert("RGB").filter(ImageFilter.GaussianBlur(2))
        sky = Image.blend(ImageEnhance.Color(sky).enhance(.65), Image.new("RGB", sky.size, "#53646a"), .32)
        floor = world.crop((530, 729, 1298, 729 + SIZE[1] - FLOOR)).convert("RGB")
    image = Image.new("RGB", SIZE)
    image.paste(sky)
    image.paste(ImageEnhance.Brightness(floor).enhance(.77), (0, FLOOR))
    return image


def make_videos(frames, destination=DEST):
    with (frames / "contacts.csv").open() as stream:
        checks = list(csv.DictReader(stream))
    if {(r["left"],r["kit"]) for r in checks} != {(f,k) for f in ("True","False") for k in ("Workshop","Yard")}:
        raise ValueError("Missing cargo contact checks")
    limits={"maxGripPx":1, "maxPlantDriftPx":1, "maxGroundMotionPx":.1, "joinPx":.3}
    for row in checks:
        for key,limit in limits.items():
            if not 0 <= float(row[key]) < limit:
                raise ValueError(f"{row['kit']} / left={row['left']} / {key}: {row[key]}")
    with (frames/"scene-travel.csv").open() as stream:
        travel=list(csv.DictReader(stream))
    if (len(travel)!=2 or {r["left"] for r in travel}!={"True","False"} or
        any(int(r["boundaryResets"])!=1 or not 0<=float(r["maxRootErrorPx"])<.05 or
            not 0<=float(r["handoffGripPx"])<1 for r in travel)):
        raise ValueError("Interactive scene travel check failed")
    destination.mkdir(parents=True, exist_ok=True)
    plate = backdrop()
    previews, stills, frame_ticks = [], [], []
    source_frame = 0
    for action, keyframes in (("PickUp", [0, 14, 27, 40, 58]), ("Carry", [0, 7, 15, 22, 29])):
        files = sorted((frames / action).glob("*.png"))
        valid_count = range(59,63) if action=="PickUp" else (90,)
        if len(files) not in valid_count or any(f.stem != f"{i:03}" for i,f in enumerate(files)):
            raise ValueError(f"Incomplete recording of {action}: {len(files)} frames")
        movie = destination / (action + ".mp4")
        temporary = movie.with_suffix(".tmp.mp4")
        command = ["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pixel_format", "rgb24",
                   "-video_size", "768x448", "-framerate", str(FPS), "-i", "-", "-c:v", "libx264",
                   "-crf", "17", "-pix_fmt", "yuv420p", "-movflags", "+faststart", str(temporary)]
        with subprocess.Popen(command, stdin=subprocess.PIPE) as encoder:
            for i, path in enumerate(files):
                with Image.open(path) as raw:
                    actor = raw.convert("RGBA")
                if actor.size != SIZE or not actor.getchannel("A").getbbox():
                    raise ValueError(f"Empty or invalid camera image: {path}")
                frame = plate.copy()
                frame.paste(actor, (0,0), actor)
                encoder.stdin.write(frame.tobytes())
                if source_frame%2==0:
                    frame_ticks.append(round(source_frame*100/FPS))
                    previews.append(frame.resize((480,280), Image.Resampling.LANCZOS))
                source_frame += 1
                if i in keyframes:
                    # Identical camera crop for every key in a row, retaining ground and scale.
                    stills.append(frame.crop((197,27,515,427)).resize((191,240), Image.Resampling.LANCZOS))
            encoder.stdin.close()
            if encoder.wait():
                raise RuntimeError(f"Encoding failed: {movie}")
        temporary.replace(movie)
    # A shared palette keeps the fixed background identical between GIF frames.
    sample=Image.new("RGB",(480,280*3))
    for row,index in enumerate((0,len(previews)//3,len(previews)-1)):
        sample.paste(previews[index],(0,row*280))
    palette=sample.quantize(colors=256)
    previews=[im.quantize(palette=palette,dither=Image.Dither.NONE) for im in previews]
    # GIF delays are whole centiseconds; round cumulative timestamps, including the last hold.
    frame_ticks.append(round(source_frame*100/FPS))
    durations=[(end-start)*10 for start,end in zip(frame_ticks,frame_ticks[1:])]
    previews[0].save(destination/"pickup-carry.gif",save_all=True,append_images=previews[1:],
                     duration=durations,loop=0,disposal=1)
    with Image.open(destination/"pickup-carry.gif") as preview:
        encoded_ms=sum(frame.info["duration"] for frame in ImageSequence.Iterator(preview))
    if abs(encoded_ms-source_frame*1000/FPS)>5:
        raise ValueError(f"Preview timing differs from the recording: {encoded_ms} ms")
    sheet=Image.new("RGB",(955,540),"#272e30")
    draw=ImageDraw.Draw(sheet)
    try:
        font=ImageFont.truetype("segoeui.ttf",17)
    except OSError:
        font=ImageFont.load_default(size=17)
    for r,title in enumerate(("PickUp   /   approach, contact, lift", "Carry   /   one complete step cycle")):
        y=r*270
        draw.text((10,y+3),title,font=font,fill="#e6e2cf")
        for c in range(5):
            sheet.paste(stills[r*5+c],(c*191,y+30))
    sheet.save(destination/"phases.jpg",quality=93)
    for name in ("contacts.csv","scene-travel.csv"):
        shutil.copyfile(frames/name,destination/name)


if __name__ == "__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--frames",type=Path,default=ROOT/"Library/HumanoidCargoFrames")
    make_videos(parser.parse_args().frames)
