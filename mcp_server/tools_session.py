"""Session, document, inspection, and live viewport screenshot helpers."""

from __future__ import annotations

import datetime
import os
from pathlib import Path
from typing import Any

from PIL import Image

from .bridge_client import PROJECT_ROOT, get_bridge_client

OUTPUT_DIR = PROJECT_ROOT / "output"
CHECKPOINTS_DIR = OUTPUT_DIR / "checkpoints"


def capture_viewport_png(
    output_path: str = "",
    named_view: str = "",
    width: int = 1600,
    height: int = 1000,
) -> dict[str, Any]:
    """Capture the live SolidWorks viewport via SaveBMP and convert to crisp PNG."""
    CHECKPOINTS_DIR.mkdir(parents=True, exist_ok=True)
    if output_path:
        png_path = Path(output_path).resolve()
        png_path.parent.mkdir(parents=True, exist_ok=True)
    else:
        ts = datetime.datetime.now().strftime("%Y%m%d_%H%M%S")
        suffix = f"_{named_view.strip('* ')}" if named_view else ""
        png_path = CHECKPOINTS_DIR / f"viewport_{ts}{suffix}.png"

    bmp_path = png_path.with_name(f"{png_path.stem}_tmp.bmp") if png_path.suffix.lower() == ".bmp" else png_path.with_suffix(".bmp")
    client = get_bridge_client()
    raw = client.call(
        "capture_viewport",
        {
            "bmp_path": str(bmp_path),
            "width": width,
            "height": height,
            "named_view": named_view,
        },
    )

    with Image.open(bmp_path) as img:
        img.save(png_path, format="PNG", optimize=True)

    try:
        os.remove(bmp_path)
    except OSError:
        pass

    return {
        "png_path": str(png_path),
        "width": raw.get("width", width),
        "height": raw.get("height", height),
        "named_view": raw.get("named_view", named_view),
        "document": raw.get("document", {}),
    }
