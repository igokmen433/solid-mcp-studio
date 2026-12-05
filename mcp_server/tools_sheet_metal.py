"""Python MCP tool registration for Phase 3 Sheet Metal (3D + Flat Pattern Drawing + 1:1 Laser DXF)."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

from .bridge_client import PROJECT_ROOT, get_bridge_client

OUTPUT_DIR = PROJECT_ROOT / "output"


def _ok(data: Any) -> str:
    return json.dumps({"ok": True, "data": data}, ensure_ascii=False, indent=2)


def _err(exc: Exception) -> str:
    return json.dumps({"ok": False, "error": str(exc)}, ensure_ascii=False, indent=2)


def register_sheet_metal_tools(mcp: Any) -> None:
    """Register all 8 Sheet Metal 3D, Flat Pattern drawing, and 1:1 Laser DXF tools on `mcp`."""

    @mcp.tool()
    def sw_sm_base_flange(
        thickness_mm: float,
        bend_radius_mm: float,
        k_factor: float = 0.47,
        reverse_dir: bool = False,
    ) -> str:
        """Create a 3D Sheet Metal Base Flange from the active/latest closed sketch (mm, K-factor default 0.47)."""
        try:
            return _ok(
                get_bridge_client().call(
                    "sm_base_flange",
                    {
                        "thickness_mm": thickness_mm,
                        "bend_radius_mm": bend_radius_mm,
                        "k_factor": k_factor,
                        "reverse_dir": reverse_dir,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_sm_edge_flange(
        edges_near_mm: list[list[float]],
        length_mm: float,
        angle_deg: float = 90.0,
        radius_mm: float = 0.0,
        flip_dir: bool = False,
    ) -> str:
        """Add a 3D Sheet Metal Edge Flange to edges nearest edges_near_mm [[x,y,z], ...] (mm, deg)."""
        try:
            return _ok(
                get_bridge_client().call(
                    "sm_edge_flange",
                    {
                        "edges_near_mm": edges_near_mm,
                        "length_mm": length_mm,
                        "angle_deg": angle_deg,
                        "radius_mm": radius_mm,
                        "flip_dir": flip_dir,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_sm_hem(
        edges_near_mm: list[list[float]],
        hem_type: str = "closed",
        length_mm: float = 10.0,
        gap_mm: float = 0.0,
        flip_dir: bool = False,
    ) -> str:
        """Add a 3D Sheet Metal Hem (180-deg edge fold: 'closed', 'open', 'teardrop', 'rolled')."""
        try:
            return _ok(
                get_bridge_client().call(
                    "sm_hem",
                    {
                        "edges_near_mm": edges_near_mm,
                        "hem_type": hem_type,
                        "length_mm": length_mm,
                        "gap_mm": gap_mm,
                        "flip_dir": flip_dir,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_sm_set_flat_state(flatten: bool = True) -> str:
        """Flatten (flatten=True) or fold back (flatten=False) the active 3D sheet metal part live in SolidWorks."""
        try:
            return _ok(get_bridge_client().call("sm_set_flat_state", {"flatten": flatten}))
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_sm_inspect_bends(file_path: str = "") -> str:
        """Inspect a sheet metal part to read thickness_mm, bend_radius_mm, k_factor, bend_feature_count,
        folded_bbox_mm, and exact flat_blank_mm [L, W].
        """
        try:
            return _ok(get_bridge_client().call("sm_inspect_bends", {"file_path": file_path}))
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_drawing_add_flat_pattern(
        part_path: str = "",
        show_bend_lines: bool = True,
        show_bend_notes: bool = True,
        place_x_mm: float = 0.0,
        place_y_mm: float = 0.0,
    ) -> str:
        """Add a Sheet Metal Flat Pattern view to the active Landscape A3 drawing with bend lines,
        Up/Down bend notes, center marks, and 'ACINIM R=... K=... | KESIM ZARFI: L x W mm' header.
        """
        try:
            return _ok(
                get_bridge_client().call(
                    "drawing_add_flat_pattern",
                    {
                        "part_path": part_path,
                        "show_bend_lines": show_bend_lines,
                        "show_bend_notes": show_bend_notes,
                        "place_x_mm": place_x_mm,
                        "place_y_mm": place_y_mm,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_drawing_set_sheet_metal_notes(
        part_name: str = "",
        thickness_mm: float = 2.0,
        bend_radius_mm: float = 2.0,
        k_factor: float = 0.47,
        material: str = "",
        coating: str = "",
        dxf_filename: str = "",
    ) -> str:
        """Place the standardized 8-item Sheet Metal production notes block on the active drawing."""
        try:
            return _ok(
                get_bridge_client().call(
                    "drawing_set_sheet_metal_notes",
                    {
                        "part_name": part_name,
                        "thickness_mm": thickness_mm,
                        "bend_radius_mm": bend_radius_mm,
                        "k_factor": k_factor,
                        "material": material,
                        "coating": coating,
                        "dxf_filename": dxf_filename,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_export_flat_dxf(part_path: str = "", output_dxf_path: str = "") -> str:
        """Export a 1:1 laser-ready Flat Pattern .DXF (Layer 0 pure cut geometry, NO bend lines, NO text/dimensions)."""
        try:
            out_dxf = output_dxf_path
            if out_dxf:
                out_dxf = str(Path(out_dxf).resolve())
            else:
                stem = Path(part_path).stem if part_path else "FlatPattern"
                OUTPUT_DIR.mkdir(parents=True, exist_ok=True)
                out_dxf = str((OUTPUT_DIR / f"{stem}.DXF").resolve())
            resolved_part = str(Path(part_path).resolve()) if part_path else ""
            return _ok(
                get_bridge_client().call(
                    "export_flat_dxf",
                    {"part_path": resolved_part, "output_dxf_path": out_dxf},
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)
