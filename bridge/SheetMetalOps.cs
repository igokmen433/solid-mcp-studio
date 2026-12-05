using System;
using System.Collections.Generic;
using System.IO;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwBridge
{
    public static class SheetMetalOps
    {
        private const double MM_TO_M = 0.001;

        private static ModelDoc2 RequireActivePart(SwSession session)
        {
            SldWorks app = session.GetApp(true);
            ModelDoc2 model = (ModelDoc2)app.ActiveDoc;
            if (model == null) throw new InvalidOperationException("No active SolidWorks document.");
            if (model.GetType() != (int)swDocumentTypes_e.swDocPART)
            {
                throw new InvalidOperationException("Active document is not a Part (.SLDPRT).");
            }
            return model;
        }

        private static DrawingDoc RequireActiveDrawing(SwSession session, out ModelDoc2 model)
        {
            SldWorks app = session.GetApp(true);
            model = (ModelDoc2)app.ActiveDoc;
            if (model == null) throw new InvalidOperationException("No active SolidWorks document.");
            if (model.GetType() != (int)swDocumentTypes_e.swDocDRAWING)
            {
                throw new InvalidOperationException("Active document is not a Drawing (.SLDDRW).");
            }
            return (DrawingDoc)model;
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
            catch { return 0; }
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

        private static List<Edge> FindClosestEdges(ModelDoc2 model, List<double[]> nearPointsMm)
        {
            PartDoc part = (PartDoc)model;
            object[] bodies = part.GetBodies2((int)swBodyType_e.swSolidBody, true) as object[];
            if (bodies == null || bodies.Length == 0)
            {
                throw new InvalidOperationException("Part has no solid bodies for edge selection.");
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

            List<Edge> matched = new List<Edge>();
            if (nearPointsMm == null || nearPointsMm.Count == 0) return matched;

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
                if (best != null && !matched.Contains(best))
                {
                    matched.Add(best);
                }
            }
            return matched;
        }

        // ==================================================================
        // 1. 3D SHEET METAL: BASE FLANGE
        // ==================================================================

        public static Dictionary<string, object> BaseFlange(
            SwSession session,
            double thicknessMm,
            double bendRadiusMm,
            double kFactor,
            bool reverseDir)
        {
            ModelDoc2 model = RequireActivePart(session);
            double preVol = GetVolumeMm3(model);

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

            double kf = (kFactor > 0.01 && kFactor < 1.0) ? kFactor : 0.47;
            CustomBendAllowance cba = model.FeatureManager.CreateCustomBendAllowance();
            cba.Type = (int)swBendAllowanceTypes_e.swBendAllowanceKFactor;
            cba.KFactor = kf;

            Feature feat = model.FeatureManager.InsertSheetMetalBaseFlange2(
                thicknessMm * MM_TO_M,
                reverseDir,
                bendRadiusMm * MM_TO_M,
                0.0, 0.0,
                false,
                0, 0, 1,
                cba,
                true,
                (int)swSheetMetalReliefTypes_e.swSheetMetalReliefRectangular,
                0.0, 0.0, 0.5, true,
                true, true, true);

            if (feat == null)
            {
                throw new InvalidOperationException("InsertSheetMetalBaseFlange2 failed (ensure active/latest sketch is a closed profile).");
            }

            model.ClearSelection2(true);
            model.ForceRebuild3(false);
            try { model.ViewZoomtofit2(); } catch { }

            bool isWarn = false;
            int errCode = 0;
            try { errCode = feat.GetErrorCode2(out isWarn); } catch { }
            double postVol = GetVolumeMm3(model);

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["feature_name"] = feat.Name ?? "Base-Flange";
            res["error_code"] = errCode;
            res["is_warning"] = isWarn;
            res["thickness_mm"] = thicknessMm;
            res["bend_radius_mm"] = bendRadiusMm;
            res["k_factor"] = kf;
            res["body_count_after"] = GetSolidBodyCount(model);
            res["volume_delta_mm3"] = Math.Round(postVol - preVol, 3);
            return res;
        }

        // ==================================================================
        // 2. 3D SHEET METAL: EDGE FLANGE
        // ==================================================================

        public static Dictionary<string, object> EdgeFlange(
            SwSession session,
            List<double[]> edgesNearMm,
            double lengthMm,
            double angleDeg,
            double radiusMm,
            bool flipDir)
        {
            ModelDoc2 model = RequireActivePart(session);
            double preVol = GetVolumeMm3(model);

            List<Edge> edges = FindClosestEdges(model, edgesNearMm);
            if (edges.Count == 0)
            {
                throw new InvalidOperationException("No matching edges found for edge flange.");
            }

            object[] edgeObjs = new object[edges.Count];
            for (int i = 0; i < edges.Count; i++) edgeObjs[i] = edges[i];

            int opts = (int)swInsertEdgeFlangeOptions_e.swInsertEdgeFlangeUseDefaultRelief;
            if (radiusMm <= 0.0)
            {
                opts |= (int)swInsertEdgeFlangeOptions_e.swInsertEdgeFlangeUseDefaultRadius;
            }
            if (flipDir)
            {
                opts |= 16; // Flip edge flange direction
            }

            double angRad = (angleDeg > 0 ? angleDeg : 90.0) * Math.PI / 180.0;
            double radM = (radiusMm > 0 ? radiusMm : 2.0) * MM_TO_M;

            Feature feat = model.FeatureManager.InsertSheetMetalEdgeFlange2(
                edgeObjs,
                null,
                opts,
                angRad,
                radM,
                (int)swFlangePositionTypes_e.swFlangePositionTypeMaterialInside,
                lengthMm * MM_TO_M,
                (int)swSheetMetalReliefTypes_e.swSheetMetalReliefRectangular,
                0.5, 0.0, 0.0,
                (int)swFlangeDimTypes_e.swFlangeDimTypeOuterVirtualSharp,
                null);

            if (feat == null)
            {
                throw new InvalidOperationException("InsertSheetMetalEdgeFlange2 failed.");
            }

            model.ClearSelection2(true);
            model.ForceRebuild3(false);
            try { model.ViewZoomtofit2(); } catch { }

            bool isWarn = false;
            int errCode = 0;
            try { errCode = feat.GetErrorCode2(out isWarn); } catch { }
            double postVol = GetVolumeMm3(model);

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["feature_name"] = feat.Name ?? "Edge-Flange";
            res["error_code"] = errCode;
            res["is_warning"] = isWarn;
            res["selected_edges"] = edges.Count;
            res["length_mm"] = lengthMm;
            res["angle_deg"] = angleDeg;
            res["volume_delta_mm3"] = Math.Round(postVol - preVol, 3);
            return res;
        }

        // ==================================================================
        // 3. 3D SHEET METAL: HEM (180° Edge Fold)
        // ==================================================================

        public static Dictionary<string, object> Hem(
            SwSession session,
            List<double[]> edgesNearMm,
            string hemType,
            double lengthMm,
            double gapMm,
            bool flipDir)
        {
            ModelDoc2 model = RequireActivePart(session);
            double preVol = GetVolumeMm3(model);

            List<Edge> edges = FindClosestEdges(model, edgesNearMm);
            if (edges.Count == 0)
            {
                throw new InvalidOperationException("No matching edges found for hem.");
            }

            model.ClearSelection2(true);
            for (int i = 0; i < edges.Count; i++)
            {
                ((Entity)edges[i]).Select4(i > 0, null);
            }

            string ht = (hemType ?? "closed").Trim().ToLowerInvariant();
            int swType = (int)swHemTypes_e.swHemTypeClosed;
            if (ht == "open") swType = (int)swHemTypes_e.swHemTypeOpen;
            else if (ht == "teardrop") swType = (int)swHemTypes_e.swHemTypeTearDrop;
            else if (ht == "rolled") swType = (int)swHemTypes_e.swHemTypeRolled;

            Feature feat = model.FeatureManager.InsertSheetMetalHem2(
                swType,
                0, // MaterialInside
                flipDir,
                (lengthMm > 0 ? lengthMm : 10.0) * MM_TO_M,
                (gapMm > 0 ? gapMm : 0.1) * MM_TO_M,
                Math.PI,
                0.001,
                0.001,
                null,
                true,
                (int)swSheetMetalReliefTypes_e.swSheetMetalReliefRectangular,
                0,
                true, 0.5, 0.0, 0.0);

            if (feat == null)
            {
                throw new InvalidOperationException("InsertSheetMetalHem2 failed.");
            }

            model.ClearSelection2(true);
            model.ForceRebuild3(false);
            try { model.ViewZoomtofit2(); } catch { }

            bool isWarn = false;
            int errCode = 0;
            try { errCode = feat.GetErrorCode2(out isWarn); } catch { }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["feature_name"] = feat.Name ?? "Hem";
            res["error_code"] = errCode;
            res["is_warning"] = isWarn;
            res["volume_delta_mm3"] = Math.Round(GetVolumeMm3(model) - preVol, 3);
            return res;
        }

        // ==================================================================
        // 4. 3D SHEET METAL: TOGGLE FLAT / FOLDED STATE
        // ==================================================================

        public static Dictionary<string, object> SetFlatState(SwSession session, bool flatten)
        {
            ModelDoc2 model = RequireActivePart(session);
            int targetState = flatten
                ? (int)swSMBendState_e.swSMBendStateFlattened
                : (int)swSMBendState_e.swSMBendStateFolded;

            int status = model.SetBendState(targetState);
            model.ForceRebuild3(false);
            try { model.ViewZoomtofit2(); } catch { }

            PartDoc part = (PartDoc)model;
            double[] box = part.GetPartBox(true) as double[];
            double[] dimsMm = new double[] { 0, 0, 0 };
            if (box != null && box.Length >= 6)
            {
                dimsMm = new double[]
                {
                    Math.Round(Math.Abs(box[3] - box[0]) * 1000.0, 2),
                    Math.Round(Math.Abs(box[4] - box[1]) * 1000.0, 2),
                    Math.Round(Math.Abs(box[5] - box[2]) * 1000.0, 2)
                };
            }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["flattened"] = flatten;
            res["bend_state_status"] = status;
            res["bbox_dimensions_mm"] = dimsMm;
            return res;
        }

        // ==================================================================
        // 5. INSPECT SHEET METAL PARAMETERS (t, R, K-factor, flat bbox)
        // ==================================================================

        public static Dictionary<string, object> InspectBends(SwSession session, string filePath)
        {
            SldWorks app = session.GetApp(true);
            ModelDoc2 model = null;
            bool openedByUs = false;

            if (!string.IsNullOrWhiteSpace(filePath))
            {
                string abs = Path.GetFullPath(filePath);
                if (!File.Exists(abs)) throw new FileNotFoundException("Part file not found.", abs);
                model = (ModelDoc2)app.GetOpenDocumentByName(abs);
                if (model == null)
                {
                    int errs = 0, warns = 0;
                    int opts = (int)swOpenDocOptions_e.swOpenDocOptions_Silent | (int)swOpenDocOptions_e.swOpenDocOptions_ReadOnly;
                    model = (ModelDoc2)app.OpenDoc6(abs, (int)swDocumentTypes_e.swDocPART, opts, "", ref errs, ref warns);
                    if (model == null) throw new InvalidOperationException("Failed to open part: " + abs);
                    openedByUs = true;
                }
            }
            else
            {
                model = RequireActivePart(session);
            }

            try
            {
                double thicknessMm = 0.0;
                double bendRadiusMm = 0.0;
                double kFactor = 0.47;
                int bendFeatureCount = 0;
                bool hasFlatPattern = false;

                Feature feat = (Feature)model.FirstFeature();
                while (feat != null)
                {
                    string fType = feat.GetTypeName2() ?? "";
                    if (string.Equals(fType, "SheetMetal", StringComparison.OrdinalIgnoreCase))
                    {
                        try
                        {
                            SheetMetalFeatureData smData = (SheetMetalFeatureData)feat.GetDefinition();
                            if (smData != null)
                            {
                                thicknessMm = Math.Round(smData.Thickness * 1000.0, 3);
                                bendRadiusMm = Math.Round(smData.BendRadius * 1000.0, 3);
                                CustomBendAllowance cba = smData.GetCustomBendAllowance();
                                if (cba != null && cba.KFactor > 0.01 && cba.KFactor < 1.0)
                                {
                                    kFactor = Math.Round(cba.KFactor, 3);
                                }
                            }
                        }
                        catch { }
                    }
                    else if (string.Equals(fType, "FlatPattern", StringComparison.OrdinalIgnoreCase))
                    {
                        hasFlatPattern = true;
                    }
                    else if (fType.IndexOf("Bend", StringComparison.OrdinalIgnoreCase) >= 0
                          || fType.IndexOf("Flange", StringComparison.OrdinalIgnoreCase) >= 0
                          || string.Equals(fType, "Hem", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.Equals(fType, "SMBaseFlange", StringComparison.OrdinalIgnoreCase)
                            && !string.Equals(fType, "ProcessBends", StringComparison.OrdinalIgnoreCase)
                            && !string.Equals(fType, "FlattenBends", StringComparison.OrdinalIgnoreCase))
                        {
                            bendFeatureCount++;
                        }
                    }

                    feat = (Feature)feat.GetNextFeature();
                }

                // Read folded bounding box
                PartDoc part = (PartDoc)model;
                double[] foldedBox = part.GetPartBox(true) as double[];
                double[] foldedMm = new double[] { 0, 0, 0 };
                if (foldedBox != null && foldedBox.Length >= 6)
                {
                    foldedMm = new double[]
                    {
                        Math.Round(Math.Abs(foldedBox[3] - foldedBox[0]) * 1000.0, 2),
                        Math.Round(Math.Abs(foldedBox[4] - foldedBox[1]) * 1000.0, 2),
                        Math.Round(Math.Abs(foldedBox[5] - foldedBox[2]) * 1000.0, 2)
                    };
                }

                // Temporarily flatten to read exact flat pattern outer blank dimensions (L x W)
                double[] flatBlankMm = new double[] { 0, 0 };
                if (hasFlatPattern)
                {
                    try
                    {
                        model.SetBendState((int)swSMBendState_e.swSMBendStateFlattened);
                        model.ForceRebuild3(false);
                        double[] fbox = part.GetPartBox(true) as double[];
                        if (fbox != null && fbox.Length >= 6)
                        {
                            double[] d3 = new double[]
                            {
                                Math.Abs(fbox[3] - fbox[0]) * 1000.0,
                                Math.Abs(fbox[4] - fbox[1]) * 1000.0,
                                Math.Abs(fbox[5] - fbox[2]) * 1000.0
                            };
                            Array.Sort(d3);
                            flatBlankMm = new double[] { Math.Round(d3[2], 2), Math.Round(d3[1], 2) };
                            if (thicknessMm <= 0.0) thicknessMm = Math.Round(d3[0], 3);
                        }
                    }
                    finally
                    {
                        try
                        {
                            model.SetBendState((int)swSMBendState_e.swSMBendStateFolded);
                            model.ForceRebuild3(false);
                        }
                        catch { }
                    }
                }

                Dictionary<string, object> res = new Dictionary<string, object>();
                res["title"] = model.GetTitle() ?? "";
                res["path"] = model.GetPathName() ?? "";
                res["is_sheet_metal"] = (thicknessMm > 0.0 || hasFlatPattern);
                res["thickness_mm"] = thicknessMm;
                res["bend_radius_mm"] = bendRadiusMm;
                res["k_factor"] = kFactor;
                res["bend_feature_count"] = bendFeatureCount;
                res["has_flat_pattern"] = hasFlatPattern;
                res["folded_bbox_mm"] = foldedMm;
                res["flat_blank_mm"] = flatBlankMm;
                return res;
            }
            finally
            {
                if (openedByUs && model != null)
                {
                    try { app.CloseDoc(model.GetTitle()); } catch { }
                }
            }
        }

        // ==================================================================
        // 6. DRAWING: ADD FLAT PATTERN VIEW WITH BEND LINES & BEND NOTES
        // ==================================================================

        public static Dictionary<string, object> AddFlatPatternView(
            SwSession session,
            string partPath,
            bool showBendLines,
            bool showBendNotes,
            double placeXmm,
            double placeYmm)
        {
            ModelDoc2 model;
            DrawingDoc drw = RequireActiveDrawing(session, out model);

            string resolvedPart = partPath;
            if (string.IsNullOrWhiteSpace(resolvedPart))
            {
                View first = (View)drw.GetFirstView();
                if (first != null) first = (View)first.GetNextView();
                if (first != null) resolvedPart = first.GetReferencedModelName();
            }
            if (string.IsNullOrWhiteSpace(resolvedPart) || !File.Exists(resolvedPart))
            {
                throw new FileNotFoundException("Sheet metal part_path not found for Flat Pattern view.", resolvedPart ?? "");
            }
            resolvedPart = Path.GetFullPath(resolvedPart);

            Dictionary<string, object> smInfo = InspectBends(session, resolvedPart);
            double bendR = Convert.ToDouble(smInfo["bend_radius_mm"]);
            double kFac = Convert.ToDouble(smInfo["k_factor"]);
            double[] flatBlank = smInfo["flat_blank_mm"] as double[];

            Sheet sheet = (Sheet)drw.GetCurrentSheet();
            double[] props = sheet.GetProperties2() as double[];
            double sheetW = (props != null && props.Length >= 7 && props[5] > 0.05) ? props[5] : 0.420;
            double sheetH = (props != null && props.Length >= 7 && props[6] > 0.05) ? props[6] : 0.297;

            // Find a guaranteed non-overlapping slot on Landscape A3 when placeXmm/placeYmm are 0
            double px = placeXmm > 0 ? placeXmm * MM_TO_M : sheetW * 0.78;
            double py = placeYmm > 0 ? placeYmm * MM_TO_M : sheetH * 0.70;
            if (placeXmm <= 0 && placeYmm <= 0)
            {
                // Inspect existing views to place FlatPattern cleanly to the right of Front/Left
                // or in the largest open quadrant
                double maxRightX = 0.0;
                View ev = (View)drw.GetFirstView();
                if (ev != null) ev = (View)ev.GetNextView();
                while (ev != null)
                {
                    double[] eo = ev.GetOutline() as double[];
                    if (eo != null && eo.Length >= 4 && eo[2] > maxRightX)
                    {
                        maxRightX = eo[2];
                    }
                    ev = (View)ev.GetNextView();
                }
                if ((sheetW - maxRightX) > 0.085)
                {
                    px = maxRightX + (sheetW - maxRightX) * 0.50;
                    py = sheetH * 0.68;
                }
                else
                {
                    px = sheetW * 0.66;
                    py = sheetH * 0.36;
                }
            }

            View flatView = (View)drw.CreateFlatPatternViewFromModelView3(
                resolvedPart, "", px, py, 0.0, false, false);
            if (flatView == null)
            {
                throw new InvalidOperationException("CreateFlatPatternViewFromModelView3 returned null (verify part has FlatPattern feature).");
            }

            // Clean Hidden Lines Removed + Show Sheet Metal Bend Notes per drawing_rules.md
            flatView.SetDisplayMode4(false, 2, false, true, true);
            try { flatView.ShowSheetMetalBendNotes = showBendNotes; } catch { }
            model.ForceRebuild3(false);

            // Auto-fit scale inside available A3 slot without breaking A3 format!
            double[] fo = flatView.GetOutline() as double[];
            if (fo != null && fo.Length >= 4)
            {
                double fw = Math.Max(fo[2] - fo[0], 1e-6);
                double fh = Math.Max(fo[3] - fo[1], 1e-6);
                double maxW = Math.Max(0.070, Math.Min(sheetW * 0.44, (sheetW - px) * 1.85));
                double maxH = sheetH * 0.44;
                if (fw > maxW || fh > maxH)
                {
                    double[] sr = flatView.ScaleRatio as double[];
                    double curR = (sr != null && sr.Length >= 2 && sr[1] > 0) ? (sr[0] / sr[1]) : 0.5;
                    double targetR = curR * Math.Min(maxW / fw, maxH / fh) * 0.90;
                    double[][] scales = new double[][]
                    {
                        new double[] { 2, 1 }, new double[] { 1, 1 }, new double[] { 1, 2 },
                        new double[] { 1, 2.5 }, new double[] { 1, 4 }, new double[] { 1, 5 },
                        new double[] { 1, 10 }, new double[] { 1, 20 }
                    };
                    double bn = 1, bd = 10;
                    for (int i = 0; i < scales.Length; i++)
                    {
                        if ((scales[i][0] / scales[i][1]) <= targetR + 1e-6)
                        {
                            bn = scales[i][0];
                            bd = scales[i][1];
                            break;
                        }
                    }
                    flatView.UseSheetScale = 0;
                    flatView.ScaleRatio = new double[] { bn, bd };
                    flatView.Position = new double[] { px, py };
                    model.ForceRebuild3(false);
                }
            }

            double[] finalOut = flatView.GetOutline() as double[];

            // Add center marks on flat pattern holes
            try
            {
                model.ClearSelection2(true);
                if (model.Extension.SelectByID2(flatView.Name, "DRAWINGVIEW", 0, 0, 0, false, 0, null, 0))
                {
                    flatView.AutoInsertCenterMarks2(1, 0, true, true, true, 0.0025, 0.0015, true, false, 0.0);
                }
            }
            catch { }

            // Place standard "ACINIM: R=... K=... | KESIM ZARFI: L x W mm" header right above flat pattern
            if (finalOut != null && finalOut.Length >= 4)
            {
                string blankText = (flatBlank != null && flatBlank.Length >= 2 && flatBlank[0] > 0)
                    ? string.Format("  |  KESIM ZARFI: {0:0.#} x {1:0.#} mm", flatBlank[0], flatBlank[1])
                    : "";
                string header = string.Format("ACINIM  R={0:0.##}  K={1:0.##}{2}", bendR, kFac, blankText);
                drw.ActivateSheet(sheet.GetName());
                model.ClearSelection2(true);
                Note note = (Note)model.InsertNote(header);
                if (note != null)
                {
                    Annotation ann = (Annotation)note.GetAnnotation();
                    if (ann != null)
                    {
                        ann.SetPosition2(finalOut[0], Math.Min(sheetH - 0.014, finalOut[3] + 0.010), 0.0);
                    }
                }
            }

            model.ClearSelection2(true);
            model.ForceRebuild3(false);
            try { model.ViewZoomtofit2(); } catch { }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["name"] = flatView.Name;
            res["is_flat_pattern"] = flatView.IsFlatPatternView();
            res["show_bend_notes"] = showBendNotes;
            res["bend_radius_mm"] = bendR;
            res["k_factor"] = kFac;
            res["flat_blank_mm"] = flatBlank;
            if (finalOut != null && finalOut.Length >= 4)
            {
                res["outline_mm"] = new double[]
                {
                    Math.Round(finalOut[0] * 1000.0, 2), Math.Round(finalOut[1] * 1000.0, 2),
                    Math.Round(finalOut[2] * 1000.0, 2), Math.Round(finalOut[3] * 1000.0, 2)
                };
            }
            return res;
        }

        // ==================================================================
        // 7. DRAWING: 8-ITEM STANDARD SHEET METAL PRODUCTION NOTES BLOCK
        // ==================================================================

        public static Dictionary<string, object> SetSheetMetalNotes(
            SwSession session,
            string partName,
            double thicknessMm,
            double bendRadiusMm,
            double kFactor,
            string material,
            string coating,
            string dxfFilename)
        {
            ModelDoc2 model;
            DrawingDoc drw = RequireActiveDrawing(session, out model);
            Sheet sheet = (Sheet)drw.GetCurrentSheet();
            double[] props = sheet.GetProperties2() as double[];
            double sheetW = (props != null && props.Length >= 7 && props[5] > 0.05) ? props[5] : 0.420;

            string dxfRef = !string.IsNullOrWhiteSpace(dxfFilename)
                ? dxfFilename
                : string.Format("{0}_s{1:0.##}.dxf", string.IsNullOrWhiteSpace(partName) ? "Parca" : partName, thicknessMm);
            string matStr = !string.IsNullOrWhiteSpace(material)
                ? material
                : string.Format("Sac {0:0.##} mm Celik EN 10114", thicknessMm);
            string coatStr = !string.IsNullOrWhiteSpace(coating) ? coating : "Belirtilmedi (Ham / Boya)";
            double kf = (kFactor > 0.01 && kFactor < 1.0) ? kFactor : 0.47;

            List<string> lines = new List<string>();
            lines.Add("SAC METAL IMALAT NOTLARI:");
            lines.Add("1. * Referans olculer");
            lines.Add("2. ** Kalip / abkant olcusu");
            lines.Add("3. Lazer DXF Dosyasi: " + dxfRef);
            lines.Add("4. Genel Tolerans: DIN ISO 2768 - m");
            lines.Add(string.Format("5. Ic Bukum R = {0:0.##} mm, K-Faktoru = {1:0.##}", bendRadiusMm, kf));
            lines.Add("6. Keskin kenarlari kiriniz, capak aliniz 0,1..0,3 mm");
            lines.Add("7. Tum olculer mm cinsindendir");
            lines.Add("8. Malzeme: " + matStr + "  |  Kaplama: " + coatStr);

            string text = string.Join("\r\n", lines.ToArray());
            drw.ActivateSheet(sheet.GetName());
            model.ClearSelection2(true);
            Note note = (Note)model.InsertNote(text);
            if (note != null)
            {
                Annotation ann = (Annotation)note.GetAnnotation();
                if (ann != null)
                {
                    // Place cleanly at bottom-center/left on blank A3 sheet
                    ann.SetPosition2(0.018, 0.052, 0.0);
                }
            }

            model.ClearSelection2(true);
            model.ForceRebuild3(false);

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["note_added"] = (note != null);
            res["dxf_reference"] = dxfRef;
            return res;
        }

        // ==================================================================
        // 8. EXPORT 1:1 LASER-READY FLAT PATTERN .DXF (Layer 0, Geometry Only!)
        // ==================================================================

        public static Dictionary<string, object> ExportFlatDxf(
            SwSession session,
            string partPath,
            string outputDxfPath)
        {
            SldWorks app = session.GetApp(true);
            ModelDoc2 model = null;
            bool openedByUs = false;

            ModelDoc2 prevActive = (ModelDoc2)app.ActiveDoc;
            string prevTitle = prevActive != null ? (prevActive.GetTitle() ?? "") : "";

            if (!string.IsNullOrWhiteSpace(partPath))
            {
                string abs = Path.GetFullPath(partPath);
                if (!File.Exists(abs)) throw new FileNotFoundException("Part file not found.", abs);
                model = (ModelDoc2)app.GetOpenDocumentByName(abs);
                if (model == null)
                {
                    int errs = 0, warns = 0;
                    int opts = (int)swOpenDocOptions_e.swOpenDocOptions_Silent;
                    model = (ModelDoc2)app.OpenDoc6(abs, (int)swDocumentTypes_e.swDocPART, opts, "", ref errs, ref warns);
                    if (model == null) throw new InvalidOperationException("Failed to open part: " + abs);
                    openedByUs = true;
                }
            }
            else
            {
                model = RequireActivePart(session);
            }

            try
            {
                // SolidWorks PartDoc.ExportToDWG2 requires the Part to be the ACTIVE document
                int actErr = 0;
                app.ActivateDoc3(model.GetTitle(), false, (int)swRebuildOnActivation_e.swDontRebuildActiveDoc, ref actErr);

                string modelPath = model.GetPathName();
                if (string.IsNullOrWhiteSpace(modelPath))
                {
                    throw new InvalidOperationException("Part must be saved before exporting flat pattern DXF.");
                }

                string absDxf = Path.GetFullPath(outputDxfPath);
                string dir = Path.GetDirectoryName(absDxf);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                if (File.Exists(absDxf)) File.Delete(absDxf);

                PartDoc part = (PartDoc)model;
                // SheetMetalOptions bitmask:
                //   Bit 0 (1) = Export Flat Pattern geometry ONLY
                //   Bit 1 (2) = Hidden edges (0 = OFF)
                //   Bit 2 (4) = Bend lines (0 = OFF -> prevents laser from cutting bend lines!)
                int smOptions = 1;
                bool ok = part.ExportToDWG2(
                    absDxf,
                    modelPath,
                    (int)swExportToDWG_e.swExportToDWG_ExportSheetMetal,
                    true,
                    null,
                    false,
                    false,
                    smOptions,
                    null);

                if (!ok || !File.Exists(absDxf))
                {
                    throw new InvalidOperationException("PartDoc.ExportToDWG2 failed for: " + absDxf);
                }

                Dictionary<string, object> res = new Dictionary<string, object>();
                res["dxf_path"] = absDxf;
                res["part_path"] = modelPath;
                res["scale"] = "1:1";
                res["bend_lines_included"] = false;
                res["layer_mode"] = "Layer 0 pure laser geometry";
                return res;
            }
            finally
            {
                if (openedByUs && model != null)
                {
                    try { app.CloseDoc(model.GetTitle()); } catch { }
                }
                if (!string.IsNullOrWhiteSpace(prevTitle))
                {
                    try
                    {
                        int rErr = 0;
                        app.ActivateDoc3(prevTitle, false, (int)swRebuildOnActivation_e.swDontRebuildActiveDoc, ref rErr);
                    }
                    catch { }
                }
            }
        }
    }
}
