"""Decides from the app log and a device screenshot which badges are drawn: check.py android|ios <log> <screenshot.png>"""
import re, struct, sys, zlib

BADGES = {"A": (255, 0, 255), "B": (0, 255, 0), "C": (255, 128, 0), "D": (0, 255, 255),
          "E": (255, 255, 0), "F": (128, 0, 255), "G": (255, 0, 0)}
# What .NET MAUI 11.0.20 does today. True = the badge is on the screen.
EXPECTED = {
    "android": {"A": False, "B": True, "C": True, "D": True, "E": True, "F": False, "G": True},
    "ios": {name: True for name in BADGES},
}
MINIMUM_PIXELS = 500


def read_png(path):
    data = open(path, "rb").read()
    position, compressed = 8, b""
    while position < len(data):
        length, kind = struct.unpack(">I4s", data[position:position + 8])
        chunk = data[position + 8:position + 8 + length]
        if kind == b"IHDR":
            width, height, depth, color_type = struct.unpack(">IIBB", chunk[:10])
        elif kind == b"IDAT":
            compressed += chunk
        position += length + 12
    channels = {2: 3, 6: 4}[color_type]
    step = channels * depth // 8
    stride = width * step
    raw = zlib.decompress(compressed)
    previous = bytearray(stride)
    for y in range(height):
        start = y * (stride + 1)
        kind, row = raw[start], bytearray(raw[start + 1:start + 1 + stride])
        for i in range(stride):
            left = row[i - step] if i >= step else 0
            up = previous[i]
            corner = previous[i - step] if i >= step else 0
            if kind == 1:
                row[i] = (row[i] + left) & 255
            elif kind == 2:
                row[i] = (row[i] + up) & 255
            elif kind == 3:
                row[i] = (row[i] + (left + up) // 2) & 255
            elif kind == 4:
                estimate = left + up - corner
                nearest = min((left, up, corner), key=lambda value: abs(estimate - value))
                row[i] = (row[i] + nearest) & 255
        previous = row
        for x in range(0, stride, step):
            yield (row[x], row[x + depth // 8], row[x + 2 * depth // 8])


def main(platform, log_path, screenshot_path):
    log = open(log_path, encoding="utf-8", errors="replace").read()
    if "REPRO DONE" not in log:
        sys.exit("FAIL: the app did not finish its report")

    counts = dict.fromkeys(BADGES, 0)
    matches = {}
    for pixel in read_png(screenshot_path):
        if pixel not in matches:
            matches[pixel] = [name for name, color in BADGES.items()
                              if all(abs(a - b) <= 40 for a, b in zip(pixel, color))]
        for name in matches[pixel]:
            counts[name] += 1

    failed = False
    for name, expected in EXPECTED[platform].items():
        row = re.search(rf"REPRO ROW {name} .*?badgePlatform=(\d+(?:\.\d+)?)x(\d+(?:\.\d+)?)", log)
        if row is None:
            sys.exit(f"FAIL: no report for row {name}")
        has_size = float(row[1]) > 0 and float(row[2]) > 0
        drawn = counts[name] >= MINIMUM_PIXELS
        as_expected = drawn == expected and has_size == expected
        failed |= not as_expected
        print(f"row {name}: badge pixels={counts[name]} platform size={row[1]}x{row[2]} "
              f"-> {'drawn' if drawn else 'NOT DRAWN'} "
              f"(expected {'drawn' if expected else 'NOT DRAWN'}) {'ok' if as_expected else 'UNEXPECTED'}")

    if failed:
        sys.exit("FAIL: the result differs from what this repro expects")
    print("PASS: " + ("the bug shows: rows A and F are not drawn" if platform == "android" else "control is clean: every badge is drawn"))


main(*sys.argv[1:])
