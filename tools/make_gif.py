"""Builds docs/demo.gif (and demo.mp4 when imageio-ffmpeg is installed) from the frames the app rendered with --render-demo."""
import glob, sys
from PIL import Image

src, out = sys.argv[1], sys.argv[2]
files = sorted(glob.glob(src + "/*.png"))
frames = [Image.open(f).convert("RGB") for f in files]
w = 720
frames = [f.resize((w, round(f.height * w / f.width)), Image.LANCZOS) for f in frames]
pal = [f.quantize(colors=128, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE) for f in frames]
pal[0].save(out + "/demo.gif", save_all=True, append_images=pal[1:], duration=160, loop=0, optimize=True)
print("gif", len(frames))
try:
    import imageio.v2 as iio, numpy as np
    with iio.get_writer(out + "/demo.mp4", fps=1000 / 160, codec="libx264", quality=8, macro_block_size=8) as wr:
        for f in frames:
            wr.append_data(np.asarray(f))
    print("mp4 ok")
except Exception as e:
    print("mp4 skipped:", e)
