"""Live verification of Phase 3 Sheet Metal tools on user-supplied .SLDPRT parts.

Usage:
    python tests/test_sheet_metal_live.py path/to/part1.SLDPRT [path/to/part2.SLDPRT ...]
"""

from __future__ import annotations

import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
if str(ROOT) not in sys.path:
    sys.path.insert(0, str(ROOT))

from mcp_server.bridge_client import get_bridge_client  # noqa: E402
from mcp_server.tools_drawing import render_pdf_to_png  # noqa: E402

OUT = ROOT / "output"


def _resolve_targets(argv: list[str]) -> list[tuple[Path, str]]:
    targets: list[tuple[Path, str]] = []
    for raw in argv:
        p = Path(raw).resolve()
        if p.is_file():
            safe_stem = p.stem.replace(" ", "_")
            targets.append((p, f"SM_{safe_stem}"))
    return targets


def inspect_dxf_bbox(dxf_path: Path) -> dict:
    lines = dxf_path.read_text(encoding="latin-1", errors="ignore").splitlines()
    pairs = [(lines[i].strip(), lines[i + 1].strip()) for i in range(0, len(lines) - 1, 2)]
    in_ent = False
    cur = None
    xs, ys = [], []
    layers = {}
    ents = {}
    for code, val in pairs:
        if code == "2" and val == "ENTITIES":
            in_ent = True
            continue
        if in_ent and code == "0" and val == "ENDSEC":
            break
        if in_ent:
            if code == "0":
                cur = val
                ents[val] = ents.get(val, 0) + 1
            elif code == "8":
                layers[val] = layers.get(val, 0) + 1
            elif code in ("10", "11") and cur in ("LINE", "ARC", "CIRCLE", "LWPOLYLINE"):
                try:
                    xs.append(float(val))
                except ValueError:
                    pass
            elif code in ("20", "21") and cur in ("LINE", "ARC", "CIRCLE", "LWPOLYLINE"):
                try:
                    ys.append(float(val))
                except ValueError:
                    pass
    bbox = [round(max(xs) - min(xs), 2), round(max(ys) - min(ys), 2)] if xs and ys else [0, 0]
    return {"bbox_mm": bbox, "layers": layers, "entities": ents}


def main() -> int:
    targets = _resolve_targets(sys.argv[1:])
    if not targets:
        print(
            "No sheet-metal .SLDPRT files provided.\n"
            "Usage: python tests/test_sheet_metal_live.py path/to/sheet_metal_part.SLDPRT",
            flush=True,
        )
        return 0

    OUT.mkdir(parents=True, exist_ok=True)
    c = get_bridge_client()
    try:
        for part_path, base in targets:
            print(f"\n================ {base} ================", flush=True)
            sm = c.call("sm_inspect_bends", {"file_path": str(part_path)})
            print("InspectBends:", json.dumps(sm, ensure_ascii=False), flush=True)

            # 1. Fixed blank Landscape A3 (420 x 297 mm, no title block)
            sh = c.call("drawing_create_sheet", {"part_path": str(part_path), "sheet_size": "auto", "show_title_block": False})
            print("Sheet:", json.dumps(sh, ensure_ascii=False), flush=True)

            # 2. Formed orthographic views (auto-scaled to A3)
            vw = c.call("drawing_add_standard_views", {"part_path": str(part_path), "profile": "prismatic", "hidden_lines_visible": True})
            print("Views:", json.dumps(vw, ensure_ascii=False), flush=True)

            # 3. Clean orthographic dimensions BEFORE Isometric
            dm = c.call("drawing_auto_dimension", {"spacing_mm": 8.0, "add_centermarks": True, "add_centerlines": False})
            print("Dims:", json.dumps(dm, ensure_ascii=False), flush=True)

            # 4. Flat Pattern view with bend notes + R/K + blank header
            fp = c.call("drawing_add_flat_pattern", {"part_path": str(part_path), "show_bend_lines": True, "show_bend_notes": True})
            print("FlatPattern:", json.dumps(fp, ensure_ascii=False), flush=True)

            # 5. Shaded With Edges dimension-free Isometric (LAST!)
            iso = c.call("drawing_add_isometric", {"part_path": str(part_path)})
            print("Iso:", json.dumps(iso, ensure_ascii=False), flush=True)

            # 6. 8-item standard sheet metal production notes
            dxf_path = OUT / f"{base}.DXF"
            nt = c.call(
                "drawing_set_sheet_metal_notes",
                {
                    "part_name": base,
                    "thickness_mm": sm["thickness_mm"],
                    "bend_radius_mm": sm["bend_radius_mm"],
                    "k_factor": sm["k_factor"],
                    "material": f"Sheet {sm['thickness_mm']} Steel EN 10114",
                    "coating": "RAL 9016",
                    "dxf_filename": dxf_path.name,
                },
            )
            print("Notes:", json.dumps(nt, ensure_ascii=False), flush=True)

            # 7. Export SLDDRW + PDF + 200 DPI PNG
            drw_path = OUT / f"{base}.SLDDRW"
            pdf_path = OUT / f"{base}.pdf"
            png_path = OUT / f"{base}.png"
            exp = c.call("drawing_export", {"slddrw_path": str(drw_path), "pdf_path": str(pdf_path)})
            render_pdf_to_png(str(pdf_path), str(png_path), dpi=200)
            print("Export:", json.dumps(exp, ensure_ascii=False), flush=True)

            # 8. Export 1:1 Laser-Ready DXF (Layer 0, geometry only)
            dxf_res = c.call("export_flat_dxf", {"part_path": str(part_path), "output_dxf_path": str(dxf_path)})
            dxf_check = inspect_dxf_bbox(dxf_path)
            print("LaserDXF:", json.dumps({**dxf_res, **dxf_check}, ensure_ascii=False), flush=True)
    finally:
        c.close()

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
