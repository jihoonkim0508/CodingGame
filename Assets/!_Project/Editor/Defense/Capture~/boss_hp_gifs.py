"""The boss plate's hit looks as GIFs (2026-12-04, '보스 피 깎이는 거 시안 여러 개 영상 찍어서 보여줘'): every frames/<look>/ folder
that ScreenTour.BossHpLooks wrote (0000.png..., times.txt with each frame's GameClock time, start.txt with the hits' zero,
beats.txt with when each beat of the hits starts) becomes <look>.gif beside frames/, at 20 fps on the game's clock (a late
frame held, not run fast), looping; and 한눈에.gif lays the 시안N looks two across, each labelled, all on the hits' clock,
with the beat under way, the time and a strip of the beats in the spare cell. One palette a GIF, dithered while that fits;
over --limit-mb it is made again undithered, then narrower (boss_gifs.py's save_gif, whose helpers this uses).

    python boss_hp_gifs.py ["<repo>/시안/2026-12-04/보스 체력"] [--limit-mb 15] [--tile 520] [--only <look>]

Pillow only (no ffmpeg, cv2 or imageio)."""
import argparse, math, sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from boss_gifs import STEP, font, nearest, picture, save_gif, timeline  # noqa: E402
from PIL import Image, ImageDraw  # noqa: E402


def read_look(folder):
    """The look's frames as [(seconds from the hits' zero, png path)] in time order, and its beats [(seconds, name)]."""
    pngs = {int(p.stem): p for p in folder.glob("*.png") if p.stem.isdigit()}
    if not pngs:
        return [], []
    times = {}
    if (folder / "times.txt").exists():
        for line in (folder / "times.txt").read_text(encoding="utf-8").splitlines():
            parts = line.split()
            if len(parts) == 2 and parts[0].isdigit():
                times[int(parts[0])] = float(parts[1])
    if not times:  # no clock: one frame a step
        times = {i: i * STEP for i in pngs}
    shots = sorted((times[i], p) for i, p in pngs.items() if i in times)
    zero = shots[0][0]
    if (folder / "start.txt").exists():
        zero = float((folder / "start.txt").read_text(encoding="utf-8").split()[0])
    beats = []
    if (folder / "beats.txt").exists():
        for line in (folder / "beats.txt").read_text(encoding="utf-8").splitlines():
            at, _, name = line.strip().partition(" ")
            try:
                beats.append((float(at), name.strip()))
            except ValueError:
                continue
    return [(t - zero, p) for t, p in shots], sorted(beats)


def beat_at(beats, t):
    """The beat under way at t (the last one started by then)."""
    name = beats[0][1] if beats else ""
    for at, label in beats:
        if at <= t + 1e-6:
            name = label
    return name


def look_gif(name, shots, out, limit_mb):
    cache = {}
    frames = [picture(nearest(shots, t), cache) for t in timeline(max(0.0, shots[0][0]), shots[-1][0])]
    return save_gif(frames, out / f"{name}.gif", limit_mb)


def grid_gif(looks, beats, out, limit_mb, tile_width):
    """The 시안N looks two across (a third row for five), each under its label, on one clock from the hits' zero; the spare
    cell (or a row under them) shows the title, the beat under way, the time and a strip of the beats with a cursor."""
    first = next(iter(looks.values()))
    with Image.open(first[0][1]) as probe:
        tile = (tile_width, round(tile_width * probe.height / probe.width) // 2 * 2)
    label_h, gap, columns = 30, 4, 2
    cells = len(looks) + 1
    rows = math.ceil(cells / columns)
    size = (columns * tile[0] + (columns + 1) * gap, rows * (tile[1] + label_h) + (rows + 1) * gap)
    start = max(0.0, min(s[0][0] for s in looks.values()))
    end = min(s[-1][0] for s in looks.values())
    big, mid, small = font(22), font(18), font(14)
    frames, cache = [], {}
    for t in timeline(start, end):
        canvas = Image.new("RGB", size, (16, 18, 28))
        draw = ImageDraw.Draw(canvas)
        for n, (name, shots) in enumerate(looks.items()):
            x = gap + (n % columns) * (tile[0] + gap)
            y = gap + (n // columns) * (tile[1] + label_h + gap)
            draw.rectangle([x, y, x + tile[0] - 1, y + label_h - 1], fill=(38, 42, 62))
            draw.text((x + 10, y + label_h / 2), name.replace("_", " "), font=mid, fill=(255, 255, 255), anchor="lm")
            canvas.paste(picture(nearest(shots, t), cache, tile), (x, y + label_h))
        n = len(looks)
        x = gap + (n % columns) * (tile[0] + gap)
        y = gap + (n // columns) * (tile[1] + label_h + gap)
        w, h = (tile[0], tile[1] + label_h) if n % columns else (size[0] - 2 * gap, tile[1] + label_h)
        draw.text((x + 14, y + 10), "보스 체력 시안 · 2026-12-04", font=mid, fill=(255, 255, 255))
        draw.text((x + 14, y + 36), "모두 같은 타격, 같은 순간", font=small, fill=(180, 186, 210))
        draw.text((x + 14, y + 62), beat_at(beats, t), font=big, fill=(255, 197, 49))
        draw.text((x + w - 14, y + 62), f"{t:5.2f}초", font=mid, fill=(220, 224, 240), anchor="ra")
        # The beats along the clip, the cursor where it is.
        bar_y, left, right = y + h - 22, x + 14, x + w - 14
        if end > start:
            draw.line([left, bar_y, right, bar_y], fill=(70, 76, 104), width=4)
            for at, _ in beats:
                if start <= at <= end:
                    bx = left + (right - left) * (at - start) / (end - start)
                    draw.line([bx, bar_y - 6, bx, bar_y + 6], fill=(120, 128, 160), width=2)
            cx = left + (right - left) * (t - start) / (end - start)
            draw.ellipse([cx - 6, bar_y - 6, cx + 6, bar_y + 6], fill=(255, 197, 49))
        frames.append(canvas)
    return save_gif(frames, out / "한눈에.gif", limit_mb)


def main():
    here = Path(__file__).resolve()
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("folder", nargs="?", default=str(here.parents[5] / "시안" / "2026-12-04" / "보스 체력"))
    parser.add_argument("--limit-mb", type=float, default=15)
    parser.add_argument("--tile", type=int, default=520, help="each look's width in 한눈에.gif")
    parser.add_argument("--only", help="one look's folder name")
    args = parser.parse_args()
    out = Path(args.folder)
    frames = out / "frames"
    if not frames.is_dir():
        sys.exit(f"no frames folder: {frames}")
    looks, beats = {}, []
    for folder in sorted(p for p in frames.iterdir() if p.is_dir()):
        if args.only and folder.name != args.only:
            continue
        shots, look_beats = read_look(folder)
        if not shots:
            print(f"{folder.name}: no frames, skipped")
            continue
        look_gif(folder.name, shots, out, args.limit_mb)
        looks[folder.name] = shots
        beats = beats or look_beats
    grid = {name: shots for name, shots in looks.items() if name.startswith("시안")}
    if len(grid) > 1:
        grid_gif(grid, beats, out, args.limit_mb, args.tile)


if __name__ == "__main__":
    main()
