"""Draw the original silhouette placeholders for the first living-yard playtest (Pillow)."""
from pathlib import Path
from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parents[2] / "Assets/_ScrapNation/Art/PrototypeA"
OUT.mkdir(parents=True, exist_ok=True)
ink, rust, steel, light, brass = "#302b2b", "#985d43", "#6b827d", "#b8c6af", "#d5a653"


def canvas(w, h):
    image = Image.new("RGBA", (w, h))
    return image, ImageDraw.Draw(image)


def plate(d, coords, color):
    d.polygon(coords, fill=color)
    d.line(coords + [coords[0]], fill=ink, width=3, joint="curve")


def rivet(d, x, y):
    d.ellipse((x-2, y-2, x+2, y+2), fill=brass, outline=ink)


def save(im, name):
    im.save(OUT / (name + ".png"))


im, d = canvas(200, 145)
for x in (77, 161):
    d.ellipse((x-19, 102, x+19, 140), fill=ink, outline=brass, width=3)
    d.ellipse((x-12, 109, x+12, 133), fill=steel, outline=ink, width=2)
    for dx, dy in ((10,0),(0,10),(7,7),(7,-7)):
        d.line((x-dx,121-dy,x+dx,121+dy),fill=ink,width=2)
    rivet(d,x,121)
plate(d, [(4,6),(13,4),(66,79),(188,83),(176,111),(68,115)], rust)
plate(d, [(43,48),(194,42),(180,96),(69,101)], steel)
plate(d, [(46,52),(192,45),(189,55),(52,64)], brass)
plate(d, [(83,68),(156,62),(151,86),(89,90)], rust)
for x, y in ((60,69),(77,92),(180,56),(168,88),(95,72),(144,82)):
    rivet(d,x,y)
save(im,"Handcart")
im,d=canvas(132,62)
for shape,c in [([(0,55),(6,24),(32,13),(51,45)],rust), ([(33,55),(31,24),(72,17),(85,55)],steel),
                ([(62,55),(47,31),(66,4),(91,2),(109,36),(96,53)],brass),
                ([(82,54),(91,27),(119,12),(131,48),(125,58)],steel)]:
    plate(d,shape,c)
d.ellipse((60,14,82,34),fill=ink);save(im,"CartLoad")
im,d=canvas(48,235)
plate(d,[(4,225),(10,232),(37,43),(30,40)],rust)
plate(d,[(29,55),(18,69),(26,28),(44,3),(43,50),(36,44),(30,70)],light)
for y in (105,112,119,126):
    d.line((16,y,29,y+3),fill=brass,width=4)
save(im,"Harpoon")
for name,w,h,outline in [
    ("Shoulder",66,48,[(1,32),(7,15),(24,3),(43,6),(63,27),(58,42),(23,36),(7,45)]),
    ("Bracer",34,54,[(3,5),(26,2),(32,40),(23,51),(7,46)]),
    ("Breastplate",69,84,[(8,3),(31,9),(59,2),(67,24),(53,69),(31,82),(8,64),(1,26)]),
    ("Visor",63,38,[(2,23),(10,6),(37,2),(54,10),(61,28),(43,27),(30,35),(12,29)])]:
    im,d=canvas(w,h)
    plate(d,outline,steel if name!="Bracer" else rust)
    d.line([outline[1],outline[2],outline[3]],fill=light,width=3)
    d.line((w//5,h//2,w*4//5,h//2-4),fill=ink,width=3)
    rivet(d,w//4,h//2+4);rivet(d,w*3//4,h//2)
    save(im,name)
im,d=canvas(103,185)
plate(d,[(9,181),(16,181),(16,5),(9,3)],steel)
plate(d,[(17,9),(48,6),(99,20),(75,37),(98,53),(50,51),(17,58)],"#a64938")
d.line((24,22,44,32,25,44),fill=brass,width=4)
save(im,"CampFlag")
