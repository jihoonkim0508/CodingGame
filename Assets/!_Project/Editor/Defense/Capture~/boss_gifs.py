"""The boss entrance looks as GIFs (2026-12-04): every frames/<look>/ folder that ScreenTour.BossEntranceLooks wrote (0000.png...,
times.txt with each frame's GameClock time, entrance.txt with the entrance's first beat) becomes <look>.gif beside frames/, at
20 fps on the game's clock (a late frame is held, not skipped over), looping, from at most PRE seconds before the boss's
entrance to the end; and 한눈에.gif lays the 시안N looks side by side, smaller, synced on the entrance. One palette a GIF
(no flicker between frames), dithered while that fits; a GIF over --limit-mb is made again undithered, then narrower.

    python boss_gifs.py ["<repo>/시안/2026-12-04/보스 출현"] [--limit-mb 15] [--pre 2] [--only <look>]

Pillow only (no ffmpeg, cv2 or imageio)."""
import argparse, bisect, math, os, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

FPS = 20
STEP = 1 / FPS
HOLD_MS = 600  # the last frame's, so the loop reads as a loop


def read_look(folder):
    """The look's frames as [(seconds from the entrance, png path)], in time order."""
    pngs = {int(p.stem): p for p in folder.glob("*.png") if p.stem.isdigit()}
    if not pngs:
        return []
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
    if (folder / "entrance.txt").exists():
        zero = float((folder / "entrance.txt").read_text(encoding="utf-8").split()[0])
    return [(t - zero, p) for t, p in shots]


def timeline(start, end):
    """Output times, one a step, from start to end."""
    count = max(1, int(math.floor((end - start) / STEP + 1e-6)) + 1)
    return [start + k * STEP for k in range(count)]


def nearest(shots, t):
    """The frame shown at t: the one nearest in time."""
    keys = [s[0] for s in shots]
    i = bisect.bisect_left(keys, t)
    if i == 0:
        return shots[0][1]
    if i == len(shots):
        return shots[-1][1]
    return shots[i][1] if keys[i] - t < t - keys[i - 1] else shots[i - 1][1]


def font(size):
    """A font with Hangul: the project's Pretendard Bold (unless it is still a Git LFS pointer), else Malgun Gothic."""
    here = Path(__file__).resolve()
    candidates = [here.parents[5] / "Assets" / "TextMesh Pro" / "Fonts" / "PretendardBold.ttf",
                  Path(os.environ.get("WINDIR", r"C:\Windows")) / "Fonts" / "malgunbd.ttf",
                  Path(os.environ.get("WINDIR", r"C:\Windows")) / "Fonts" / "malgun.ttf"]
    for path in candidates:
        try:
            return ImageFont.truetype(str(path), size)
        except OSError:
            continue
    return ImageFont.load_default(size)


def save_gif(frames, path, limit_mb):
    """frames: RGB images, all one size. Tried dithered at full size, then undithered, then smaller (by the area the last try
    says fits), until under limit_mb."""
    width, height = frames[0].size
    scale, dither = 1.0, Image.Dither.FLOYDSTEINBERG
    for attempt in range(6):
        size = (round(width * scale) // 2 * 2, round(height * scale) // 2 * 2)
        shown = frames if scale == 1 else [f.resize(size, Image.Resampling.LANCZOS) for f in frames]
        # One palette from frames across the clip (the warning's reds and yellows, the roar's flash), so it does not flicker.
        picks = shown[:: max(1, len(shown) // 8)][:8]
        sheet = Image.new("RGB", (size[0], size[1] * len(picks)))
        for i, f in enumerate(picks):
            sheet.paste(f, (0, size[1] * i))
        palette = sheet.quantize(colors=255, method=Image.Quantize.MEDIANCUT)
        shots = [f.quantize(palette=palette, dither=dither) for f in shown]
        durations = [int(STEP * 1000)] * len(shots)
        durations[-1] = HOLD_MS
        shots[0].save(path, save_all=True, append_images=shots[1:], duration=durations, loop=0, optimize=True, disposal=1)
        mb = path.stat().st_size / 1024 / 1024
        if mb <= limit_mb:
            break
        if dither == Image.Dither.FLOYDSTEINBERG:
            dither = Image.Dither.NONE
        else:
            scale *= max(.5, min(.92, math.sqrt(limit_mb / mb) * .95))
    print(f"{path.name}: {len(shots)} frames, {size[0]}x{size[1]}, {'dithered' if dither == Image.Dither.FLOYDSTEINBERG else 'undithered'}, {mb:.1f} MB")
    return path


def picture(path, cache, size=None):
    """A frame as RGB (at size), read once however often the clock shows it (cache: one clip's, so a look's full-size
    frames are let go before the next)."""
    key = (path, size)
    if key not in cache:
        image = Image.open(path).convert("RGB")
        cache[key] = image.resize(size, Image.Resampling.LANCZOS) if size else image
    return cache[key]


def look_gif(name, shots, out, pre, limit_mb):
    start = max(shots[0][0], -pre)
    cache = {}
    frames = [picture(nearest(shots, t), cache) for t in timeline(start, shots[-1][0])]
    return save_gif(frames, out / f"{name}.gif", limit_mb)


def grid_gif(looks, out, pre, limit_mb, tile_width=400):
    """The 시안N looks in a grid (three across), each labelled, on one clock from the entrance; the spare cell shows the time.
    It starts as early as the look filmed longest before its entrance allows (at most `pre` before): a look whose footage
    starts later holds its first frame until then."""
    first = next(iter(looks.values()))
    tile = (tile_width, round(tile_width * Image.open(first[0][1]).height / Image.open(first[0][1]).width) // 2 * 2)
    label_h, gap = 34, 4
    columns = 3
    cells = len(looks) + 1
    rows = math.ceil(cells / columns)
    size = (columns * tile[0] + (columns + 1) * gap, rows * (tile[1] + label_h) + (rows + 1) * gap)
    start = max(min(s[0][0] for s in looks.values()), -pre)
    end = min(s[-1][0] for s in looks.values())
    big, small = font(20), font(16)
    frames, cache = [], {}
    for t in timeline(start, end):
        canvas = Image.new("RGB", size, (16, 18, 28))
        draw = ImageDraw.Draw(canvas)
        for n, (name, shots) in enumerate(looks.items()):
            x = gap + (n % columns) * (tile[0] + gap)
            y = gap + (n // columns) * (tile[1] + label_h + gap)
            draw.rectangle([x, y, x + tile[0] - 1, y + label_h - 1], fill=(38, 42, 62))
            draw.text((x + 10, y + label_h / 2), name.replace("_", " "), font=big, fill=(255, 255, 255), anchor="lm")
            canvas.paste(picture(nearest(shots, t), cache, tile), (x, y + label_h))
        n = len(looks)
        x = gap + (n % columns) * (tile[0] + gap)
        y = gap + (n // columns) * (tile[1] + label_h + gap)
        draw.text((x + 16, y + 20), "보스 출현 시안 · 2026-12-04", font=big, fill=(255, 255, 255))
        draw.text((x + 16, y + 52), "모두 같은 순간 (보스 등장 기준)", font=small, fill=(180, 186, 210))
        clock = f"보스 등장 {-t:.2f}초 전" if t < 0 else f"보스 등장 +{t:.2f}초"
        draw.text((x + 16, y + 84), clock, font=big, fill=(255, 197, 49))
        frames.append(canvas)
    return save_gif(frames, out / "한눈에.gif", limit_mb)


def main():
    here = Path(__file__).resolve()
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("folder", nargs="?", default=str(here.parents[5] / "시안" / "2026-12-04" / "보스 출현"))
    parser.add_argument("--limit-mb", type=float, default=15)
    parser.add_argument("--pre", type=float, default=2.0, help="seconds kept before the entrance")
    parser.add_argument("--only", help="one look's folder name")
    args = parser.parse_args()
    out = Path(args.folder)
    frames = out / "frames"
    if not frames.is_dir():
        sys.exit(f"no frames folder: {frames}")
    looks = {}
    for folder in sorted(p for p in frames.iterdir() if p.is_dir()):
        if args.only and folder.name != args.only:
            continue
        shots = read_look(folder)
        if not shots:
            print(f"{folder.name}: no frames, skipped")
            continue
        look_gif(folder.name, shots, out, args.pre, args.limit_mb)
        looks[folder.name] = shots
    grid = {name: shots for name, shots in looks.items() if name.startswith("시안")}
    if len(grid) > 1:
        grid_gif(grid, out, args.pre, args.limit_mb)


if __name__ == "__main__":
    main()
