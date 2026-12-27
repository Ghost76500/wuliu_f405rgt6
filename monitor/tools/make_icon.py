"""Build a multi-resolution Windows icon from the supplied square artwork."""

from pathlib import Path
import sys

from PIL import Image, ImageDraw


SIZES = (256, 128, 64, 48, 32, 24, 16)


def rounded_icon(source: Image.Image, size: int) -> Image.Image:
    image = source.convert("RGBA").resize((size, size), Image.Resampling.LANCZOS)
    # Supersample the mask so the rounded corners stay smooth at each target size.
    scale = 4
    mask = Image.new("L", (size * scale, size * scale), 0)
    draw = ImageDraw.Draw(mask)
    radius = max(2, round(size * 0.19)) * scale
    draw.rounded_rectangle(
        (0, 0, size * scale - 1, size * scale - 1),
        radius=radius,
        fill=255,
    )
    mask = mask.resize((size, size), Image.Resampling.LANCZOS)
    image.putalpha(mask)
    return image


def main() -> int:
    if len(sys.argv) != 3:
        print("usage: make_icon.py SOURCE.jpg OUTPUT.ico")
        return 2
    source_path = Path(sys.argv[1])
    output_path = Path(sys.argv[2])
    with Image.open(source_path) as opened:
        source = opened.convert("RGB")
        if source.width != source.height:
            side = min(source.width, source.height)
            left = (source.width - side) // 2
            top = (source.height - side) // 2
            source = source.crop((left, top, left + side, top + side))
        frames = [rounded_icon(source, size) for size in SIZES]
        output_path.parent.mkdir(parents=True, exist_ok=True)
        frames[0].save(
            output_path,
            format="ICO",
            sizes=[(s, s) for s in SIZES],
            append_images=frames[1:],
        )
    print(f"created {output_path} ({output_path.stat().st_size} bytes)")
    print("sizes:", ", ".join(str(s) for s in SIZES))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
