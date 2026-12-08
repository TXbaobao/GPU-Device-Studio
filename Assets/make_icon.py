"""生成 app.ico（纯 Python，无第三方依赖）：蓝色圆角底 + 白色双风扇显卡图形。

- 4x4 超采样抗锯齿
- 尺寸 16/20/24/32/48/128/256，128 与 256 用 PNG 压缩条目控制体积
- 同时导出 PNG 预览（仅用于肉眼检查）
"""

import math
import os
import struct
import zlib

OUT_DIR = os.path.dirname(os.path.abspath(__file__))
SIZES = [16, 20, 24, 32, 48, 128, 256]
PNG_SIZES = {128, 256}
SS = 4

BG_TOP = (0x5E, 0x8C, 0xFF)
BG_BOTTOM = (0x2C, 0x52, 0xCC)
CARD = (0xF4, 0xF8, 0xFF)
FAN = (0x2A, 0x50, 0xC8)
HUB = (0xF4, 0xF8, 0xFF)

FAN_R = 0.112
HUB_R = 0.030
BLADE_IN = 0.040
BLADE_OUT = 0.100
BLADE_HALF = 0.0072
BLADE_SWIRL = 34.0  # 叶片后掠角度，做出风扇的弧线感
BLADE_COUNT = 5


def sd_round_box(px, py, cx, cy, hw, hh, r):
    dx = abs(px - cx) - (hw - r)
    dy = abs(py - cy) - (hh - r)
    ax, ay = max(dx, 0.0), max(dy, 0.0)
    return math.hypot(ax, ay) + min(max(dx, dy), 0.0) - r


def lerp(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


def in_fan(u, v, cx, cy, size):
    """风扇：蓝色盘 + 白色轮毂 + 5 片白色叶片（小尺寸省略叶片）。"""
    dx, dy = u - cx, v - cy
    r = math.hypot(dx, dy)
    if r > FAN_R:
        return None
    if r <= HUB_R:
        return HUB
    if size >= 40 and BLADE_IN <= r <= BLADE_OUT:
        angle = math.degrees(math.atan2(dy, dx)) % 360.0
        swirl = BLADE_SWIRL * (r - BLADE_IN) / (BLADE_OUT - BLADE_IN)
        for k in range(BLADE_COUNT):
            target = (20.0 + k * (360.0 / BLADE_COUNT) + swirl) % 360.0
            delta = abs((angle - target + 180.0) % 360.0 - 180.0)
            if math.radians(delta) * r < BLADE_HALF:
                return CARD
    return FAN


def sample(u, v, size):
    # 底板
    if sd_round_box(u, v, 0.5, 0.5, 0.47, 0.47, 0.21) > 0:
        return None

    color = lerp(BG_TOP, BG_BOTTOM, min(1.0, max(0.0, (v - 0.03) / 0.94)))

    if size >= 48 and v < 0.10 and 0.18 < u < 0.82:
        k = 1.0 - (v - 0.03) / 0.07
        if k > 0:
            color = lerp(color, (0xFF, 0xFF, 0xFF), 0.16 * k)

    # 挡板
    if sd_round_box(u, v, 0.146, 0.500, 0.028, 0.208, 0.010) <= 0:
        return CARD

    # 金手指（下方 3 段）
    if 0.662 <= v <= 0.706:
        for cx in (0.320, 0.452, 0.584):
            if sd_round_box(u, v, cx, 0.684, 0.026, 0.022, 0.008) <= 0:
                return CARD

    # 显卡本体
    if sd_round_box(u, v, 0.515, 0.485, 0.335, 0.165, 0.045) <= 0:
        for cx in (0.375, 0.655):
            fan = in_fan(u, v, cx, 0.485, size)
            if fan is not None:
                return fan
        return CARD

    return color


def render(size):
    buf = bytearray()
    step = 1.0 / (size * SS)
    for y in range(size):
        row = bytearray()
        for x in range(size):
            acc_r = acc_g = acc_b = 0.0
            hits = 0
            for sy in range(SS):
                for sx in range(SS):
                    u = (x * SS + sx + 0.5) * step
                    v = (y * SS + sy + 0.5) * step
                    c = sample(u, v, size)
                    if c is not None:
                        acc_r += c[0]
                        acc_g += c[1]
                        acc_b += c[2]
                        hits += 1
            total = SS * SS
            if hits == 0:
                row += b"\x00\x00\x00\x00"
            else:
                alpha = int(round(255 * hits / total))
                row += bytes((
                    int(round(acc_b / hits)),
                    int(round(acc_g / hits)),
                    int(round(acc_r / hits)),
                    alpha))
        buf += row
    stride = size * 4
    rows = [bytes(buf[i * stride:(i + 1) * stride]) for i in range(size)]
    return b"".join(reversed(rows))


def dib(size):
    pixels = render(size)
    header = struct.pack(
        "<IiiHHIIiiII",
        40, size, size * 2, 1, 32, 0, len(pixels), 0, 0, 0, 0)
    mask_stride = ((size + 31) // 32) * 4
    return header + pixels + (b"\x00" * (mask_stride * size))


def png(size):
    pixels = render(size)
    stride = size * 4
    raw = bytearray()
    for y in range(size):
        flipped = pixels[(size - 1 - y) * stride:(size - y) * stride]
        raw.append(0)
        for i in range(0, len(flipped), 4):
            b, g, r, a = flipped[i], flipped[i + 1], flipped[i + 2], flipped[i + 3]
            raw += bytes((r, g, b, a))

    def chunk(tag, data):
        return (struct.pack(">I", len(data)) + tag + data
                + struct.pack(">I", zlib.crc32(tag + data) & 0xFFFFFFFF))

    ihdr = struct.pack(">IIBBBBB", size, size, 8, 6, 0, 0, 0)
    return (b"\x89PNG\r\n\x1a\n"
            + chunk(b"IHDR", ihdr)
            + chunk(b"IDAT", zlib.compress(bytes(raw), 9))
            + chunk(b"IEND", b""))


def main():
    images = [(s, png(s) if s in PNG_SIZES else dib(s)) for s in SIZES]

    out = bytearray(struct.pack("<HHH", 0, 1, len(images)))
    offset = 6 + 16 * len(images)
    for size, data in images:
        out += struct.pack(
            "<BBBBHHII",
            0 if size >= 256 else size,
            0 if size >= 256 else size,
            0, 0, 1, 32, len(data), offset)
        offset += len(data)
    for _, data in images:
        out += data

    ico_path = os.path.join(OUT_DIR, "app.ico")
    with open(ico_path, "wb") as f:
        f.write(bytes(out))

    for s in (256, 48, 32):
        with open(os.path.join(OUT_DIR, "preview_%d.png" % s), "wb") as f:
            f.write(png(s))

    print("ico:", ico_path, len(out), "bytes")


if __name__ == "__main__":
    main()
