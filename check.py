"""Decides from the app log and a screenshot which rows are wrong: check.py android|ios|android-net11|fixed <log> <screenshot.png>"""
import re, struct, sys, zlib

# row: (color on the screen, control row with the same content in a Grid)
ROWS = {
    "text": ((255, 0, 255), "text-grid"), "text-grid": ((0, 255, 0), None),
    "tag": ((255, 128, 0), "tag-grid"), "tag-grid": ((0, 255, 255), None),
    "first": ((255, 0, 0), "first-grid"), "first-grid": ((0, 0, 255), None),
    "absolute-code": ((128, 0, 255), "absolute-grid"), "absolute-xaml": ((255, 255, 0), "absolute-grid"),
    "absolute-grid": ((0, 128, 128), None),
    "button": ((255, 192, 203), "button-grid"), "button-grid": ((144, 238, 144), None),
}
# The rows that are wrong today, for each platform. "button" is about the background of the nested layout and the tap.
WRONG = {
    "android": {"text", "tag", "first", "absolute-code", "button"},
    "ios": {"button"},
    "android-net11": {"text", "tag", "first", "absolute-code", "absolute-xaml", "button"},
    "fixed": set(),
}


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


def main(expected, log_path, screenshot_path):
    log = open(log_path, encoding="utf-8", errors="replace").read()
    if "REPRO DONE" not in log:
        sys.exit("FAIL: the app did not finish its report")

    counts = dict.fromkeys(ROWS, 0)
    matches = {}
    for pixel in read_png(screenshot_path):
        if pixel not in matches:
            matches[pixel] = [name for name, (color, _) in ROWS.items()
                              if all(abs(a - b) <= 30 for a, b in zip(pixel, color))]
        for name in matches[pixel]:
            counts[name] += 1

    failed = False
    for name, (_, control) in ROWS.items():
        if control is None:
            if counts[name] < 1000:
                sys.exit(f"FAIL: the control row {name} is not drawn")
            continue
        drawn = counts[name] >= 0.8 * counts[control]
        details = f"pixels={counts[name]} control={counts[control]}"
        if name == "button":
            tapped = f"REPRO CLICKED {name}\n" in log
            details += f" tap={'arrives' if tapped else 'LOST'}"
            if tapped != drawn or f"REPRO CLICKED {control}\n" not in log:
                sys.exit(f"FAIL: unexpected tap result for {name}: {details}")
        as_expected = drawn != (name in WRONG[expected])
        failed |= not as_expected
        print(f"{name:14} {'same as the control' if drawn else 'WRONG':20} {details} {'' if as_expected else '<- UNEXPECTED'}".rstrip())

    if failed:
        sys.exit(f"FAIL: the result differs from what this repro expects for {expected}")
    print(f"PASS: wrong rows are exactly the expected ones for {expected}: {', '.join(sorted(WRONG[expected])) or 'none'}")


main(*sys.argv[1:])
