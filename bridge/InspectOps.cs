using System;
using System.Collections.Generic;
using System.IO;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwBridge
{
    public static class InspectOps
    {
        private static readonly HashSet<string> SystemFeatureTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "HistoryFolder", "SelectionSetFolder", "SensorFolder", "DetailCabinet",
            "SolidBodyFolder", "SurfaceBodyFolder", "MaterialFolder", "RefPlane",
            "OriginProfileFeature", "ProfileFeature", "3DProfileFeature", "RefAxis",
            "RefPoint", "CoordSys", "EqnFolder", "CommentsFolder", "FavoriteFolder",
            "FtrFolder", "EndTag", "EnvFolder", "MateGroup", "LiveSectionFolder",
            "DocsFolder", "InkMarkupFolder"
        };

        private static readonly HashSet<string> SheetMetalTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "SheetMetal", "SMBaseFlange", "EdgeFlange", "MiterFlange", "Hem", "Jog",
            "SketchedBend", "FlatPattern", "SheetMetalFolder", "Bends", "ProcessBends",
            "FlattenBends", "OneBend", "SketchBend", "LoftedBend", "SweptFlange"
        };

        private static readonly HashSet<string> RevolveTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Revolution", "RevolutionThin", "RevCut", "RevCutThin", "Thread", "CosmeticThread", "Helix"
        };

        private static readonly HashSet<string> BossTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Extrusion", "ExtrusionThin", "Boss", "BossThin", "Sweep", "Loft", "BoundaryBoss", "Thicken"
        };

        private static readonly HashSet<string> HoleCutTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "HoleWzd", "SimpleHole", "HoleSeries", "Cut", "CutThin", "RevCut", "RevCutThin",
            "SweepCut", "LoftCut", "BoundaryCut", "Shell", "ThickenCut"
        };

        private static readonly HashSet<string> FinishingTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Fillet", "Chamfer", "Draft", "MirrorSolid", "MirrorPattern",
            "LPattern", "CirPattern", "CurvePattern", "SketchPattern", "VarFillet"
        };

        private static double R3(double v)
        {
            return Math.Round(v, 3);
        }

        private static bool IsCutFeatureName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string low = name.ToLowerInvariant();
            return low.Contains("cut") || low.Contains("kes") || low.Contains("hole") || low.Contains("delik");
        }

        public static Dictionary<string, object> InspectPart(SwSession session, string filePath, bool keepOpen)
        {
            SldWorks app = session.GetApp(true);
            ModelDoc2 model = null;
            bool openedByUs = false;

            if (!string.IsNullOrWhiteSpace(filePath))
            {
                string absPath = Path.GetFullPath(filePath);
                if (!File.Exists(absPath))
                {
                    throw new FileNotFoundException("Part file not found.", absPath);
                }
                model = (ModelDoc2)app.GetOpenDocumentByName(absPath);
                if (model == null)
                {
                    int errs = 0;
                    int warns = 0;
                    int opts = (int)swOpenDocOptions_e.swOpenDocOptions_Silent;
                    if (!keepOpen)
                    {
                        opts |= (int)swOpenDocOptions_e.swOpenDocOptions_ReadOnly;
                    }
                    model = (ModelDoc2)app.OpenDoc6(
                        absPath,
                        (int)swDocumentTypes_e.swDocPART,
                        opts,
                        "",
                        ref errs,
                        ref warns);
                    if (model == null)
                    {
                        throw new InvalidOperationException(
                            string.Format("Failed to open '{0}' (errors={1}, warnings={2}).", absPath, errs, warns));
                    }
                    openedByUs = true;
                }
                if (keepOpen)
                {
                    int actErr = 0;
                    app.ActivateDoc3(model.GetTitle(), false, (int)swRebuildOnActivation_e.swDontRebuildActiveDoc, ref actErr);
                    app.Visible = true;
                    try { model.ViewZoomtofit2(); } catch { }
                }
            }
            else
            {
                model = (ModelDoc2)app.ActiveDoc;
                if (model == null)
                {
                    throw new InvalidOperationException("No active document and no file_path provided.");
                }
            }

            if (model.GetType() != (int)swDocumentTypes_e.swDocPART)
            {
                throw new InvalidOperationException("Target document is not a Part (.SLDPRT): " + SwSession.DocTypeName(model.GetType()));
            }

            PartDoc part = (PartDoc)model;
            try
            {
                // 1. Real 3D Bounding Box in meters -> mm
                double[] box = part.GetPartBox(true) as double[];
                if (box == null || box.Length < 6)
                {
                    throw new InvalidOperationException("GetPartBox returned empty; part may have no solid bodies.");
                }

                double dx = Math.Abs(box[3] - box[0]) * 1000.0;
                double dy = Math.Abs(box[4] - box[1]) * 1000.0;
                double dz = Math.Abs(box[5] - box[2]) * 1000.0;
                double[] sorted = new double[] { dx, dy, dz };
                Array.Sort(sorted);

                // 2. Mass Properties & Material
                double massKg = 0.0;
                double volumeMm3 = 0.0;
                double areaMm2 = 0.0;
                double[] comMm = new double[] { 0.0, 0.0, 0.0 };
                try
                {
                    MassProperty2 mp = (MassProperty2)model.Extension.CreateMassProperty2();
                    if (mp != null)
                    {
                        mp.Recalculate();
                        massKg = Math.Round(mp.Mass, 6);
                        volumeMm3 = R3(mp.Volume * 1e9);
                        areaMm2 = R3(mp.SurfaceArea * 1e6);
                        double[] com = mp.CenterOfMass as double[];
                        if (com != null && com.Length >= 3)
                        {
                            comMm = new double[] { R3(com[0] * 1000.0), R3(com[1] * 1000.0), R3(com[2] * 1000.0) };
                        }
                    }
                }
                catch { }

                string material = "Unspecified";
                try
                {
                    string dbName = "";
                    string matName = part.GetMaterialPropertyName2("", out dbName);
                    if (!string.IsNullOrWhiteSpace(matName))
                    {
                        material = matName.Trim();
                    }
                }
                catch { }

                // 3. Feature Tree Traversal
                List<object> featureList = new List<object>();
                int smCount = 0, revCount = 0, bossCount = 0, cutCount = 0, finCount = 0;
                bool hasShell = false, hasHoleWzd = false, primaryIsRevolve = false, primaryFound = false;

                Feature feat = (Feature)model.FirstFeature();
                while (feat != null)
                {
                    string fName = feat.Name ?? "";
                    string fType = feat.GetTypeName2() ?? "";
                    bool suppressed = false;
                    try
                    {
                        bool[] supArr = feat.IsSuppressed2(1, null) as bool[];
                        if (supArr != null && supArr.Length > 0) suppressed = supArr[0];
                    }
                    catch { }

                    if (!string.IsNullOrEmpty(fType) && !SystemFeatureTypes.Contains(fType))
                    {
                        Dictionary<string, object> fDict = new Dictionary<string, object>();
                        fDict["name"] = fName;
                        fDict["type_name"] = fType;
                        fDict["suppressed"] = suppressed;
                        featureList.Add(fDict);

                        if (!suppressed)
                        {
                            if (SheetMetalTypes.Contains(fType)) smCount++;
                            if (RevolveTypes.Contains(fType)) revCount++;
                            if (BossTypes.Contains(fType) || (fType == "ICE" && !IsCutFeatureName(fName))) bossCount++;
                            if (HoleCutTypes.Contains(fType) || (fType == "ICE" && IsCutFeatureName(fName))) cutCount++;
                            if (FinishingTypes.Contains(fType)) finCount++;
                            if (string.Equals(fType, "Shell", StringComparison.OrdinalIgnoreCase)) hasShell = true;
                            if (string.Equals(fType, "HoleWzd", StringComparison.OrdinalIgnoreCase)) hasHoleWzd = true;

                            if (!primaryFound)
                            {
                                if (RevolveTypes.Contains(fType))
                                {
                                    primaryIsRevolve = true;
                                    primaryFound = true;
                                }
                                else if (BossTypes.Contains(fType) || SheetMetalTypes.Contains(fType))
                                {
                                    primaryFound = true;
                                }
                            }
                        }
                    }

                    feat = (Feature)feat.GetNextFeature();
                }

                // 4. Solid Bodies & Surface Topology
                object[] bodies = part.GetBodies2((int)swBodyType_e.swSolidBody, true) as object[];
                int bodyCount = bodies != null ? bodies.Length : 0;
                int faceCount = 0, edgeCount = 0;
                int planeCnt = 0, cylCnt = 0, coneCnt = 0, sphereCnt = 0, torusCnt = 0, bsurfCnt = 0, otherCnt = 0;
                double totalArea = 0.0, planarArea = 0.0, cylConeArea = 0.0, maxCylRadiusM = 0.0;

                if (bodies != null)
                {
                    for (int b = 0; b < bodies.Length; b++)
                    {
                        Body2 body = bodies[b] as Body2;
                        if (body == null) continue;

                        object[] edges = body.GetEdges() as object[];
                        if (edges != null) edgeCount += edges.Length;

                        object[] faces = body.GetFaces() as object[];
                        if (faces == null) continue;

                        for (int f = 0; f < faces.Length; f++)
                        {
                            Face2 face = faces[f] as Face2;
                            if (face == null) continue;
                            faceCount++;

                            double fArea = face.GetArea();
                            totalArea += fArea;

                            Surface surf = (Surface)face.GetSurface();
                            int stype = surf != null ? surf.Identity() : 0;
                            if (stype == (int)swSurfaceTypes_e.PLANE_TYPE)
                            {
                                planeCnt++;
                                planarArea += fArea;
                            }
                            else if (stype == (int)swSurfaceTypes_e.CYLINDER_TYPE)
                            {
                                cylCnt++;
                                cylConeArea += fArea;
                                try
                                {
                                    double[] cp = surf.CylinderParams as double[];
                                    if (cp != null && cp.Length >= 7)
                                    {
                                        double rad = Math.Abs(cp[6]);
                                        if (rad > maxCylRadiusM) maxCylRadiusM = rad;
                                    }
                                }
                                catch { }
                            }
                            else if (stype == (int)swSurfaceTypes_e.CONE_TYPE)
                            {
                                coneCnt++;
                                cylConeArea += fArea;
                            }
                            else if (stype == (int)swSurfaceTypes_e.SPHERE_TYPE) sphereCnt++;
                            else if (stype == (int)swSurfaceTypes_e.TORUS_TYPE) torusCnt++;
                            else if (stype == (int)swSurfaceTypes_e.BSURF_TYPE) bsurfCnt++;
                            else otherCnt++;
                        }
                    }
                }

                double planarRatio = totalArea > 1e-12 ? Math.Round(planarArea / totalArea, 4) : 0.0;
                double cylRatio = totalArea > 1e-12 ? Math.Round(cylConeArea / totalArea, 4) : 0.0;

                // 5. 3-Profile Classification
                bool pairLowRound = sorted[1] > 1e-3 && Math.Abs(sorted[1] - sorted[0]) / sorted[1] <= 0.15;
                bool pairHighRound = sorted[2] > 1e-3 && Math.Abs(sorted[2] - sorted[1]) / sorted[2] <= 0.15;
                string profile;
                List<string> reasons = new List<string>();

                if (smCount > 0)
                {
                    profile = "sheet_metal";
                    reasons.Add("Active sheet metal features detected (" + smCount + ").");
                }
                else if ((primaryIsRevolve && cylRatio >= 0.35)
                    || (cylRatio >= 0.50 && (pairLowRound || pairHighRound))
                    || (revCount > 0 && bossCount == 0 && cylRatio >= 0.30))
                {
                    profile = "cylindrical";
                    reasons.Add(string.Format("Rotational/cylindrical part (cyl/cone area {0:P1}).", cylRatio));
                }
                else
                {
                    profile = "prismatic";
                    reasons.Add(string.Format("General mechanical part (planar {0:P1}, cyl/cone {1:P1}).", planarRatio, cylRatio));
                }

                bool needsSection = hasShell || hasHoleWzd || (cutCount >= 2 && cylCnt >= 2);
                bool needsBroken = false;
                if (profile == "cylindrical")
                {
                    double refD = pairLowRound ? sorted[1] : sorted[0];
                    if (refD > 1e-3 && (sorted[2] / refD) >= 4.0)
                    {
                        needsBroken = true;
                        reasons.Add(string.Format("Slender shaft (L/D={0:F1}) -> Broken View recommended.", sorted[2] / refD));
                    }
                }

                Dictionary<string, object> dims = new Dictionary<string, object>();
                dims["x"] = R3(dx);
                dims["y"] = R3(dy);
                dims["z"] = R3(dz);
                dims["min"] = R3(sorted[0]);
                dims["mid"] = R3(sorted[1]);
                dims["max"] = R3(sorted[2]);

                Dictionary<string, object> surfCounts = new Dictionary<string, object>();
                surfCounts["plane"] = planeCnt;
                surfCounts["cylinder"] = cylCnt;
                surfCounts["cone"] = coneCnt;
                surfCounts["sphere"] = sphereCnt;
                surfCounts["torus"] = torusCnt;
                surfCounts["bsurf"] = bsurfCnt;
                surfCounts["other"] = otherCnt;

                Dictionary<string, object> featCounts = new Dictionary<string, object>();
                featCounts["sheet_metal"] = smCount;
                featCounts["revolve"] = revCount;
                featCounts["boss_extrude"] = bossCount;
                featCounts["holes_and_cuts"] = cutCount;
                featCounts["finishing"] = finCount;

                Dictionary<string, object> res = new Dictionary<string, object>();
                res["title"] = model.GetTitle() ?? "";
                res["path"] = model.GetPathName() ?? "";
                res["material"] = material;
                res["bbox_min_mm"] = new double[] { R3(box[0] * 1000.0), R3(box[1] * 1000.0), R3(box[2] * 1000.0) };
                res["bbox_max_mm"] = new double[] { R3(box[3] * 1000.0), R3(box[4] * 1000.0), R3(box[5] * 1000.0) };
                res["dimensions_mm"] = dims;
                res["mass_kg"] = massKg;
                res["mass_g"] = R3(massKg * 1000.0);
                res["volume_mm3"] = volumeMm3;
                res["surface_area_mm2"] = areaMm2;
                res["center_of_mass_mm"] = comMm;
                res["solid_body_count"] = bodyCount;
                res["face_count"] = faceCount;
                res["edge_count"] = edgeCount;
                res["surface_counts"] = surfCounts;
                res["planar_area_ratio"] = planarRatio;
                res["cylindrical_area_ratio"] = cylRatio;
                res["max_cylinder_radius_mm"] = R3(maxCylRadiusM * 1000.0);
                res["feature_counts"] = featCounts;
                res["modeling_features"] = featureList;
                res["profile"] = profile;
                res["classification_reasons"] = reasons;
                res["needs_section_view"] = needsSection;
                res["needs_broken_view"] = needsBroken;
                res["needs_flat_pattern"] = (profile == "sheet_metal");
                return res;
            }
            finally
            {
                if (openedByUs && !keepOpen)
                {
                    try
                    {
                        model.ClearSelection2(true);
                        app.CloseDoc(model.GetTitle());
                    }
                    catch { }
                }
            }
        }
    }
}
