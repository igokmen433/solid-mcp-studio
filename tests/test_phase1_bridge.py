"""Phase 1 live verification: C# sw_bridge.exe + Python MCP client against SolidWorks 2025."""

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
    part_arg = sys.argv[1] if len(sys.argv) > 1 else ""
    client = get_bridge_client()
    try:
        print("=== 1. BRIDGE PING ===")
        print(json.dumps(client.call("ping"), indent=2))

        print("\n=== 2. SOLIDWORKS LIVE STATUS ===")
        print(json.dumps(client.call("status", {"launch_if_closed": True}), ensure_ascii=False, indent=2))

        if part_arg and Path(part_arg).is_file():
            print(f"\n=== 3. LIVE OPEN & INSPECT {Path(part_arg).name} ===")
            opened = client.call("open_doc", {"file_path": str(Path(part_arg).resolve()), "read_only": True, "activate": True})
            print(json.dumps(opened, ensure_ascii=False, indent=2))
        else:
            print("\n=== 3. CREATE & INSPECT SAMPLE PART (40x40x10 mm) ===")
            print(json.dumps(client.call("new_part"), ensure_ascii=False, indent=2))
            client.call("sketch_start", {"plane": "front"})
            client.call("sketch_rect", {"x1": 0, "y1": 0, "x2": 20, "y2": 20, "centered": True})
            boss = client.call("extrude_boss", {"depth_mm": 10.0, "end_condition": "mid_plane"})
            print(json.dumps(boss, ensure_ascii=False, indent=2))

        inspected = client.call("inspect_part", {"file_path": "", "keep_open": True})
        print("\n=== 4. PART INSPECTION ===")
        print(json.dumps(inspected, ensure_ascii=False, indent=2))

        print("\n=== 5. LIVE VIEWPORT SCREENSHOT (*Isometric) ===")
        shot = capture_viewport_png(
            output_path=str(ROOT / "output" / "checkpoints" / "phase1_iso.png"),
            named_view="*Isometric",
            width=1400,
            height=900,
        )
        print(json.dumps(shot, ensure_ascii=False, indent=2))
    finally:
        client.close()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
