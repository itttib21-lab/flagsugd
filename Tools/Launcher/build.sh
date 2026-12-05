#!/usr/bin/env sh
set -eu

cd "$(dirname "$0")/../.."

if ! command -v zig >/dev/null 2>&1; then
    echo "Zig compiler not found. Install ziglang or adjust this script to use your Zig path." >&2
    exit 1
fi

zig cc \
    -target x86_64-windows-gnu \
    -O2 \
    -s \
    -static \
    -municode \
    -Wl,--subsystem,windows \
    Tools/Launcher/main.c \
    -o ToiletCityLauncher.exe \
    -luser32 \
    -lshell32 \
    -lole32

echo "Built ToiletCityLauncher.exe"
