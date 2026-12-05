using System;
using System.Collections.Generic;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwBridge
{
    public static class ModelingOps
    {
        private const double MM_TO_M = 0.001;

        private static ModelDoc2 RequireActivePart(SwSession session)
        {
            SldWorks app = session.GetApp(true);
            ModelDoc2 model = (ModelDoc2)app.ActiveDoc;
            if (model == null)
            {
                throw new InvalidOperationException("No active SolidWorks document.");
            }
            if (model.GetType() != (int)swDocumentTypes_e.swDocPART)
            {
                throw new InvalidOperationException("Active document is not a Part (.SLDPRT).");
            }
            return model;
        }

        private static double GetVolumeMm3(ModelDoc2 model)
        {
            try
            {
                MassProperty2 mp = (MassProperty2)model.Extension.CreateMassProperty2();
                if (mp != null)
                {
                    mp.Recalculate();
                    return Math.Round(mp.Volume * 1e9, 3);
                }
            }
            catch { }
            return 0.0;
        }

        private static int GetSolidBodyCount(ModelDoc2 model)
        {
            try
            {
                PartDoc part = (PartDoc)model;
                object[] bodies = part.GetBodies2((int)swBodyType_e.swSolidBody, true) as object[];
                return bodies != null ? bodies.Length : 0;
            }
            catch
            {
                return 0;
            }
        }

        private static Dictionary<string, object> BuildFeatureReport(
            ModelDoc2 model,
            Feature feat,
            string fallbackName,
            double preVol,
            int preBodies)
        {
            model.ClearSelection2(true);
            model.ForceRebuild3(false);
            try { model.ViewZoomtofit2(); } catch { }

            int errCode = 0;
            bool isWarn = false;
            string featName = fallbackName;
            if (feat != null)
            {
                featName = feat.Name ?? fallbackName;
                try
                {
                    errCode = feat.GetErrorCode2(out isWarn);
                }
                catch { }
            }

            double postVol = GetVolumeMm3(model);
            int postBodies = GetSolidBodyCount(model);

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["feature_name"] = featName;
            res["error_code"] = errCode;
            res["is_warning"] = isWarn;
            res["body_count_before"] = preBodies;
            res["body_count_after"] = postBodies;
            res["volume_before_mm3"] = preVol;
            res["volume_after_mm3"] = postVol;
            res["volume_delta_mm3"] = Math.Round(postVol - preVol, 3);
            return res;
        }

        private static string SelectRefPlaneByIndex(ModelDoc2 model, int planeIndex)
        {
            model.ClearSelection2(true);
            List<Feature> planes = new List<Feature>();
            Feature feat = (Feature)model.FirstFeature();
            while (feat != null && planes.Count < 3)
            {
                string tname = feat.GetTypeName2() ?? "";
                if (string.Equals(tname, "RefPlane", StringComparison.OrdinalIgnoreCase))
                {
                    planes.Add(feat);
                }
                feat = (Feature)feat.GetNextFeature();
            }

            if (planeIndex < 0 || planeIndex >= planes.Count)
            {
                throw new InvalidOperationException("Reference plane index out of range: " + planeIndex);
            }

            Feature target = planes[planeIndex];
            string name = target.Name ?? "";
            if (!target.Select2(false, 0))
            {
                if (!model.Extension.SelectByID2(name, "PLANE", 0, 0, 0, false, 0, null, 0))
                {
                    throw new InvalidOperationException("Failed to select reference plane: " + name);
                }
            }
            return name;
        }

        private static bool SelectClosestPlanarFace(ModelDoc2 model, double[] ptMm, double[] normalFilter)
        {
            PartDoc part = (PartDoc)model;
            object[] bodies = part.GetBodies2((int)swBodyType_e.swSolidBody, true) as object[];
            if (bodies == null || bodies.Length == 0)
            {
                throw new InvalidOperationException("Part has no solid bodies to select a face from.");
            }

            double px = ptMm[0] * MM_TO_M;
            double py = ptMm[1] * MM_TO_M;
            double pz = ptMm[2] * MM_TO_M;

            Face2 bestFace = null;
            double bestDistSq = double.MaxValue;

            for (int b = 0; b < bodies.Length; b++)
            {
                Body2 body = bodies[b] as Body2;
                if (body == null) continue;
                object[] faces = body.GetFaces() as object[];
                if (faces == null) continue;

                for (int f = 0; f < faces.Length; f++)
                {
                    Face2 face = faces[f] as Face2;
                    if (face == null) continue;
                    Surface surf = (Surface)face.GetSurface();
                    if (surf == null || surf.Identity() != (int)swSurfaceTypes_e.PLANE_TYPE) continue;

                    if (normalFilter != null && normalFilter.Length >= 3)
                    {
                        double[] fn = face.Normal as double[];
                        if (fn != null && fn.Length >= 3)
                        {
                            double dot = fn[0] * normalFilter[0] + fn[1] * normalFilter[1] + fn[2] * normalFilter[2];
                            if (dot < 0.85) continue;
                        }
                    }

                    double[] closest = face.GetClosestPointOn(px, py, pz) as double[];
                    if (closest == null || closest.Length < 3) continue;

                    double dx = closest[0] - px;
                    double dy = closest[1] - py;
                    double dz = closest[2] - pz;
                    double d2 = dx * dx + dy * dy + dz * dz;
                    if (d2 < bestDistSq)
                    {
                        bestDistSq = d2;
                        bestFace = face;
                    }
                }
            }

            if (bestFace == null)
            {
                throw new InvalidOperationException("No matching planar face found near specified point.");
            }

            model.ClearSelection2(true);
            return ((Entity)bestFace).Select4(false, null);
        }

        private static Feature FindLastSketchFeature(ModelDoc2 model)
        {
            Feature lastSketch = null;
            Feature feat = (Feature)model.FirstFeature();
            while (feat != null)
            {
                string tname = feat.GetTypeName2() ?? "";
                if (string.Equals(tname, "ProfileFeature", StringComparison.OrdinalIgnoreCase))
                {
                    lastSketch = feat;
                }
                feat = (Feature)feat.GetNextFeature();
            }
            return lastSketch;
        }

        private static void EnsureSketchClosedAndSelected(ModelDoc2 model)
        {
            if (model.SketchManager.ActiveSketch != null)
            {
                model.SketchManager.InsertSketch(true);
            }
            Feature lastSk = FindLastSketchFeature(model);
            if (lastSk != null)
            {
                model.ClearSelection2(true);
                lastSk.Select2(false, 0);
            }
        }

        private static Dictionary<string, SketchSegment> GetActiveSketchSegmentMap(ModelDoc2 model)
        {
            Sketch sk = model.SketchManager.ActiveSketch;
            if (sk == null)
            {
                throw new InvalidOperationException("No active sketch. Call sw_sketch_start first.");
            }

            Dictionary<string, SketchSegment> map = new Dictionary<string, SketchSegment>(StringComparer.OrdinalIgnoreCase);
            object[] segs = sk.GetSketchSegments() as object[];
            if (segs != null)
            {
                for (int i = 0; i < segs.Length; i++)
                {
                    SketchSegment seg = segs[i] as SketchSegment;
                    if (seg == null) continue;
                    string sname = seg.GetName();
                    if (!string.IsNullOrEmpty(sname) && !map.ContainsKey(sname))
                    {
                        map[sname] = seg;
                    }
                }
            }
            return map;
        }

        // ==================================================================
        // SKETCH OPERATIONS
        // ==================================================================

        public static Dictionary<string, object> SketchStart(
            SwSession session,
            string plane,
            double[] facePointMm,
            double[] faceNormal)
        {
            ModelDoc2 model = RequireActivePart(session);
            if (model.SketchManager.ActiveSketch != null)
            {
                model.SketchManager.InsertSketch(true);
            }

            string targetDesc;
            if (facePointMm != null && facePointMm.Length >= 3)
            {
                if (!SelectClosestPlanarFace(model, facePointMm, faceNormal))
                {
                    throw new InvalidOperationException("Failed to select planar face for sketch.");
                }
                targetDesc = string.Format("Face({0:F1},{1:F1},{2:F1})", facePointMm[0], facePointMm[1], facePointMm[2]);
            }
            else
            {
                int idx = 0;
                string p = (plane ?? "front").Trim().ToLowerInvariant();
                if (p == "top" || p == "ust" || p == "üst") idx = 1;
                else if (p == "right" || p == "sag" || p == "sağ") idx = 2;
                targetDesc = SelectRefPlaneByIndex(model, idx);
            }

            model.SketchManager.InsertSketch(true);
            Sketch active = model.SketchManager.ActiveSketch;
            if (active == null)
            {
                throw new InvalidOperationException("SolidWorks failed to enter sketch mode on: " + targetDesc);
            }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["sketch_active"] = true;
            res["plane_or_face"] = targetDesc;
            return res;
        }

        public static Dictionary<string, object> SketchLine(
            SwSession session,
            double x1, double y1,
            double x2, double y2,
            bool construction)
        {
            ModelDoc2 model = RequireActivePart(session);
            if (model.SketchManager.ActiveSketch == null)
            {
                throw new InvalidOperationException("No active sketch.");
            }

            SketchSegment seg = construction
                ? model.SketchManager.CreateCenterLine(x1 * MM_TO_M, y1 * MM_TO_M, 0.0, x2 * MM_TO_M, y2 * MM_TO_M, 0.0)
                : model.SketchManager.CreateLine(x1 * MM_TO_M, y1 * MM_TO_M, 0.0, x2 * MM_TO_M, y2 * MM_TO_M, 0.0);

            if (seg == null)
            {
                throw new InvalidOperationException("CreateLine failed.");
            }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["segment"] = seg.GetName();
            res["construction"] = construction;
            return res;
        }

        public static Dictionary<string, object> SketchCircle(
            SwSession session,
            double cx, double cy,
            double diameterMm,
            bool construction)
        {
            ModelDoc2 model = RequireActivePart(session);
            if (model.SketchManager.ActiveSketch == null)
            {
                throw new InvalidOperationException("No active sketch.");
            }

            double radiusM = (diameterMm * 0.5) * MM_TO_M;
            SketchSegment seg = model.SketchManager.CreateCircleByRadius(cx * MM_TO_M, cy * MM_TO_M, 0.0, radiusM);
            if (seg == null)
            {
                throw new InvalidOperationException("CreateCircleByRadius failed.");
            }
            if (construction)
            {
                seg.ConstructionGeometry = true;
            }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["segment"] = seg.GetName();
            res["diameter_mm"] = diameterMm;
            res["construction"] = construction;
            return res;
        }

        public static Dictionary<string, object> SketchArc(
            SwSession session,
            double cx, double cy,
            double x1, double y1,
            double x2, double y2,
            int direction)
        {
            ModelDoc2 model = RequireActivePart(session);
            if (model.SketchManager.ActiveSketch == null)
            {
                throw new InvalidOperationException("No active sketch.");
            }

            short dir = (short)(direction >= 0 ? 1 : -1);
            SketchSegment seg = model.SketchManager.CreateArc(
                cx * MM_TO_M, cy * MM_TO_M, 0.0,
                x1 * MM_TO_M, y1 * MM_TO_M, 0.0,
                x2 * MM_TO_M, y2 * MM_TO_M, 0.0,
                dir);

            if (seg == null)
            {
                throw new InvalidOperationException("CreateArc failed.");
            }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["segment"] = seg.GetName();
            return res;
        }

        public static Dictionary<string, object> SketchRect(
            SwSession session,
            double x1, double y1,
            double x2, double y2,
            bool centered)
        {
            ModelDoc2 model = RequireActivePart(session);
            if (model.SketchManager.ActiveSketch == null)
            {
                throw new InvalidOperationException("No active sketch.");
            }

            object raw = centered
                ? model.SketchManager.CreateCenterRectangle(x1 * MM_TO_M, y1 * MM_TO_M, 0.0, x2 * MM_TO_M, y2 * MM_TO_M, 0.0)
                : model.SketchManager.CreateCornerRectangle(x1 * MM_TO_M, y1 * MM_TO_M, 0.0, x2 * MM_TO_M, y2 * MM_TO_M, 0.0);

            object[] segs = raw as object[];
            List<string> names = new List<string>();
            if (segs != null)
            {
                for (int i = 0; i < segs.Length; i++)
                {
                    SketchSegment seg = segs[i] as SketchSegment;
                    if (seg != null && !seg.ConstructionGeometry)
                    {
                        names.Add(seg.GetName());
                    }
                }
            }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["segments"] = names;
            res["centered"] = centered;
            return res;
        }

        public static Dictionary<string, object> SketchPolygon(
            SwSession session,
            double cx, double cy,
            int sides,
            double diameterMm,
            bool inscribed,
            double rotationDeg)
        {
            ModelDoc2 model = RequireActivePart(session);
            if (model.SketchManager.ActiveSketch == null)
            {
                throw new InvalidOperationException("No active sketch.");
            }

            double rad = (diameterMm * 0.5) * MM_TO_M;
            double ang = rotationDeg * Math.PI / 180.0;
            double vx = cx * MM_TO_M + rad * Math.Cos(ang);
            double vy = cy * MM_TO_M + rad * Math.Sin(ang);

            object raw = model.SketchManager.CreatePolygon(
                cx * MM_TO_M, cy * MM_TO_M, 0.0,
                vx, vy, 0.0,
                sides,
                inscribed);

            object[] segs = raw as object[];
            List<string> names = new List<string>();
            if (segs != null)
            {
                for (int i = 0; i < segs.Length; i++)
                {
                    SketchSegment seg = segs[i] as SketchSegment;
                    if (seg != null && !seg.ConstructionGeometry)
                    {
                        names.Add(seg.GetName());
                    }
                }
            }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["segments"] = names;
            res["sides"] = sides;
            return res;
        }

        public static Dictionary<string, object> SketchDimension(
            SwSession session,
            List<string> entityNames,
            double valueMm,
            double textX,
            double textY,
            bool isAngle)
        {
            SldWorks app = session.GetApp(true);
            ModelDoc2 model = RequireActivePart(session);
            Dictionary<string, SketchSegment> map = GetActiveSketchSegmentMap(model);

            if (entityNames == null || entityNames.Count == 0)
            {
                throw new ArgumentException("At least one sketch segment name is required.");
            }

            model.ClearSelection2(true);
            for (int i = 0; i < entityNames.Count; i++)
            {
                SketchSegment seg;
                if (!map.TryGetValue(entityNames[i], out seg))
                {
                    throw new InvalidOperationException("Sketch segment not found in active sketch: " + entityNames[i]);
                }
                if (!seg.Select4(i > 0, null))
                {
                    throw new InvalidOperationException("Failed to select sketch segment: " + entityNames[i]);
                }
            }

            bool prevPref = app.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate);
            app.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate, false);
            try
            {
                DisplayDimension dispDim = (DisplayDimension)model.AddDimension2(
                    textX * MM_TO_M,
                    textY * MM_TO_M,
                    0.0);

                if (dispDim == null)
                {
                    throw new InvalidOperationException("AddDimension2 returned null for entities: " + string.Join(", ", entityNames.ToArray()));
                }

                dispDim.MarkedForDrawing = true;
                Dimension dim = (Dimension)dispDim.GetDimension2(0);
                double finalVal = valueMm;
                if (dim != null && valueMm > 0)
                {
                    double sysVal = isAngle ? (valueMm * Math.PI / 180.0) : (valueMm * MM_TO_M);
                    dim.SetSystemValue3(
                        sysVal,
                        (int)swSetValueInConfiguration_e.swSetValue_InThisConfiguration,
                        null);
                    finalVal = isAngle ? (dim.SystemValue * 180.0 / Math.PI) : (dim.SystemValue * 1000.0);
                }

                model.ClearSelection2(true);
                Dictionary<string, object> res = new Dictionary<string, object>();
                res["dimension_name"] = dim != null ? dim.FullName : "";
                res["value"] = Math.Round(finalVal, 3);
                res["is_angle"] = isAngle;
                res["marked_for_drawing"] = true;
                return res;
            }
            finally
            {
                // Always restore user preference
                app.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate, prevPref);
            }
        }

        public static Dictionary<string, object> SketchRelation(
            SwSession session,
            List<string> entityNames,
            string relation)
        {
            ModelDoc2 model = RequireActivePart(session);
            Dictionary<string, SketchSegment> map = GetActiveSketchSegmentMap(model);

            Dictionary<string, string> relMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "horizontal", "sgHORIZONTAL2D" },
                { "vertical", "sgVERTICAL2D" },
                { "equal", "sgEQUAL" },
                { "concentric", "sgCONCENTRIC" },
                { "tangent", "sgTANGENT" },
                { "coincident", "sgCOINCIDENT" },
                { "parallel", "sgPARALLEL" },
                { "perpendicular", "sgPERPENDICULAR" },
                { "symmetric", "sgSYMMETRIC" },
                { "fix", "sgFIXED" }
            };

            string swRel;
            if (!relMap.TryGetValue(relation ?? "", out swRel))
            {
                throw new ArgumentException("Unsupported sketch relation: " + relation);
            }

            model.ClearSelection2(true);
            for (int i = 0; i < entityNames.Count; i++)
            {
                SketchSegment seg;
                if (!map.TryGetValue(entityNames[i], out seg))
                {
                    throw new InvalidOperationException("Sketch segment not found: " + entityNames[i]);
                }
                seg.Select4(i > 0, null);
            }

            model.SketchAddConstraints(swRel);
            model.ClearSelection2(true);

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["relation"] = relation;
            res["sw_constraint"] = swRel;
            res["entities"] = entityNames;
            return res;
        }

        public static Dictionary<string, object> SketchClose(SwSession session)
        {
            ModelDoc2 model = RequireActivePart(session);
            bool wasActive = model.SketchManager.ActiveSketch != null;
            if (wasActive)
            {
                model.SketchManager.InsertSketch(true);
            }
            model.ClearSelection2(true);
            Feature lastSk = FindLastSketchFeature(model);

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["closed"] = wasActive;
            res["last_sketch_name"] = lastSk != null ? lastSk.Name : "";
            return res;
        }

        // ==================================================================
        // SOLID FEATURE OPERATIONS
        // ==================================================================

        private static int ParseEndCondition(string cond, bool isCut)
        {
            string c = (cond ?? "blind").Trim().ToLowerInvariant();
            if (c == "mid_plane" || c == "midplane") return (int)swEndConditions_e.swEndCondMidPlane;
            if (c == "through_all" || c == "throughall" || c == "through_all_both") return (int)swEndConditions_e.swEndCondThroughAll;
            return (int)swEndConditions_e.swEndCondBlind;
        }

        public static Dictionary<string, object> ExtrudeBoss(
            SwSession session,
            double depthMm,
            string endCondition,
            bool directionFlip,
            double startOffsetMm,
            bool flipOffset,
            bool merge)
        {
            ModelDoc2 model = RequireActivePart(session);
            double preVol = GetVolumeMm3(model);
            int preBodies = GetSolidBodyCount(model);

            EnsureSketchClosedAndSelected(model);

            int t1 = ParseEndCondition(endCondition, false);
            int startCond = Math.Abs(startOffsetMm) > 1e-6
                ? (int)swStartConditions_e.swStartOffset
                : (int)swStartConditions_e.swStartSketchPlane;

            Feature feat = model.FeatureManager.FeatureExtrusion2(
                true,            // Sd (single direction)
                false,           // Flip
                directionFlip,   // Dir
                t1,              // T1
                0,               // T2
                depthMm * MM_TO_M,
                0.0,
                false, false, false, false,
                0.0, 0.0,
                false, false, false, false,
                merge,           // Merge
                true,            // UseFeatScope
                true,            // UseAutoSelect
                startCond,
                Math.Abs(startOffsetMm) * MM_TO_M,
                flipOffset);

            if (feat == null)
            {
                throw new InvalidOperationException("FeatureExtrusion2 failed to create Boss Extrude.");
            }

            return BuildFeatureReport(model, feat, "Boss-Extrude", preVol, preBodies);
        }

        public static Dictionary<string, object> ExtrudeCut(
            SwSession session,
            double depthMm,
            string endCondition,
            bool directionFlip,
            double startOffsetMm,
            bool flipOffset)
        {
            ModelDoc2 model = RequireActivePart(session);
            double preVol = GetVolumeMm3(model);
            int preBodies = GetSolidBodyCount(model);

            EnsureSketchClosedAndSelected(model);

            string c = (endCondition ?? "through_all_both").Trim().ToLowerInvariant();
            bool both = (c == "through_all_both");
            int t1 = ParseEndCondition(c, true);
            int t2 = both ? (int)swEndConditions_e.swEndCondThroughAll : 0;
            int startCond = Math.Abs(startOffsetMm) > 1e-6
                ? (int)swStartConditions_e.swStartOffset
                : (int)swStartConditions_e.swStartSketchPlane;

            Feature feat = model.FeatureManager.FeatureCut4(
                !both,           // Sd (false = both directions)
                false,           // Flip (side to cut)
                directionFlip,   // Dir
                t1,
                t2,
                depthMm * MM_TO_M,
                0.0,
                false, false, false, false,
                0.0, 0.0,
                false, false, false, false,
                false,           // NormalCut
                true,            // UseFeatScope
                true,            // UseAutoSelect
                true,            // AssemblyFeatureScope
                true,            // AutoSelectComponents
                false,           // PropagateFeatureToParts
                startCond,
                Math.Abs(startOffsetMm) * MM_TO_M,
                flipOffset,
                false);          // OptimizeGeometry

            if (feat == null)
            {
                throw new InvalidOperationException("FeatureCut4 failed to create Cut Extrude.");
            }

            return BuildFeatureReport(model, feat, "Cut-Extrude", preVol, preBodies);
        }

        public static Dictionary<string, object> Revolve(
            SwSession session,
            bool isCut,
            double angleDeg,
            bool merge)
        {
            ModelDoc2 model = RequireActivePart(session);
            double preVol = GetVolumeMm3(model);
            int preBodies = GetSolidBodyCount(model);

            EnsureSketchClosedAndSelected(model);

            double angleRad = angleDeg * Math.PI / 180.0;
            Feature feat = model.FeatureManager.FeatureRevolve2(
                true,            // SingleDir
                true,            // IsSolid
                false,           // IsThin
                isCut,           // IsCut
                false,           // ReverseDir
                false,           // BothDirectionUpToSameEntity
                (int)swEndConditions_e.swEndCondBlind,
                0,
                angleRad,
                0.0,
                false, false,
                0.0, 0.0,
                0,
                0.0, 0.0,
                merge,
                true,
                true);

            if (feat == null)
            {
                throw new InvalidOperationException("FeatureRevolve2 failed (ensure sketch has a construction centerline axis).");
            }

            return BuildFeatureReport(model, feat, isCut ? "Cut-Revolve" : "Revolve", preVol, preBodies);
        }

        private static int SelectEdgesByPointsOrAll(ModelDoc2 model, List<double[]> nearPointsMm, bool verticalOnly)
        {
            PartDoc part = (PartDoc)model;
            object[] bodies = part.GetBodies2((int)swBodyType_e.swSolidBody, true) as object[];
            if (bodies == null || bodies.Length == 0)
            {
                throw new InvalidOperationException("No solid bodies found for edge selection.");
            }

            List<Edge> allEdges = new List<Edge>();
            for (int b = 0; b < bodies.Length; b++)
            {
                Body2 body = bodies[b] as Body2;
                if (body == null) continue;
                object[] edges = body.GetEdges() as object[];
                if (edges == null) continue;
                for (int e = 0; e < edges.Length; e++)
                {
                    Edge ed = edges[e] as Edge;
                    if (ed != null) allEdges.Add(ed);
                }
            }

            model.ClearSelection2(true);
            int selected = 0;

            if (nearPointsMm != null && nearPointsMm.Count > 0)
            {
                for (int p = 0; p < nearPointsMm.Count; p++)
                {
                    double[] pt = nearPointsMm[p];
                    if (pt == null || pt.Length < 3) continue;
                    double px = pt[0] * MM_TO_M;
                    double py = pt[1] * MM_TO_M;
                    double pz = pt[2] * MM_TO_M;

                    Edge best = null;
                    double bestD2 = double.MaxValue;
                    for (int i = 0; i < allEdges.Count; i++)
                    {
                        Curve cv = (Curve)allEdges[i].GetCurve();
                        if (cv == null) continue;
                        double[] cp = cv.GetClosestPointOn(px, py, pz) as double[];
                        if (cp == null || cp.Length < 3) continue;
                        double dx = cp[0] - px;
                        double dy = cp[1] - py;
                        double dz = cp[2] - pz;
                        double d2 = dx * dx + dy * dy + dz * dz;
                        if (d2 < bestD2)
                        {
                            bestD2 = d2;
                            best = allEdges[i];
                        }
                    }

                    if (best != null && ((Entity)best).Select4(true, null))
                    {
                        selected++;
                    }
                }
            }
            else if (verticalOnly)
            {
                // Select straight edges parallel to Z axis
                for (int i = 0; i < allEdges.Count; i++)
                {
                    Curve cv = (Curve)allEdges[i].GetCurve();
                    if (cv == null || !cv.IsLine()) continue;
                    double[] lp = cv.LineParams as double[];
                    if (lp != null && lp.Length >= 6 && Math.Abs(lp[5]) > 0.98)
                    {
                        if (((Entity)allEdges[i]).Select4(true, null))
                        {
                            selected++;
                        }
                    }
                }
            }

            return selected;
        }

        public static Dictionary<string, object> Fillet(
            SwSession session,
            double radiusMm,
            List<double[]> edgesNearMm,
            bool verticalEdgesOnly)
        {
            ModelDoc2 model = RequireActivePart(session);
            double preVol = GetVolumeMm3(model);
            int preBodies = GetSolidBodyCount(model);

            int cnt = SelectEdgesByPointsOrAll(model, edgesNearMm, verticalEdgesOnly);
            if (cnt == 0)
            {
                throw new InvalidOperationException("No edges matched for fillet.");
            }

            Feature feat = (Feature)model.FeatureManager.FeatureFillet3(
                195, // Propagate | UniformRadius | OverflowDefault
                radiusMm * MM_TO_M,
                0.0, 0.0, 0, 0, 0,
                null, null, null, null, null, null, null);

            if (feat == null)
            {
                throw new InvalidOperationException("FeatureFillet3 failed (radius may be too large for selected edges).");
            }

            Dictionary<string, object> rep = BuildFeatureReport(model, feat, "Fillet", preVol, preBodies);
            rep["selected_edges"] = cnt;
            return rep;
        }

        public static Dictionary<string, object> Chamfer(
            SwSession session,
            double distanceMm,
            double angleDeg,
            List<double[]> edgesNearMm)
        {
            ModelDoc2 model = RequireActivePart(session);
            double preVol = GetVolumeMm3(model);
            int preBodies = GetSolidBodyCount(model);

            int cnt = SelectEdgesByPointsOrAll(model, edgesNearMm, false);
            if (cnt == 0)
            {
                throw new InvalidOperationException("No edges matched for chamfer.");
            }

            Feature feat = (Feature)model.FeatureManager.InsertFeatureChamfer(
                (int)swFeatureChamferOption_e.swFeatureChamferTangentPropagation,
                (int)swChamferType_e.swChamferAngleDistance,
                distanceMm * MM_TO_M,
                angleDeg * Math.PI / 180.0,
                0.0, 0.0, 0.0, 0.0);

            if (feat == null)
            {
                throw new InvalidOperationException("InsertFeatureChamfer failed.");
            }

            Dictionary<string, object> rep = BuildFeatureReport(model, feat, "Chamfer", preVol, preBodies);
            rep["selected_edges"] = cnt;
            return rep;
        }

        public static Dictionary<string, object> SetMaterial(
            SwSession session,
            string materialName,
            string database)
        {
            ModelDoc2 model = RequireActivePart(session);
            PartDoc part = (PartDoc)model;
            string db = string.IsNullOrWhiteSpace(database) ? "SOLIDWORKS Materials" : database;
            part.SetMaterialPropertyName2("", db, materialName);
            model.ForceRebuild3(false);

            string outDb = "";
            string applied = part.GetMaterialPropertyName2("", out outDb);
            double massKg = 0.0;
            try
            {
                MassProperty2 mp = (MassProperty2)model.Extension.CreateMassProperty2();
                if (mp != null)
                {
                    mp.Recalculate();
                    massKg = Math.Round(mp.Mass, 6);
                }
            }
            catch { }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["requested_material"] = materialName;
            res["applied_material"] = applied ?? "";
            res["database"] = outDb ?? db;
            res["mass_g"] = Math.Round(massKg * 1000.0, 3);
            return res;
        }

        public static Dictionary<string, object> Undo(SwSession session, int steps)
        {
            ModelDoc2 model = RequireActivePart(session);
            int n = steps > 0 ? steps : 1;
            model.EditUndo2(n);
            model.ForceRebuild3(false);
            try { model.ViewZoomtofit2(); } catch { }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["undone_steps"] = n;
            res["volume_mm3"] = GetVolumeMm3(model);
            res["body_count"] = GetSolidBodyCount(model);
            return res;
        }

        public static Dictionary<string, object> DeleteFeature(SwSession session, string featureName)
        {
            ModelDoc2 model = RequireActivePart(session);
            model.ClearSelection2(true);
            if (!model.Extension.SelectByID2(featureName, "BODYFEATURE", 0, 0, 0, false, 0, null, 0))
            {
                if (!model.Extension.SelectByID2(featureName, "SKETCH", 0, 0, 0, false, 0, null, 0))
                {
                    throw new InvalidOperationException("Feature not found: " + featureName);
                }
            }

            bool ok = model.Extension.DeleteSelection2((int)swDeleteSelectionOptions_e.swDelete_Absorbed);
            model.ForceRebuild3(false);

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["deleted"] = ok;
            res["feature_name"] = featureName;
            res["volume_mm3"] = GetVolumeMm3(model);
            return res;
        }
    }
}
