"""Phase 2 live parametric 3D modeling test with checkpoint viewport screenshots."""

from __future__ import annotations

import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
if str(ROOT) not in sys.path:
    sys.path.insert(0, str(ROOT))

from mcp_server.bridge_client import get_bridge_client  # noqa: E402
from mcp_server.tools_session import capture_viewport_png  # noqa: E402


def main() -> int:
    c = get_bridge_client()
    cp_dir = ROOT / "output" / "checkpoints"
    out_part = str(ROOT / "output" / "Phase2_Parametric_Block.SLDPRT")

    try:
        print("=== 1. NEW PART ===")
        print(json.dumps(c.call("new_part"), indent=2))

        print("\n=== 2. SKETCH 1: 100x60 mm PARAMETRIC RECTANGLE + 20 mm MID-PLANE BOSS ===")
        c.call("sketch_start", {"plane": "front"})
        rect = c.call("sketch_rect", {"x1": 0, "y1": 0, "x2": 50, "y2": 30, "centered": True})
        segs = rect["segments"]
        print("Rect segments:", segs)
        # Add real parametric dimensions on top edge (100 mm) and right edge (60 mm)
        d1 = c.call("sketch_dimension", {"entities": [segs[0]], "value_mm": 100.0, "text_x": 0.0, "text_y": 45.0})
        d2 = c.call("sketch_dimension", {"entities": [segs[1]], "value_mm": 60.0, "text_x": 65.0, "text_y": 0.0})
        print("Dim 1:", d1, "Dim 2:", d2)
        boss = c.call("extrude_boss", {"depth_mm": 20.0, "end_condition": "mid_plane"})
        print("Boss result:", json.dumps(boss, indent=2))

        shot1 = capture_viewport_png(
            output_path=str(cp_dir / "phase2_cp1_base.png"),
            named_view="*Isometric",
            width=1400,
            height=900,
        )
        print("Checkpoint 1:", shot1["png_path"])

        print("\n=== 3. SKETCH 2: PARAMETRIC CENTER Ø30 mm + 4x Ø10 mm CORNER HOLES ===")
        c.call("sketch_start", {"face_point_mm": [0, 0, 10], "face_normal": [0, 0, 1]})
        center_c = c.call("sketch_circle", {"cx": 0, "cy": 0, "diameter_mm": 30.0})
        c.call("sketch_dimension", {"entities": [center_c["segment"]], "value_mm": 30.0, "text_x": 22.0, "text_y": 22.0})

        corner_coords = [(-38.0, -18.0), (38.0, -18.0), (38.0, 18.0), (-38.0, 18.0)]
        corner_segs = []
        for idx, (hx, hy) in enumerate(corner_coords):
            hc = c.call("sketch_circle", {"cx": hx, "cy": hy, "diameter_mm": 10.0})
            corner_segs.append(hc["segment"])
        c.call("sketch_dimension", {"entities": [corner_segs[0]], "value_mm": 10.0, "text_x": -52.0, "text_y": -28.0})
        for s in corner_segs[1:]:
            c.call("sketch_relation", {"entities": [corner_segs[0], s], "relation": "equal"})

        cut = c.call("extrude_cut", {"end_condition": "through_all_both"})
        print("Cut result:", json.dumps(cut, indent=2))

        shot2 = capture_viewport_png(
            output_path=str(cp_dir / "phase2_cp2_holes.png"),
            named_view="*Isometric",
            width=1400,
            height=900,
        )
        print("Checkpoint 2:", shot2["png_path"])

        print("\n=== 4. R6 mm OUTER VERTICAL FILLETS + 2x45° TOP EDGE CHAMFER + MATERIAL ===")
        fillet = c.call(
            "fillet",
            {
                "radius_mm": 6.0,
                "edges_near_mm": [[-50, -30, 0], [50, -30, 0], [50, 30, 0], [-50, 30, 0]],
            },
        )
        print("Fillet result:", json.dumps(fillet, indent=2))

        chamfer = c.call(
            "chamfer",
            {
                "distance_mm": 2.0,
                "angle_deg": 45.0,
                "edges_near_mm": [[0, 30, 10]],
            },
        )
        print("Chamfer result:", json.dumps(chamfer, indent=2))

        mat = c.call("set_material", {"material_name": "AISI 1045"})
        print("Material result:", json.dumps(mat, indent=2))

        saved = c.call("save_doc", {"output_path": out_part})
        print("Saved:", saved["saved_path"])

        inspected = c.call("inspect_part", {"file_path": "", "keep_open": True})
        print("\n=== 5. FINAL PART INSPECTION ===")
        print(json.dumps(inspected, ensure_ascii=False, indent=2))

        shot3 = capture_viewport_png(
            output_path=str(cp_dir / "phase2_cp3_final.png"),
            named_view="*Isometric",
            width=1400,
            height=900,
        )
        print("Checkpoint 3:", shot3["png_path"])
    finally:
        c.close()

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
