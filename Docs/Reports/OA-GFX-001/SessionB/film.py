"""Join five caps from the Development Player, in order, at native cadence."""
from pathlib import Path
import argparse
import subprocess

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("folders", type=Path, nargs=5)
parser.add_argument("--ffmpeg", default="ffmpeg")
parser.add_argument("--output", type=Path, default=Path("Canopy.mp4"))
parser.add_argument("--master", action="store_true")
args = parser.parse_args()
cmd = [args.ffmpeg, "-nostdin", "-loglevel", "error", "-filter_complex_threads", "1"]
for directory in args.folders:
    for frame in range(288):
        image = directory / f"{frame:05}.jpg"
        if not image.is_file():
            raise FileNotFoundError(image)
    cmd += ["-threads", "1", "-framerate", "24", "-i", str(directory / "%05d.jpg")]
graph = "".join(f"[{i}:v]" for i in range(len(args.folders))) + "concat=n=5:v=1:a=0[v]"
cmd += ["-filter_complex", graph, "-map", "[v]", "-an", "-c:v", "libx264",
        "-pix_fmt", "yuv420p", "-threads", "1", "-preset", "veryfast",
        "-movflags", "+faststart"]
cmd += ["-crf", "17"] if args.master else ["-b:v", "1750k"]
subprocess.run(cmd + [str(args.output)], check=True)
result = subprocess.run([args.ffmpeg, "-nostdin", "-loglevel", "error", "-xerror",
                         "-threads", "1", "-i", str(args.output), "-progress", "pipe:1",
                         "-f", "null", "-"], stdout=subprocess.PIPE, text=True, check=True)
assert "frame=1440" in result.stdout, result.stdout
print(args.output, args.output.stat().st_size, "1440 frames")
