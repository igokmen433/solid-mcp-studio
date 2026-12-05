"""Python MCP tool registration for Phase 2 live parametric 3D modeling."""

from __future__ import annotations

import json
from typing import Any

from .bridge_client import get_bridge_client


def _ok(data: Any) -> str:
    return json.dumps({"ok": True, "data": data}, ensure_ascii=False, indent=2)


def _err(exc: Exception) -> str:
    return json.dumps({"ok": False, "error": str(exc)}, ensure_ascii=False, indent=2)


def register_modeling_tools(mcp: Any) -> None:
    """Register all Phase 2 sketch, dimension, relation, and solid feature tools on `mcp`."""

    @mcp.tool()
    def sw_sketch_start(
        plane: str = "front",
        face_point_mm: list[float] | None = None,
        face_normal: list[float] | None = None,
    ) -> str:
        """Start a 2D sketch on a reference plane ('front', 'top', 'right' - language-independent)
        or on a planar solid face nearest to face_point_mm [x, y, z] (in mm).
        """
        try:
            params: dict[str, Any] = {"plane": plane}
            if face_point_mm is not None:
                params["face_point_mm"] = face_point_mm
            if face_normal is not None:
                params["face_normal"] = face_normal
            return _ok(get_bridge_client().call("sketch_start", params))
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_sketch_line(
        x1: float,
        y1: float,
        x2: float,
        y2: float,
        construction: bool = False,
    ) -> str:
        """Draw a line or construction centerline in the active sketch (coordinates in mm). Returns segment name."""
        try:
            return _ok(
                get_bridge_client().call(
                    "sketch_line",
                    {"x1": x1, "y1": y1, "x2": x2, "y2": y2, "construction": construction},
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_sketch_circle(
        cx: float,
        cy: float,
        diameter_mm: float,
        construction: bool = False,
    ) -> str:
        """Draw a circle by center (mm) and diameter (mm) in the active sketch. Returns segment name."""
        try:
            return _ok(
                get_bridge_client().call(
                    "sketch_circle",
                    {"cx": cx, "cy": cy, "diameter_mm": diameter_mm, "construction": construction},
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_sketch_arc(
        cx: float,
        cy: float,
        x1: float,
        y1: float,
        x2: float,
        y2: float,
        direction: int = 1,
    ) -> str:
        """Draw a center-start-end arc in the active sketch (mm). direction=1 CCW, -1 CW. Returns segment name."""
        try:
            return _ok(
                get_bridge_client().call(
                    "sketch_arc",
                    {"cx": cx, "cy": cy, "x1": x1, "y1": y1, "x2": x2, "y2": y2, "direction": direction},
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_sketch_rect(
        x1: float,
        y1: float,
        x2: float,
        y2: float,
        centered: bool = False,
    ) -> str:
        """Draw a corner or center rectangle in the active sketch (mm). Returns list of 4 edge segment names."""
        try:
            return _ok(
                get_bridge_client().call(
                    "sketch_rect",
                    {"x1": x1, "y1": y1, "x2": x2, "y2": y2, "centered": centered},
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_sketch_polygon(
        cx: float,
        cy: float,
        sides: int,
        diameter_mm: float,
        inscribed: bool = True,
        rotation_deg: float = 0.0,
    ) -> str:
        """Draw a regular polygon in the active sketch (mm, deg). Returns list of edge segment names."""
        try:
            return _ok(
                get_bridge_client().call(
                    "sketch_polygon",
                    {
                        "cx": cx,
                        "cy": cy,
                        "sides": sides,
                        "diameter_mm": diameter_mm,
                        "inscribed": inscribed,
                        "rotation_deg": rotation_deg,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_sketch_dimension(
        entities: list[str],
        value_mm: float,
        text_x: float,
        text_y: float,
        is_angle: bool = False,
    ) -> str:
        """Add a real parametric SolidWorks sketch dimension (marked for drawing) to 1 or 2 named sketch segments.
        Safely suppresses and restores swInputDimValOnCreate.
        """
        try:
            return _ok(
                get_bridge_client().call(
                    "sketch_dimension",
                    {
                        "entities": entities,
                        "value_mm": value_mm,
                        "text_x": text_x,
                        "text_y": text_y,
                        "is_angle": is_angle,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_sketch_relation(entities: list[str], relation: str) -> str:
        """Add a geometric relation ('horizontal', 'vertical', 'equal', 'concentric', 'tangent',
        'coincident', 'parallel', 'perpendicular', 'symmetric', 'fix') to named sketch segments.
        """
        try:
            return _ok(
                get_bridge_client().call(
                    "sketch_relation",
                    {"entities": entities, "relation": relation},
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_sketch_close() -> str:
        """Close the active sketch cleanly."""
        try:
            return _ok(get_bridge_client().call("sketch_close"))
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_extrude_boss(
        depth_mm: float,
        end_condition: str = "blind",
        direction_flip: bool = False,
        start_offset_mm: float = 0.0,
        flip_offset: bool = False,
        merge: bool = True,
    ) -> str:
        """Extrude the active/latest sketch into a solid boss (mm). end_condition: 'blind', 'mid_plane', 'through_all'.
        Returns feature name, error_code, body_count, and volume delta (mm^3).
        """
        try:
            return _ok(
                get_bridge_client().call(
                    "extrude_boss",
                    {
                        "depth_mm": depth_mm,
                        "end_condition": end_condition,
                        "direction_flip": direction_flip,
                        "start_offset_mm": start_offset_mm,
                        "flip_offset": flip_offset,
                        "merge": merge,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_extrude_cut(
        depth_mm: float = 0.0,
        end_condition: str = "through_all_both",
        direction_flip: bool = False,
        start_offset_mm: float = 0.0,
        flip_offset: bool = False,
    ) -> str:
        """Cut-extrude the active/latest sketch. end_condition: 'blind', 'mid_plane', 'through_all', 'through_all_both'.
        Returns feature name, error_code, body_count, and volume delta (mm^3).
        """
        try:
            return _ok(
                get_bridge_client().call(
                    "extrude_cut",
                    {
                        "depth_mm": depth_mm,
                        "end_condition": end_condition,
                        "direction_flip": direction_flip,
                        "start_offset_mm": start_offset_mm,
                        "flip_offset": flip_offset,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_revolve_boss(angle_deg: float = 360.0, merge: bool = True) -> str:
        """Revolve the active/latest sketch around its construction centerline into a solid boss."""
        try:
            return _ok(
                get_bridge_client().call(
                    "revolve_boss",
                    {"angle_deg": angle_deg, "merge": merge},
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_revolve_cut(angle_deg: float = 360.0) -> str:
        """Cut-revolve the active/latest sketch around its construction centerline."""
        try:
            return _ok(get_bridge_client().call("revolve_cut", {"angle_deg": angle_deg}))
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_fillet(
        radius_mm: float,
        edges_near_mm: list[list[float]] | None = None,
        vertical_edges_only: bool = False,
    ) -> str:
        """Apply a constant-radius fillet (mm) to edges nearest to edges_near_mm [[x,y,z], ...] or all Z-parallel edges."""
        try:
            params: dict[str, Any] = {
                "radius_mm": radius_mm,
                "vertical_edges_only": vertical_edges_only,
            }
            if edges_near_mm is not None:
                params["edges_near_mm"] = edges_near_mm
            return _ok(get_bridge_client().call("fillet", params))
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_chamfer(
        distance_mm: float,
        edges_near_mm: list[list[float]],
        angle_deg: float = 45.0,
    ) -> str:
        """Apply an angle-distance chamfer (mm, deg) to edges nearest to edges_near_mm [[x,y,z], ...]."""
        try:
            return _ok(
                get_bridge_client().call(
                    "chamfer",
                    {
                        "distance_mm": distance_mm,
                        "angle_deg": angle_deg,
                        "edges_near_mm": edges_near_mm,
                    },
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_set_material(material_name: str, database: str = "SOLIDWORKS Materials") -> str:
        """Assign a SolidWorks material (e.g. 'AISI 1045', '6061 Alloy', 'Alumina') and return updated mass (g)."""
        try:
            return _ok(
                get_bridge_client().call(
                    "set_material",
                    {"material_name": material_name, "database": database},
                )
            )
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_undo(steps: int = 1) -> str:
        """Undo the last N operations on the active SolidWorks part."""
        try:
            return _ok(get_bridge_client().call("undo", {"steps": steps}))
        except Exception as exc:  # noqa: BLE001
            return _err(exc)

    @mcp.tool()
    def sw_delete_feature(feature_name: str) -> str:
        """Delete a named feature (and its absorbed sketch) from the active SolidWorks part."""
        try:
            return _ok(get_bridge_client().call("delete_feature", {"feature_name": feature_name}))
        except Exception as exc:  # noqa: BLE001
            return _err(exc)
