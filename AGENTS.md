# SolidWorks CAD MCP Engineering Rules (`solid-mcp-studio`)

This repository is a bidirectional **Python MCP (`server.py`) + C# SolidWorks Interop Bridge (`bridge\bin\sw_bridge.exe`)** automation server that operates on a live, visible SolidWorks session.

## Mandatory Engineering Workflow

1. **Use `solidworks-cad-mcp` MCP Tools Directly:**
   - Do not write ad-hoc COM scripts when an MCP tool exists (`sw_status`, `sw_new_part`, `sw_open_doc`, `sw_sketch_*`, `sw_extrude_*`, `sw_revolve_*`, `sw_fillet`, `sw_chamfer`, `sw_capture_viewport`, `sw_inspect_part`, `sw_save_doc`, `sw_undo`, `sw_drawing_*`, `sw_sm_*`).
   - Keep documents visible so the user can watch every operation live in SolidWorks; never silently close user documents or modify SolidWorks system templates/settings.

2. **Photo / PDF / Text → 3D Parametric Modeling:**
   - **Never guess missing dimensions:** Extract all visible dimensions and features first, ask short clarifying questions for anything ambiguous (hidden depth, fillet/chamfer size, material, keyway/hole specs), and wait for user approval of the **Dimension & Feature Table** before modeling.
   - **Parametric Sketches Required:** Add explicit dimensions (`sw_sketch_dimension`) and geometric relations (`sw_sketch_relation`) to every sketch — never leave floating un-dimensioned entities.
   - **Step-by-Step Verification & Visual Checkpoints:** After every solid feature, check `error_code == 0`, `body_count`, and `volume_delta_mm3` (use `sw_undo` on failure). Capture and visually inspect viewport screenshots (`sw_capture_viewport`) after the main body, after cuts/holes, and after final fillets/chamfers.

3. **3D → Production-Ready Technical Drawings (Phase 3):**
   - Read `rules/drawing_rules.md` via `sw_get_drawing_rules` first, then inspect the part with `sw_inspect_part` and `sw_capture_viewport`.
   - Ask concise questions about manufacturing method (CNC milling, turning, grinding, sheet metal), critical fit tolerances (`H6/H7/h6/k6`), surface roughness (`Ra`), and section/detail requirements before creating the drawing.
   - **Title-Block-Free Landscape A3 Default:** Unless requested otherwise, open a clean title-block-free Landscape A3 sheet (`show_title_block=False`, `swDwgTemplateNone`).
   - **Shaft / Cylindrical Section Rule:** Cut the section line through the center of the circular side view (`*Right` or `*Left`) so the `Front` view becomes a full longitudinal section (`KESİT A-A`). Use only 1 longitudinal section and omit the isometric view on shafts.
   - **Isometric & Layout Rule:** For general parts (`prismatic`, `flange_body`, `sheet_metal`), place a **Shaded With Edges**, un-dimensioned isometric view last in the **bottom-right** corner; place manufacturing notes in the **bottom-center**.
   - **Calm, Targeted Dimensioning (No Cluttered Auto-Dump):** Do not use `sw_drawing_auto_dimension` by default. Inspect each view with `sw_drawing_inspect_view` and place clean, non-overlapping manufacturing dimensions one by one with `sw_drawing_add_dimension`.
   - **In-Place Revision on the Same `.SLDDRW`:** Export a 200 DPI PNG via `sw_drawing_export` and visually inspect it. If any annotation overlaps, overflows, or is missing, **never create a new sheet** — fix it in place using `sw_drawing_move_annotation`, `sw_drawing_delete_annotation`, `sw_drawing_add_dimension`, and `sw_drawing_add_note`.

4. **Autonomous `jobs/` Workspace Workflow:**
   - When given a file under `jobs/`, read and follow `rules/autonomous_workflow.md`:
     - **`jobs/parcadan_teknik_resim/`** (`.SLDPRT`/`.STEP`/`.IGES`): Open the part, run `sw_inspect_part` + 7-angle `sw_capture_viewport` (`Isometric`, `Front`, `Back`, `Top`, `Bottom`, `Right`, `Left`) into `jobs/_analiz/<part>/`, write `teknik_resim_plani.md`, and execute after approval.
     - **`jobs/teknik_resimden_parca/`** (`.PDF`/`.PNG`/`.JPG`): Inspect the drawing thoroughly, write `jobs/_analiz/<part>/modelleme_plani.md` with the Dimension & Feature Table + step-by-step plan, and model after approval.

For detailed specifications, see `rules/modeling_rules.md`, `rules/drawing_rules.md`, and `rules/autonomous_workflow.md`.
