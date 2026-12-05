"""SolidWorks CAD MCP Server (Hybrid Python MCP + C# SolidWorks Interop Bridge).

Operates directly on the user's live, visible SolidWorks session so every step
can be watched in real time and verified with viewport/drawing screenshots.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any

try:
    from mcp.server.mcpserver import MCPServer as FastMCP
except ImportError:  # mcp 1.x fallback
    from mcp.server.fastmcp import FastMCP

from mcp_server.bridge_client import BridgeError, get_bridge_client
from mcp_server.tools_drawing import register_drawing_tools
from mcp_server.tools_modeling import register_modeling_tools
from mcp_server.tools_session import capture_viewport_png
from mcp_server.tools_sheet_metal import register_sheet_metal_tools

mcp = FastMCP("solidworks-cad-mcp")
register_modeling_tools(mcp)
register_drawing_tools(mcp)
register_sheet_metal_tools(mcp)


def _ok(data: Any) -> str:
    return json.dumps({"ok": True, "data": data}, ensure_ascii=False, indent=2)


def _err(exc: Exception) -> str:
    return json.dumps({"ok": False, "error": str(exc)}, ensure_ascii=False, indent=2)


@mcp.tool()
def sw_status(launch_if_closed: bool = True) -> str:
    """Check live SolidWorks connection, version, open document count, and active document state."""
    try:
        return _ok(get_bridge_client().call("status", {"launch_if_closed": launch_if_closed}))
    except Exception as exc:  # noqa: BLE001
        return _err(exc)


@mcp.tool()
def sw_list_docs() -> str:
    """List all currently open documents in the live SolidWorks session."""
    try:
        return _ok(get_bridge_client().call("list_docs"))
    except Exception as exc:  # noqa: BLE001
        return _err(exc)


@mcp.tool()
def sw_activate_doc(title_or_path: str) -> str:
    """Bring an already-open SolidWorks document to the foreground as the active window."""
    try:
        return _ok(get_bridge_client().call("activate_doc", {"title_or_path": title_or_path}))
    except Exception as exc:  # noqa: BLE001
        return _err(exc)


@mcp.tool()
def sw_open_doc(file_path: str, read_only: bool = False, activate: bool = True) -> str:
    """Open a .SLDPRT, .SLDASM, or .SLDDRW file in the live visible SolidWorks window."""
    try:
        return _ok(
            get_bridge_client().call(
                "open_doc",
                {
                    "file_path": str(Path(file_path).resolve()) if file_path else "",
                    "read_only": read_only,
                    "activate": activate,
                },
            )
        )
    except Exception as exc:  # noqa: BLE001
        return _err(exc)


@mcp.tool()
def sw_new_part() -> str:
    """Create a new empty .SLDPRT document in the live SolidWorks window (using default template read-only)."""
    try:
        return _ok(get_bridge_client().call("new_part"))
    except Exception as exc:  # noqa: BLE001
        return _err(exc)


@mcp.tool()
def sw_save_doc(output_path: str = "") -> str:
    """Save the active SolidWorks document (in place if output_path is empty, or SaveAs3 to output_path)."""
    try:
        return _ok(
            get_bridge_client().call(
                "save_doc",
                {"output_path": str(Path(output_path).resolve()) if output_path else ""},
            )
        )
    except Exception as exc:  # noqa: BLE001
        return _err(exc)


@mcp.tool()
def sw_zoom_fit(named_view: str = "") -> str:
    """Zoom to fit the active SolidWorks viewport, optionally switching to a named view (e.g. '*Isometric', '*Front', '*Top')."""
    try:
        return _ok(get_bridge_client().call("zoom_fit", {"named_view": named_view}))
    except Exception as exc:  # noqa: BLE001
        return _err(exc)


@mcp.tool()
def sw_capture_viewport(
    output_path: str = "",
    named_view: str = "",
    width: int = 1600,
    height: int = 1000,
) -> str:
    """Capture a crisp PNG screenshot of the live SolidWorks viewport for visual checkpoint verification."""
    try:
        return _ok(
            capture_viewport_png(
                output_path=output_path,
                named_view=named_view,
                width=width,
                height=height,
            )
        )
    except (BridgeError, Exception) as exc:  # noqa: BLE001
        return _err(exc)


@mcp.tool()
def sw_inspect_part(file_path: str = "", keep_open: bool = True) -> str:
    """Inspect a SolidWorks part (active document if file_path is empty): real GetPartBox, mass/volume,
    feature tree, surface topology, and 3-profile classification (prismatic / cylindrical / sheet_metal).
    """
    try:
        return _ok(
            get_bridge_client().call(
                "inspect_part",
                {
                    "file_path": str(Path(file_path).resolve()) if file_path else "",
                    "keep_open": keep_open,
                },
            )
        )
    except Exception as exc:  # noqa: BLE001
        return _err(exc)


def main() -> None:
    mcp.run()


if __name__ == "__main__":
    main()
