# python sheets.py <renders> <out_dir>
# Lays the reflector_drafts.py renders out into 시안N_<이름>_평상시/반사중.png and 한눈에 비교.png (1920x1080 each).
import sys, os, json
from PIL import Image, ImageDraw, ImageFont

R, OUT = sys.argv[1:3]
F = lambda size, bold=False: ImageFont.truetype('C:/Windows/Fonts/malgunbd.ttf' if bold else 'C:/Windows/Fonts/malgun.ttf', size)
BG, CARD, INK, SUB, LINE = (240, 235, 226), (250, 248, 243), (42, 50, 64), (122, 130, 144), (222, 214, 200)
W, H = 1920, 1080
NAME = {'1': '가시 구체', '2': '가시 갑주병', '3': '육각 거북봇'}
DESC = {'1': '몸을 웅크린 아르마딜로 로봇. 흰 돔 껍질에 차콜 금속 가시가 줄지어 박힘, 앞에 차콜 머리와 주황 바이저',
        '2': '서 있는 중갑 로봇. 가시 달린 어깨 갑주와 팔 보호대, 등에 세 줄 세라믹 가시, 주황 바이저와 가슴 코어',
        '3': '낮은 거북 로봇. 육각 판 등껍질의 판마다 육각 금속 가시, 쐐기 머리에 주황 바이저'}
STATE = {'n': '평상시', 'r': '반사중'}
stats = json.load(open(os.path.join(R, 'stats.json')))
marks = json.load(open(os.path.join(R, 'battle.json')))
shot = Image.open(os.path.join(R, 'battle.png')).convert('RGBA')


def load(tag, view):
    im = Image.open(os.path.join(R, f'{tag}_{view}.png')).convert('RGBA')
    return im.crop(im.getbbox())


def fit(im, w, h):
    f = min(w / im.width, h / im.height)
    return im.resize((round(im.width * f), round(im.height * f)), Image.LANCZOS)


def crop(key, pad=14):
    m = marks[key]
    return shot.crop((int(m['left']) - pad, int(m['top']) - pad, int(m['right']) + pad, int(m['bottom']) + pad))


def sheet(n, st):
    tag = f'{n}_{st}'
    c = Image.new('RGBA', (W, H), BG); d = ImageDraw.Draw(c)
    d.text((60, 62), f'시안 {n}  {NAME[n]}  ·  {STATE[st]}', font=F(44, True), fill=INK, anchor='lm')
    d.text((60, 114), DESC[n] + ('  ·  반사 중: 반투명 돔 + 바깥쪽 가시' if st == 'r' else ''), font=F(21), fill=SUB, anchor='lm')
    d.rounded_rectangle((30, 160, 1130, 1050), 24, fill=CARD, outline=LINE, width=2)
    big = fit(load(tag, 'big'), 1040, 840)
    c.alpha_composite(big, (30 + (1100 - big.width) // 2, 165 + (880 - big.height) // 2))
    x0, x1 = 1160, 1890
    d.rounded_rectangle((x0, 160, x1, 820), 24, fill=CARD, outline=LINE, width=2)
    d.text((x0 + 28, 196), '전투 카메라 실제 크기 (왼쪽 로봇) · 아래는 확대', font=F(21, True), fill=SUB, anchor='lm')
    # one strip of road holding the robot and this option, as the camera sees them side by side
    ms = [marks['robot'], marks[tag]]
    t, bt = min(m['top'] for m in ms) - 14, max(m['bottom'] for m in ms) + 14
    rob = shot.crop((int(ms[0]['left']) - 14, int(t), int(ms[0]['right']) + 14, int(bt)))
    me = shot.crop((int(ms[1]['left']) - 14, int(t), int(ms[1]['right']) + 14, int(bt)))
    pair = Image.new('RGBA', (rob.width + me.width, rob.height)); pair.paste(rob, (0, 0)); pair.paste(me, (rob.width, 0))
    c.alpha_composite(pair, (x0 + (x1 - x0 - pair.width) // 2, 230))
    f = min(2.0, (x1 - x0 - 60) / pair.width, 330 / pair.height)
    p2 = pair.resize((round(pair.width * f), round(pair.height * f)), Image.LANCZOS)
    c.alpha_composite(p2, (x0 + (x1 - x0 - p2.width) // 2, 800 - p2.height))
    d.rounded_rectangle((x0, 840, x1, 1050), 24, fill=CARD, outline=LINE, width=2)
    t = stats[tag]
    lines = [f'모델 삼각형 약 {round(t["base_tris"], -2):,}개 (반사 돔 제외)',
             f'초안 렌더용 다듬은 메시 약 {round(t["render_tris"], -3):,}개',
             '흰 몸 · 회색/차콜 관절 · 주황 포인트' + (' · 반사막 황갈색 반투명' if st == 'r' else '')]
    for i, s in enumerate(lines):
        d.text((x0 + 28, 884 + i * 52), s, font=F(21, i == 0), fill=INK if i == 0 else SUB, anchor='lm')
    c.convert('RGB').save(os.path.join(OUT, f'시안{n}_{NAME[n]}_{STATE[st]}.png'))


def compare():
    c = Image.new('RGBA', (W, H), BG); d = ImageDraw.Draw(c)
    d.text((60, 62), '반사병 가시 리모델 · 한눈에 비교', font=F(44, True), fill=INK, anchor='lm')
    d.text((60, 114), '위: 모두 같은 비율, 왼쪽은 실제 근거리 로봇 · 아래: 전투 카메라 실제 크기', font=F(21), fill=SUB, anchor='lm')
    d.rounded_rectangle((30, 160, W - 30, 700), 24, fill=CARD, outline=LINE, width=2)
    tags = ['robot_n'] + [f'{n}_{s}' for n in NAME for s in 'nr']
    ims = [load(t, 'cmp') for t in tags]
    gap = 24
    f = min(1.0, (W - 140 - gap * (len(ims) - 1)) / sum(i.width for i in ims), 420 / max(i.height for i in ims))
    floor = 600
    x = (W - round(sum(i.width for i in ims) * f) - gap * (len(ims) - 1)) // 2
    for t, im in zip(tags, ims):
        im = im.resize((round(im.width * f), round(im.height * f)), Image.LANCZOS)
        c.alpha_composite(im, (x, floor - im.height))
        n, s = t.split('_')
        label = '로봇' if n == 'robot' else f'{n} {NAME[n]}'
        d.text((x + im.width // 2, floor + 36), label, font=F(22, True), fill=INK, anchor='mm')
        if n != 'robot': d.text((x + im.width // 2, floor + 68), STATE[s], font=F(18), fill=SUB, anchor='mm')
        x += im.width + gap
    d.rounded_rectangle((30, 720, W - 30, 1050), 24, fill=(36, 46, 64), outline=LINE, width=2)
    ks = ['robot'] + tags[1:]
    l = min(marks[k]['left'] for k in ks) - 30; r = max(marks[k]['right'] for k in ks) + 30
    t = min(marks[k]['top'] for k in ks) - 20; b = max(marks[k]['bottom'] for k in ks) + 40
    strip = fit(shot.crop((int(l), int(t), int(r), int(b))), W - 120, 300)
    c.alpha_composite(strip, ((W - strip.width) // 2, 735))
    c.convert('RGB').save(os.path.join(OUT, '한눈에 비교.png'))


os.makedirs(OUT, exist_ok=True)
for n in NAME:
    for st in 'nr': sheet(n, st)
compare()
