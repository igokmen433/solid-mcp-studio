using System;
using System.Collections.Generic;
using System.IO;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwBridge
{
    public static class DrawingOps
    {
        private const double MM_TO_M = 0.001;

        private const int MODE_HIDDEN_VISIBLE = 1;
        private const int MODE_HIDDEN_REMOVED = 2;
        private const int MODE_SHADED_WITH_EDGES = 3;

        private static readonly double[][] IsoScales = new double[][]
        {
            new double[] { 5.0, 1.0 },
            new double[] { 2.0, 1.0 },
            new double[] { 1.0, 1.0 },
            new double[] { 1.0, 2.0 },
            new double[] { 1.0, 2.5 },
            new double[] { 1.0, 5.0 },
            new double[] { 1.0, 10.0 },
            new double[] { 1.0, 20.0 },
            new double[] { 1.0, 50.0 }
        };

        private static DrawingDoc RequireActiveDrawing(SwSession session, out ModelDoc2 model)
        {
            SldWorks app = session.GetApp(true);
            model = (ModelDoc2)app.ActiveDoc;
            if (model == null)
            {
                throw new InvalidOperationException("No active SolidWorks document.");
            }
            if (model.GetType() != (int)swDocumentTypes_e.swDocDRAWING)
            {
                throw new InvalidOperationException("Active document is not a Drawing (.SLDDRW).");
            }
            return (DrawingDoc)model;
        }

        private static string FormatScale(double num, double den)
        {
            string nStr = Math.Abs(num - Math.Round(num)) < 1e-6 ? ((int)Math.Round(num)).ToString() : num.ToString("0.##");
            string dStr = Math.Abs(den - Math.Round(den)) < 1e-6 ? ((int)Math.Round(den)).ToString() : den.ToString("0.##");
            return nStr + ":" + dStr;
        }

        private static void GetSheetMetrics(
            DrawingDoc drw,
            out Sheet sheet,
            out double sheetW,
            out double sheetH,
            out bool isPortrait,
            out double safeXmin,
            out double safeXmax,
            out double safeYmin,
            out double safeYmax,
            out double[] tbRect)
        {
            sheet = (Sheet)drw.GetCurrentSheet();
            double[] props = sheet.GetProperties2() as double[];
            sheetW = (props != null && props.Length >= 7 && props[5] > 0.05) ? props[5] : 0.420;
            sheetH = (props != null && props.Length >= 7 && props[6] > 0.05) ? props[6] : 0.297;
            isPortrait = sheetH > sheetW;

            safeXmin = 0.025;
            safeXmax = sheetW - 0.015;
            safeYmax = sheetH - 0.015;

            string tplName = "";
            try { tplName = sheet.GetTemplateName() ?? ""; } catch { }
            bool hasTitleBlock = !string.IsNullOrWhiteSpace(tplName);

            if (!hasTitleBlock)
            {
                // Blank sheet without title block table
                tbRect = new double[] { 0.0, 0.0, 0.0, 0.0 };
                safeYmin = 0.015;
            }
            else if (isPortrait)
            {
                // Portrait A4 ISO title block spans full bottom width (~0..72mm)
                tbRect = new double[] { 0.0, 0.0, sheetW, 0.074 };
                safeYmin = tbRect[3] + 0.008;
            }
            else
            {
                // Landscape A3/A2/A1 ISO title block sits bottom-right (~185x64mm)
                double tbW = Math.Min(0.190, sheetW * 0.58);
                tbRect = new double[] { sheetW - tbW - 0.010, 0.0, sheetW, 0.068 };
                safeYmin = 0.015;
            }
        }

        private static bool RectsOverlap(double[] a, double[] b, double margin)
        {
            return !(
                (a[2] + margin) <= b[0] ||
                (b[2] + margin) <= a[0] ||
                (a[3] + margin) <= b[1] ||
                (b[3] + margin) <= a[1]);
        }

        private static double[] GetViewOutline(View view)
        {
            double[] o = view.GetOutline() as double[];
            if (o == null || o.Length < 4)
            {
                throw new InvalidOperationException("Failed to read GetOutline() for view: " + view.Name);
            }
            return o;
        }

        private static void SetViewPosition(View view, double cx, double cy)
        {
            view.Position = new double[] { cx, cy };
        }

        private static string FindIsoSheetFormat(SldWorks app, string sheetSize, out int paperSize, out double wM, out double hM)
        {
            string sz = (sheetSize ?? "A3").Trim().ToUpperInvariant();
            string fileName;
            if (sz == "A4")
            {
                paperSize = (int)swDwgPaperSizes_e.swDwgPaperA4size;
                wM = 0.210; hM = 0.297;
                fileName = "a4 - iso.slddrt";
            }
            else if (sz == "A2")
            {
                paperSize = (int)swDwgPaperSizes_e.swDwgPaperA2size;
                wM = 0.594; hM = 0.420;
                fileName = "a2 - iso.slddrt";
            }
            else if (sz == "A1")
            {
                paperSize = (int)swDwgPaperSizes_e.swDwgPaperA1size;
                wM = 0.841; hM = 0.594;
                fileName = "a1 - iso.slddrt";
            }
            else
            {
                paperSize = (int)swDwgPaperSizes_e.swDwgPaperA3size;
                wM = 0.420; hM = 0.297;
                fileName = "a3 - iso.slddrt";
            }

            List<string> dirs = new List<string>();
            try
            {
                string pref = app.GetUserPreferenceStringValue((int)swUserPreferenceStringValue_e.swFileLocationsSheetFormat);
                if (!string.IsNullOrWhiteSpace(pref))
                {
                    string[] parts = pref.Split(';');
                    for (int i = 0; i < parts.Length; i++)
                    {
                        string d = parts[i].Trim();
                        if (!string.IsNullOrEmpty(d) && Directory.Exists(d)) dirs.Add(d);
                    }
                }
            }
            catch { }

            string swRoot = @"C:\ProgramData\SOLIDWORKS";
            if (Directory.Exists(swRoot))
            {
                string[] found = Directory.GetFiles(swRoot, fileName, SearchOption.AllDirectories);
                if (found.Length > 0)
                {
                    Array.Sort(found, StringComparer.OrdinalIgnoreCase);
                    return found[found.Length - 1];
                }
            }

            for (int i = 0; i < dirs.Count; i++)
            {
                string candidate = Path.Combine(dirs[i], fileName);
                if (File.Exists(candidate)) return candidate;
            }

            throw new FileNotFoundException("Could not find ISO sheet format: " + fileName);
        }

        private static List<View> GetAllDrawingViews(DrawingDoc drw)
        {
            List<View> views = new List<View>();
            View v = (View)drw.GetFirstView();
            if (v != null)
            {
                // First view is always the Sheet itself; skip it
                v = (View)v.GetNextView();
            }
            while (v != null)
            {
                views.Add(v);
                v = (View)v.GetNextView();
            }
            return views;
        }

        private static View FindViewByName(DrawingDoc drw, string viewName)
        {
            List<View> views = GetAllDrawingViews(drw);
            if (string.IsNullOrWhiteSpace(viewName))
            {
                return views.Count > 0 ? views[0] : null;
            }
            for (int i = 0; i < views.Count; i++)
            {
                if (string.Equals(views[i].Name, viewName, StringComparison.OrdinalIgnoreCase))
                {
                    return views[i];
                }
            }
            return null;
        }

        private static string ResolvePartPath(SwSession session, string partPath)
        {
            if (!string.IsNullOrWhiteSpace(partPath))
            {
                string abs = Path.GetFullPath(partPath);
                if (!File.Exists(abs)) throw new FileNotFoundException("Part file not found.", abs);
                return abs;
            }

            SldWorks app = session.GetApp(true);
            ModelDoc2 active = (ModelDoc2)app.ActiveDoc;
            if (active != null && active.GetType() == (int)swDocumentTypes_e.swDocPART)
            {
                string p = active.GetPathName();
                if (!string.IsNullOrWhiteSpace(p) && File.Exists(p)) return p;
            }

            // If active doc is already a drawing, look at its first view's referenced document
            if (active != null && active.GetType() == (int)swDocumentTypes_e.swDocDRAWING)
            {
                List<View> views = GetAllDrawingViews((DrawingDoc)active);
                for (int i = 0; i < views.Count; i++)
                {
                    string rp = views[i].GetReferencedModelName();
                    if (!string.IsNullOrWhiteSpace(rp) && File.Exists(rp)) return rp;
                }
            }

            throw new InvalidOperationException("Please provide part_path (or have a saved .SLDPRT active).");
        }

        // ==================================================================
        // 1. CREATE ISO SHEET (First Angle Projection)
        // ==================================================================

        public static Dictionary<string, object> CreateSheet(
            SwSession session,
            string partPath,
            string sheetSize,
            double scaleNum,
            double scaleDen,
            bool showTitleBlock = false)
        {
            SldWorks app = session.GetApp(true);
            string resolvedPart = "";
            string chosenSheet = (sheetSize ?? "auto").Trim().ToUpperInvariant();
            double sNum = scaleNum > 0 ? scaleNum : 1.0;
            double sDen = scaleDen > 0 ? scaleDen : 2.0;

            if (!string.IsNullOrWhiteSpace(partPath) || chosenSheet == "AUTO")
            {
                resolvedPart = ResolvePartPath(session, partPath);
                Dictionary<string, object> info = InspectOps.InspectPart(session, resolvedPart, false);
                Dictionary<string, object> dims = info["dimensions_mm"] as Dictionary<string, object>;
                double dx = dims != null ? Convert.ToDouble(dims["x"]) : 100.0;
                double dy = dims != null ? Convert.ToDouble(dims["y"]) : 80.0;
                double dz = dims != null ? Convert.ToDouble(dims["z"]) : 60.0;
                double maxDim = Math.Max(dx, Math.Max(dy, dz));

                if (chosenSheet == "AUTO")
                {
                    // Rule: NEVER break the A3 landscape format — ALWAYS stay on A3 (420x297)
                    // and adjust standard ISO scale to fit the part cleanly on A3!
                    chosenSheet = "A3";
                }
            }

            if (chosenSheet == "AUTO") chosenSheet = "A3";

            string drwTpl = session.FindDefaultTemplate((int)swUserPreferenceStringValue_e.swDefaultTemplateDrawing, ".drwdot");
            int paperSize = (int)swDwgPaperSizes_e.swDwgPaperA3size;
            double wM = 0.420;
            double hM = 0.297;
            string fmtPath = "";
            if (showTitleBlock)
            {
                fmtPath = FindIsoSheetFormat(app, chosenSheet, out paperSize, out wM, out hM);
            }
            else
            {
                // Use Custom Sheet Size (swDwgPapersUserDefined) + swDwgTemplateNone so SolidWorks
                // produces a completely blank, table-free sheet (default: Landscape A3 = 420 x 297 mm)
                // without inheriting any embedded title block from the .DRWDOT template.
                paperSize = (int)swDwgPaperSizes_e.swDwgPapersUserDefined;
                string sz = (chosenSheet ?? "A3").Trim().ToUpperInvariant();
                if (sz == "A4") { wM = 0.297; hM = 0.210; }
                else if (sz == "A2") { wM = 0.594; hM = 0.420; }
                else if (sz == "A1") { wM = 0.841; hM = 0.594; }
                else { wM = 0.420; hM = 0.297; chosenSheet = "A3"; }
            }

            ModelDoc2 model = (ModelDoc2)app.NewDocument(drwTpl, paperSize, wM, hM);
            if (model == null)
            {
                throw new InvalidOperationException("Failed to create drawing from template: " + drwTpl);
            }

            app.Visible = true;
            DrawingDoc drw = (DrawingDoc)model;
            Sheet sheet = (Sheet)drw.GetCurrentSheet();
            string sheetName = sheet.GetName();

            // Strict ISO First Angle Projection (firstAngle = true).
            // By default (showTitleBlock=false), use swDwgPapersUserDefined + swDwgTemplateNone
            // so no title-block table or sheet format border is loaded.
            int templateType = showTitleBlock
                ? (int)swDwgTemplates_e.swDwgTemplateCustom
                : (int)swDwgTemplates_e.swDwgTemplateNone;

            drw.SetupSheet5(
                sheetName,
                paperSize,
                templateType,
                sNum,
                sDen,
                true,   // firstAngle = true (ISO Birinci Bölge)
                fmtPath,
                wM,
                hM,
                "Default",
                true);

            if (!showTitleBlock)
            {
                try
                {
                    sheet.SetProperties2(paperSize, templateType, sNum, sDen, true, wM, hM, true);
                    sheet.SetTemplateName("");
                }
                catch { }
            }

            model.ForceRebuild3(false);
            try { model.ViewZoomtofit2(); } catch { }

            double liveW, liveH, sXmin, sXmax, sYmin, sYmax;
            bool isPort;
            double[] tbRect;
            GetSheetMetrics(drw, out sheet, out liveW, out liveH, out isPort, out sXmin, out sXmax, out sYmin, out sYmax, out tbRect);

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["drawing_title"] = model.GetTitle() ?? "";
            res["sheet_name"] = sheetName;
            res["sheet_size"] = chosenSheet;
            res["orientation"] = isPort ? "Portrait" : "Landscape";
            res["sheet_dimensions_mm"] = new double[] { Math.Round(liveW * 1000.0, 1), Math.Round(liveH * 1000.0, 1) };
            res["scale"] = FormatScale(sNum, sDen);
            res["projection"] = "ISO First Angle";
            res["show_title_block"] = showTitleBlock;
            res["part_path"] = resolvedPart;
            return res;
        }

        // ==================================================================
        // 2. ADD STANDARD ORTHOGRAPHIC VIEWS (GetOutline Fit Loop)
        // ==================================================================

        public static Dictionary<string, object> AddStandardViews(
            SwSession session,
            string partPath,
            string profileOverride,
            bool hiddenLinesVisible)
        {
            ModelDoc2 model;
            DrawingDoc drw = RequireActiveDrawing(session, out model);
            string resolvedPart = ResolvePartPath(session, partPath);

            Dictionary<string, object> partInfo = InspectOps.InspectPart(session, resolvedPart, false);
            string profile = string.IsNullOrWhiteSpace(profileOverride) || string.Equals(profileOverride, "auto", StringComparison.OrdinalIgnoreCase)
                ? Convert.ToString(partInfo["profile"])
                : profileOverride.Trim().ToLowerInvariant();

            Sheet sheet;
            double sheetW, sheetH, safeXmin, safeXmax, safeYmin, safeYmax;
            bool isPortrait;
            double[] tbRect;
            GetSheetMetrics(drw, out sheet, out sheetW, out sheetH, out isPortrait, out safeXmin, out safeXmax, out safeYmin, out safeYmax, out tbRect);

            int orthoMode = hiddenLinesVisible ? MODE_HIDDEN_VISIBLE : MODE_HIDDEN_REMOVED;

            double cxLeft = safeXmin + (safeXmax - safeXmin) * 0.28;
            double cxRight = safeXmin + (safeXmax - safeXmin) * 0.72;
            double cyTop = safeYmin + (safeYmax - safeYmin) * 0.70;
            double cyBottom = safeYmin + (safeYmax - safeYmin) * 0.28;

            List<View> orthoViews = new List<View>();
            List<string> roles = new List<string>();

            // Front View (Top-Left) — for cylindrical/shaft profile, place circular end view (*Left) on left as parent for longitudinal section A-A
            string primaryViewName = (profile == "cylindrical") ? "*Left" : "*Front";
            View frontView = (View)drw.CreateDrawViewFromModelView3(resolvedPart, primaryViewName, cxLeft, cyTop, 0.0);
            if (frontView == null) throw new InvalidOperationException("Failed to create " + primaryViewName + " view.");
            frontView.SetDisplayMode4(false, orthoMode, false, true, true);
            orthoViews.Add(frontView);
            roles.Add(profile == "cylindrical" ? "circular_end" : "front");

            // Projected Left View (Top-Right in ISO First Angle)
            View leftView = null;
            if (profile != "cylindrical")
            {
                model.ClearSelection2(true);
                if (model.Extension.SelectByID2(frontView.Name, "DRAWINGVIEW", 0, 0, 0, false, 0, null, 0))
                {
                    leftView = (View)drw.CreateUnfoldedViewAt3(cxRight, cyTop, 0.0, false);
                }
                if (leftView == null)
                {
                    leftView = (View)drw.CreateDrawViewFromModelView3(resolvedPart, "*Left", cxRight, cyTop, 0.0);
                }
                if (leftView != null)
                {
                    leftView.SetDisplayMode4(false, orthoMode, false, true, true);
                    orthoViews.Add(leftView);
                    roles.Add("left");
                }
            }

            // Projected Top View (Bottom-Left in ISO First Angle)
            View topView = null;
            if (profile != "cylindrical" && profile != "flange_body")
            {
                model.ClearSelection2(true);
                if (model.Extension.SelectByID2(frontView.Name, "DRAWINGVIEW", 0, 0, 0, false, 0, null, 0))
                {
                    topView = (View)drw.CreateUnfoldedViewAt3(cxLeft, cyBottom, 0.0, false);
                }
                if (topView == null)
                {
                    topView = (View)drw.CreateDrawViewFromModelView3(resolvedPart, "*Top", cxLeft, cyBottom, 0.0);
                }
                if (topView != null)
                {
                    topView.SetDisplayMode4(false, orthoMode, false, true, true);
                    orthoViews.Add(topView);
                    roles.Add("top");
                }
            }

            // Sheet Metal Flat Pattern if applicable
            if (profile == "sheet_metal")
            {
                View flatView = (View)drw.CreateFlatPatternViewFromModelView3(resolvedPart, "", cxRight, cyBottom, 0.0, false, false);
                if (flatView != null)
                {
                    flatView.SetDisplayMode4(false, MODE_HIDDEN_REMOVED, false, true, true);
                    try { flatView.ShowSheetMetalBendNotes = true; } catch { }
                    orthoViews.Add(flatView);
                    roles.Add("flat_pattern");
                }
            }

            model.ClearSelection2(true);
            model.ForceRebuild3(false);

            // Real GetOutline() Fit & Scale-Down Loop (generous dimension breathing room!)
            double padTop = isPortrait ? 0.028 : 0.024;
            double padOuter = isPortrait ? 0.020 : 0.024;
            double gapX = isPortrait ? 0.036 : 0.048;
            double gapY = isPortrait ? 0.036 : 0.046;

            double chosenNum = 1.0, chosenDen = 2.0;
            bool fitted = false;

            for (int s = 0; s < IsoScales.Length; s++)
            {
                chosenNum = IsoScales[s][0];
                chosenDen = IsoScales[s][1];
                sheet.SetScale(chosenNum, chosenDen, true, true);
                model.ForceRebuild3(false);

                double[] fOut = GetViewOutline(frontView);
                double fw = fOut[2] - fOut[0];
                double fh = fOut[3] - fOut[1];

                double lw = 0.0, lh = 0.0;
                if (leftView != null)
                {
                    double[] lOut = GetViewOutline(leftView);
                    lw = lOut[2] - lOut[0];
                    lh = lOut[3] - lOut[1];
                }

                double tw = 0.0, th = 0.0;
                if (topView != null)
                {
                    double[] tOut = GetViewOutline(topView);
                    tw = tOut[2] - tOut[0];
                    th = tOut[3] - tOut[1];
                }

                double usableW = (safeXmax - safeXmin) - 2.0 * padOuter;
                double usableH = (safeYmax - safeYmin) - padTop - padOuter;

                double colLeftW = Math.Max(fw, tw);
                double totalW = colLeftW + (leftView != null ? (gapX + lw) : 0.0);
                double rowTopH = Math.Max(fh, lh);
                double totalH = rowTopH + (topView != null ? (gapY + th) : 0.0);

                // For cylindrical horizontal shaft, leave lower 35% open for KESIT / DETAY views
                double maxAllowedH = (profile == "cylindrical") ? (usableH * 0.55) : usableH;
                if (totalW > usableW || totalH > maxAllowedH)
                {
                    continue;
                }

                // Position views cleanly in ISO First Angle grid
                double leftStart = (profile == "cylindrical")
                    ? (safeXmin + padOuter + usableW * 0.08)
                    : (safeXmin + padOuter + (usableW - totalW) * (isPortrait ? 0.32 : 0.30));
                double topEnd = (profile == "cylindrical")
                    ? (safeYmin + padOuter + usableH * 0.52 + rowTopH * 0.5)
                    : (safeYmax - padTop - (usableH - totalH) * (isPortrait ? 0.28 : 0.20));

                double fCx = leftStart + colLeftW * 0.5;
                double fCy = topEnd - rowTopH * 0.5;
                SetViewPosition(frontView, fCx, fCy);

                if (leftView != null)
                {
                    double lCx = leftStart + colLeftW + gapX + lw * 0.5;
                    SetViewPosition(leftView, lCx, fCy);
                }
                if (topView != null)
                {
                    double tCy = topEnd - rowTopH - gapY - th * 0.5;
                    SetViewPosition(topView, fCx, tCy);
                }

                model.ForceRebuild3(false);

                // Verify live outlines against borders, title block, and pairwise overlap
                bool ok = true;
                List<double[]> outs = new List<double[]>();
                for (int i = 0; i < orthoViews.Count; i++)
                {
                    double[] o = GetViewOutline(orthoViews[i]);
                    outs.Add(o);
                    if (o[0] < safeXmin + 0.010 || o[2] > safeXmax - 0.010 || o[1] < safeYmin + 0.010 || o[3] > safeYmax - 0.014)
                    {
                        ok = false;
                        break;
                    }
                    if (RectsOverlap(o, tbRect, 0.008))
                    {
                        ok = false;
                        break;
                    }
                }
                if (ok)
                {
                    for (int i = 0; i < outs.Count && ok; i++)
                    {
                        for (int j = i + 1; j < outs.Count; j++)
                        {
                            if (RectsOverlap(outs[i], outs[j], 0.016))
                            {
                                ok = false;
                                break;
                            }
                        }
                    }
                }

                if (ok)
                {
                    fitted = true;
                    break;
                }
            }

            try { model.ViewZoomtofit2(); } catch { }

            List<object> viewSummaries = new List<object>();
            for (int i = 0; i < orthoViews.Count; i++)
            {
                double[] o = GetViewOutline(orthoViews[i]);
                Dictionary<string, object> vd = new Dictionary<string, object>();
                vd["name"] = orthoViews[i].Name;
                vd["role"] = roles[i];
                vd["display_mode"] = hiddenLinesVisible ? "HiddenLinesVisible" : "HiddenLinesRemoved";
                vd["outline_mm"] = new double[]
                {
                    Math.Round(o[0] * 1000.0, 2), Math.Round(o[1] * 1000.0, 2),
                    Math.Round(o[2] * 1000.0, 2), Math.Round(o[3] * 1000.0, 2)
                };
                viewSummaries.Add(vd);
            }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["profile"] = profile;
            res["fitted"] = fitted;
            res["sheet_scale"] = FormatScale(chosenNum, chosenDen);
            res["views"] = viewSummaries;
            return res;
        }

        // ==================================================================
        // 3. ADD SECTION VIEW (KESİT A-A, Hidden Lines Removed + Hatch)
        // ==================================================================

        public static Dictionary<string, object> AddSectionView(
            SwSession session,
            string parentViewName,
            string orientation,
            double offsetMm,
            string label,
            double placeXmm,
            double placeYmm)
        {
            ModelDoc2 model;
            DrawingDoc drw = RequireActiveDrawing(session, out model);
            View parent = FindViewByName(drw, parentViewName);
            if (parent == null) throw new InvalidOperationException("Parent view not found: " + parentViewName);

            double[] pOut = GetViewOutline(parent);
            double cx = 0.5 * (pOut[0] + pOut[2]);
            double cy = 0.5 * (pOut[1] + pOut[3]);
            double pw = pOut[2] - pOut[0];
            double ph = pOut[3] - pOut[1];

            bool isVert = !string.Equals(orientation, "horizontal", StringComparison.OrdinalIgnoreCase);
            double offM = offsetMm * MM_TO_M;

            double[] xform = parent.GetXform() as double[];
            double tx = (xform != null && xform.Length >= 2) ? xform[0] : cx;
            double ty = (xform != null && xform.Length >= 2) ? xform[1] : cy;
            double vScale = (xform != null && xform.Length >= 3 && xform[2] > 1e-9) ? xform[2] : 1.0;

            drw.ActivateView(parent.Name);
            model.ClearSelection2(true);

            double sx1, sy1, sx2, sy2;
            if (isVert)
            {
                sx1 = cx + offM;
                sx2 = cx + offM;
                sy1 = pOut[1] - 0.008;
                sy2 = pOut[3] + 0.008;
            }
            else
            {
                sx1 = pOut[0] - 0.008;
                sx2 = pOut[2] + 0.008;
                sy1 = cy + offM;
                sy2 = cy + offM;
            }

            double vx1 = (sx1 - tx) / vScale;
            double vy1 = (sy1 - ty) / vScale;
            double vx2 = (sx2 - tx) / vScale;
            double vy2 = (sy2 - ty) / vScale;

            SketchSegment cutLine = model.SketchManager.CreateLine(vx1, vy1, 0.0, vx2, vy2, 0.0);
            if (cutLine == null) throw new InvalidOperationException("Failed to sketch section cutting line.");

            cutLine.Select4(false, null);

            double px = placeXmm > 0 ? placeXmm * MM_TO_M : (isVert ? (pOut[2] + pw * 0.8 + 0.035) : cx);
            double py = placeYmm > 0 ? placeYmm * MM_TO_M : (isVert ? cy : (pOut[1] - ph * 0.8 - 0.035));
            string secLabel = string.IsNullOrWhiteSpace(label) ? "A" : label.Trim().ToUpperInvariant();

            View secView = (View)drw.CreateSectionViewAt5(px, py, 0.0, secLabel, 0, null, 0.0);
            if (secView == null) throw new InvalidOperationException("CreateSectionViewAt5 returned null.");

            // Per drawing_rules.md: Section views ALWAYS Hidden Lines Removed + clean hatching
            secView.SetDisplayMode4(false, MODE_HIDDEN_REMOVED, false, true, true);
            model.ClearSelection2(true);
            model.ForceRebuild3(false);
            try { model.ViewZoomtofit2(); } catch { }

            double[] sOut = GetViewOutline(secView);
            Dictionary<string, object> res = new Dictionary<string, object>();
            res["name"] = secView.Name;
            res["label"] = "KESİT " + secLabel + "-" + secLabel;
            res["display_mode"] = "HiddenLinesRemoved";
            res["outline_mm"] = new double[]
            {
                Math.Round(sOut[0] * 1000.0, 2), Math.Round(sOut[1] * 1000.0, 2),
                Math.Round(sOut[2] * 1000.0, 2), Math.Round(sOut[3] * 1000.0, 2)
            };
            return res;
        }

        // ==================================================================
        // 4. ADD DETAIL VIEW (DETAY X ÖLÇEK 2:1 / 5:1)
        // ==================================================================

        public static Dictionary<string, object> AddDetailView(
            SwSession session,
            string parentViewName,
            double centerXmm,
            double centerYmm,
            double radiusMm,
            double scaleNum,
            double scaleDen,
            string label,
            double placeXmm,
            double placeYmm)
        {
            ModelDoc2 model;
            DrawingDoc drw = RequireActiveDrawing(session, out model);
            View parent = FindViewByName(drw, parentViewName);
            if (parent == null) throw new InvalidOperationException("Parent view not found: " + parentViewName);

            double[] pOut = GetViewOutline(parent);
            double cx = centerXmm > 0 ? centerXmm * MM_TO_M : 0.5 * (pOut[0] + pOut[2]);
            double cy = centerYmm > 0 ? centerYmm * MM_TO_M : 0.5 * (pOut[1] + pOut[3]);
            double rad = (radiusMm > 0 ? radiusMm : 10.0) * MM_TO_M;

            drw.ActivateView(parent.Name);
            model.ClearSelection2(true);
            SketchSegment circle = model.SketchManager.CreateCircleByRadius(cx, cy, 0.0, rad);
            if (circle == null) throw new InvalidOperationException("Failed to sketch detail circle.");
            circle.Select4(false, null);

            double px = placeXmm > 0 ? placeXmm * MM_TO_M : (pOut[0] + 0.045);
            double py = placeYmm > 0 ? placeYmm * MM_TO_M : Math.Max(0.085, pOut[1] - 0.055);
            string detLabel = string.IsNullOrWhiteSpace(label) ? "X" : label.Trim().ToUpperInvariant();
            double sNum = scaleNum > 0 ? scaleNum : 2.0;
            double sDen = scaleDen > 0 ? scaleDen : 1.0;

            View detView = (View)drw.CreateDetailViewAt4(
                px, py, 0.0,
                (int)swDetViewStyle_e.swDetViewSTANDARD,
                sNum, sDen,
                detLabel,
                (int)swDetCircleShowType_e.swDetCircleCIRCLE,
                true, true, false, 0);

            if (detView == null) throw new InvalidOperationException("CreateDetailViewAt4 returned null.");
            detView.SetDisplayMode4(false, MODE_HIDDEN_REMOVED, false, true, true);
            model.ClearSelection2(true);
            model.ForceRebuild3(false);

            double[] dOut = GetViewOutline(detView);
            Dictionary<string, object> res = new Dictionary<string, object>();
            res["name"] = detView.Name;
            res["label"] = "DETAY " + detLabel + " ÖLÇEK " + FormatScale(sNum, sDen);
            res["outline_mm"] = new double[]
            {
                Math.Round(dOut[0] * 1000.0, 2), Math.Round(dOut[1] * 1000.0, 2),
                Math.Round(dOut[2] * 1000.0, 2), Math.Round(dOut[3] * 1000.0, 2)
            };
            return res;
        }

        // ==================================================================
        // 5. DUAL-LAYER AUTO DIMENSION + BORDER SANITIZER (BEFORE ISOMETRIC!)
        // ==================================================================

        public static Dictionary<string, object> AutoDimension(
            SwSession session,
            double spacingMm,
            bool addCenterMarks,
            bool addCenterLines)
        {
            SldWorks app = session.GetApp(true);
            ModelDoc2 model;
            DrawingDoc drw = RequireActiveDrawing(session, out model);

            Sheet sheet;
            double sheetW, sheetH, safeXmin, safeXmax, safeYmin, safeYmax;
            bool isPortrait;
            double[] tbRect;
            GetSheetMetrics(drw, out sheet, out sheetW, out sheetH, out isPortrait, out safeXmin, out safeXmax, out safeYmin, out safeYmax, out tbRect);

            List<View> views = GetAllDrawingViews(drw);
            model.ClearSelection2(true);

            // Layer 1: InsertModelAnnotations3 (EliminateDuplicates=true, NO 118° drill-point profile clutter!)
            int annFlags = (int)swInsertAnnotation_e.swInsertDimensionsMarkedForDrawing
                         | (int)swInsertAnnotation_e.swInsertHoleWizardLocationDimensions;
            try
            {
                drw.InsertModelAnnotations3(
                    (int)swImportModelItemsSource_e.swImportModelItemsFromEntireModel,
                    annFlags,
                    true,   // AllViews (only ortho/section/detail exist before Isometric!)
                    true,   // EliminateDuplicates = true
                    false,  // HiddenFeatureDims = false
                    false); // UsePlacementInSketch = false
            }
            catch { }

            // Center marks & centerlines on each view
            for (int i = 0; i < views.Count; i++)
            {
                if (addCenterMarks)
                {
                    try
                    {
                        model.ClearSelection2(true);
                        if (model.Extension.SelectByID2(views[i].Name, "DRAWINGVIEW", 0, 0, 0, false, 0, null, 0))
                        {
                            views[i].AutoInsertCenterMarks2(1, 0, true, true, true, 0.0025, 0.0015, true, false, 0.0);
                        }
                    }
                    catch { }
                }
                if (addCenterLines)
                {
                    try
                    {
                        // Auto-insert centerlines non-interactively via AutoInsertCenterMarks2 (slot/hole centerlines)
                        // Avoid InsertCenterLine2() which can open a modal PropertyManager on complex curved parts.
                    }
                    catch { }
                }
            }

            // AutoArrange dimensions cleanly per view
            double spM = (spacingMm > 0 ? spacingMm : 8.0) * MM_TO_M;
            int totalDims = 0;
            for (int i = 0; i < views.Count; i++)
            {
                model.ClearSelection2(true);
                int viewDims = 0;
                DisplayDimension dd = (DisplayDimension)views[i].GetFirstDisplayDimension5();
                while (dd != null)
                {
                    try
                    {
                        Annotation ann = (Annotation)dd.GetAnnotation();
                        if (ann != null)
                        {
                            ann.Select3(true, null);
                            viewDims++;
                        }
                    }
                    catch { }
                    dd = (DisplayDimension)dd.GetNext5();
                }
                if (viewDims > 0)
                {
                    try
                    {
                        model.Extension.AlignDimensions(0, spM);
                    }
                    catch { }
                }
                totalDims += viewDims;
            }
            model.ClearSelection2(true);

            // Layer 2: Smart Balanced Topology Dimensioning ("Kararinca Olcu") for STEP / undimensioned parts
            int topoAdded = 0;
            if (totalDims < 2 && views.Count > 0)
            {
                topoAdded = ApplySmartTopologyDimensions(app, model, drw, views, ref totalDims);
            }

            // Layer 3: Border & Title-Block Sanitizer — clamp any out-of-bounds annotations inside sheet!
            int clampedCount = 0;
            double clampXmin = safeXmin + 0.008;
            double clampXmax = safeXmax - 0.008;
            double clampYmin = safeYmin + 0.008;
            double clampYmax = safeYmax - 0.010;

            for (int i = 0; i < views.Count; i++)
            {
                DisplayDimension dd = (DisplayDimension)views[i].GetFirstDisplayDimension5();
                while (dd != null)
                {
                    try
                    {
                        Annotation ann = (Annotation)dd.GetAnnotation();
                        if (ann != null)
                        {
                            double[] pos = ann.GetPosition() as double[];
                            if (pos != null && pos.Length >= 2)
                            {
                                double nx = pos[0];
                                double ny = pos[1];
                                bool moved = false;
                                if (nx < clampXmin) { nx = clampXmin; moved = true; }
                                if (nx > clampXmax) { nx = clampXmax; moved = true; }
                                if (ny < clampYmin) { ny = clampYmin; moved = true; }
                                if (ny > clampYmax) { ny = clampYmax; moved = true; }
                                // Keep out of title block
                                if (nx > tbRect[0] - 0.006 && ny < tbRect[3] + 0.006)
                                {
                                    ny = tbRect[3] + 0.010;
                                    moved = true;
                                }
                                if (moved)
                                {
                                    ann.SetPosition2(nx, ny, 0.0);
                                    clampedCount++;
                                }
                            }
                        }
                    }
                    catch { }
                    dd = (DisplayDimension)dd.GetNext5();
                }
            }

            model.ClearSelection2(true);
            model.ForceRebuild3(false);

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["total_dimensions"] = totalDims;
            res["topology_fallback_added"] = topoAdded;
            res["border_sanitized_count"] = clampedCount;
            return res;
        }

        // ==================================================================
        // 6. ADD ISOMETRIC VIEW LAST (ALWAYS Shaded With Edges & Dimension-Free!)
        // ==================================================================

        public static Dictionary<string, object> AddIsometric(
            SwSession session,
            string partPath,
            double placeXmm,
            double placeYmm)
        {
            ModelDoc2 model;
            DrawingDoc drw = RequireActiveDrawing(session, out model);
            string resolvedPart = ResolvePartPath(session, partPath);

            Sheet sheet;
            double sheetW, sheetH, safeXmin, safeXmax, safeYmin, safeYmax;
            bool isPortrait;
            double[] tbRect;
            GetSheetMetrics(drw, out sheet, out sheetW, out sheetH, out isPortrait, out safeXmin, out safeXmax, out safeYmin, out safeYmax, out tbRect);

            List<View> existing = GetAllDrawingViews(drw);

            // Place Isometric prominently in the BOTTOM-RIGHT area (large & clear, never a tiny dot).
            double boxXmin = safeXmin + (safeXmax - safeXmin) * 0.60;
            double boxXmax = safeXmax - 0.010;
            double boxYmin = tbRect[3] + 0.012;
            double boxYmax = safeYmin + (safeYmax - safeYmin) * 0.46;

            // Keep enough height so isometric is never shrunk too small
            if ((boxYmax - boxYmin) < 0.085)
            {
                boxYmax = Math.Min(safeYmax - 0.015, boxYmin + 0.095);
            }

            if (existing.Count >= 3)
            {
                double[] fOut = GetViewOutline(existing[0]);
                double[] lOut = GetViewOutline(existing[1]);
                double[] tOut = GetViewOutline(existing[2]);
                boxXmin = Math.Max(tOut[2] + 0.020, lOut[0] - 0.010);
                boxYmax = Math.Min(fOut[1] - 0.014, lOut[1] - 0.014);
                if ((boxYmax - boxYmin) < 0.085)
                {
                    boxYmax = Math.Min(safeYmax - 0.015, boxYmin + 0.095);
                }
            }

            double isoCx = placeXmm > 0 ? placeXmm * MM_TO_M : 0.5 * (boxXmin + boxXmax);
            double isoCy = placeYmm > 0 ? placeYmm * MM_TO_M : 0.5 * (boxYmin + boxYmax);

            View isoView = (View)drw.CreateDrawViewFromModelView3(resolvedPart, "*Isometric", isoCx, isoCy, 0.0);
            if (isoView == null) throw new InvalidOperationException("Failed to create *Isometric view.");

            // MANDATORY RULE: ALWAYS Shaded With Edges (High Quality) & ZERO dimensions
            isoView.SetDisplayMode4(false, MODE_SHADED_WITH_EDGES, false, true, true);
            model.ForceRebuild3(false);

            // Balanced ISO scale fit inside target box: keep Isometric prominent (never shrink to a tiny dot!)
            double availW = Math.Max(boxXmax - boxXmin, 0.075);
            double availH = Math.Max(boxYmax - boxYmin, 0.075);
            double[] isoOut = GetViewOutline(isoView);
            double curW = Math.Max(isoOut[2] - isoOut[0], 1e-6);
            double curH = Math.Max(isoOut[3] - isoOut[1], 1e-6);

            double[] sr = isoView.ScaleRatio as double[];
            double curRatio = (sr != null && sr.Length >= 2 && sr[1] > 0) ? (sr[0] / sr[1]) : 0.5;
            double bestNum = sr != null && sr.Length >= 2 ? sr[0] : 1.0;
            double bestDen = sr != null && sr.Length >= 2 ? sr[1] : 2.0;

            double[][] isoScaleCandidates = new double[][]
            {
                new double[] { 1.0, 1.0 },
                new double[] { 3.0, 4.0 },
                new double[] { 2.0, 3.0 },
                new double[] { 1.0, 2.0 },
                new double[] { 1.0, 2.5 },
                new double[] { 1.0, 3.0 },
                new double[] { 1.0, 4.0 },
                new double[] { 1.0, 5.0 },
                new double[] { 1.0, 10.0 }
            };

            double maxRatio = curRatio * Math.Min(availW / curW, availH / curH) * 0.92;
            if (curW > availW || curH > availH || (curW < availW * 0.45 && curH < availH * 0.45))
            {
                for (int s = 0; s < isoScaleCandidates.Length; s++)
                {
                    double r = isoScaleCandidates[s][0] / isoScaleCandidates[s][1];
                    if (r <= maxRatio + 1e-6)
                    {
                        bestNum = isoScaleCandidates[s][0];
                        bestDen = isoScaleCandidates[s][1];
                        break;
                    }
                }
                isoView.UseSheetScale = 0;
                isoView.ScaleRatio = new double[] { bestNum, bestDen };
            }

            SetViewPosition(isoView, isoCx, isoCy);
            model.ForceRebuild3(false);
            try { model.ViewZoomtofit2(); } catch { }

            double[] finalOut = GetViewOutline(isoView);
            Dictionary<string, object> res = new Dictionary<string, object>();
            res["name"] = isoView.Name;
            res["display_mode"] = "ShadedWithEdges";
            res["scale"] = FormatScale(bestNum, bestDen);
            res["has_dimensions"] = false;
            res["outline_mm"] = new double[]
            {
                Math.Round(finalOut[0] * 1000.0, 2), Math.Round(finalOut[1] * 1000.0, 2),
                Math.Round(finalOut[2] * 1000.0, 2), Math.Round(finalOut[3] * 1000.0, 2)
            };
            return res;
        }

        // ==================================================================
        // 7. SURGICAL ANNOTATION INSPECTION, MOVE & DELETE
        // ==================================================================

        public static List<object> ListAnnotations(SwSession session, string viewName)
        {
            ModelDoc2 model;
            DrawingDoc drw = RequireActiveDrawing(session, out model);
            List<View> views = string.IsNullOrWhiteSpace(viewName)
                ? GetAllDrawingViews(drw)
                : new List<View> { FindViewByName(drw, viewName) };

            List<object> list = new List<object>();
            for (int v = 0; v < views.Count; v++)
            {
                if (views[v] == null) continue;
                int idx = 0;
                DisplayDimension dd = (DisplayDimension)views[v].GetFirstDisplayDimension5();
                while (dd != null)
                {
                    Annotation ann = (Annotation)dd.GetAnnotation();
                    double[] pos = ann != null ? (ann.GetPosition() as double[]) : null;
                    Dimension dim = (Dimension)dd.GetDimension2(0);

                    Dictionary<string, object> item = new Dictionary<string, object>();
                    item["view_name"] = views[v].Name;
                    item["index"] = idx;
                    item["name"] = ann != null ? ann.GetName() : "";
                    item["value_mm"] = dim != null ? Math.Round(dim.SystemValue * 1000.0, 3) : 0.0;
                    item["x_mm"] = (pos != null && pos.Length >= 2) ? Math.Round(pos[0] * 1000.0, 2) : 0.0;
                    item["y_mm"] = (pos != null && pos.Length >= 2) ? Math.Round(pos[1] * 1000.0, 2) : 0.0;
                    list.Add(item);

                    idx++;
                    dd = (DisplayDimension)dd.GetNext5();
                }
            }
            return list;
        }

        public static Dictionary<string, object> MoveAnnotation(
            SwSession session,
            string viewName,
            int annotationIndex,
            double xMm,
            double yMm)
        {
            ModelDoc2 model;
            DrawingDoc drw = RequireActiveDrawing(session, out model);
            View v = FindViewByName(drw, viewName);
            if (v == null) throw new InvalidOperationException("View not found: " + viewName);

            int idx = 0;
            DisplayDimension dd = (DisplayDimension)v.GetFirstDisplayDimension5();
            while (dd != null)
            {
                if (idx == annotationIndex)
                {
                    Annotation ann = (Annotation)dd.GetAnnotation();
                    ann.SetPosition2(xMm * MM_TO_M, yMm * MM_TO_M, 0.0);
                    model.ForceRebuild3(false);
                    Dictionary<string, object> res = new Dictionary<string, object>();
                    res["moved"] = true;
                    res["view_name"] = v.Name;
                    res["index"] = annotationIndex;
                    res["x_mm"] = xMm;
                    res["y_mm"] = yMm;
                    return res;
                }
                idx++;
                dd = (DisplayDimension)dd.GetNext5();
            }

            throw new ArgumentOutOfRangeException("annotation_index", "Annotation index not found in view: " + viewName);
        }

        public static Dictionary<string, object> DeleteAnnotation(
            SwSession session,
            string viewName,
            int annotationIndex)
        {
            ModelDoc2 model;
            DrawingDoc drw = RequireActiveDrawing(session, out model);
            View v = FindViewByName(drw, viewName);
            if (v == null) throw new InvalidOperationException("View not found: " + viewName);

            int idx = 0;
            DisplayDimension dd = (DisplayDimension)v.GetFirstDisplayDimension5();
            while (dd != null)
            {
                if (idx == annotationIndex)
                {
                    Annotation ann = (Annotation)dd.GetAnnotation();
                    model.ClearSelection2(true);
                    ann.Select3(false, null);
                    bool ok = model.Extension.DeleteSelection2(0);
                    model.ForceRebuild3(false);
                    Dictionary<string, object> res = new Dictionary<string, object>();
                    res["deleted"] = ok;
                    res["view_name"] = v.Name;
                    res["index"] = annotationIndex;
                    return res;
                }
                idx++;
                dd = (DisplayDimension)dd.GetNext5();
            }

            throw new ArgumentOutOfRangeException("annotation_index", "Annotation index not found in view: " + viewName);
        }

        // ==================================================================
        // 8. METADATA, TITLE BLOCK GUARD & PRODUCTION NOTES
        // ==================================================================

        public static Dictionary<string, object> SetMetadata(
            SwSession session,
            string title,
            string material,
            string weight,
            string scale,
            string generalTolerance,
            string surfaceRoughness,
            string manufacturingNotes)
        {
            ModelDoc2 model;
            DrawingDoc drw = RequireActiveDrawing(session, out model);

            Sheet sheet;
            double sheetW, sheetH, safeXmin, safeXmax, safeYmin, safeYmax;
            bool isPortrait;
            double[] tbRect;
            GetSheetMetrics(drw, out sheet, out sheetW, out sheetH, out isPortrait, out safeXmin, out safeXmax, out safeYmin, out safeYmax, out tbRect);

            // Title block overflow guard: keep short drawing number <= 18 chars
            string safeTitle = string.IsNullOrWhiteSpace(title) ? (model.GetTitle() ?? "PART") : title.Trim();
            if (safeTitle.Length > 18) safeTitle = safeTitle.Substring(0, 18);

            string today = DateTime.Now.ToString("yyyy-MM-dd");
            Dictionary<string, string> props = new Dictionary<string, string>();
            props["Parça Adı"] = safeTitle;
            props["Title"] = safeTitle;
            props["Malzeme"] = string.IsNullOrWhiteSpace(material) ? "Belirtilmedi" : material;
            props["Material"] = props["Malzeme"];
            if (!string.IsNullOrWhiteSpace(weight))
            {
                props["Kütle"] = weight;
                props["Weight"] = weight;
            }
            if (!string.IsNullOrWhiteSpace(scale))
            {
                props["Ölçek"] = scale;
                props["Scale"] = scale;
            }
            props["Tarih"] = today;
            props["Date"] = today;

            CustomPropertyManager cpm = model.Extension.CustomPropertyManager[""];
            foreach (KeyValuePair<string, string> kv in props)
            {
                cpm.Add3(
                    kv.Key,
                    (int)swCustomInfoType_e.swCustomInfoText,
                    kv.Value,
                    (int)swCustomPropertyAddOption_e.swCustomPropertyReplaceValue);
            }

            // Place clean Turkish production note block in safe empty lower area
            List<string> noteLines = new List<string>();
            noteLines.Add("IMALAT NOTLARI:");
            if (!string.IsNullOrWhiteSpace(generalTolerance))
            {
                noteLines.Add("1. Genel Tolerans: " + generalTolerance);
            }
            if (!string.IsNullOrWhiteSpace(surfaceRoughness))
            {
                noteLines.Add("2. Yuzey Puruzlulugu: " + surfaceRoughness);
            }
            noteLines.Add("3. Keskin kenarlari kiriniz, capak aliniz.");
            if (!string.IsNullOrWhiteSpace(manufacturingNotes))
            {
                noteLines.Add("4. " + manufacturingNotes.Trim());
            }

            string noteText = string.Join("\r\n", noteLines.ToArray());
            drw.ActivateSheet(sheet.GetName());
            model.ClearSelection2(true);

            // Remove any previous IMALAT NOTLARI note on sheet to avoid duplicates
            try
            {
                View sheetView = (View)drw.GetFirstView();
                if (sheetView != null)
                {
                    Note existingNote = (Note)sheetView.GetFirstNote();
                    List<Annotation> toDelete = new List<Annotation>();
                    while (existingNote != null)
                    {
                        string nt = existingNote.GetText() ?? "";
                        if (nt.StartsWith("IMALAT NOTLARI", StringComparison.OrdinalIgnoreCase))
                        {
                            Annotation ea = (Annotation)existingNote.GetAnnotation();
                            if (ea != null) toDelete.Add(ea);
                        }
                        existingNote = (Note)existingNote.GetNext();
                    }
                    for (int i = 0; i < toDelete.Count; i++)
                    {
                        model.ClearSelection2(true);
                        toDelete[i].Select3(false, null);
                        model.Extension.DeleteSelection2(0);
                    }
                }
            }
            catch { }

            model.ClearSelection2(true);
            Note note = (Note)model.InsertNote(noteText);
            if (note != null)
            {
                Annotation ann = (Annotation)note.GetAnnotation();
                if (ann != null)
                {
                    // Place production notes in BOTTOM-CENTER area
                    double nx = isPortrait ? (safeXmin + 0.008) : (safeXmin + (safeXmax - safeXmin) * 0.28);
                    double ny = isPortrait ? (tbRect[3] + 0.026) : (safeYmin + 0.032);
                    ann.SetPosition2(nx, ny, 0.0);
                }
            }

            model.ClearSelection2(true);
            model.ForceRebuild3(false);

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["properties"] = props;
            res["note_added"] = (note != null);
            return res;
        }

        // ==================================================================
        // 9. EXPORT .SLDDRW & .PDF
        // ==================================================================

        public static Dictionary<string, object> ExportDrawing(
            SwSession session,
            string slddrwPath,
            string pdfPath)
        {
            ModelDoc2 model;
            DrawingDoc drw = RequireActiveDrawing(session, out model);
            model.ClearSelection2(true);
            model.ForceRebuild3(false);

            int errs = 0, warns = 0;

            string absDrw = Path.GetFullPath(slddrwPath);
            string dirDrw = Path.GetDirectoryName(absDrw);
            if (!string.IsNullOrEmpty(dirDrw)) Directory.CreateDirectory(dirDrw);
            bool okDrw = model.Extension.SaveAs3(
                absDrw,
                (int)swSaveAsVersion_e.swSaveAsCurrentVersion,
                (int)swSaveAsOptions_e.swSaveAsOptions_Silent,
                null, null,
                ref errs, ref warns);
            if (!okDrw || !File.Exists(absDrw))
            {
                throw new InvalidOperationException(
                    string.Format("Failed to save SLDDRW '{0}' (errors={1}, warnings={2}).", absDrw, errs, warns));
            }

            string absPdf = "";
            if (!string.IsNullOrWhiteSpace(pdfPath))
            {
                absPdf = Path.GetFullPath(pdfPath);
                string dirPdf = Path.GetDirectoryName(absPdf);
                if (!string.IsNullOrEmpty(dirPdf)) Directory.CreateDirectory(dirPdf);
                errs = 0; warns = 0;
                bool okPdf = model.Extension.SaveAs3(
                    absPdf,
                    (int)swSaveAsVersion_e.swSaveAsCurrentVersion,
                    (int)swSaveAsOptions_e.swSaveAsOptions_Silent,
                    null, null,
                    ref errs, ref warns);
                if (!okPdf || !File.Exists(absPdf))
                {
                    throw new InvalidOperationException(
                        string.Format("Failed to export PDF '{0}' (errors={1}, warnings={2}).", absPdf, errs, warns));
                }
            }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["slddrw_path"] = absDrw;
            res["pdf_path"] = absPdf;
            return res;
        }

        // ==================================================================
        // 10. SMART BALANCED TOPOLOGY DIMENSIONING & SURGICAL VIEW TOOLS
        // ==================================================================

        private sealed class ViewLineEdge
        {
            public Edge EdgeObj;
            public double X1;
            public double Y1;
            public double X2;
            public double Y2;
            public double MidX;
            public double MidY;
            public double SheetLen;
            public double ModelLenMm;
            public bool IsHorizontal;
            public bool IsVertical;
        }

        private sealed class ViewCircleEdge
        {
            public Edge EdgeObj;
            public double Cx;
            public double Cy;
            public double RadiusMm;
            public double DiameterMm;
            public bool IsFullCircle;
            public bool IsFaceOn;
        }

        private sealed class ViewTopology
        {
            public List<ViewLineEdge> HorizontalEdges = new List<ViewLineEdge>();
            public List<ViewLineEdge> VerticalEdges = new List<ViewLineEdge>();
            public List<ViewCircleEdge> FullCircles = new List<ViewCircleEdge>();
            public List<ViewCircleEdge> Arcs = new List<ViewCircleEdge>();
        }

        private static int BucketHalfMm(double valMm)
        {
            return (int)Math.Round(valMm * 2.0);
        }

        private static bool TransformModelPtToSheet(double[] m, double x, double y, double z, out double sx, out double sy)
        {
            sx = 0.0;
            sy = 0.0;
            if (m == null || m.Length < 13) return false;
            double sc = m[12];
            if (Math.Abs(sc) < 1e-9) sc = 1.0;
            // SolidWorks MathTransform.ArrayData: 3x3 rotation (m[0..8]), translation (m[9..11]), scale (m[12])
            sx = (x * m[0] + y * m[3] + z * m[6]) * sc + m[9];
            sy = (x * m[1] + y * m[4] + z * m[7]) * sc + m[10];
            return true;
        }

        private static ViewTopology ExtractViewTopology(SldWorks app, View view)
        {
            ViewTopology topo = new ViewTopology();
            object[] comps = view.GetVisibleComponents() as object[];
            if (comps == null || comps.Length == 0) return topo;

            MathTransform m2v = view.ModelToViewTransform;
            if (m2v == null) return topo;
            double[] m = m2v.ArrayData as double[];
            if (m == null || m.Length < 13) return topo;

            for (int c = 0; c < comps.Length; c++)
            {
                Component2 comp = comps[c] as Component2;
                if (comp == null) continue;
                object[] ents = view.GetVisibleEntities2(comp, (int)swViewEntityType_e.swViewEntityType_Edge) as object[];
                if (ents == null || ents.Length == 0) continue;

                for (int e = 0; e < ents.Length; e++)
                {
                    Edge ed = ents[e] as Edge;
                    if (ed == null) continue;
                    Curve cv = null;
                    try { cv = (Curve)ed.GetCurve(); } catch { }
                    if (cv == null) continue;

                    double sp = 0.0, ep = 0.0;
                    bool isClosed = false, isPeriodic = false;
                    try
                    {
                        if (!cv.GetEndParams(out sp, out ep, out isClosed, out isPeriodic)) continue;
                    }
                    catch { continue; }

                    if (cv.IsLine())
                    {
                        double[] p0 = null;
                        double[] p1 = null;
                        try
                        {
                            p0 = cv.Evaluate2(sp, 1) as double[];
                            p1 = cv.Evaluate2(ep, 1) as double[];
                        }
                        catch { }
                        if (p0 == null || p0.Length < 3 || p1 == null || p1.Length < 3) continue;

                        double sx0, sy0, sx1, sy1;
                        if (!TransformModelPtToSheet(m, p0[0], p0[1], p0[2], out sx0, out sy0)) continue;
                        if (!TransformModelPtToSheet(m, p1[0], p1[1], p1[2], out sx1, out sy1)) continue;

                        double dx = Math.Abs(sx1 - sx0);
                        double dy = Math.Abs(sy1 - sy0);
                        double sLen = Math.Sqrt(dx * dx + dy * dy);
                        if (sLen < 0.0005) continue;

                        double modelLenMm = Math.Round(
                            Math.Sqrt((p1[0] - p0[0]) * (p1[0] - p0[0]) + (p1[1] - p0[1]) * (p1[1] - p0[1]) + (p1[2] - p0[2]) * (p1[2] - p0[2])) * 1000.0, 2);
                        if (modelLenMm < 0.4) continue;

                        bool isH = (dy < 0.00035 && dx >= 0.0012);
                        bool isV = (dx < 0.00035 && dy >= 0.0012);
                        if (!isH && !isV) continue;

                        ViewLineEdge vle = new ViewLineEdge();
                        vle.EdgeObj = ed;
                        vle.X1 = Math.Min(sx0, sx1);
                        vle.X2 = Math.Max(sx0, sx1);
                        vle.Y1 = Math.Min(sy0, sy1);
                        vle.Y2 = Math.Max(sy0, sy1);
                        vle.MidX = 0.5 * (sx0 + sx1);
                        vle.MidY = 0.5 * (sy0 + sy1);
                        vle.SheetLen = sLen;
                        vle.ModelLenMm = modelLenMm;
                        vle.IsHorizontal = isH;
                        vle.IsVertical = isV;

                        if (isH) topo.HorizontalEdges.Add(vle);
                        else if (isV) topo.VerticalEdges.Add(vle);
                    }
                    else if (cv.IsCircle())
                    {
                        double[] cp = null;
                        try { cp = cv.CircleParams as double[]; } catch { }
                        if (cp == null || cp.Length < 7) continue;

                        double radM = Math.Abs(cp[6]);
                        double radMm = Math.Round(radM * 1000.0, 2);
                        if (radMm < 0.4) continue;

                        double cx, cy, ax, ay;
                        if (!TransformModelPtToSheet(m, cp[0], cp[1], cp[2], out cx, out cy)) continue;
                        if (!TransformModelPtToSheet(m, cp[0] + cp[3] * 0.01, cp[1] + cp[4] * 0.01, cp[2] + cp[5] * 0.01, out ax, out ay)) continue;

                        double axisProj = Math.Sqrt((ax - cx) * (ax - cx) + (ay - cy) * (ay - cy));
                        bool faceOn = (axisProj < 0.0006);
                        if (!faceOn) continue;

                        bool full = isClosed || Math.Abs(ep - sp) >= 6.18;

                        // Deduplicate coincident front/back edges of the same hole/arc in this view
                        List<ViewCircleEdge> targetList = full ? topo.FullCircles : topo.Arcs;
                        bool dup = false;
                        for (int k = 0; k < targetList.Count; k++)
                        {
                            double dist = Math.Sqrt((targetList[k].Cx - cx) * (targetList[k].Cx - cx) + (targetList[k].Cy - cy) * (targetList[k].Cy - cy));
                            if (dist < 0.0006 && Math.Abs(targetList[k].RadiusMm - radMm) < 0.15)
                            {
                                dup = true;
                                break;
                            }
                        }
                        if (dup) continue;

                        ViewCircleEdge vce = new ViewCircleEdge();
                        vce.EdgeObj = ed;
                        vce.Cx = cx;
                        vce.Cy = cy;
                        vce.RadiusMm = radMm;
                        vce.DiameterMm = Math.Round(radMm * 2.0, 2);
                        vce.IsFullCircle = full;
                        vce.IsFaceOn = true;
                        targetList.Add(vce);
                    }
                }
            }

            // Sort lines by descending model length for predictable indexing
            topo.HorizontalEdges.Sort(delegate(ViewLineEdge a, ViewLineEdge b) { return b.ModelLenMm.CompareTo(a.ModelLenMm); });
            topo.VerticalEdges.Sort(delegate(ViewLineEdge a, ViewLineEdge b) { return b.ModelLenMm.CompareTo(a.ModelLenMm); });
            topo.FullCircles.Sort(delegate(ViewCircleEdge a, ViewCircleEdge b) { return b.DiameterMm.CompareTo(a.DiameterMm); });
            topo.Arcs.Sort(delegate(ViewCircleEdge a, ViewCircleEdge b) { return b.RadiusMm.CompareTo(a.RadiusMm); });
            return topo;
        }

        private static DisplayDimension TryAddSingleDim(ModelDoc2 model, SelectData sd, Edge ed, double tx, double ty, string prefix, string suffix)
        {
            if (ed == null) return null;
            model.ClearSelection2(true);
            if (!((Entity)ed).Select4(false, sd)) return null;
            DisplayDimension dd = null;
            try { dd = (DisplayDimension)model.AddDimension2(tx, ty, 0.0); } catch { }
            if (dd != null)
            {
                try
                {
                    if (!string.IsNullOrEmpty(prefix))
                        dd.SetText((int)swDimensionTextParts_e.swDimensionTextPrefix, prefix);
                    if (!string.IsNullOrEmpty(suffix))
                        dd.SetText((int)swDimensionTextParts_e.swDimensionTextSuffix, suffix);
                }
                catch { }
            }
            return dd;
        }

        private static DisplayDimension TryAddPairDim(ModelDoc2 model, SelectData sd, Edge ed1, Edge ed2, double tx, double ty, string prefix, string suffix)
        {
            if (ed1 == null || ed2 == null || ed1 == ed2) return null;
            model.ClearSelection2(true);
            if (!((Entity)ed1).Select4(false, sd)) return null;
            if (!((Entity)ed2).Select4(true, sd)) return null;
            DisplayDimension dd = null;
            try { dd = (DisplayDimension)model.AddDimension2(tx, ty, 0.0); } catch { }
            if (dd != null)
            {
                try
                {
                    if (!string.IsNullOrEmpty(prefix))
                        dd.SetText((int)swDimensionTextParts_e.swDimensionTextPrefix, prefix);
                    if (!string.IsNullOrEmpty(suffix))
                        dd.SetText((int)swDimensionTextParts_e.swDimensionTextSuffix, suffix);
                }
                catch { }
            }
            return dd;
        }

        private static int ApplySmartTopologyDimensions(
            SldWorks app,
            ModelDoc2 model,
            DrawingDoc drw,
            List<View> views,
            ref int totalDims)
        {
            int added = 0;
            bool prevInputDim = app.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate);
            app.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate, false);

            HashSet<int> usedEnvelope = new HashSet<int>();
            HashSet<int> usedFeatureLen = new HashSet<int>();
            HashSet<int> usedHoleDia = new HashSet<int>();
            HashSet<int> usedArcRad = new HashSet<int>();
            bool bendCalloutAdded = false;

            try
            {
                SelectionMgr selMgr = (SelectionMgr)model.SelectionManager;

                for (int i = 0; i < views.Count; i++)
                {
                    View v = views[i];
                    // Never dimension shaded isometric views
                    try
                    {
                        if (v.GetDisplayMode2() == MODE_SHADED_WITH_EDGES) continue;
                    }
                    catch { }

                    double[] vo = GetViewOutline(v);
                    double vw = vo[2] - vo[0];
                    double vh = vo[3] - vo[1];
                    if (vw < 0.005 || vh < 0.005) continue;

                    double[] xform = v.GetXform() as double[];
                    double vScale = (xform != null && xform.Length >= 3 && xform[2] > 1e-6) ? xform[2] : 0.5;

                    ViewTopology topo = ExtractViewTopology(app, v);
                    SelectData sd = (SelectData)selMgr.CreateSelectData();
                    sd.View = v;

                    double envXmm = Math.Round((vw / vScale) * 1000.0, 1);
                    double envYmm = Math.Round((vh / vScale) * 1000.0, 1);

                    // 1. HORIZONTAL ENVELOPE (placed cleanly ABOVE the view, never duplicated across views)
                    int bEnvX = BucketHalfMm(envXmm);
                    bool addedHorizEnv = false;
                    if (envXmm >= 5.0 && !usedEnvelope.Contains(bEnvX))
                    {
                        ViewLineEdge fullH = null;
                        for (int h = 0; h < topo.HorizontalEdges.Count; h++)
                        {
                            if (topo.HorizontalEdges[h].ModelLenMm >= envXmm * 0.96)
                            {
                                fullH = topo.HorizontalEdges[h];
                                break;
                            }
                        }

                        DisplayDimension ddH = null;
                        if (fullH != null)
                        {
                            ddH = TryAddSingleDim(model, sd, fullH.EdgeObj, 0.5 * (vo[0] + vo[2]), vo[3] + 0.015, "", "");
                        }
                        else if (topo.VerticalEdges.Count >= 2)
                        {
                            ViewLineEdge leftMost = topo.VerticalEdges[0];
                            ViewLineEdge rightMost = topo.VerticalEdges[0];
                            for (int k = 1; k < topo.VerticalEdges.Count; k++)
                            {
                                if (topo.VerticalEdges[k].MidX < leftMost.MidX) leftMost = topo.VerticalEdges[k];
                                if (topo.VerticalEdges[k].MidX > rightMost.MidX) rightMost = topo.VerticalEdges[k];
                            }
                            if (leftMost != rightMost && (rightMost.MidX - leftMost.MidX) >= vw * 0.90)
                            {
                                ddH = TryAddPairDim(model, sd, leftMost.EdgeObj, rightMost.EdgeObj, 0.5 * (vo[0] + vo[2]), vo[3] + 0.015, "", "");
                            }
                        }

                        if (ddH != null)
                        {
                            added++;
                            totalDims++;
                            addedHorizEnv = true;
                            usedEnvelope.Add(bEnvX);
                            usedFeatureLen.Add(bEnvX);
                        }
                    }

                    // 2. VERTICAL ENVELOPE (placed cleanly LEFT of the view, never duplicated across views)
                    int bEnvY = BucketHalfMm(envYmm);
                    if (envYmm >= 5.0 && !usedEnvelope.Contains(bEnvY))
                    {
                        ViewLineEdge fullV = null;
                        for (int k = 0; k < topo.VerticalEdges.Count; k++)
                        {
                            if (topo.VerticalEdges[k].ModelLenMm >= envYmm * 0.96)
                            {
                                fullV = topo.VerticalEdges[k];
                                break;
                            }
                        }

                        DisplayDimension ddV = null;
                        if (fullV != null)
                        {
                            ddV = TryAddSingleDim(model, sd, fullV.EdgeObj, vo[0] - 0.014, 0.5 * (vo[1] + vo[3]), "", "");
                        }
                        else if (topo.HorizontalEdges.Count >= 2)
                        {
                            ViewLineEdge botMost = topo.HorizontalEdges[0];
                            ViewLineEdge topMost = topo.HorizontalEdges[0];
                            for (int k = 1; k < topo.HorizontalEdges.Count; k++)
                            {
                                if (topo.HorizontalEdges[k].MidY < botMost.MidY) botMost = topo.HorizontalEdges[k];
                                if (topo.HorizontalEdges[k].MidY > topMost.MidY) topMost = topo.HorizontalEdges[k];
                            }
                            if (botMost != topMost && (topMost.MidY - botMost.MidY) >= vh * 0.90)
                            {
                                ddV = TryAddPairDim(model, sd, botMost.EdgeObj, topMost.EdgeObj, vo[0] - 0.014, 0.5 * (vo[1] + vo[3]), "", "");
                            }
                        }

                        if (ddV != null)
                        {
                            added++;
                            totalDims++;
                            usedEnvelope.Add(bEnvY);
                            usedFeatureLen.Add(bEnvY);
                        }
                    }

                    // 3. INNER FEATURE LINEAR DIMENSIONS (max 1 distinct horizontal + 1 distinct vertical per view)
                    // Horizontal feature (e.g. central tab width or louver length) placed on inner tier above or below
                    for (int h = 0; h < topo.HorizontalEdges.Count; h++)
                    {
                        ViewLineEdge he = topo.HorizontalEdges[h];
                        if (he.ModelLenMm < 12.0 || he.ModelLenMm > envXmm * 0.85) continue;
                        int bh = BucketHalfMm(he.ModelLenMm);
                        if (usedFeatureLen.Contains(bh) || usedEnvelope.Contains(bh)) continue;

                        double ty = addedHorizEnv ? (vo[3] + 0.0075) : (vo[3] + 0.011);
                        if (he.MidY < 0.5 * (vo[1] + vo[3])) ty = vo[1] - 0.010;
                        DisplayDimension ddFeat = TryAddSingleDim(model, sd, he.EdgeObj, he.MidX, ty, "", "");
                        if (ddFeat != null)
                        {
                            added++;
                            totalDims++;
                            usedFeatureLen.Add(bh);
                            break;
                        }
                    }

                    // Vertical feature (e.g. flange drop height) placed cleanly on RIGHT of view
                    for (int k = 0; k < topo.VerticalEdges.Count; k++)
                    {
                        ViewLineEdge ve = topo.VerticalEdges[k];
                        if (ve.ModelLenMm < 8.0 || ve.ModelLenMm > envYmm * 0.85) continue;
                        int bv = BucketHalfMm(ve.ModelLenMm);
                        if (usedFeatureLen.Contains(bv) || usedEnvelope.Contains(bv)) continue;

                        DisplayDimension ddFeatV = TryAddSingleDim(model, sd, ve.EdgeObj, vo[2] + 0.013, ve.MidY, "", "");
                        if (ddFeatV != null)
                        {
                            added++;
                            totalDims++;
                            usedFeatureLen.Add(bv);
                            break;
                        }
                    }

                    // 4. GROUPED FULL HOLES (N x Ø...) + HORIZONTAL PAIR CENTER-TO-CENTER PITCH
                    Dictionary<int, List<ViewCircleEdge>> holeGroups = new Dictionary<int, List<ViewCircleEdge>>();
                    for (int k = 0; k < topo.FullCircles.Count; k++)
                    {
                        ViewCircleEdge hc = topo.FullCircles[k];
                        if (hc.DiameterMm < 2.0) continue;
                        int bd = BucketHalfMm(hc.DiameterMm);
                        if (!holeGroups.ContainsKey(bd)) holeGroups[bd] = new List<ViewCircleEdge>();
                        holeGroups[bd].Add(hc);
                    }

                    int holeGroupsDimmed = 0;
                    foreach (KeyValuePair<int, List<ViewCircleEdge>> kv in holeGroups)
                    {
                        if (holeGroupsDimmed >= 2) break;
                        if (usedHoleDia.Contains(kv.Key)) continue;

                        List<ViewCircleEdge> grp = kv.Value;
                        // Pick circle closest to an outer edge so leader is short and exits outward
                        ViewCircleEdge bestHole = grp[0];
                        double bestMargin = double.MaxValue;
                        for (int k = 0; k < grp.Count; k++)
                        {
                            double m = Math.Min(
                                Math.Min(Math.Abs(grp[k].Cx - vo[0]), Math.Abs(vo[2] - grp[k].Cx)),
                                Math.Min(Math.Abs(grp[k].Cy - vo[1]), Math.Abs(vo[3] - grp[k].Cy)));
                            if (m < bestMargin) { bestMargin = m; bestHole = grp[k]; }
                        }

                        double tx = (bestHole.Cx < 0.5 * (vo[0] + vo[2])) ? (vo[0] - 0.013) : (vo[2] + 0.013);
                        double ty = (bestHole.Cy < 0.5 * (vo[1] + vo[3])) ? (vo[1] - 0.010 - holeGroupsDimmed * 0.007) : (vo[3] + 0.009);
                        string pfx = grp.Count > 1 ? (grp.Count.ToString() + " x ") : "";

                        DisplayDimension ddHole = TryAddSingleDim(model, sd, bestHole.EdgeObj, tx, ty, pfx, "");
                        if (ddHole != null)
                        {
                            added++;
                            totalDims++;
                            holeGroupsDimmed++;
                            usedHoleDia.Add(kv.Key);

                            // If horizontal pair (2 holes at same Y), also add center-to-center pitch below view
                            if (grp.Count == 2 && Math.Abs(grp[0].Cy - grp[1].Cy) < 0.0012 && Math.Abs(grp[0].Cx - grp[1].Cx) >= 0.006)
                            {
                                DisplayDimension ddPitch = TryAddPairDim(
                                    model, sd, grp[0].EdgeObj, grp[1].EdgeObj,
                                    0.5 * (grp[0].Cx + grp[1].Cx), vo[1] - 0.011, "", "");
                                if (ddPitch != null)
                                {
                                    added++;
                                    totalDims++;
                                }
                            }
                        }
                    }

                    // 5. OUTWARD-LEADER ARC RADIUS (max 1 distinct arc per view, nearest side so leader never crosses!)
                    for (int k = 0; k < topo.Arcs.Count; k++)
                    {
                        ViewCircleEdge arc = topo.Arcs[k];
                        if (arc.RadiusMm < 2.0) continue;
                        int br = BucketHalfMm(arc.RadiusMm);
                        if (usedArcRad.Contains(br) || usedHoleDia.Contains(BucketHalfMm(arc.DiameterMm))) continue;

                        double tx = (arc.Cx < 0.5 * (vo[0] + vo[2])) ? (vo[0] - 0.014) : (vo[2] + 0.014);
                        double ty = (arc.Cy < 0.5 * (vo[1] + vo[3])) ? (vo[1] - 0.010) : (vo[3] + 0.009);
                        DisplayDimension ddArc = TryAddSingleDim(model, sd, arc.EdgeObj, tx, ty, "", "");
                        if (ddArc != null)
                        {
                            added++;
                            totalDims++;
                            usedArcRad.Add(br);
                            break;
                        }
                    }

                    // 6. SHEET METAL BEND CALLOUT ON PROFILE VIEW (for STEP sheet metal lacking native Flat Pattern)
                    if (!bendCalloutAdded && i == 1 && envYmm < envXmm * 0.55 && topo.Arcs.Count > 0)
                    {
                        // Look for small bend fillet arc (0.5..5.0 mm) near top corners of U-profile
                        ViewCircleEdge bendArc = null;
                        for (int k = topo.Arcs.Count - 1; k >= 0; k--)
                        {
                            ViewCircleEdge a = topo.Arcs[k];
                            if (a.RadiusMm >= 0.5 && a.RadiusMm <= 5.0 && a.Cy > (vo[1] + vh * 0.65))
                            {
                                bendArc = a;
                                break;
                            }
                        }
                        if (bendArc != null)
                        {
                            try
                            {
                                drw.ActivateView(v.Name);
                                model.ClearSelection2(true);
                                string bendTxt = string.Format("BUKUM 90\u00B0 R{0:0.#}", bendArc.RadiusMm);
                                Note bn = (Note)model.InsertNote(bendTxt);
                                if (bn != null)
                                {
                                    Annotation bAnn = (Annotation)bn.GetAnnotation();
                                    if (bAnn != null)
                                    {
                                        double btx = (bendArc.Cx < 0.5 * (vo[0] + vo[2])) ? (vo[0] - 0.022) : (vo[2] + 0.014);
                                        double bty = vo[3] + 0.006;
                                        bAnn.SetPosition2(btx, bty, 0.0);
                                        bendCalloutAdded = true;
                                    }
                                }
                            }
                            catch { }
                        }
                    }
                }
            }
            finally
            {
                app.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate, prevInputDim);
                model.ClearSelection2(true);
            }

            return added;
        }

        public static Dictionary<string, object> InspectView(SwSession session, string viewName)
        {
            SldWorks app = session.GetApp(true);
            ModelDoc2 model;
            DrawingDoc drw = RequireActiveDrawing(session, out model);
            View v = FindViewByName(drw, viewName);
            if (v == null) throw new InvalidOperationException("View not found: " + viewName);

            double[] vo = GetViewOutline(v);
            ViewTopology topo = ExtractViewTopology(app, v);

            List<object> hList = new List<object>();
            for (int i = 0; i < Math.Min(topo.HorizontalEdges.Count, 25); i++)
            {
                ViewLineEdge e = topo.HorizontalEdges[i];
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["index"] = i;
                d["length_mm"] = e.ModelLenMm;
                d["x1_mm"] = Math.Round(e.X1 * 1000.0, 2);
                d["x2_mm"] = Math.Round(e.X2 * 1000.0, 2);
                d["y_mm"] = Math.Round(e.MidY * 1000.0, 2);
                hList.Add(d);
            }

            List<object> vList = new List<object>();
            for (int i = 0; i < Math.Min(topo.VerticalEdges.Count, 25); i++)
            {
                ViewLineEdge e = topo.VerticalEdges[i];
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["index"] = i;
                d["length_mm"] = e.ModelLenMm;
                d["x_mm"] = Math.Round(e.MidX * 1000.0, 2);
                d["y1_mm"] = Math.Round(e.Y1 * 1000.0, 2);
                d["y2_mm"] = Math.Round(e.Y2 * 1000.0, 2);
                vList.Add(d);
            }

            List<object> cList = new List<object>();
            for (int i = 0; i < Math.Min(topo.FullCircles.Count, 25); i++)
            {
                ViewCircleEdge c = topo.FullCircles[i];
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["index"] = i;
                d["diameter_mm"] = c.DiameterMm;
                d["cx_mm"] = Math.Round(c.Cx * 1000.0, 2);
                d["cy_mm"] = Math.Round(c.Cy * 1000.0, 2);
                cList.Add(d);
            }

            List<object> aList = new List<object>();
            for (int i = 0; i < Math.Min(topo.Arcs.Count, 25); i++)
            {
                ViewCircleEdge a = topo.Arcs[i];
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["index"] = i;
                d["radius_mm"] = a.RadiusMm;
                d["cx_mm"] = Math.Round(a.Cx * 1000.0, 2);
                d["cy_mm"] = Math.Round(a.Cy * 1000.0, 2);
                aList.Add(d);
            }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["view_name"] = v.Name;
            res["outline_mm"] = new double[]
            {
                Math.Round(vo[0] * 1000.0, 2), Math.Round(vo[1] * 1000.0, 2),
                Math.Round(vo[2] * 1000.0, 2), Math.Round(vo[3] * 1000.0, 2)
            };
            res["horizontal_edges"] = hList;
            res["vertical_edges"] = vList;
            res["full_circles"] = cList;
            res["arcs"] = aList;
            return res;
        }

        private static Edge ResolveTopoEdge(ViewTopology topo, string entityType, int idx)
        {
            if (idx < 0 || string.IsNullOrWhiteSpace(entityType)) return null;
            string t = entityType.Trim().ToLowerInvariant();
            if (t == "horizontal" || t == "h") return idx < topo.HorizontalEdges.Count ? topo.HorizontalEdges[idx].EdgeObj : null;
            if (t == "vertical" || t == "v") return idx < topo.VerticalEdges.Count ? topo.VerticalEdges[idx].EdgeObj : null;
            if (t == "circle" || t == "hole") return idx < topo.FullCircles.Count ? topo.FullCircles[idx].EdgeObj : null;
            if (t == "arc" || t == "radius") return idx < topo.Arcs.Count ? topo.Arcs[idx].EdgeObj : null;
            return null;
        }

        public static Dictionary<string, object> AddDimension(
            SwSession session,
            string viewName,
            string entity1Type,
            int entity1Index,
            string entity2Type,
            int entity2Index,
            double textXmm,
            double textYmm,
            string prefix,
            string suffix)
        {
            SldWorks app = session.GetApp(true);
            ModelDoc2 model;
            DrawingDoc drw = RequireActiveDrawing(session, out model);
            View v = FindViewByName(drw, viewName);
            if (v == null) throw new InvalidOperationException("View not found: " + viewName);

            ViewTopology topo = ExtractViewTopology(app, v);
            Edge e1 = ResolveTopoEdge(topo, entity1Type, entity1Index);
            if (e1 == null) throw new InvalidOperationException("Entity 1 not found in view: " + entity1Type + "[" + entity1Index + "]");

            Edge e2 = (!string.IsNullOrWhiteSpace(entity2Type) && entity2Index >= 0)
                ? ResolveTopoEdge(topo, entity2Type, entity2Index)
                : null;

            double[] vo = GetViewOutline(v);
            double tx = textXmm > 0 ? textXmm * MM_TO_M : 0.5 * (vo[0] + vo[2]);
            double ty = textYmm > 0 ? textYmm * MM_TO_M : (vo[3] + 0.012);

            bool prevInputDim = app.GetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate);
            app.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate, false);
            DisplayDimension dd = null;
            try
            {
                SelectionMgr selMgr = (SelectionMgr)model.SelectionManager;
                SelectData sd = (SelectData)selMgr.CreateSelectData();
                sd.View = v;

                dd = (e2 != null)
                    ? TryAddPairDim(model, sd, e1, e2, tx, ty, prefix, suffix)
                    : TryAddSingleDim(model, sd, e1, tx, ty, prefix, suffix);
            }
            finally
            {
                app.SetUserPreferenceToggle((int)swUserPreferenceToggle_e.swInputDimValOnCreate, prevInputDim);
                model.ClearSelection2(true);
                model.ForceRebuild3(false);
            }

            if (dd == null) throw new InvalidOperationException("AddDimension2 returned null for requested entities.");

            double valMm = 0.0;
            try
            {
                Dimension dim = (Dimension)dd.GetDimension2(0);
                if (dim != null) valMm = Math.Round(dim.GetSystemValue2("") * 1000.0, 2);
            }
            catch { }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["added"] = true;
            res["view_name"] = v.Name;
            res["value_mm"] = valMm;
            res["x_mm"] = Math.Round(tx * 1000.0, 2);
            res["y_mm"] = Math.Round(ty * 1000.0, 2);
            res["prefix"] = prefix ?? "";
            res["suffix"] = suffix ?? "";
            return res;
        }

        public static Dictionary<string, object> AddNote(
            SwSession session,
            string viewName,
            string text,
            double textXmm,
            double textYmm)
        {
            ModelDoc2 model;
            DrawingDoc drw = RequireActiveDrawing(session, out model);
            if (!string.IsNullOrWhiteSpace(viewName))
            {
                View v = FindViewByName(drw, viewName);
                if (v != null) drw.ActivateView(v.Name);
            }
            else
            {
                Sheet sheet = (Sheet)drw.GetCurrentSheet();
                drw.ActivateSheet(sheet.GetName());
            }

            model.ClearSelection2(true);
            Note note = (Note)model.InsertNote(text ?? "");
            if (note == null) throw new InvalidOperationException("InsertNote returned null.");

            Annotation ann = (Annotation)note.GetAnnotation();
            if (ann != null && (textXmm > 0 || textYmm > 0))
            {
                ann.SetPosition2(textXmm * MM_TO_M, textYmm * MM_TO_M, 0.0);
            }
            model.ClearSelection2(true);
            model.ForceRebuild3(false);

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["added"] = true;
            res["text"] = text ?? "";
            res["x_mm"] = textXmm;
            res["y_mm"] = textYmm;
            return res;
        }
    }
}
