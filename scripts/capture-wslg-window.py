"""Capture the WSLg window of a Linux GUI app as the user actually sees it, frame by frame.

Why this exists: under WSLg the app window is a RAIL remote window. XTest-injected input never
reaches it and reading the X window pixmap with XGetImage returns stale compositor buffers, so the
only trustworthy frames are grabbed on the Windows side.

How it is used for motion checks: the target walks a timeline on its own and writes the latest
event marker into its window title (see TinyPost.Avalonia.Tests Program `--live`); every grabbed
frame is stored together with the title read at the same moment, so frames are labelled without
any clock synchronisation. Frames are kept from 40 ms before each marker change until KEEP_MS
after it.

Usage (from the repository root, Windows side):
    python scripts/capture-wslg-window.py --out <dir> [--keep-ms 420] -- <command run inside WSL>

Example:
    python scripts/capture-wslg-window.py --out dist-motion/live \\
        -- "cd /mnt/d/Project/TinyPost/dist-motion && DISPLAY=:0 ./probe-linux/TinyPost.Avalonia.Tests --live /tmp/unused"

Writes <dir>/NNNN-<marker>+<offset>ms.png and <dir>/frames.json (file, tMs, marker, offsetMs).
"""
import argparse
import ctypes
import json
import os
import subprocess
import sys
import time
from ctypes import wintypes

from PIL import ImageGrab

parser = argparse.ArgumentParser(description="Capture a WSLg window frame by frame from the Windows side.")
parser.add_argument("--out", required=True, help="output directory for PNG frames and frames.json")
parser.add_argument("--distro", default="Ubuntu-24.04", help="WSL distribution name")
parser.add_argument("--title", default="TinyPost|evt=", help="substring of the window title to look for")
parser.add_argument("--start-marker", default="|evt=ready|", help="capture starts when the title contains this")
parser.add_argument("--done-marker", default="|evt=done|", help="capture ends shortly after the title contains this")
parser.add_argument("--content", default="1320x880+22+22",
                    help="client area inside the RAIL window rectangle: WIDTHxHEIGHT+LEFT+TOP (physical pixels)")
parser.add_argument("--keep-ms", type=int, default=420, help="keep frames up to this long after each marker change")
parser.add_argument("command", nargs=argparse.REMAINDER, help="-- <command run inside WSL via bash -lc>")
args = parser.parse_args()
command = args.command[1:] if args.command and args.command[0] == "--" else args.command
if not command:
    sys.exit("missing command after --")
width, height, offset_x, offset_y = (int(part) for part in args.content.replace("x", "+").split("+"))
os.makedirs(args.out, exist_ok=True)

user32 = ctypes.WinDLL("user32", use_last_error=True)
try:
    user32.SetProcessDpiAwarenessContext(ctypes.c_void_p(-4))  # physical pixels for the window rectangle and the grab
except AttributeError:
    user32.SetProcessDPIAware()
ENUMPROC = ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
user32.EnumWindows.argtypes = [ENUMPROC, wintypes.LPARAM]
user32.GetWindowTextW.argtypes = [wintypes.HWND, wintypes.LPWSTR, ctypes.c_int]
user32.GetWindowRect.argtypes = [wintypes.HWND, ctypes.POINTER(wintypes.RECT)]
user32.SetWindowPos.argtypes = [wintypes.HWND, wintypes.HWND, ctypes.c_int, ctypes.c_int, ctypes.c_int, ctypes.c_int, wintypes.UINT]
HWND_TOPMOST, HWND_NOTOPMOST = wintypes.HWND(-1), wintypes.HWND(-2)
SWP_FLAGS = 0x0001 | 0x0002 | 0x0010  # NOSIZE | NOMOVE | NOACTIVATE


def title_of(hwnd):
    buffer = ctypes.create_unicode_buffer(512)
    user32.GetWindowTextW(hwnd, buffer, 512)
    return buffer.value


def find_window(timeout):
    deadline = time.time() + timeout
    while time.time() < deadline:
        found = []

        @ENUMPROC
        def visit(hwnd, _):
            # WSLg RAIL window titles carry a prefix and a suffix: "[WARN:COPY MODE] <title> (<distro>)"
            if args.title in title_of(hwnd):
                found.append(hwnd)
            return True

        user32.EnumWindows(visit, 0)
        if found:
            return found[0]
        time.sleep(0.1)
    sys.exit("window with title %r not found" % args.title)


def marker_of(title):
    return title.split("|evt=")[1].split("|")[0] if "|evt=" in title else "unknown"


log = subprocess.Popen(["wsl.exe", "-d", args.distro, "--", "bash", "-lc", " ".join(command)],
                       stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
hwnd = None
kept, idle, index, start, current, marker_started, done_at = [], None, 0, None, None, 0, None
try:
    hwnd = find_window(40)
    # Keep it above the active window without stealing focus, so the grab sees the app and not another window.
    user32.SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_FLAGS)
    while args.start_marker not in title_of(hwnd):
        time.sleep(0.05)
    rect = wintypes.RECT()
    user32.GetWindowRect(hwnd, ctypes.byref(rect))
    box = (rect.left + offset_x, rect.top + offset_y, rect.left + offset_x + width, rect.top + offset_y + height)
    print("window rect:", box, "title:", title_of(hwnd))
    start = time.monotonic()
    while True:
        title = title_of(hwnd)
        t = int((time.monotonic() - start) * 1000)
        image = ImageGrab.grab(bbox=box, all_screens=True)
        marker = marker_of(title)
        if marker != current:
            if idle is not None:
                kept.append(idle)  # the last frame before the marker changed
            if args.done_marker in title:
                done_at = t
            current, marker_started = marker, t
        record = (index, t, marker, t - marker_started, image)
        index += 1
        idle = record
        if t - marker_started <= args.keep_ms:
            kept.append(record)
        if done_at is not None and t - done_at > 600:
            break
        if t > 45000:
            break
finally:
    if hwnd is not None:
        user32.SetWindowPos(hwnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_FLAGS)
    log.terminate()

manifest = []
for seq, t, marker, offset, image in kept:
    name = "%04d-%s+%dms.png" % (seq, marker, offset)
    image.convert("RGB").save(os.path.join(args.out, name))
    manifest.append({"file": name, "tMs": t, "marker": marker, "offsetMs": offset})
with open(os.path.join(args.out, "frames.json"), "w", encoding="utf-8") as handle:
    json.dump(manifest, handle, ensure_ascii=False, indent=1)
per_marker = {}
for item in manifest:
    per_marker.setdefault(item["marker"], []).append(item["offsetMs"])
print("frames kept:", len(manifest))
for marker, offsets in per_marker.items():
    print("  %-12s %2d frames, offsets ms: %s" % (marker, len(offsets), offsets[:16]))
