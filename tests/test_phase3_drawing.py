"""Phase 3 live end-to-end test: ISO technical drawings per drawing_rules.md."""

from __future__ import annotations

import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
if str(ROOT) not in sys.path:
    sys.path.insert(0, str(ROOT))

from mcp_server.bridge_client import get_bridge_client  # noqa: E402
from mcp_server.tools_drawing import render_pdf_to_png  # noqa: E402

TEST_PARTS = [
    (str(ROOT / "output" / "Phase2_Parametric_Block.SLDPRT"), "Block_01", "auto"),
    (r"C:\Yeni klasör\mechanical-bench-vise-3d-cad-model-1.snapshot.1\Part1.SLDPRT", "Part1_ISO", "auto"),
    (r"C:\Yeni klasör\mechanical-bench-vise-3d-cad-model-1.snapshot.1\Part2.SLDPRT", "Part2_ISO", "auto"),
]


def main() -> int:
    c = get_bridge_client()
    out_dir = ROOT / "output"
    out_dir.mkdir(parents=True, exist_ok=True)

    try:
        for part_path, base_name, sheet_sz in TEST_PARTS:
            if not Path(part_path).is_file():
                print(f"SKIP (not found): {part_path}")
                continue

            print(f"\n================ {base_name} ================")
            info = c.call("inspect_part", {"file_path": part_path, "keep_open": False})
            sheet = c.call("drawing_create_sheet", {"part_path": part_path, "sheet_size": sheet_sz})
            print("Sheet:", json.dumps(sheet, ensure_ascii=False))

            views = c.call(
                "drawing_add_standard_views",
                {"part_path": part_path, "profile": "auto", "hidden_lines_visible": True},
            )
            print("Views:", json.dumps(views, ensure_ascii=False))

            dims = c.call(
                "drawing_auto_dimension",
                {"spacing_mm": 8.0, "add_centermarks": True, "add_centerlines": True},
            )
            print("Dims:", json.dumps(dims, ensure_ascii=False))

            iso = c.call("drawing_add_isometric", {"part_path": part_path})
            print("Iso:", json.dumps(iso, ensure_ascii=False))

            meta = c.call(
                "drawing_set_metadata",
                {
                    "title": info["title"],
                    "material": info["material"],
                    "weight": f"{info['mass_g']:.1f} g",
                    "scale": views["sheet_scale"],
                    "general_tolerance": "ISO 2768-mK",
                    "surface_roughness": "Ra 3,2 (Ra 0,8)",
                },
            )
            print("Meta:", json.dumps(meta, ensure_ascii=False))

            drw_path = str(out_dir / f"{base_name}.SLDDRW")
            pdf_path = str(out_dir / f"{base_name}.pdf")
            png_path = str(out_dir / f"{base_name}.png")
            exp = c.call("drawing_export", {"slddrw_path": drw_path, "pdf_path": pdf_path})
            render_pdf_to_png(pdf_path, png_path, dpi=200)
            exp["png_path"] = png_path
            print("Export:", json.dumps(exp, ensure_ascii=False))
    finally:
        c.close()

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
