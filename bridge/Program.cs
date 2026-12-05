using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Web.Script.Serialization;

namespace SwBridge
{
    internal static class Program
    {
        private static string GetStr(Dictionary<string, object> p, string key, string defVal)
        {
            object val;
            if (p != null && p.TryGetValue(key, out val) && val != null)
            {
                return Convert.ToString(val);
            }
            return defVal;
        }

        private static bool GetBool(Dictionary<string, object> p, string key, bool defVal)
        {
            object val;
            if (p != null && p.TryGetValue(key, out val) && val != null)
            {
                try { return Convert.ToBoolean(val); } catch { }
            }
            return defVal;
        }

        private static int GetInt(Dictionary<string, object> p, string key, int defVal)
        {
            object val;
            if (p != null && p.TryGetValue(key, out val) && val != null)
            {
                try { return Convert.ToInt32(val); } catch { }
            }
            return defVal;
        }

        private static double GetDouble(Dictionary<string, object> p, string key, double defVal)
        {
            object val;
            if (p != null && p.TryGetValue(key, out val) && val != null)
            {
                try { return Convert.ToDouble(val); } catch { }
            }
            return defVal;
        }

        private static double[] GetDoubleArray(Dictionary<string, object> p, string key)
        {
            object val;
            if (p == null || !p.TryGetValue(key, out val) || val == null) return null;
            IEnumerable seq = val as IEnumerable;
            if (seq == null || val is string) return null;
            List<double> list = new List<double>();
            foreach (object item in seq)
            {
                list.Add(Convert.ToDouble(item));
            }
            return list.Count > 0 ? list.ToArray() : null;
        }

        private static List<string> GetStringList(Dictionary<string, object> p, string key)
        {
            List<string> list = new List<string>();
            object val;
            if (p == null || !p.TryGetValue(key, out val) || val == null) return list;
            IEnumerable seq = val as IEnumerable;
            if (seq == null || val is string) return list;
            foreach (object item in seq)
            {
                if (item != null) list.Add(Convert.ToString(item));
            }
            return list;
        }

        private static List<double[]> GetPointList(Dictionary<string, object> p, string key)
        {
            List<double[]> list = new List<double[]>();
            object val;
            if (p == null || !p.TryGetValue(key, out val) || val == null) return list;
            IEnumerable seq = val as IEnumerable;
            if (seq == null || val is string) return list;
            foreach (object item in seq)
            {
                IEnumerable inner = item as IEnumerable;
                if (inner == null || item is string) continue;
                List<double> coords = new List<double>();
                foreach (object c in inner) coords.Add(Convert.ToDouble(c));
                if (coords.Count >= 3) list.Add(coords.ToArray());
            }
            return list;
        }

        [STAThread]
        private static int Main(string[] args)
        {
            Console.InputEncoding = new UTF8Encoding(false);
            Console.OutputEncoding = new UTF8Encoding(false);

            JavaScriptSerializer json = new JavaScriptSerializer();
            json.MaxJsonLength = int.MaxValue;

            SwSession session = new SwSession();

            string line;
            while ((line = Console.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                Dictionary<string, object> resp = new Dictionary<string, object>();
                object reqId = null;

                try
                {
                    Dictionary<string, object> req = json.Deserialize<Dictionary<string, object>>(line);
                    if (req == null)
                    {
                        throw new ArgumentException("Invalid JSON request.");
                    }

                    req.TryGetValue("id", out reqId);
                    string cmd = GetStr(req, "cmd", "");
                    Dictionary<string, object> p = req.ContainsKey("params")
                        ? (req["params"] as Dictionary<string, object>)
                        : new Dictionary<string, object>();

                    object data = Dispatch(session, cmd, p);
                    resp["id"] = reqId;
                    resp["ok"] = true;
                    resp["data"] = data;
                }
                catch (Exception ex)
                {
                    resp["id"] = reqId;
                    resp["ok"] = false;
                    resp["error"] = ex.Message;
                    resp["error_type"] = ex.GetType().Name;
                }

                Console.WriteLine(json.Serialize(resp));
                Console.Out.Flush();
            }

            return 0;
        }

        private static object Dispatch(SwSession session, string cmd, Dictionary<string, object> p)
        {
            switch (cmd)
            {
                // Phase 1: Session & Inspection
                case "ping":
                    {
                        Dictionary<string, object> d = new Dictionary<string, object>();
                        d["pong"] = true;
                        d["bridge"] = "sw_bridge_net48_x64";
                        return d;
                    }
                case "status":
                    return session.GetStatus(GetBool(p, "launch_if_closed", true));
                case "list_docs":
                    return session.ListOpenDocs();
                case "activate_doc":
                    return session.ActivateDoc(GetStr(p, "title_or_path", ""));
                case "open_doc":
                    return session.OpenDoc(
                        GetStr(p, "file_path", ""),
                        GetBool(p, "read_only", false),
                        GetBool(p, "activate", true));
                case "new_part":
                    return session.NewPart();
                case "save_doc":
                    return session.SaveDoc(GetStr(p, "output_path", ""));
                case "zoom_fit":
                    return session.ZoomFit(GetStr(p, "named_view", ""));
                case "capture_viewport":
                    return session.CaptureViewport(
                        GetStr(p, "bmp_path", ""),
                        GetInt(p, "width", 1600),
                        GetInt(p, "height", 1000),
                        GetStr(p, "named_view", ""));
                case "inspect_part":
                    return InspectOps.InspectPart(
                        session,
                        GetStr(p, "file_path", ""),
                        GetBool(p, "keep_open", true));

                // Phase 2: Parametric 3D Sketch & Features
                case "sketch_start":
                    return ModelingOps.SketchStart(
                        session,
                        GetStr(p, "plane", "front"),
                        GetDoubleArray(p, "face_point_mm"),
                        GetDoubleArray(p, "face_normal"));
                case "sketch_line":
                    return ModelingOps.SketchLine(
                        session,
                        GetDouble(p, "x1", 0), GetDouble(p, "y1", 0),
                        GetDouble(p, "x2", 0), GetDouble(p, "y2", 0),
                        GetBool(p, "construction", false));
                case "sketch_circle":
                    return ModelingOps.SketchCircle(
                        session,
                        GetDouble(p, "cx", 0), GetDouble(p, "cy", 0),
                        GetDouble(p, "diameter_mm", 10),
                        GetBool(p, "construction", false));
                case "sketch_arc":
                    return ModelingOps.SketchArc(
                        session,
                        GetDouble(p, "cx", 0), GetDouble(p, "cy", 0),
                        GetDouble(p, "x1", 0), GetDouble(p, "y1", 0),
                        GetDouble(p, "x2", 0), GetDouble(p, "y2", 0),
                        GetInt(p, "direction", 1));
                case "sketch_rect":
                    return ModelingOps.SketchRect(
                        session,
                        GetDouble(p, "x1", 0), GetDouble(p, "y1", 0),
                        GetDouble(p, "x2", 10), GetDouble(p, "y2", 10),
                        GetBool(p, "centered", false));
                case "sketch_polygon":
                    return ModelingOps.SketchPolygon(
                        session,
                        GetDouble(p, "cx", 0), GetDouble(p, "cy", 0),
                        GetInt(p, "sides", 6),
                        GetDouble(p, "diameter_mm", 20),
                        GetBool(p, "inscribed", true),
                        GetDouble(p, "rotation_deg", 0));
                case "sketch_dimension":
                    return ModelingOps.SketchDimension(
                        session,
                        GetStringList(p, "entities"),
                        GetDouble(p, "value_mm", 0),
                        GetDouble(p, "text_x", 0),
                        GetDouble(p, "text_y", 0),
                        GetBool(p, "is_angle", false));
                case "sketch_relation":
                    return ModelingOps.SketchRelation(
                        session,
                        GetStringList(p, "entities"),
                        GetStr(p, "relation", ""));
                case "sketch_close":
                    return ModelingOps.SketchClose(session);
                case "extrude_boss":
                    return ModelingOps.ExtrudeBoss(
                        session,
                        GetDouble(p, "depth_mm", 10),
                        GetStr(p, "end_condition", "blind"),
                        GetBool(p, "direction_flip", false),
                        GetDouble(p, "start_offset_mm", 0),
                        GetBool(p, "flip_offset", false),
                        GetBool(p, "merge", true));
                case "extrude_cut":
                    return ModelingOps.ExtrudeCut(
                        session,
                        GetDouble(p, "depth_mm", 10),
                        GetStr(p, "end_condition", "through_all_both"),
                        GetBool(p, "direction_flip", false),
                        GetDouble(p, "start_offset_mm", 0),
                        GetBool(p, "flip_offset", false));
                case "revolve_boss":
                    return ModelingOps.Revolve(
                        session, false,
                        GetDouble(p, "angle_deg", 360),
                        GetBool(p, "merge", true));
                case "revolve_cut":
                    return ModelingOps.Revolve(
                        session, true,
                        GetDouble(p, "angle_deg", 360),
                        true);
                case "fillet":
                    return ModelingOps.Fillet(
                        session,
                        GetDouble(p, "radius_mm", 2),
                        GetPointList(p, "edges_near_mm"),
                        GetBool(p, "vertical_edges_only", false));
                case "chamfer":
                    return ModelingOps.Chamfer(
                        session,
                        GetDouble(p, "distance_mm", 1),
                        GetDouble(p, "angle_deg", 45),
                        GetPointList(p, "edges_near_mm"));
                case "set_material":
                    return ModelingOps.SetMaterial(
                        session,
                        GetStr(p, "material_name", ""),
                        GetStr(p, "database", "SOLIDWORKS Materials"));
                case "undo":
                    return ModelingOps.Undo(session, GetInt(p, "steps", 1));
                case "delete_feature":
                    return ModelingOps.DeleteFeature(session, GetStr(p, "feature_name", ""));

                // Phase 3: Production ISO Technical Drawing Operations
                case "drawing_create_sheet":
                    return DrawingOps.CreateSheet(
                        session,
                        GetStr(p, "part_path", ""),
                        GetStr(p, "sheet_size", "auto"),
                        GetDouble(p, "scale_num", 0),
                        GetDouble(p, "scale_den", 0),
                        GetBool(p, "show_title_block", false));
                case "drawing_add_standard_views":
                    return DrawingOps.AddStandardViews(
                        session,
                        GetStr(p, "part_path", ""),
                        GetStr(p, "profile", "auto"),
                        GetBool(p, "hidden_lines_visible", true));
                case "drawing_add_section_view":
                    return DrawingOps.AddSectionView(
                        session,
                        GetStr(p, "parent_view", ""),
                        GetStr(p, "orientation", "vertical"),
                        GetDouble(p, "offset_mm", 0),
                        GetStr(p, "label", "A"),
                        GetDouble(p, "place_x_mm", 0),
                        GetDouble(p, "place_y_mm", 0));
                case "drawing_add_detail_view":
                    return DrawingOps.AddDetailView(
                        session,
                        GetStr(p, "parent_view", ""),
                        GetDouble(p, "center_x_mm", 0),
                        GetDouble(p, "center_y_mm", 0),
                        GetDouble(p, "radius_mm", 10),
                        GetDouble(p, "scale_num", 2),
                        GetDouble(p, "scale_den", 1),
                        GetStr(p, "label", "X"),
                        GetDouble(p, "place_x_mm", 0),
                        GetDouble(p, "place_y_mm", 0));
                case "drawing_auto_dimension":
                    return DrawingOps.AutoDimension(
                        session,
                        GetDouble(p, "spacing_mm", 8.0),
                        GetBool(p, "add_centermarks", true),
                        GetBool(p, "add_centerlines", true));
                case "drawing_add_isometric":
                    return DrawingOps.AddIsometric(
                        session,
                        GetStr(p, "part_path", ""),
                        GetDouble(p, "place_x_mm", 0),
                        GetDouble(p, "place_y_mm", 0));
                case "drawing_list_annotations":
                    return DrawingOps.ListAnnotations(session, GetStr(p, "view_name", ""));
                case "drawing_move_annotation":
                    return DrawingOps.MoveAnnotation(
                        session,
                        GetStr(p, "view_name", ""),
                        GetInt(p, "annotation_index", 0),
                        GetDouble(p, "x_mm", 0),
                        GetDouble(p, "y_mm", 0));
                case "drawing_delete_annotation":
                    return DrawingOps.DeleteAnnotation(
                        session,
                        GetStr(p, "view_name", ""),
                        GetInt(p, "annotation_index", 0));
                case "drawing_set_metadata":
                    return DrawingOps.SetMetadata(
                        session,
                        GetStr(p, "title", ""),
                        GetStr(p, "material", ""),
                        GetStr(p, "weight", ""),
                        GetStr(p, "scale", ""),
                        GetStr(p, "general_tolerance", "ISO 2768-mK"),
                        GetStr(p, "surface_roughness", "Ra 3,2 (Ra 0,8)"),
                        GetStr(p, "manufacturing_notes", ""));
                case "drawing_export":
                    return DrawingOps.ExportDrawing(
                        session,
                        GetStr(p, "slddrw_path", ""),
                        GetStr(p, "pdf_path", ""));
                case "drawing_inspect_view":
                    return DrawingOps.InspectView(
                        session,
                        GetStr(p, "view_name", ""));
                case "drawing_add_dimension":
                    return DrawingOps.AddDimension(
                        session,
                        GetStr(p, "view_name", ""),
                        GetStr(p, "entity1_type", ""),
                        GetInt(p, "entity1_index", -1),
                        GetStr(p, "entity2_type", ""),
                        GetInt(p, "entity2_index", -1),
                        GetDouble(p, "text_x_mm", 0),
                        GetDouble(p, "text_y_mm", 0),
                        GetStr(p, "prefix", ""),
                        GetStr(p, "suffix", ""));
                case "drawing_add_note":
                    return DrawingOps.AddNote(
                        session,
                        GetStr(p, "view_name", ""),
                        GetStr(p, "text", ""),
                        GetDouble(p, "text_x_mm", 0),
                        GetDouble(p, "text_y_mm", 0));

                // Phase 3 Sheet Metal: 3D Bends + Flat Pattern Drawing + 1:1 Laser DXF
                case "sm_base_flange":
                    return SheetMetalOps.BaseFlange(
                        session,
                        GetDouble(p, "thickness_mm", 2.0),
                        GetDouble(p, "bend_radius_mm", 2.0),
                        GetDouble(p, "k_factor", 0.47),
                        GetBool(p, "reverse_dir", false));
                case "sm_edge_flange":
                    return SheetMetalOps.EdgeFlange(
                        session,
                        GetPointList(p, "edges_near_mm"),
                        GetDouble(p, "length_mm", 20.0),
                        GetDouble(p, "angle_deg", 90.0),
                        GetDouble(p, "radius_mm", 0.0),
                        GetBool(p, "flip_dir", false));
                case "sm_hem":
                    return SheetMetalOps.Hem(
                        session,
                        GetPointList(p, "edges_near_mm"),
                        GetStr(p, "hem_type", "closed"),
                        GetDouble(p, "length_mm", 10.0),
                        GetDouble(p, "gap_mm", 0.0),
                        GetBool(p, "flip_dir", false));
                case "sm_set_flat_state":
                    return SheetMetalOps.SetFlatState(session, GetBool(p, "flatten", true));
                case "sm_inspect_bends":
                    return SheetMetalOps.InspectBends(session, GetStr(p, "file_path", ""));
                case "drawing_add_flat_pattern":
                    return SheetMetalOps.AddFlatPatternView(
                        session,
                        GetStr(p, "part_path", ""),
                        GetBool(p, "show_bend_lines", true),
                        GetBool(p, "show_bend_notes", true),
                        GetDouble(p, "place_x_mm", 0),
                        GetDouble(p, "place_y_mm", 0));
                case "drawing_set_sheet_metal_notes":
                    return SheetMetalOps.SetSheetMetalNotes(
                        session,
                        GetStr(p, "part_name", ""),
                        GetDouble(p, "thickness_mm", 2.0),
                        GetDouble(p, "bend_radius_mm", 2.0),
                        GetDouble(p, "k_factor", 0.47),
                        GetStr(p, "material", ""),
                        GetStr(p, "coating", ""),
                        GetStr(p, "dxf_filename", ""));
                case "export_flat_dxf":
                    return SheetMetalOps.ExportFlatDxf(
                        session,
                        GetStr(p, "part_path", ""),
                        GetStr(p, "output_dxf_path", ""));

                default:
                    throw new NotSupportedException("Unknown bridge command: " + cmd);
            }
        }
    }
}
