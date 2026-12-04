"""The selected robot's shimmer looks as GIFs (선택 반짝임 시안, 2026-12-05): every frames/<n>_<name>/ and frames/<n>_<name>_가까이/
folder that ScreenTour.SelectLooks wrote (0000.png..., times.txt with each frame's GameClock time, select.txt with the click on
that clock) becomes <n>_<name>.gif or <n>_<name>_가까이.gif beside frames/, the whole clip at 20 fps on the game's clock (a late
frame is held, not skipped over), looping; and 한눈에.gif lays the looks at the battle's distance side by side (three across,
at their own pixels), labelled, under a banner with the time, synced on each look's click with --lead seconds before it, 한눈에_가까이.gif the close-ups the same
way (halved). One palette a GIF, dithered while that fits; a GIF over --limit-mb is made again undithered, then narrower
(boss_gifs.save_gif).

    python select_gifs.py ["<repo>/시안/2026-12-05/선택 반짝임"] [--limit-mb 15] [--lead 0.3] [--only <n>_<name>]

Pillow only (no ffmpeg, cv2 or imageio)."""
import argparse, math, sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from boss_gifs import STEP, font, nearest, picture, save_gif, timeline  # noqa: E402
from shot_gifs import read_numbers  # noqa: E402
from PIL import Image, ImageDraw  # noqa: E402

NEAR = "_가까이"


def read_look(folder):
    """(frames as [(GameClock seconds, png path)] in time order, the click on that clock: the first frame's time if none)."""
    pngs = {int(p.stem): p for p in folder.glob("*.png") if p.stem.isdigit()}
    if not pngs:
        return [], None
    times = {int(r[0]): r[1] for r in read_numbers(folder / "times.txt") if len(r) == 2}
    if not times:  # no clock: one frame a step
        times = {i: i * STEP for i in pngs}
    frames = sorted((times[i], p) for i, p in pngs.items() if i in times)
    clicks = [r[0] for r in read_numbers(folder / "select.txt") if len(r) == 1]
    return frames, clicks[0] if clicks else frames[0][0]


def look_gif(name, frames, out, limit_mb):
    cache = {}
    pictures = [picture(nearest(frames, t), cache) for t in timeline(frames[0][0], frames[-1][0])]
    return save_gif(pictures, out / f"{name}.gif", limit_mb)


def grid_gif(looks, path, distance, lead, limit_mb, tile_width):
    """The looks in a grid (three across), each labelled, on one clock from its click, under a banner with the time. It runs
    from `lead` before the clicks (a look filmed less before its click holds its first frame) until the shortest ends."""
    with Image.open(next(iter(looks.values()))[0][0][1]) as image:
        tile = (tile_width, round(tile_width * image.height / image.width) // 2 * 2)
    banner_h, label_h, gap, columns = 44, 34, 4, 3
    rows = math.ceil(len(looks) / columns)
    size = (columns * tile[0] + (columns + 1) * gap, banner_h + rows * (tile[1] + label_h) + (rows + 1) * gap)
    end = min(frames[-1][0] - click for frames, click in looks.values())
    big, small = font(20), font(16)
    pictures, cache = [], {}
    for t in timeline(-lead, end):
        canvas = Image.new("RGB", size, (16, 18, 28))
        draw = ImageDraw.Draw(canvas)
        draw.text((gap + 12, banner_h / 2), "선택 반짝임 시안 · 2026-12-05", font=big, fill=(255, 255, 255), anchor="lm")
        draw.text((gap + 330, banner_h / 2), f"{distance} · 모두 같은 순간 (클릭 기준)", font=small, fill=(180, 186, 210), anchor="lm")
        clock = f"클릭 {-t:.2f}초 전" if t < 0 else f"클릭 +{t:.2f}초"
        draw.text((size[0] - gap - 12, banner_h / 2), clock, font=big, fill=(255, 197, 49), anchor="rm")
        for n, (name, (frames, click)) in enumerate(looks.items()):
            x = gap + (n % columns) * (tile[0] + gap)
            y = banner_h + gap + (n // columns) * (tile[1] + label_h + gap)
            draw.rectangle([x, y, x + tile[0] - 1, y + label_h - 1], fill=(38, 42, 62))
            draw.text((x + 10, y + label_h / 2), name.replace("_", " "), font=big, fill=(255, 255, 255), anchor="lm")
            canvas.paste(picture(nearest(frames, click + t), cache, tile), (x, y + label_h))
        pictures.append(canvas)
    return save_gif(pictures, path, limit_mb)


def main():
    here = Path(__file__).resolve()
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("folder", nargs="?", default=str(here.parents[5] / "시안" / "2026-12-05" / "선택 반짝임"))
    parser.add_argument("--limit-mb", type=float, default=15)
    parser.add_argument("--lead", type=float, default=.3, help="seconds kept before the click in 한눈에.gif")
    parser.add_argument("--only", help="one look's folder name (<n>_<name>); its close-up comes with it")
    args = parser.parse_args()
    out = Path(args.folder)
    frames_root = out / "frames"
    if not frames_root.is_dir():
        sys.exit(f"no frames folder: {frames_root}")
    far, near = {}, {}
    for folder in sorted((p for p in frames_root.iterdir() if p.is_dir()), key=lambda p: p.name):
        close = folder.name.endswith(NEAR)
        look = folder.name[:-len(NEAR)] if close else folder.name
        if args.only and look != args.only:
            continue
        frames, click = read_look(folder)
        if not frames:
            print(f"{folder.name}: no frames, skipped")
            continue
        look_gif(folder.name, frames, out, args.limit_mb)
        (near if close else far)[look] = (frames, click)
    if len(far) > 1:
        grid_gif(far, out / "한눈에.gif", "전투 거리 그대로 (시작 줌)", args.lead, args.limit_mb, 480)
    if len(near) > 1:
        grid_gif(near, out / f"한눈에{NEAR}.gif", "가까이 (줌 .5, 절반 크기)", args.lead, args.limit_mb, 480)


if __name__ == "__main__":
    main()
