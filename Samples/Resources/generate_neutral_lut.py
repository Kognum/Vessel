#!/usr/bin/python3
"""Generate a neutral (identity) RGBA8 horizontal-strip 3D LUT PNG."""

import argparse
import struct
import zlib


def write_png_rgba8(path: str, width: int, height: int, rgba_bytes: bytes) -> None:
    def chunk(chunk_type: bytes, data: bytes) -> bytes:
        crc = zlib.crc32(chunk_type + data) & 0xFFFFFFFF
        return struct.pack(">I", len(data)) + chunk_type + data + struct.pack(">I", crc)

    raw_rows = bytearray()
    stride = width * 4
    for y in range(height):
        raw_rows.append(0)  # Filter type: None
        raw_rows.extend(rgba_bytes[y * stride : (y + 1) * stride])

    ihdr = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)  # 8-bit RGBA
    idat = zlib.compress(bytes(raw_rows), level=9)

    png = (
        b"\x89PNG\r\n\x1a\n"
        + chunk(b"IHDR", ihdr)
        + chunk(b"IDAT", idat)
        + chunk(b"IEND", b"")
    )
    with open(path, "wb") as f:
        f.write(png)


def generate_identity_lut(size: int) -> tuple[int, int, bytes]:
    if size < 2:
        raise ValueError("LUT size must be >= 2")

    width = size * size
    height = size
    scale = 255.0 / (size - 1)
    data = bytearray(width * height * 4)

    for g in range(height):
        g_byte = round(g * scale)
        row_offset = g * width * 4
        for b in range(size):
            b_byte = round(b * scale)
            slice_offset = row_offset + b * size * 4
            for r in range(size):
                idx = slice_offset + r * 4
                data[idx] = round(r * scale)
                data[idx + 1] = g_byte
                data[idx + 2] = b_byte
                data[idx + 3] = 255

    return width, height, bytes(data)


def main() -> None:
    parser = argparse.ArgumentParser(description="Generate a neutral 3D LUT PNG strip.")
    parser.add_argument("-s", "--size", type=int, default=32, help="Cube dimension N (default: 32 -> 1024x32)")
    parser.add_argument("-o", "--output", default="neutral_lut.png", help="Output PNG path")
    args = parser.parse_args()

    width, height, rgba = generate_identity_lut(args.size)
    write_png_rgba8(args.output, width, height, rgba)
    print(f"Wrote {args.output} ({width}x{height}, {args.size}x{args.size}x{args.size} RGBA8)")


if __name__ == "__main__":
    main()
