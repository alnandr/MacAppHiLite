# Read by dmgbuild. Coordinates are in Finder points relative to the top left.
from pathlib import Path

stage = Path(defines["stage"])
files = [str(stage / "AppHiLite.app")]
symlinks = {"Applications": "/Applications"}
icon = str(stage / "AppHiLite.app/Contents/Resources/AppHiLite.icns")
background = str(stage / "install.png")
window_rect = ((180, 150), (600, 360))
icon_size = 114
text_size = 14
icon_locations = {"AppHiLite.app": (150, 180), "Applications": (450, 180)}
