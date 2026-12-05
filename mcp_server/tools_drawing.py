"""Python MCP tool registration for Phase 3 production ISO technical drawings."""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

import pymupdf

from .bridge_client import PROJECT_ROOT, get_bridge_client

RULES_PATH = PROJECT_ROOT / "rules" / "drawing_rules.md"
OUTPUT_DIR = PROJECT_ROOT / "output"


def _ok(data: Any) -> str:
    return json.dumps({"ok": True, "data": data}, ensure_ascii=False, indent=2)


def _err(exc: Exception) -> str:
    return json.dumps({"ok": False, "error": str(exc)}, ensure_ascii=False, indent=2)


def render_pdf_to_png(pdf_path: str, png_path: str, dpi: int = 200) -> str:
    """Render page 1 of an exported technical drawing PDF to a crisp PNG preview."""
    doc = pymupdf.open(pdf_path)
    try:
        if len(doc) == 0:
            raise RuntimeError(f"Exported PDF has 0 pages: {pdf_path}")
        page = doc[0]
        zoom = dpi / 72.0
        pix = page.get_pixmap(matrix=pymupdf.Matrix(zoom, zoom), alpha=False)
        Path(png_path).parent.mkdir(parents=True, exist_ok=True)
        pix.save(png_path)
    finally:
        doc.close()
    return png_path


def register_drawing_tools(mcp: Any) -> None:
    """Register all Phase 3 ISO technical drawing tools on `mcp`."""

    @mcp.tool()
    def sw_get_drawing_rules() -> str:
        """Read rules/drawing_rules.md (TS/ISO golden reference drawing rules).
        Call this before creating any technical drawing so all views, sections, details,
        dimensions, and Shaded With Edges isometric rules are strictly followed.
        """
        if not RULES_PATH.is_file():
            return json.dumps({"ok": False, "error": f"Rules file not found: {RULES_PATH}"}, ensure_ascii=False)
        return RULES_PATH.read_text(encoding="utf-8")

    @mcp.tool()
    def sw_drawing_create_sheet(
        part_path: str = "",
        sheet_size: str = "auto",
        scale_num: float = 0.0,
        scale_den: float = 0.0,
        show_title_block: bool = False,
    ) -> str:
        """Create a new live ISO First Angle Projection drawing (.SLDDRW) in Landscape A3 (or A2/A1/A4).
        Defaults to a clean sheet WITHOUT title-block table (show_title_block=False) unless explicitly requested.
        IMPORTANT: Do NOT call this again to fix dimension or layout issues — edit the existing open drawing in-place.
        """
        try:
            return _ok(
                get_bridge_client().call(
                    "drawing_create_sheet",
                    {
                        "part_path": part_path,
                        "sheet_size": sheet_size,
                        "scale_num": scale_num,
                        "scale_den": scale_den,
                        "show_title_block": show_title_block,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_drawing_add_standard_views(
        part_path: str = "",
        profile: str = "auto",
        hidden_lines_visible: bool = True,
    ) -> str:
        """Place profile-aware orthographic views (Top-Left Front, Top-Right Left, Bottom-Left Top;
        or horizontal shaft / flange / sheet metal layout) with real GetOutline fit & scale-down loop.
        Always call BEFORE selective dimensioning (sw_drawing_inspect_view + sw_drawing_add_dimension) and sw_drawing_add_isometric.
        """
        try:
            return _ok(
                get_bridge_client().call(
                    "drawing_add_standard_views",
                    {
                        "part_path": part_path,
                        "profile": profile,
                        "hidden_lines_visible": hidden_lines_visible,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_drawing_add_section_view(
        parent_view: str = "",
        orientation: str = "vertical",
        offset_mm: float = 0.0,
        label: str = "A",
        place_x_mm: float = 0.0,
        place_y_mm: float = 0.0,
    ) -> str:
        """Create an ISO Section View (KESIT A-A, Hidden Lines Removed + clean hatching) from parent_view."""
        try:
            return _ok(
                get_bridge_client().call(
                    "drawing_add_section_view",
                    {
                        "parent_view": parent_view,
                        "orientation": orientation,
                        "offset_mm": offset_mm,
                        "label": label,
                        "place_x_mm": place_x_mm,
                        "place_y_mm": place_y_mm,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_drawing_add_detail_view(
        parent_view: str = "",
        center_x_mm: float = 0.0,
        center_y_mm: float = 0.0,
        radius_mm: float = 10.0,
        scale_num: float = 2.0,
        scale_den: float = 1.0,
        label: str = "X",
        place_x_mm: float = 0.0,
        place_y_mm: float = 0.0,
    ) -> str:
        """Create an enlarged ISO Detail View (DETAY X OLCEK 2:1 / 5:1) for center holes, grooves, or small fillets."""
        try:
            return _ok(
                get_bridge_client().call(
                    "drawing_add_detail_view",
                    {
                        "parent_view": parent_view,
                        "center_x_mm": center_x_mm,
                        "center_y_mm": center_y_mm,
                        "radius_mm": radius_mm,
                        "scale_num": scale_num,
                        "scale_den": scale_den,
                        "label": label,
                        "place_x_mm": place_x_mm,
                        "place_y_mm": place_y_mm,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_drawing_auto_dimension(
        spacing_mm: float = 8.0,
        add_centermarks: bool = True,
        add_centerlines: bool = True,
    ) -> str:
        """OPTIONAL / AVOID BY DEFAULT: Bulk-inserts model annotations via InsertModelAnnotations3, which often dumps
        excessive, cluttered, and overlapping sketch dimensions onto views.
        PREFERRED WORKFLOW: Do NOT call this by default; instead inspect each view with sw_drawing_inspect_view and
        place only essential manufacturing dimensions cleanly one-by-one using sw_drawing_add_dimension.
        """
        try:
            return _ok(
                get_bridge_client().call(
                    "drawing_auto_dimension",
                    {
                        "spacing_mm": spacing_mm,
                        "add_centermarks": add_centermarks,
                        "add_centerlines": add_centerlines,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_drawing_add_isometric(
        part_path: str = "",
        place_x_mm: float = 0.0,
        place_y_mm: float = 0.0,
    ) -> str:
        """Add the Isometric view LAST in the bottom-right space above the title block.
        MANDATORY RULE: Always Shaded With Edges (SetDisplayMode4 mode=3) and dimension-free, with balanced scale.
        """
        try:
            return _ok(
                get_bridge_client().call(
                    "drawing_add_isometric",
                    {
                        "part_path": part_path,
                        "place_x_mm": place_x_mm,
                        "place_y_mm": place_y_mm,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_drawing_list_annotations(view_name: str = "") -> str:
        """List all display dimensions on the drawing (or specific view) with index, value_mm, and (x_mm, y_mm)."""
        try:
            return _ok(get_bridge_client().call("drawing_list_annotations", {"view_name": view_name}))
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_drawing_move_annotation(
        view_name: str,
        annotation_index: int,
        x_mm: float,
        y_mm: float,
    ) -> str:
        """Surgically move a single overlapping dimension to (x_mm, y_mm) without rebuilding the drawing."""
        try:
            return _ok(
                get_bridge_client().call(
                    "drawing_move_annotation",
                    {
                        "view_name": view_name,
                        "annotation_index": annotation_index,
                        "x_mm": x_mm,
                        "y_mm": y_mm,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_drawing_delete_annotation(view_name: str, annotation_index: int) -> str:
        """Surgically delete a single redundant or cluttered dimension by its view_name and annotation_index."""
        try:
            return _ok(
                get_bridge_client().call(
                    "drawing_delete_annotation",
                    {"view_name": view_name, "annotation_index": annotation_index},
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_drawing_set_metadata(
        title: str = "",
        material: str = "",
        weight: str = "",
        scale: str = "",
        general_tolerance: str = "ISO 2768-mK",
        surface_roughness: str = "Ra 3,2 (Ra 0,8)",
        manufacturing_notes: str = "",
    ) -> str:
        """Populate title-block Custom Properties (with length-overflow guard) and place a clean Turkish
        production notes block (General Tolerance, Surface Roughness, Deburr/Break Sharp Edges).
        """
        try:
            return _ok(
                get_bridge_client().call(
                    "drawing_set_metadata",
                    {
                        "title": title,
                        "material": material,
                        "weight": weight,
                        "scale": scale,
                        "general_tolerance": general_tolerance,
                        "surface_roughness": surface_roughness,
                        "manufacturing_notes": manufacturing_notes,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_drawing_export(
        output_dir: str = "",
        base_name: str = "Drawing1",
        export_pdf: bool = True,
        export_png: bool = True,
        dpi: int = 200,
    ) -> str:
        """Save the active drawing as .SLDDRW, export .PDF, and render a 200 DPI .PNG preview for Vision Self-Check."""
        try:
            out_root = (Path(output_dir) if output_dir else OUTPUT_DIR).resolve()
            out_root.mkdir(parents=True, exist_ok=True)
            stem = Path(base_name).stem or "Drawing1"
            slddrw_path = str(out_root / f"{stem}.SLDDRW")
            pdf_path = str(out_root / f"{stem}.pdf") if (export_pdf or export_png) else ""
            png_path = str(out_root / f"{stem}.png") if export_png else ""

            res = get_bridge_client().call(
                "drawing_export",
                {"slddrw_path": slddrw_path, "pdf_path": pdf_path},
            )
            if export_png and pdf_path:
                render_pdf_to_png(pdf_path, png_path, dpi=dpi)
                res["png_path"] = png_path
            return _ok(res)
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_drawing_inspect_view(view_name: str = "") -> str:
        """Inspect a drawing view's measurable visible topology (horizontal/vertical edges, full circles, arcs)
        with indexed coordinates in sheet mm so missing manufacturing dimensions can be added surgically.
        """
        try:
            return _ok(get_bridge_client().call("drawing_inspect_view", {"view_name": view_name}))
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_drawing_add_dimension(
        view_name: str,
        entity1_type: str,
        entity1_index: int,
        entity2_type: str = "",
        entity2_index: int = -1,
        text_x_mm: float = 0.0,
        text_y_mm: float = 0.0,
        prefix: str = "",
        suffix: str = "",
    ) -> str:
        """Surgically add a single dimension to a drawing view using entity indices from sw_drawing_inspect_view.
        entity_type: 'horizontal', 'vertical', 'circle', or 'arc'. Pass entity2_* for edge-to-edge or hole-to-hole distance.
        """
        try:
            return _ok(
                get_bridge_client().call(
                    "drawing_add_dimension",
                    {
                        "view_name": view_name,
                        "entity1_type": entity1_type,
                        "entity1_index": entity1_index,
                        "entity2_type": entity2_type,
                        "entity2_index": entity2_index,
                        "text_x_mm": text_x_mm,
                        "text_y_mm": text_y_mm,
                        "prefix": prefix,
                        "suffix": suffix,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_drawing_add_note(
        text: str,
        view_name: str = "",
        text_x_mm: float = 0.0,
        text_y_mm: float = 0.0,
    ) -> str:
        """Place a clean text note (e.g. bend callout 'YUKARI 90° R1,5' or thickness 's=1,5*') on a drawing view or sheet."""
        try:
            return _ok(
                get_bridge_client().call(
                    "drawing_add_note",
                    {
                        "view_name": view_name,
                        "text": text,
                        "text_x_mm": text_x_mm,
                        "text_y_mm": text_y_mm,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)
