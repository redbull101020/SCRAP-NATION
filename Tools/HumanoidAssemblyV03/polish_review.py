"""Compare two capture roots made with the same V03 cameras; no per-pose resizing."""
import argparse
import subprocess
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont
from cargo_review import backdrop


def frame(root, action, index):
    folder = "HumanoidCargoFrames/PickUp" if action == "PickUp" else "HumanoidV03Frames/" + action
    return Image.open(root / folder / f"{index:03}.png").convert("RGBA")


def review(before, after, dest):
    dest.mkdir(parents=True, exist_ok=True)
    roots = (before, after)
    font = ImageFont.load_default(size=16)
    for name, actions in (("Walk", ("Walk",)), ("PickUp-Carry", ("PickUp", "Carry"))):
        movie = dest / (name + ".mp4")
        command = ["ffmpeg","-v","error","-y","-f","rawvideo","-pix_fmt","rgb24","-s","576x528",
                   "-r","24","-i","-","-c:v","libx264","-crf","17","-pix_fmt","yuv420p","-movflags","+faststart",str(movie)]
        with subprocess.Popen(command, stdin=subprocess.PIPE) as proc:
            for action in actions:
                count = {"Walk":72, "PickUp":60, "Carry":30}[action]
                for i in range(count):
                    panel = Image.new("RGB",(576,528),"#273033")
                    draw = ImageDraw.Draw(panel)
                    for row, root in enumerate(roots):
                        with Image.open(root/"HumanoidPolishWorld"/action/f"{i:03}.png") as im:
                            panel.paste(im,(0,row*264+24))
                        draw.text((12,row*264+2),f"{('Before','After')[row]}   /   {action}",font=font)
                    proc.stdin.write(panel.tobytes())
            proc.stdin.close()
            if proc.wait():
                raise RuntimeError("Failed encoding " + str(movie))

    plate = backdrop()
    poses = [("Walk_Shop_R",i) for i in (0,3,6,12)] + [("PickUp",i) for i in (14,27,38,60)]
    board = Image.new("RGB",(1120,860),"#263034")
    pen = ImageDraw.Draw(board)
    for row, root in enumerate(roots):
        caption = ("Before","After")[row]
        for col,(action,i) in enumerate(poses):
            actor = frame(root,action,i)
            cargo = action=="PickUp"
            # Match each capture lens to the neutral standing figure once.
            neutral = frame(before,"PickUp" if cargo else "Idle_Shop_R",0)
            _,top,_,bottom = neutral.getchannel("A").getbbox()
            area = (135,22,430,425) if cargo else (42,0,320,448)
            actor = actor.crop(area)
            x=66+col*131
            pen.text((x,row*430+5),f"{action.split('_')[0]} {i/24:.2f}s",font=font)
            for h,off in ((160,32),(96,220),(64,345)):
                scale=h/(bottom-top)
                size=tuple(round(v*scale) for v in actor.size)
                ground = 409-area[1] if cargo else 433-area[1]
                cell=plate.resize((768,round(448*ground/409))).crop((130,0,130+actor.width,actor.height))
                cell.paste(actor,mask=actor.getchannel("A"))
                board.paste(cell.resize(size,Image.Resampling.LANCZOS),(x,row*430+off))
                if col==0:
                    pen.text((3,row*430+off),caption+"\n"+str(h)+" px",font=font)
    board.save(dest/"poses.jpg",quality=95)

    sheet=Image.new("RGB",(960,536),"#495052")
    pen=ImageDraw.Draw(sheet)
    detail=[("Walk_Shop_R",7,(82,258,242,438)),("Walk_Yard_L",18,(83,258,243,438)),
            ("PickUp",27,(205,199,365,379)),("PickUp",32,(236,225,396,405))]
    for row,root in enumerate(roots):
        for col,(action,i,area) in enumerate(detail):
            tile=frame(root,action,i).crop(area)
            sheet.paste(tile,(col*190,35+row*265),tile)
            pen.text((col*190,8+row*265),("Boot / knee","Bare ankle","Sleeve / free hand","Grip")[col],font=font)
        head=Image.open(root/"HumanoidV03Frames"/("Head3.png" if row==0 else "Portrait.png")).convert("RGBA")
        head=head.crop((105,0,266,156))
        sheet.paste(head,(765,35+row*265),head)
        pen.text((765,8+row*265),("V03 layers","V01 portrait")[row],font=font)
    sheet.save(dest/"details.jpg",quality=95)

    # The real Animator recording includes its boundary frame. Keep every frame at 24 fps.
    transition = ["ffmpeg","-v","error","-y","-f","rawvideo","-pix_fmt","rgb24","-s","768x248",
                  "-r","24","-i","-","-c:v","libx264","-crf","17","-pix_fmt","yuv420p",
                  "-movflags","+faststart",str(dest/"transition.mp4")]
    plate=backdrop()
    with subprocess.Popen(transition, stdin=subprocess.PIPE) as proc:
        for action in ("PickUp","Carry"):
            recordings=[sorted((r/"HumanoidCargoFrames"/action).glob("*.png")) for r in roots]
            if len(recordings[0]) != len(recordings[1]) or not recordings[0]:
                raise ValueError("Incompatible Animator recordings")
            for pair in zip(*recordings):
                tile=Image.new("RGB",(768,248),"#263034")
                for col,path in enumerate(pair):
                    with Image.open(path) as actor:
                        stage=plate.copy()
                        stage.paste(actor,mask=actor.getchannel("A"))
                    tile.paste(stage.resize((384,224),Image.Resampling.LANCZOS),(384*col,24))
                    ImageDraw.Draw(tile).text((384*col+8,2),("Before","After")[col]+" / "+action,font=font)
                proc.stdin.write(tile.tobytes())
        proc.stdin.close()
        if proc.wait(): raise RuntimeError("Failed encoding Animator transition")

    sheet=Image.new("RGB",(870,590),"#263034")
    pen=ImageDraw.Draw(sheet)
    for col,(action,i) in enumerate((("Walk_Shop_R",6),("PickUp",27))):
        actor=frame(after,action,i)
        cargo=action=="PickUp"
        neutral=frame(before,"PickUp" if cargo else "Idle_Shop_R",0).getchannel("A").getbbox()
        actor=actor.crop((145,22,428,425) if cargo else (40,0,323,448))
        for row,height in enumerate((160,96,64)):
            factor=height/(neutral[3]-neutral[1])
            for bg,color in enumerate(("#eee9dc","#252c30",None)):
                ground = 409-22 if cargo else 433
                world = plate.resize((768,round(448*ground/409)))
                tile=Image.new("RGB",actor.size,color) if color else world.crop((75,0,75+actor.width,actor.height))
                tile.paste(actor,mask=actor.getchannel("A"))
                tile=tile.resize(tuple(round(v*factor) for v in tile.size),Image.Resampling.LANCZOS)
                x=col*435+bg*144; y=(28,249,444)[row]
                sheet.paste(tile,(x,y))
                pen.text((x+2,y-20),f"{action.split('_')[0]}  {height} px",font=font)
    sheet.save(dest/"backgrounds.jpg",quality=95)


if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    for key in ("before","after","dest"):
        parser.add_argument(key,type=Path)
    args=parser.parse_args()
    review(args.before,args.after,args.dest)
