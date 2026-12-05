#!/usr/bin/env python3
"""Собирает Windows-иконки из одного PNG.

Из картинки делается квадратный RGBA-холст и два файла в каталоге
shadowsocks-csharp (иконка exe и логотип в окне «О программе»):

  shadowsocks.ico   — 16/24/32/48/64/128/256 px
  Resources/ssw128.png — 128 px

usage: python tools/make-windows-icon.py <source.png> [--repo DIR]

  <source.png>  квадратная картинка 256+ px (берётся, например, из нашего APK:
                res/mipmap-xxxhdpi-v4/ic_launcher.webp)
  --repo DIR    каталог checkout'а shadowsocks-windows
                (по умолчанию — корень этого репозитория)

Требует Pillow (есть в комплекте с bundled Python).
"""

from __future__ import annotations

import argparse
import hashlib
import sys
from pathlib import Path

from PIL import Image

ICO_SIZES = [16, 24, 32, 48, 64, 128, 256]


def square_rgba(image: Image.Image, size: int) -> Image.Image:
    """Вписывает картинку в прозрачный квадрат size x size без искажений."""
    image = image.convert("RGBA")
    if image.width != image.height:
        side = max(image.width, image.height)
        canvas = Image.new("RGBA", (side, side), (0, 0, 0, 0))
        canvas.paste(image, ((side - image.width) // 2, (side - image.height) // 2))
        image = canvas
    return image.resize((size, size), Image.LANCZOS)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="PNG -> shadowsocks.ico + ssw128.png")
    parser.add_argument("source", type=Path, help="исходный PNG (256 px и больше)")
    parser.add_argument(
        "--repo",
        type=Path,
        default=Path(__file__).resolve().parent.parent,
        help="каталог checkout'а shadowsocks-windows",
    )
    args = parser.parse_args(argv)

    project = args.repo / "shadowsocks-csharp"
    if not (project / "shadowsocks-csharp.csproj").is_file():
        parser.error(f"не похоже на checkout shadowsocks-windows: {args.repo}")
    if not args.source.is_file():
        parser.error(f"нет файла: {args.source}")

    source = Image.open(args.source)
    if min(source.size) < 256:
        print(f"warning: {args.source} {source.size}, для 256 px будет апскейл", file=sys.stderr)

    ico_path = project / "shadowsocks.ico"
    png_path = project / "Resources" / "ssw128.png"

    frames = [square_rgba(source, size) for size in ICO_SIZES]
    frames[-1].save(ico_path, format="ICO", sizes=[(s, s) for s in ICO_SIZES])
    square_rgba(source, 128).save(png_path, format="PNG")

    for path in (ico_path, png_path):
        digest = hashlib.sha256(path.read_bytes()).hexdigest()[:16]
        print(f"{path}  {path.stat().st_size} B  sha256:{digest}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
