"""Build SpTrainer.dll from src/ against the SimplePlanes managed assemblies and BepInEx core.

Usage:
    python scripts/build.py

Environment:
    SIMPLEPLANES_DIR   Game install folder (default: standard Steam path)
    BEPINEX_CORE       Folder containing BepInEx.dll and 0Harmony.dll
                       (default: <SIMPLEPLANES_DIR>/BepInEx/core)
"""
import glob
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)

DEFAULT_GAME = r"D:\steam\steamapps\common\SimplePlanes"
GAME = os.environ.get("SIMPLEPLANES_DIR", DEFAULT_GAME)
MANAGED = os.path.join(GAME, "SimplePlanes_Data", "Managed")
CORE = os.environ.get("BEPINEX_CORE", os.path.join(GAME, "BepInEx", "core"))

CSC_candidates = [
    r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe",
    r"C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe",
]
OUT_DIR = os.path.join(ROOT, "dist")
OUT = os.path.join(OUT_DIR, "SpTrainer.dll")

UNITY_REFERENCE_NAMES = [
    "UnityEngine.CoreModule.dll",
    "UnityEngine.PhysicsModule.dll",
    "UnityEngine.IMGUIModule.dll",
    "UnityEngine.InputLegacyModule.dll",
    "UnityEngine.TextRenderingModule.dll",
    "UnityEngine.JSONSerializeModule.dll",
    "UnityEngine.dll",
    "netstandard.dll",
]
BEPINEX_REFERENCE_NAMES = ["BepInEx.dll", "0Harmony.dll"]


def find_csc():
    for path in CSC_candidates:
        if os.path.exists(path):
            return path
    sys.exit("error: csc.exe not found (install .NET Framework 4.x)")


def main():
    if not os.path.isdir(MANAGED):
        sys.exit("error: game assemblies not found at %s\n"
                 "       set SIMPLEPLANES_DIR to your SimplePlanes folder" % MANAGED)
    if not os.path.isdir(CORE):
        sys.exit("error: BepInEx core not found at %s\n"
                 "       set BEPINEX_CORE to your BepInEx\\core folder" % CORE)

    sources = sorted(glob.glob(os.path.join(ROOT, "src", "*.cs")))
    if not sources:
        sys.exit("error: no sources found in %s" % os.path.join(ROOT, "src"))

    refs = []
    for name in UNITY_REFERENCE_NAMES:
        path = os.path.join(MANAGED, name)
        if os.path.exists(path):
            refs.append("/r:" + path)
    for name in BEPINEX_REFERENCE_NAMES:
        path = os.path.join(CORE, name)
        if not os.path.exists(path):
            sys.exit("error: missing %s in %s" % (name, CORE))
        refs.append("/r:" + path)

    os.makedirs(OUT_DIR, exist_ok=True)

    cmd = [find_csc(), "/nologo", "/target:library", "/platform:x64", "/langversion:5",
           "/out:" + OUT, "/nowarn:0169,0414,0649,1591,0618,0162,0114"] + refs + sources
    result = subprocess.run(cmd, capture_output=True, text=True, encoding="gbk", errors="replace")
    if result.returncode != 0:
        print(result.stdout)
        print(result.stderr)
        sys.exit("BUILD FAILED (%d sources)" % len(sources))

    print("build ok: %s (%d bytes, %d sources)" % (OUT, os.path.getsize(OUT), len(sources)))


if __name__ == "__main__":
    main()
