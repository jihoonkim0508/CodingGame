# 한눈에 보기.png: the five close views of StageFourMapDrafts.RenderTreeSpot (and the current switch tree) labelled, 3 x 2.
#   python "Art~/ServerRoom/tree_spot_sheet.py" "시안/2026-12-03/4스테이지 트리 소품 대체"
import glob, os, sys
from PIL import Image, ImageDraw, ImageFont

folder = sys.argv[1]
shots = sorted(glob.glob(os.path.join(folder, "시안 * 가까이.png"))) + [os.path.join(folder, "현재 스위치 트리.png")]
assert len(shots) == 6, shots
w, h, bar = 960, 540, 64
sheet = Image.new("RGB", (w * 3, (h + bar) * 2), (24, 30, 38))
font = ImageFont.truetype("C:/Windows/Fonts/malgunbd.ttf", 34)
draw = ImageDraw.Draw(sheet)
for i, path in enumerate(shots):
    x, y = (i % 3) * w, (i // 3) * (h + bar)
    sheet.paste(Image.open(path).convert("RGB").resize((w, h), Image.LANCZOS), (x, y + bar))
    label = os.path.basename(path)[:-4].replace(" 가까이", "")
    draw.text((x + 20, y + 12), label, font=font, fill=(240, 244, 248))
sheet.save(os.path.join(folder, "한눈에 보기.png"))
