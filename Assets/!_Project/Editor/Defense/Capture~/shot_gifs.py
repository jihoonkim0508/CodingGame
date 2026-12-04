"""The ranged shot looks as GIFs (원거리 발사 시안, 2026-12-04): every frames/<n>_<name>/ folder that ScreenTour.ShotLooks wrote
(0000.png..., times.txt with each frame's GameClock time, shots.txt with each shot's launch and impact on that clock) becomes
<n>_<name>.gif beside frames/, the whole clip at 20 fps on the game's clock (a late frame is held, not skipped over), looping;
and 한눈에.gif lays the looks side by side (three across), smaller and labelled, synced on each look's first shot with at
least LEAD seconds filmed before it. One palette a GIF, dithered while that fits; a GIF over --limit-mb is made again
undithered, then narrower (boss_gifs.save_gif).

    python shot_gifs.py ["<repo>/시안/2026-12-04/원거리 발사"] [--limit-mb 15] [--lead 0.3] [--only <n>_<name>]

Pillow only (no ffmpeg, cv2 or imageio)."""
import argparse, math, sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from boss_gifs import STEP, font, nearest, picture, save_gif, timeline  # noqa: E402
from PIL import Image, ImageDraw  # noqa: E402


def read_numbers(path):
    """The rows of numbers in a text file, skipping '#' lines."""
    rows = []
    if path.exists():
        for line in path.read_text(encoding="utf-8").splitlines():
            if line.strip() and not line.startswith("#"):
                rows.append([float(v) for v in line.split()])
    return rows


def read_look(folder):
    """(frames as [(GameClock seconds, png path)] in time order, shots as [(launch, impact)])."""
    pngs = {int(p.stem): p for p in folder.glob("*.png") if p.stem.isdigit()}
    if not pngs:
        return [], []
    times = {int(r[0]): r[1] for r in read_numbers(folder / "times.txt") if len(r) == 2}
    if not times:  # no clock: one frame a step
        times = {i: i * STEP for i in pngs}
    frames = sorted((times[i], p) for i, p in pngs.items() if i in times)
    shots = sorted((r[0], r[1]) for r in read_numbers(folder / "shots.txt") if len(r) == 2)
    return frames, shots


def look_gif(name, frames, out, limit_mb):
    cache = {}
    pictures = [picture(nearest(frames, t), cache) for t in timeline(frames[0][0], frames[-1][0])]
    return save_gif(pictures, out / f"{name}.gif", limit_mb)


def first_shot(frames, shots, lead):
    """The launch the grid syncs on: the first with `lead` seconds filmed before it (else the first, else the clip's start)."""
    for launch, _ in shots:
        if launch - lead >= frames[0][0] - STEP / 2:
            return launch
    return shots[0][0] if shots else frames[0][0]


def grid_gif(looks, out, lead, limit_mb, tile_width=400):
    """The looks in a grid (three across), each labelled, on one clock from its first shot; the spare cell shows the time.
    It runs until the shortest of them ends after its own first shot."""
    zeros = {name: first_shot(frames, shots, lead) for name, (frames, shots) in looks.items()}
    first = next(iter(looks.values()))[0][0][1]
    with Image.open(first) as image:
        tile = (tile_width, round(tile_width * image.height / image.width) // 2 * 2)
    label_h, gap, columns = 34, 4, 3
    cells = len(looks) + 1
    rows = math.ceil(cells / columns)
    size = (columns * tile[0] + (columns + 1) * gap, rows * (tile[1] + label_h) + (rows + 1) * gap)
    start = -lead
    end = min(frames[-1][0] - zeros[name] for name, (frames, _) in looks.items())
    big, small = font(20), font(16)
    pictures, cache = [], {}
    for t in timeline(start, end):
        canvas = Image.new("RGB", size, (16, 18, 28))
        draw = ImageDraw.Draw(canvas)
        for n, (name, (frames, shots)) in enumerate(looks.items()):
            x = gap + (n % columns) * (tile[0] + gap)
            y = gap + (n // columns) * (tile[1] + label_h + gap)
            draw.rectangle([x, y, x + tile[0] - 1, y + label_h - 1], fill=(38, 42, 62))
            draw.text((x + 10, y + label_h / 2), name.replace("_", " "), font=big, fill=(255, 255, 255), anchor="lm")
            canvas.paste(picture(nearest(frames, zeros[name] + t), cache, tile), (x, y + label_h))
        n = len(looks)
        x = gap + (n % columns) * (tile[0] + gap)
        y = gap + (n // columns) * (tile[1] + label_h + gap)
        draw.text((x + 16, y + 20), "원거리 발사 시안 · 2026-12-04", font=big, fill=(255, 255, 255))
        draw.text((x + 16, y + 52), "모두 같은 순간 (첫 발사 기준)", font=small, fill=(180, 186, 210))
        clock = f"발사 {-t:.2f}초 전" if t < 0 else f"발사 +{t:.2f}초"
        draw.text((x + 16, y + 84), clock, font=big, fill=(255, 197, 49))
        pictures.append(canvas)
    return save_gif(pictures, out / "한눈에.gif", limit_mb)


def main():
    here = Path(__file__).resolve()
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("folder", nargs="?", default=str(here.parents[5] / "시안" / "2026-12-04" / "원거리 발사"))
    parser.add_argument("--limit-mb", type=float, default=15)
    parser.add_argument("--lead", type=float, default=.3, help="seconds kept before the first shot in 한눈에.gif")
    parser.add_argument("--only", help="one look's folder name")
    args = parser.parse_args()
    out = Path(args.folder)
    frames_root = out / "frames"
    if not frames_root.is_dir():
        sys.exit(f"no frames folder: {frames_root}")
    looks = {}
    for folder in sorted((p for p in frames_root.iterdir() if p.is_dir()), key=lambda p: p.name):
        if args.only and folder.name != args.only:
            continue
        frames, shots = read_look(folder)
        if not frames:
            print(f"{folder.name}: no frames, skipped")
            continue
        look_gif(folder.name, frames, out, args.limit_mb)
        looks[folder.name] = (frames, shots)
    if len(looks) > 1:
        grid_gif(looks, out, args.lead, args.limit_mb)


if __name__ == "__main__":
    main()
