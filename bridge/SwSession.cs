using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using SolidWorks.Interop.sldworks;
using SolidWorks.Interop.swconst;

namespace SwBridge
{
    public sealed class SwSession
    {
        private SldWorks _swApp;

        public SldWorks GetApp(bool launchIfClosed)
        {
            if (_swApp != null)
            {
                try
                {
                    string rev = _swApp.RevisionNumber();
                    if (!string.IsNullOrEmpty(rev))
                    {
                        return _swApp;
                    }
                }
                catch
                {
                    _swApp = null;
                }
            }

            try
            {
                object activeObj = Marshal.GetActiveObject("SldWorks.Application");
                _swApp = activeObj as SldWorks;
                if (_swApp != null)
                {
                    _swApp.Visible = true;
                    return _swApp;
                }
            }
            catch
            {
                if (!launchIfClosed)
                {
                    throw new InvalidOperationException("SolidWorks is not running and launch_if_closed is false.");
                }
            }

            // Avoid Activator.CreateInstance CO_E_SERVER_EXEC_FAILURE during slow cold boot
            // and never spawn a duplicate SLDWORKS.exe if a visible one is already running/starting.
            Process[] existingProcs = Process.GetProcessesByName("SLDWORKS");
            bool hasVisibleProc = false;
            if (existingProcs != null && existingProcs.Length > 0)
            {
                for (int i = 0; i < existingProcs.Length; i++)
                {
                    try
                    {
                        if (existingProcs[i].MainWindowHandle != IntPtr.Zero)
                        {
                            hasVisibleProc = true;
                        }
                        else if ((DateTime.Now - existingProcs[i].StartTime).TotalSeconds > 60)
                        {
                            // Clean up orphaned headless SLDWORKS process that has no window for >60s
                            existingProcs[i].Kill();
                        }
                    }
                    catch { }
                }
            }

            if (!hasVisibleProc)
            {
                string swExe = @"C:\Program Files\SOLIDWORKS Corp\SOLIDWORKS\SLDWORKS.exe";
                if (File.Exists(swExe))
                {
                    ProcessStartInfo psi = new ProcessStartInfo(swExe);
                    psi.UseShellExecute = true;
                    Process.Start(psi);
                }
                else
                {
                    Type swType = Type.GetTypeFromProgID("SldWorks.Application");
                    if (swType == null)
                    {
                        throw new InvalidOperationException("SldWorks.Application ProgID is not registered on this machine.");
                    }
                    _swApp = Activator.CreateInstance(swType) as SldWorks;
                    if (_swApp != null)
                    {
                        _swApp.Visible = true;
                        return _swApp;
                    }
                }
            }

            DateTime deadline = DateTime.UtcNow.AddSeconds(90);
            while (DateTime.UtcNow < deadline)
            {
                try
                {
                    object activeObj = Marshal.GetActiveObject("SldWorks.Application");
                    _swApp = activeObj as SldWorks;
                    if (_swApp != null)
                    {
                        string rev = _swApp.RevisionNumber();
                        if (!string.IsNullOrEmpty(rev))
                        {
                            _swApp.Visible = true;
                            return _swApp;
                        }
                    }
                }
                catch
                {
                    // Still booting or busy
                }
                Thread.Sleep(1000);
            }

            throw new TimeoutException("Timed out waiting 90s for SolidWorks to register in COM Running Object Table.");
        }

        public static string DocTypeName(int docType)
        {
            switch (docType)
            {
                case (int)swDocumentTypes_e.swDocPART:
                    return "Part";
                case (int)swDocumentTypes_e.swDocASSEMBLY:
                    return "Assembly";
                case (int)swDocumentTypes_e.swDocDRAWING:
                    return "Drawing";
                default:
                    return "Unknown(" + docType + ")";
            }
        }

        public static Dictionary<string, object> DescribeModel(ModelDoc2 model)
        {
            Dictionary<string, object> info = new Dictionary<string, object>();
            if (model == null)
            {
                info["loaded"] = false;
                return info;
            }

            bool hasActiveSketch = false;
            try
            {
                Sketch activeSk = model.SketchManager != null ? model.SketchManager.ActiveSketch : null;
                hasActiveSketch = activeSk != null;
            }
            catch
            {
                hasActiveSketch = false;
            }

            int selCount = 0;
            try
            {
                SelectionMgr selMgr = (SelectionMgr)model.SelectionManager;
                if (selMgr != null)
                {
                    selCount = selMgr.GetSelectedObjectCount2(-1);
                }
            }
            catch
            {
                selCount = 0;
            }

            info["loaded"] = true;
            info["title"] = model.GetTitle() ?? "";
            info["path"] = model.GetPathName() ?? "";
            info["doc_type"] = DocTypeName(model.GetType());
            info["has_active_sketch"] = hasActiveSketch;
            info["selected_count"] = selCount;
            return info;
        }

        public Dictionary<string, object> GetStatus(bool launchIfClosed)
        {
            SldWorks app = GetApp(launchIfClosed);
            ModelDoc2 active = (ModelDoc2)app.ActiveDoc;
            Dictionary<string, object> res = new Dictionary<string, object>();
            res["connected"] = true;
            res["revision"] = app.RevisionNumber() ?? "";
            res["visible"] = app.Visible;
            res["open_document_count"] = app.GetDocumentCount();
            res["active_document"] = DescribeModel(active);
            return res;
        }

        public List<object> ListOpenDocs()
        {
            SldWorks app = GetApp(true);
            List<object> list = new List<object>();
            object rawDocs = app.GetDocuments();
            object[] docs = rawDocs as object[];
            if (docs == null)
            {
                return list;
            }

            ModelDoc2 active = (ModelDoc2)app.ActiveDoc;
            string activeTitle = active != null ? (active.GetTitle() ?? "") : "";

            for (int i = 0; i < docs.Length; i++)
            {
                ModelDoc2 doc = docs[i] as ModelDoc2;
                if (doc == null)
                {
                    continue;
                }
                Dictionary<string, object> d = DescribeModel(doc);
                d["is_active"] = string.Equals((string)d["title"], activeTitle, StringComparison.OrdinalIgnoreCase);
                list.Add(d);
            }
            return list;
        }

        public Dictionary<string, object> ActivateDoc(string titleOrPath)
        {
            SldWorks app = GetApp(true);
            if (string.IsNullOrWhiteSpace(titleOrPath))
            {
                throw new ArgumentException("title_or_path is required.");
            }

            string targetName = titleOrPath;
            if (File.Exists(titleOrPath))
            {
                ModelDoc2 existing = (ModelDoc2)app.GetOpenDocumentByName(Path.GetFullPath(titleOrPath));
                if (existing != null)
                {
                    targetName = existing.GetTitle();
                }
            }

            int errors = 0;
            ModelDoc2 activated = (ModelDoc2)app.ActivateDoc3(
                targetName,
                false,
                (int)swRebuildOnActivation_e.swDontRebuildActiveDoc,
                ref errors);

            if (activated == null)
            {
                throw new InvalidOperationException("Failed to activate document '" + titleOrPath + "' (errors=" + errors + ").");
            }

            app.Visible = true;
            return DescribeModel(activated);
        }

        public Dictionary<string, object> OpenDoc(string filePath, bool readOnly, bool activate)
        {
            SldWorks app = GetApp(true);
            string absPath = Path.GetFullPath(filePath);
            if (!File.Exists(absPath))
            {
                throw new FileNotFoundException("SolidWorks file not found.", absPath);
            }

            ModelDoc2 existing = (ModelDoc2)app.GetOpenDocumentByName(absPath);
            bool openedByUs = false;
            ModelDoc2 model = existing;

            if (model == null)
            {
                string ext = Path.GetExtension(absPath).ToLowerInvariant();
                if (ext == ".step" || ext == ".stp" || ext == ".iges" || ext == ".igs"
                    || ext == ".x_t" || ext == ".x_b" || ext == ".sat")
                {
                    int loadErrors = 0;
                    object importData = null;
                    try
                    {
                        importData = app.GetImportFileData(absPath);
                    }
                    catch
                    {
                        importData = null;
                    }
                    model = (ModelDoc2)app.LoadFile4(absPath, "r", importData, ref loadErrors);
                    if (model == null)
                    {
                        model = (ModelDoc2)app.ActiveDoc;
                    }
                    if (model == null)
                    {
                        throw new InvalidOperationException(
                            string.Format("LoadFile4 failed for '{0}' (errors={1}).", absPath, loadErrors));
                    }
                    openedByUs = true;
                }
                else
                {
                    int docType = (int)swDocumentTypes_e.swDocPART;
                    if (ext == ".sldasm")
                    {
                        docType = (int)swDocumentTypes_e.swDocASSEMBLY;
                    }
                    else if (ext == ".slddrw")
                    {
                        docType = (int)swDocumentTypes_e.swDocDRAWING;
                    }

                    int options = (int)swOpenDocOptions_e.swOpenDocOptions_Silent;
                    if (readOnly)
                    {
                        options |= (int)swOpenDocOptions_e.swOpenDocOptions_ReadOnly;
                    }

                    int errors = 0;
                    int warnings = 0;
                    model = (ModelDoc2)app.OpenDoc6(absPath, docType, options, "", ref errors, ref warnings);
                    if (model == null)
                    {
                        throw new InvalidOperationException(
                            string.Format("OpenDoc6 failed for '{0}' (errors={1}, warnings={2}).", absPath, errors, warnings));
                    }
                    openedByUs = true;
                }
            }

            if (activate)
            {
                int actErr = 0;
                app.ActivateDoc3(model.GetTitle(), false, (int)swRebuildOnActivation_e.swDontRebuildActiveDoc, ref actErr);
                app.Visible = true;
                try
                {
                    model.ViewZoomtofit2();
                }
                catch
                {
                    // Ignore zoom errors on non-graphical states
                }
            }

            Dictionary<string, object> res = DescribeModel(model);
            res["opened_by_us"] = openedByUs;
            return res;
        }

        public string FindDefaultTemplate(int prefEnum, string expectedExt)
        {
            SldWorks app = GetApp(true);
            try
            {
                string tpl = app.GetUserPreferenceStringValue(prefEnum);
                if (!string.IsNullOrWhiteSpace(tpl)
                    && tpl.EndsWith(expectedExt, StringComparison.OrdinalIgnoreCase)
                    && File.Exists(tpl))
                {
                    return tpl;
                }
            }
            catch
            {
                // Fallback below
            }

            string swRoot = @"C:\ProgramData\SOLIDWORKS";
            if (Directory.Exists(swRoot))
            {
                string[] found = Directory.GetFiles(swRoot, "*" + expectedExt, SearchOption.AllDirectories);
                if (found.Length > 0)
                {
                    Array.Sort(found, StringComparer.OrdinalIgnoreCase);
                    return found[found.Length - 1];
                }
            }

            throw new FileNotFoundException("Could not locate default SolidWorks template with extension " + expectedExt);
        }

        public Dictionary<string, object> NewPart()
        {
            SldWorks app = GetApp(true);
            string tpl = FindDefaultTemplate((int)swUserPreferenceStringValue_e.swDefaultTemplatePart, ".prtdot");
            ModelDoc2 model = (ModelDoc2)app.NewDocument(tpl, 0, 0.0, 0.0);
            if (model == null)
            {
                throw new InvalidOperationException("NewDocument failed for part template: " + tpl);
            }

            app.Visible = true;
            model.ClearSelection2(true);
            return DescribeModel(model);
        }

        public Dictionary<string, object> SaveDoc(string outPath)
        {
            SldWorks app = GetApp(true);
            ModelDoc2 model = (ModelDoc2)app.ActiveDoc;
            if (model == null)
            {
                throw new InvalidOperationException("No active SolidWorks document to save.");
            }

            int errors = 0;
            int warnings = 0;
            bool ok;
            string savedPath;

            if (string.IsNullOrWhiteSpace(outPath))
            {
                savedPath = model.GetPathName() ?? "";
                if (string.IsNullOrWhiteSpace(savedPath))
                {
                    throw new InvalidOperationException("Document has never been saved; please provide output_path.");
                }
                ok = model.Save3((int)swSaveAsOptions_e.swSaveAsOptions_Silent, ref errors, ref warnings);
            }
            else
            {
                savedPath = Path.GetFullPath(outPath);
                string dir = Path.GetDirectoryName(savedPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                ok = model.Extension.SaveAs3(
                    savedPath,
                    (int)swSaveAsVersion_e.swSaveAsCurrentVersion,
                    (int)swSaveAsOptions_e.swSaveAsOptions_Silent,
                    null,
                    null,
                    ref errors,
                    ref warnings);
            }

            if (!ok)
            {
                throw new InvalidOperationException(
                    string.Format("Save failed for '{0}' (errors={1}, warnings={2}).", savedPath, errors, warnings));
            }

            Dictionary<string, object> res = DescribeModel(model);
            res["saved_path"] = savedPath;
            return res;
        }

        public Dictionary<string, object> ZoomFit(string namedView)
        {
            SldWorks app = GetApp(true);
            ModelDoc2 model = (ModelDoc2)app.ActiveDoc;
            if (model == null)
            {
                throw new InvalidOperationException("No active SolidWorks document.");
            }

            if (!string.IsNullOrWhiteSpace(namedView))
            {
                try
                {
                    model.ShowNamedView2(namedView, -1);
                }
                catch
                {
                    // Keep current orientation if named view does not exist
                }
            }

            model.ViewZoomtofit2();
            Dictionary<string, object> res = DescribeModel(model);
            res["named_view"] = namedView ?? "";
            return res;
        }

        public Dictionary<string, object> CaptureViewport(string bmpPath, int width, int height, string namedView)
        {
            SldWorks app = GetApp(true);
            ModelDoc2 model = (ModelDoc2)app.ActiveDoc;
            if (model == null)
            {
                throw new InvalidOperationException("No active SolidWorks document to capture.");
            }

            string absPath = Path.GetFullPath(bmpPath);
            string dir = Path.GetDirectoryName(absPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            if (!string.IsNullOrWhiteSpace(namedView))
            {
                try
                {
                    model.ShowNamedView2(namedView, -1);
                }
                catch
                {
                    // Ignore if drawing or view name unavailable
                }
            }

            try
            {
                model.ViewZoomtofit2();
            }
            catch
            {
                // Ignore
            }

            int w = width > 0 ? width : 1600;
            int h = height > 0 ? height : 1000;
            bool ok = model.SaveBMP(absPath, w, h);
            if (!ok || !File.Exists(absPath))
            {
                throw new InvalidOperationException("SolidWorks SaveBMP failed for: " + absPath);
            }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["bmp_path"] = absPath;
            res["width"] = w;
            res["height"] = h;
            res["named_view"] = namedView ?? "";
            res["document"] = DescribeModel(model);
            return res;
        }
    }
}
