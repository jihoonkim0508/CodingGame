# python sheets_hp.py <render_dir> <out_dir>
# Lays out hp_turtle.py's renders: 육각 거북봇_평상시.png, _반사중.png and _와이어프레임.png (1920x1080).
import sys, os, json
from PIL import Image, ImageDraw, ImageFont

R, OUT = sys.argv[1:3]
F = lambda size, bold=False: ImageFont.truetype('C:/Windows/Fonts/malgunbd.ttf' if bold else 'C:/Windows/Fonts/malgun.ttf', size)
BG, CARD, INK, SUB, LINE = (240, 235, 226), (250, 248, 243), (42, 50, 64), (122, 130, 144), (222, 214, 200)
W, H = 1920, 1080
stats = json.load(open(os.path.join(R, 'stats.json')))
marks = json.load(open(os.path.join(R, 'battle.json')))
shot = Image.open(os.path.join(R, 'battle.png')).convert('RGBA')
AREA = [('shell', '등껍질 곡면'), ('plate', '육각 판 (홈·모따기)'), ('spike', '육각 가시 + 받침'), ('pad', '발판'),
        ('rim', '주황 테두리'), ('leg', '다리'), ('belly', '배'), ('head', '머리'), ('visor', '바이저'),
        ('neck', '목'), ('tail', '꼬리 가시'), ('eye', '눈')]


def big(name):
    im = Image.open(os.path.join(R, name)).convert('RGBA')
    im = im.crop(im.getbbox())
    f = min(1040 / im.width, 840 / im.height)
    return im.resize((round(im.width * f), round(im.height * f)), Image.LANCZOS)


def base(title, sub):
    c = Image.new('RGBA', (W, H), BG); d = ImageDraw.Draw(c)
    d.text((60, 62), title, font=F(44, True), fill=INK, anchor='lm')
    d.text((60, 114), sub, font=F(21), fill=SUB, anchor='lm')
    d.rounded_rectangle((30, 160, 1130, 1050), 24, fill=CARD, outline=LINE, width=2)
    return c, d


def place_big(c, im):
    c.alpha_composite(im, (30 + (1100 - im.width) // 2, 165 + (880 - im.height) // 2))


def state(tag, label):
    c, d = base(f'육각 거북봇 · {label}', '시안 3 고폴리 게임 메시' + (' · 반사 중: 반투명 돔 + 바깥쪽 가시' if tag == 'r' else ''))
    place_big(c, big(f'{tag}_big.png'))
    x0, x1 = 1160, 1890
    d.rounded_rectangle((x0, 160, x1, 820), 24, fill=CARD, outline=LINE, width=2)
    d.text((x0 + 28, 196), '전투 카메라 실제 크기 (왼쪽 로봇) · 아래는 확대', font=F(21, True), fill=SUB, anchor='lm')
    ms = [marks['robot'], marks[tag]]
    t, b = min(m['top'] for m in ms) - 14, max(m['bottom'] for m in ms) + 14
    parts = [shot.crop((int(m['left']) - 14, int(t), int(m['right']) + 14, int(b))) for m in ms]
    pair = Image.new('RGBA', (sum(p.width for p in parts), parts[0].height))
    pair.paste(parts[0], (0, 0)); pair.paste(parts[1], (parts[0].width, 0))
    c.alpha_composite(pair, (x0 + (x1 - x0 - pair.width) // 2, 230))
    f = min(2.0, (x1 - x0 - 60) / pair.width, 330 / pair.height)
    p2 = pair.resize((round(pair.width * f), round(pair.height * f)), Image.LANCZOS)
    c.alpha_composite(p2, (x0 + (x1 - x0 - p2.width) // 2, 800 - p2.height))
    d.rounded_rectangle((x0, 840, x1, 1050), 24, fill=CARD, outline=LINE, width=2)
    d.text((x0 + 28, 884), f'모델 삼각형 {stats["model"]:,}개 (내보낼 메시 그대로)', font=F(22, True), fill=INK, anchor='lm')
    d.text((x0 + 28, 936), f'반사막(돔 + 가시) {stats["shield"]:,}개 별도', font=F(21), fill=SUB, anchor='lm')
    d.text((x0 + 28, 988), '흰 몸 · 회색/차콜 관절 · 주황 포인트' + (' · 반사막 황갈색 반투명' if tag == 'r' else ''), font=F(21), fill=SUB, anchor='lm')
    c.convert('RGB').save(os.path.join(OUT, f'육각 거북봇_{label}.png'))


def wire():
    c, d = base('육각 거북봇 · 와이어프레임', '평상시 클로즈업에 삼각형 모서리를 그대로 표시 · 모디파이어 없음, 렌더 = 내보낼 메시')
    im = big('wire_big.png')
    place_big(c, im)
    d.text((60, 1020), f'삼각형 {stats["model"]:,}개', font=F(34, True), fill=INK, anchor='ls')
    x0, x1 = 1160, 1890
    d.rounded_rectangle((x0, 160, x1, 1050), 24, fill=CARD, outline=LINE, width=2)
    d.text((x0 + 28, 200), '부위별 삼각형', font=F(24, True), fill=INK, anchor='lm')
    y = 256
    for k, name in AREA:
        n = stats['areas'].get(k, 0)
        d.text((x0 + 200, y), name, font=F(21), fill=INK, anchor='mm')
        d.text((x1 - 60, y), f'{n:,}', font=F(21), fill=INK, anchor='rm')
        y += 50
    d.line((x0 + 28, y - 18, x1 - 28, y - 18), fill=LINE, width=2)
    d.text((x0 + 200, y + 10), '모델 합계', font=F(22, True), fill=INK, anchor='mm')
    d.text((x1 - 60, y + 10), f'{stats["model"]:,}', font=F(22, True), fill=INK, anchor='rm')
    d.text((x0 + 200, y + 60), '반사막 (별도)', font=F(21), fill=SUB, anchor='mm')
    d.text((x1 - 60, y + 60), f'{stats["shield"]:,}', font=F(21), fill=SUB, anchor='rm')
    c.convert('RGB').save(os.path.join(OUT, '육각 거북봇_와이어프레임.png'))


os.makedirs(OUT, exist_ok=True)
state('n', '평상시'); state('r', '반사중'); wire()
