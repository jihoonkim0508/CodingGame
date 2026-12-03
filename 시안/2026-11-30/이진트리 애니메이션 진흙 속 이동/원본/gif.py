# python gif.py <frames dir> <out dir>: every <frames dir>/<view>/*.png sequence -> <out dir>/<view>.gif (20 fps, looping).
import os, sys
from PIL import Image

frames, out = sys.argv[1], sys.argv[2]
for view in sorted(os.listdir(frames)):
    files = sorted(f for f in os.listdir(os.path.join(frames, view)) if f.endswith(".png"))
    if not files:
        continue
    images = [Image.open(os.path.join(frames, view, f)).convert("RGB") for f in files]
    palette = images[len(images) // 2].quantize(colors=255, method=Image.Quantize.MEDIANCUT)  # one palette: no flicker; dithered so the soft dust has no bands
    shots = [im.quantize(palette=palette, dither=Image.Dither.FLOYDSTEINBERG) for im in images]
    path = os.path.join(out, f"진흙 속 이동 {view}.gif")
    shots[0].save(path, save_all=True, append_images=shots[1:], duration=50, loop=0, optimize=True)
    print(path, len(shots), "frames", os.path.getsize(path) // 1024, "KB")
