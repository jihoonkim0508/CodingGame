# Puts eye_options.py's frames together:  python compose.py <frames dir>
# Into 시안/2026-11-30/이진트리 눈 시안/: "N 이름.png" per option (face close-up, 3-4 view, battle camera at 1x and 3x) and 눈 10안 비교.png.
import os, sys
from PIL import Image, ImageDraw, ImageFont

FRAMES = sys.argv[1]
OUT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FONT, BOLD = r"C:\Windows\Fonts\malgun.ttf", r"C:\Windows\Fonts\malgunbd.ttf"
INK, SUB, BG = (43, 36, 64), (96, 92, 110), (244, 243, 240)

OPTIONS = [  # key, name, one line, external asset
    ("0", "현재", "승인된 3차 모델의 눈 (비교용)", None),
    ("1", "반짝 왕눈", "더 크고 둥근 검은 눈에 큰 빛과 작은 빛 두 개. 가장 포켓몬다운 기본형", None),
    ("2", "옹이 구멍 눈", "몸통의 옹이처럼 솟은 껍질 테두리 속 어두운 구멍에 작은 밝은 눈동자", None),
    ("3", "졸린 반눈", "나무껍질 눈꺼풀이 위를 덮은 나른한 반눈. 느긋하고 무심한 인상", None),
    ("4", "웃는 초승달 눈", "붓으로 그은 듯한 ^^ 웃는 눈. 눈썹 없이 순한 인상", None),
    ("5", "도토리 모자 눈", "둥근 눈 위에 도토리 깍정이를 모자처럼 얹은 눈",
     "외부 에셋: Acorn (Poly by Google, Poly Pizza, CC-BY 3.0) - 깍정이만 떼어 우리 팔레트와 외곽선으로 다시 칠함"),
    ("6", "조약돌 눈", "나무껍질에 박힌 납작한 강돌 눈",
     "외부 에셋: Rock Path Round Small (Quaternius, Poly Pizza, CC0) - 돌 하나를 골라 모서리를 닳게 다듬고 다시 칠함"),
    ("7", "씨앗 눈", "윤기 나는 갈색 씨앗 모양 눈. 뾰족한 아래 끝이 살짝 안쪽",
     "외부 에셋: Squash seed (apelab, Poly Pizza, CC-BY 3.0) - 씨앗 하나를 매끈하게 다듬고 다시 칠함"),
    ("8", "호박 수액 눈", "빛나지 않는 호박색 수액 홍채에 큰 눈동자와 빛 두 개", None),
    ("9", "잎사귀 눈꺼풀 눈", "머리 새싹과 같은 잎이 눈꺼풀이 되어 비스듬히 덮은 다부진 눈", None),
    ("10", "속살 흰자 눈", "나무 속살 색 흰자에 큰 검은 눈동자. 살짝 가운데를 바라봄", None),
]
ZOOM = (145, 55, 405, 220)   # the tree inside the 540x300 battle crop


def font(path, size):
    return ImageFont.truetype(path, size)


def frame(key, name):
    return Image.open(os.path.join(FRAMES, key, name + ".png")).convert("RGB")


def sheet(key, name, line, asset):
    W, H = 2120, 1900
    im = Image.new("RGB", (W, H), BG); d = ImageDraw.Draw(im)
    d.text((40, 26), f"{key}  {name}", font=font(BOLD, 64), fill=INK)
    d.text((40, 116), line, font=font(FONT, 32), fill=INK)
    if asset:
        d.text((40, 162), asset, font=font(FONT, 26), fill=SUB)
    y = 220
    im.paste(frame(key, "정면 얼굴").resize((1000, 1000), Image.LANCZOS), (40, y))
    im.paste(frame(key, "3-4 보기").crop((200, 170, 1250, 1220)).resize((1000, 1000), Image.LANCZOS), (1080, y))  # the shot, empty margin trimmed
    lab = font(FONT, 28)
    d.text((40, y + 1010), "정면 얼굴 확대", font=lab, fill=SUB)
    d.text((1080, y + 1010), "3/4 보기 (깊이 3 전체)", font=lab, fill=SUB)
    y = 1300
    battle = frame(key, "전투 실제 크기")
    im.paste(battle, (40, y))
    zw, zh = ZOOM[2] - ZOOM[0], ZOOM[3] - ZOOM[1]
    im.paste(battle.crop(ZOOM).resize((zw * 3, zh * 3), Image.NEAREST), (620, y))
    d.text((40, y + 310), "전투 카메라, 실제 크기", font=lab, fill=SUB)
    d.text((40, y + 348), "(1920×1080 화면 그대로 1배)", font=font(FONT, 24), fill=SUB)
    d.text((620, y + zh * 3 + 10), "같은 화면 3배 확대", font=lab, fill=SUB)
    im.save(os.path.join(OUT, f"{key} {name}.png"))


def grid():
    T, L, C = 560, 64, 4
    rows = (len(OPTIONS) + 1 + C - 1) // C
    W, H = 40 + C * (T + 24), 40 + rows * (T + L + 24)
    im = Image.new("RGB", (W, H), BG); d = ImageDraw.Draw(im)
    for i, (key, name, _, asset) in enumerate(OPTIONS):
        x, y = 40 + (i % C) * (T + 24), 40 + (i // C) * (T + L + 24)
        im.paste(frame(key, "정면 얼굴").crop((150, 140, 950, 940)).resize((T, T), Image.LANCZOS), (x, y))
        d.text((x, y + T + 8), name if key == "0" else f"{key}  {name}", font=font(BOLD, 34), fill=INK)
        if asset:
            d.text((x + T - 118, y + T + 16), "외부 에셋", font=font(FONT, 24), fill=SUB)
    i = len(OPTIONS)
    x, y = 40 + (i % C) * (T + 24), 40 + (i // C) * (T + L + 24)
    note = ["군단 트리(이진트리) 눈 시안", "", "승인된 3차 모델에서 눈만 바꿈", "(줄기·입·옹이·새싹·뿌리·잎·색·카메라·조명 그대로)",
            "", "외부 에셋 사용: 5 도토리, 6 조약돌, 7 씨앗", "출처는 원본/출처.txt", "", "눈은 빛나지 않음 (빛나는 건 잎 노드뿐)"]
    for k, t in enumerate(note):
        d.text((x, y + 20 + k * 40), t, font=font(BOLD if k == 0 else FONT, 30 if k == 0 else 24), fill=INK if k == 0 else SUB)
    im.save(os.path.join(OUT, "눈 10안 비교.png"))


for key, name, line, asset in OPTIONS[1:]:
    sheet(key, name, line, asset)
grid()
print("wrote", OUT)
