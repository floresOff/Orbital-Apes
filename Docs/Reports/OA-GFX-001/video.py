"""Assemble real Windows Player captures. Requires ffmpeg with libx264."""
import argparse
from pathlib import Path
import subprocess


def frames(path, count):
    for index in range(count):
        if not (path / f"{index:05}.jpg").is_file():
            raise FileNotFoundError((path, index))
    return ["-framerate", "24", "-i", str(path / "%05d.jpg")]


def encode(args, inputs, graph, name, rate):
    path = args.output / name
    cmd = [args.ffmpeg, "-y", "-loglevel", "error", *inputs,
           "-filter_complex", graph, "-map", "[out]", "-an", "-threads", "6",
           "-preset", "fast", "-c:v", "libx264", "-pix_fmt", "yuv420p",
           "-movflags", "+faststart"]
    if args.master:
        cmd.extend(["-crf", "16"])
    else:
        cmd.extend(["-b:v", rate])
    subprocess.run(cmd + [str(path)], check=True)
    subprocess.run([args.ffmpeg, "-hide_banner", "-loglevel", "error",
                    "-xerror", "-i", str(path), "-f", "null", "-"], check=True)
    print(path, path.stat().st_size)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--ffmpeg", default="ffmpeg")
    parser.add_argument("--surface", type=Path)
    parser.add_argument("--gallery", type=Path)
    parser.add_argument("--before", type=Path)
    parser.add_argument("--after", type=Path)
    parser.add_argument("--output", type=Path, default=Path("."))
    parser.add_argument("--master", action="store_true")
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    if args.surface and args.gallery:
        sources = frames(args.surface, 4032) + frames(args.gallery, 1560)
        encode(args, sources, "[0:v][1:v]concat=n=2:v=1:a=0[out]", "AcrossAurelis.mp4", "960k")
    if args.before and args.after:
        sources = frames(args.before, 1560) + frames(args.after, 1560)
        # Keep identical frames and camera poses on both sides.
        graph = ("[0:v]scale=640:360[a];[1:v]scale=640:360[b];"
                 "[a][b]hstack=inputs=2,select='not(mod(n,2))',setpts=N/(24*TB)[out]")
        encode(args, sources, graph, "WorldsCompare.mp4", "1350k")


if __name__ == "__main__":
    main()
