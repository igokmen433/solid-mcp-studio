# SolidWorks CAD MCP Engineering Rules (`solid-mcp-studio`)

This repository is a bidirectional **Python MCP (`server.py`) + C# SolidWorks Interop Bridge (`bridge\bin\sw_bridge.exe`)** automation server that operates on a live, visible SolidWorks session.

Follow all engineering rules defined in `AGENTS.md` (and Turkish counterpart `GEMINI.md`) together with the detailed specifications in:
- `rules/modeling_rules.md` — Parametric 3D modeling & visual checkpoint rules
- `rules/drawing_rules.md` — TS/ISO technical drawing, calm targeted dimensioning & in-place revision rules
- `rules/autonomous_workflow.md` — Autonomous `jobs/` 7-angle inspection & drawing-to-3D workflows

## Core Non-Negotiables

1. Always use the `solidworks-cad-mcp` MCP tools directly instead of writing ad-hoc COM scripts; keep SolidWorks visible and never modify system templates or settings.
2. Never guess missing dimensions on 2D → 3D jobs — present a **Dimension & Feature Table** and get user approval before modeling.
3. For 3D → 2D technical drawings, call `sw_get_drawing_rules` first, default to clean title-block-free Landscape A3 (`show_title_block=False`), use calm targeted dimensioning (`sw_drawing_inspect_view` + `sw_drawing_add_dimension`) instead of `sw_drawing_auto_dimension`, and revise issues in place on the same `.SLDDRW` rather than opening a new sheet.
4. Verify geometry and drawing legibility visually using `sw_capture_viewport` and 200 DPI `sw_drawing_export` PNG previews.
