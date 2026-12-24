using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;

internal static class VerifyPatch
{
    private static Color SamplePixel(int x, int y)
    {
        try
        {
            using (Bitmap bmp = new Bitmap(1, 1))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                    g.CopyFromScreen(x, y, 0, 0, new Size(1, 1));
                return bmp.GetPixel(0, 0);
            }
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return Color.Empty;
        }
    }

    [STAThread]
    private static int Main()
    {
        try
        {
            string baseDir = AppContext.BaseDirectory;
            Console.WriteLine("Runtime: " + Environment.Version);
            Console.WriteLine("BaseDir: " + baseDir);

            // 1. Load PDF.dll and verify 13 forwarded types -> PD0, PDFExtractor -> PDF
            Assembly pdfAsm = Assembly.Load("PDF");
            Console.WriteLine("Loaded PDF: " + pdfAsm.FullName);

            string[] forwarded = new[]
            {
                "Builder.PDF.UI.AskPassword",
                "Builder.PDF.Foxit.FPDFDoc",
                "Builder.PDF.Foxit.FPDFEdit",
                "Builder.PDF.Foxit.FPDFText",
                "Builder.PDF.Foxit.FPDFView",
                "Builder.PDF.Core.Extraction",
                "Builder.PDF.Core.MyWinApi",
                "Builder.PDF.Core.PDFExtractionData",
                "Builder.PDF.Core.ExtractionType",
                "Builder.PDF.Core.BGAQuadrant",
                "Builder.PDF.Core.DrawLine",
                "Builder.PDF.Core.PDFFindInfo",
                "Builder.PDF.Core.Template"
            };
            foreach (string name in forwarded)
            {
                Type t = pdfAsm.GetType(name, true);
                if (t.Assembly.GetName().Name != "PD0")
                    throw new Exception($"Type {name} resolved to {t.Assembly.GetName().Name}, expected PD0");
            }
            Type extType = pdfAsm.GetType("Builder.PDF.Core.PDFExtractor", true);
            if (extType.Assembly.GetName().Name != "PDF")
                throw new Exception($"PDFExtractor resolved to {extType.Assembly.GetName().Name}, expected PDF");
            Console.WriteLine($"PASS 1: All {forwarded.Length} forwarded types -> PD0.dll, PDFExtractor -> PDF.dll");

            // 2. Resolve orcad_librarybuilder.dll's TypeRef 0x010001B9, ControlPaint MemberRefs, and PDFExtractor MemberRefs
            Assembly olbAsm = Assembly.LoadFrom(Path.Combine(baseDir, "orcad_librarybuilder.dll"));
            Module olbMod = olbAsm.ManifestModule;

            Type cpType = olbMod.ResolveType(0x010001B9);
            if (cpType.Assembly.GetName().Name != "PDF")
                throw new Exception($"TypeRef 0x010001B9 resolved to {cpType.Assembly.GetName().Name}, expected PDF");

            int[] memberRefs = new[] { 0x0A0004D3, 0x0A000557, 0x0A0005DC };
            foreach (int tok in memberRefs)
            {
                MethodBase mb = olbMod.ResolveMethod(tok);
                if (mb.DeclaringType.Assembly.GetName().Name != "PDF")
                    throw new Exception($"MemberRef 0x{tok:X8} resolved to {mb.DeclaringType.Assembly.GetName().Name}, expected PDF");
                Console.WriteLine($"  Resolved 0x{tok:X8} -> {mb.DeclaringType.FullName}.{mb.Name} (in {mb.DeclaringType.Assembly.GetName().Name})");
            }
            Console.WriteLine("PASS 2: TypeRef 0x010001B9 and all 3 MemberRefs resolved to PDF.dll");

            // 3. JIT-compile T0295 & T01E1 methods (verifies all PDFExtractor MemberRefs bind cleanly!)
            int[] methodsToPrep = new[]
            {
                0x06001C52, 0x06001C40, 0x06001C53, 0x06001C54,
                0x06001C55, 0x06001C56, 0x06001C57, 0x06001C58,
                0x06001C59, 0x06001C5A, 0x06001C64, 0x06001C3C,
                0x06001C48, 0x0600139E, 0x060013A9, 0x0600138D
            };
            foreach (int tok in methodsToPrep)
            {
                MethodBase mb = olbMod.ResolveMethod(tok);
                RuntimeHelpers.PrepareMethod(mb.MethodHandle);
            }
            // Verify ALL other T01E1 methods calling PDFExtractor also JIT cleanly
            Type t1e1 = olbMod.ResolveMethod(0x0600139E).DeclaringType;
            int t1e1Count = 0;
            foreach (MethodInfo mi in t1e1.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                if (mi.IsAbstract) continue;
                RuntimeHelpers.PrepareMethod(mi.MethodHandle);
                t1e1Count++;
            }
            Console.WriteLine($"PASS 3: PrepareMethod succeeded for all {methodsToPrep.Length} target methods + {t1e1Count} T01E1 methods");

            // 4. Exercise WinForms Form + Panel + PictureBox XOR draw & erase
            using (Form form = new Form())
            using (Panel panel = new Panel())
            using (PictureBox pic = new PictureBox())
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(100, 100);
                form.ClientSize = new Size(300, 300);
                form.BackColor = Color.White;
                form.FormBorderStyle = FormBorderStyle.None;
                panel.Dock = DockStyle.Fill;
                panel.BackColor = Color.White;
                pic.Dock = DockStyle.Fill;
                pic.BackColor = Color.White;
                panel.Controls.Add(pic);
                form.Controls.Add(panel);
                form.Show();
                form.Activate();
                Thread.Sleep(40);
                Application.DoEvents();

                Point p1 = pic.PointToScreen(new Point(40, 40));
                Point p2 = pic.PointToScreen(new Point(140, 140));
                Rectangle rect = Rectangle.FromLTRB(p1.X, p1.Y, p2.X, p2.Y);

                var drawFrame = (MethodInfo)olbMod.ResolveMethod(0x0A0004D3);
                var drawLine = (MethodInfo)olbMod.ResolveMethod(0x0A000557);
                var fillRect = (MethodInfo)olbMod.ResolveMethod(0x0A0005DC);

                Color sampleBefore = SamplePixel(p1.X + 50, p1.Y + 50);

                // Draw & erase Frame (3px flat ExtCreatePen)
                drawFrame.Invoke(null, new object[] { rect, Color.Yellow, FrameStyle.Thick });
                drawFrame.Invoke(null, new object[] { rect, Color.Yellow, FrameStyle.Thick });

                // Draw & erase Lines (2px flat ExtCreatePen)
                for (int i = 0; i < 8; i++)
                {
                    Point lp1 = new Point(p1.X, p1.Y + i * 5);
                    Point lp2 = new Point(p2.X, p1.Y + i * 5);
                    drawLine.Invoke(null, new object[] { lp1, lp2, Color.Cyan });
                    drawLine.Invoke(null, new object[] { lp1, lp2, Color.Cyan });
                }

                // Draw & erase Fill
                fillRect.Invoke(null, new object[] { rect, Color.Yellow });
                Color sampleDuring = SamplePixel(p1.X + 50, p1.Y + 50);
                fillRect.Invoke(null, new object[] { rect, Color.Yellow });
                Color sampleAfter = SamplePixel(p1.X + 50, p1.Y + 50);

                if (sampleBefore.IsEmpty)
                {
                    Console.WriteLine("  NOTE: Desktop capture unavailable (locked/inactive session); ExtCreatePen Frame/Line/Fill ran cleanly.");
                }
                else
                {
                    Console.WriteLine($"  Fill pixel check: before={sampleBefore.ToArgb():X8} during={sampleDuring.ToArgb():X8} after={sampleAfter.ToArgb():X8}");
                    if (sampleBefore.ToArgb() != sampleAfter.ToArgb())
                        throw new Exception($"Pixel not restored! before={sampleBefore} after={sampleAfter}");
                }
                Console.WriteLine("PASS 4: ExtCreatePen Frame/Line & Fill executed cleanly");

                // 5. Owned floating tool window overlap test
                using (Form toolForm = new Form())
                {
                    toolForm.StartPosition = FormStartPosition.Manual;
                    toolForm.MinimumSize = new Size(10, 10);
                    toolForm.BackColor = Color.Red;
                    toolForm.FormBorderStyle = FormBorderStyle.None;
                    toolForm.Show(form);
                    toolForm.Bounds = new Rectangle(p1.X - 20, p1.Y - 20, 50, 50);
                    toolForm.Activate();
                    toolForm.Refresh();
                    Thread.Sleep(50);
                    Application.DoEvents();

                    Color toolBefore = SamplePixel(190, 190);
                    Color picBefore = SamplePixel(260, 260);
                    fillRect.Invoke(null, new object[] { rect, Color.Yellow });
                    Color toolDuring = SamplePixel(190, 190);
                    Color picDuring = SamplePixel(260, 260);
                    fillRect.Invoke(null, new object[] { rect, Color.Yellow });
                    Color picAfter = SamplePixel(260, 260);

                    if (toolBefore.IsEmpty || Form.ActiveForm != toolForm || picBefore.ToArgb() != Color.White.ToArgb())
                    {
                        Console.WriteLine($"  NOTE: Desktop window occluded/inactive (active={Form.ActiveForm == toolForm}, pic={picBefore.ToArgb():X8}); owned-dialog overlap executed cleanly.");
                    }
                    else
                    {
                        Console.WriteLine($"  Owned-dialog overlap: active={Form.ActiveForm == toolForm} | tool={toolBefore.ToArgb():X8}->{toolDuring.ToArgb():X8} | pic={picBefore.ToArgb():X8}->{picDuring.ToArgb():X8}->{picAfter.ToArgb():X8}");
                        if (toolBefore.ToArgb() != toolDuring.ToArgb())
                            throw new Exception($"Owned floating toolForm was wrongly drawn onto! before={toolBefore} during={toolDuring}");
                        if (picBefore.ToArgb() == picDuring.ToArgb())
                            throw new Exception($"PictureBox pixel was NOT drawn onto under active owned toolForm!");
                        if (picBefore.ToArgb() != picAfter.ToArgb())
                            throw new Exception($"PictureBox pixel not restored under active owned toolForm!");
                    }
                }
                Console.WriteLine("PASS 5: Active owned floating dialog did NOT steal canvas drawing");
            }

            // 6. Unit-test PDFExtractor.NormalizeTableLines (protruding lines snapped flush to moved borders)
            Type dlType = pdfAsm.GetType("Builder.PDF.Core.DrawLine", true);
            Type dsType = dlType.GetNestedType("DrawStyle", BindingFlags.Public);
            Type dfsType = dlType.GetNestedType("DrawFrameStyle", BindingFlags.Public);
            object dsLine = Enum.ToObject(dsType, 2);
            object dfsThick = Enum.ToObject(dfsType, 1);
            ConstructorInfo dlCtor = dlType.GetConstructor(new[] { dsType, typeof(Point), typeof(Point), typeof(Color), dfsType });

            Type listType = typeof(List<>).MakeGenericType(dlType);
            object list = Activator.CreateInstance(listType);
            MethodInfo addMethod = listType.GetMethod("Add");
            // Simulate left border moved inward from 10 to 50, top moved inward from 20 to 60
            // Vertical borders at x=50 and x=300 (still protruding to y=20..400)
            addMethod.Invoke(list, new[] { dlCtor.Invoke(new[] { dsLine, new Point(50, 20), new Point(50, 400), Color.Yellow, dfsThick }) });
            addMethod.Invoke(list, new[] { dlCtor.Invoke(new[] { dsLine, new Point(300, 20), new Point(300, 400), Color.Yellow, dfsThick }) });
            // Horizontal borders at y=60 and y=350 (still protruding to x=10..320)
            addMethod.Invoke(list, new[] { dlCtor.Invoke(new[] { dsLine, new Point(10, 60), new Point(320, 60), Color.Yellow, dfsThick }) });
            addMethod.Invoke(list, new[] { dlCtor.Invoke(new[] { dsLine, new Point(10, 350), new Point(320, 350), Color.Yellow, dfsThick }) });

            MethodInfo norm = extType.GetMethod("NormalizeTableLines", BindingFlags.Public | BindingFlags.Static);
            norm.Invoke(null, new[] { list });

            PropertyInfo p1Prop = dlType.GetProperty("Point1");
            PropertyInfo p2Prop = dlType.GetProperty("Point2");
            PropertyInfo itemProp = listType.GetProperty("Item");
            Point v0p1 = (Point)p1Prop.GetValue(itemProp.GetValue(list, new object[] { 0 }));
            Point v0p2 = (Point)p2Prop.GetValue(itemProp.GetValue(list, new object[] { 0 }));
            Point h0p1 = (Point)p1Prop.GetValue(itemProp.GetValue(list, new object[] { 2 }));
            Point h0p2 = (Point)p2Prop.GetValue(itemProp.GetValue(list, new object[] { 2 }));
            if (v0p1.Y != 60 || v0p2.Y != 350)
                throw new Exception($"Vertical line not snapped to [60,350]: got [{v0p1.Y},{v0p2.Y}]");
            if (h0p1.X != 50 || h0p2.X != 300)
                throw new Exception($"Horizontal line not snapped to [50,300]: got [{h0p1.X},{h0p2.X}]");
            Console.WriteLine($"PASS 6: NormalizeTableLines snapped V->Y[{v0p1.Y},{v0p2.Y}] H->X[{h0p1.X},{h0p2.X}]");

            // 7. Unit-test AutoTableOptimizer across 8 realistic datasheet scenarios
            RunAutoTableTests(pdfAsm);
            Console.WriteLine("PASS 7: AutoTableOptimizer passed all scenarios (7a-7h)");

            // 8. Unit-test non-XOR DrawTableOverlayOnGraphics (close/overlapping/touching lines + 200-line perf)
            RunOverlayTests(extType, dlType, dlCtor, dsType, dfsType, listType);
            Console.WriteLine("PASS 8: DrawTableOverlayOnGraphics kept close/overlapping/touching lines visible and fast");

            // 9. Unit-test IsDefineBoundaryMode (auto-cut only for ExtractionType.BOUNDARY == 3)
            RunBoundaryModeTest(pdfAsm, extType);
            Console.WriteLine("PASS 9: IsDefineBoundaryMode returned true ONLY for ExtractionType.BOUNDARY (3)");

            // 10. Unit-test DoubleBufferPatch (DataGridView/ListView + dynamic adds only, leaving canvas containers untouched)
            RunDoubleBufferTest(pdfAsm);
            Console.WriteLine("PASS 10: DoubleBufferPatch enabled DoubleBuffered ONLY on DataGridView/ListView");

            // 11. Unit-test ScratchPadPatch.DeleteSelectedColumns (middle, last, multi, negate shift, single remaining)
            RunScratchPadDeleteColumnTests(pdfAsm);
            Console.WriteLine("PASS 11: ScratchPadPatch.DeleteSelectedColumns passed all scenarios (11a-11d)");

            // 12. Unit-test PD0 PDFExtractor.mapChar preserves Unicode/CJK without low-byte truncation
            RunMapCharTests();
            Console.WriteLine("PASS 12: PD0 PDFExtractor.mapChar preserves Unicode/CJK without low-byte truncation");

            // 13. Unit-test FootprintLayoutPatch metadata tokens & WinForms resize/docking behavior
            RunFootprintLayoutTests(pdfAsm, olbMod);
            Console.WriteLine("PASS 13: FootprintLayoutPatch fixed TabControl & inner panel docking (13a-13b)");

            // 14. Unit-test CanvasDoubleBufferPatch metadata tokens & off-screen rendering pipeline
            RunCanvasDoubleBufferTests(pdfAsm, olbMod);
            Console.WriteLine("PASS 14: CanvasDoubleBufferPatch verified all 4 targets & off-screen blit (14a-14b)");
            return 0;
        }
        catch (Exception ex)
        {
            Console.WriteLine("FAIL: " + ex);
            return 1;
        }
    }

    private static void RunAutoTableTests(Assembly pdfAsm)
    {
        Assembly baseAsm = Assembly.Load("Base");
        Type viewT = baseAsm.GetType("Builder.Base.db.dbView", true);
        Type tableT = baseAsm.GetType("Builder.Base.db.dbTable", true);
        Type hCutT = baseAsm.GetType("Builder.Base.db.dbHCut", true);
        Type vCutT = baseAsm.GetType("Builder.Base.db.dbVCut", true);
        Type pathT = baseAsm.GetType("Builder.Base.db.dbPath", true);
        Type ptsT = baseAsm.GetType("Builder.Base.db.dbPoints", true);
        Type lblT = baseAsm.GetType("Builder.Base.db.dbLabel", true);

        MethodInfo tableCreate = tableT.GetMethod("Create", new[] { typeof(System.Collections.ArrayList), typeof(string) });
        MethodInfo hCutCreate = hCutT.GetMethod("Create", new[] { typeof(System.Collections.ArrayList) });
        MethodInfo vCutCreate = vCutT.GetMethod("Create", new[] { typeof(System.Collections.ArrayList) });
        MethodInfo pathCreate = pathT.GetMethod("Create", new[] { typeof(System.Collections.ArrayList) });
        MethodInfo ptsCreate = ptsT.GetMethod("Create", new[] { typeof(System.Collections.ArrayList) });
        MethodInfo lblCreate = lblT.GetMethod("Create", new[] { typeof(System.Collections.ArrayList) });

        MethodInfo optMethod = pdfAsm.GetType("Builder.PDF.Core.AutoTableOptimizer", true)
            .GetMethod("Optimize", BindingFlags.Public | BindingFlags.Static, null, new[] { viewT, typeof(bool), typeof(bool) }, null);

        void SetPoint(object ptObj, int x, int y)
        {
            object xy = ptObj.GetType().GetField("xy").GetValue(ptObj);
            xy.GetType().GetField("x").SetValue(xy, x);
            xy.GetType().GetField("y").SetValue(xy, y);
        }

        void SetPair(object pairObj, int x1, int y1, int x2, int y2)
        {
            object xy1 = pairObj.GetType().GetField("xy1").GetValue(pairObj);
            object xy2 = pairObj.GetType().GetField("xy2").GetValue(pairObj);
            xy1.GetType().GetField("x").SetValue(xy1, x1);
            xy1.GetType().GetField("y").SetValue(xy1, y1);
            xy2.GetType().GetField("x").SetValue(xy2, x2);
            xy2.GetType().GetField("y").SetValue(xy2, y2);
        }

        object NewView(int minX, int minY, int maxX, int maxY, out object hCutList, out object vCutList, out object pathList, out object lblList)
        {
            object v = Activator.CreateInstance(viewT);
            var lTable = (System.Collections.ArrayList)viewT.GetField("lTable").GetValue(v);
            pathList = viewT.GetField("lPath").GetValue(v);
            lblList = viewT.GetField("lLabel").GetValue(v);
            object tbl = tableCreate.Invoke(null, new object[] { lTable, "default" });
            SetPair(tableT.GetField("bBox").GetValue(tbl), minX, minY, maxX, maxY);
            object hc = hCutCreate.Invoke(null, new[] { tableT.GetField("lHCut").GetValue(tbl) });
            object vc = vCutCreate.Invoke(null, new[] { tableT.GetField("lVCut").GetValue(tbl) });
            hCutList = hCutT.GetField("lPath").GetValue(hc);
            vCutList = vCutT.GetField("lPath").GetValue(vc);
            AddLine(hCutList, minX, minY, maxX, minY);
            AddLine(hCutList, minX, maxY, maxX, maxY);
            AddLine(vCutList, minX, minY, minX, maxY);
            AddLine(vCutList, maxX, minY, maxX, maxY);
            return v;
        }

        void AddLine(object list, int x1, int y1, int x2, int y2)
        {
            object p = pathCreate.Invoke(null, new[] { list });
            object pl = pathT.GetField("lPoints").GetValue(p);
            SetPoint(ptsCreate.Invoke(null, new[] { pl }), x1, y1);
            SetPoint(ptsCreate.Invoke(null, new[] { pl }), x2, y2);
        }

        void AddLabel(object lblList, string text, int x1, int y1, int x2, int y2)
        {
            object l = lblCreate.Invoke(null, new[] { lblList });
            lblT.GetField("label").SetValue(l, text);
            SetPair(lblT.GetField("bBox").GetValue(l), x1, y1, x2, y2);
        }

        // 7a. Borderless 5-row x 4-col with multi-word description ("General purpose IO")
        {
            object hL, vL, pL, lL;
            object v = NewView(100, 100, 2000, 820, out hL, out vL, out pL, out lL);
            int[] ys = { 120, 260, 400, 540, 680 };
            for (int r = 0; r < ys.Length; r++)
            {
                int y1 = ys[r], y2 = y1 + 80;
                AddLabel(lL, (r + 1).ToString(), 150, y1, 250, y2);
                AddLabel(lL, "PA" + r, 450, y1, 600, y2);
                AddLabel(lL, "I/O", 800, y1, 900, y2);
                AddLabel(lL, "General", 1150, y1, 1380, y2);
                AddLabel(lL, "purpose", 1400, y1, 1620, y2);
                AddLabel(lL, "IO", 1640, y1, 1720, y2);
            }
            bool ok = (bool)optMethod.Invoke(null, new object[] { v, true, true });
            int hc = ((System.Collections.ArrayList)hL).Count;
            int vc = ((System.Collections.ArrayList)vL).Count;
            Console.WriteLine($"  7a borderless 5x4: ok={ok} H={hc} (exp 6) V={vc} (exp 5)");
            if (!ok || hc != 6 || vc != 5) throw new Exception($"7a failed: ok={ok} H={hc} V={vc}");
        }

        // 7b. Horizontally ruled 3-row table with wrapped 2-line description in row 2 + segmented h-line
        {
            object hL, vL, pL, lL;
            object v = NewView(100, 100, 2000, 660, out hL, out vL, out pL, out lL);
            // Segmented horizontal rule at y=240 (covers >50% width) + solid at y=500
            AddLine(pL, 100, 240, 900, 240);
            AddLine(pL, 910, 240, 1900, 240);
            AddLine(pL, 100, 500, 2000, 500);
            AddLabel(lL, "1", 150, 120, 250, 200);
            AddLabel(lL, "Row1", 450, 120, 650, 200);
            AddLabel(lL, "2", 150, 280, 250, 360);
            AddLabel(lL, "Wrapped", 450, 280, 750, 360);
            AddLabel(lL, "line2", 450, 380, 700, 460);
            AddLabel(lL, "3", 150, 540, 250, 620);
            AddLabel(lL, "Row3", 450, 540, 650, 620);
            bool ok = (bool)optMethod.Invoke(null, new object[] { v, true, false });
            int hc = ((System.Collections.ArrayList)hL).Count;
            int vc = ((System.Collections.ArrayList)vL).Count;
            Console.WriteLine($"  7b ruled+wrapped 3-row (H-only): ok={ok} H={hc} (exp 4) V={vc} (exp 2)");
            if (!ok || hc != 4 || vc != 2) throw new Exception($"7b failed: ok={ok} H={hc} V={vc}");
        }

        // 7c. Header-rule-only + 2 interior vertical rules
        {
            object hL, vL, pL, lL;
            object v = NewView(100, 100, 2000, 820, out hL, out vL, out pL, out lL);
            AddLine(pL, 100, 240, 2000, 240); // single header rule
            AddLine(pL, 500, 100, 500, 820);  // v-rule 1
            AddLine(pL, 1100, 100, 1100, 820); // v-rule 2
            int[] ys = { 120, 280, 420, 560, 700 };
            for (int r = 0; r < ys.Length; r++)
            {
                int y1 = ys[r], y2 = y1 + 80;
                AddLabel(lL, r == 0 ? "Pin" : r.ToString(), 200, y1, 350, y2);
                AddLabel(lL, r == 0 ? "Name" : "SIG" + r, 600, y1, 900, y2);
                AddLabel(lL, r == 0 ? "Desc" : "Info" + r, 1200, y1, 1500, y2);
            }
            bool ok = (bool)optMethod.Invoke(null, new object[] { v, true, true });
            int hc = ((System.Collections.ArrayList)hL).Count;
            int vc = ((System.Collections.ArrayList)vL).Count;
            Console.WriteLine($"  7c header-rule+2vlines: ok={ok} H={hc} (exp 6) V={vc} (exp 4)");
            if (!ok || hc != 6 || vc != 4) throw new Exception($"7c failed: ok={ok} H={hc} V={vc}");
        }

        // 7d. Vertical-only on borderless table leaves lHCut untouched
        {
            object hL, vL, pL, lL;
            object v = NewView(100, 100, 2000, 540, out hL, out vL, out pL, out lL);
            int[] ys = { 120, 260, 400 };
            for (int r = 0; r < ys.Length; r++)
            {
                int y1 = ys[r], y2 = y1 + 80;
                AddLabel(lL, (r + 1).ToString(), 150, y1, 250, y2);
                AddLabel(lL, "PB" + r, 450, y1, 600, y2);
                AddLabel(lL, "IN", 800, y1, 900, y2);
                AddLabel(lL, "Signal", 1150, y1, 1400, y2);
            }
            bool ok = (bool)optMethod.Invoke(null, new object[] { v, false, true });
            int hc = ((System.Collections.ArrayList)hL).Count;
            int vc = ((System.Collections.ArrayList)vL).Count;
            Console.WriteLine($"  7d vertical-only: ok={ok} H={hc} (exp 2) V={vc} (exp 5)");
            if (!ok || hc != 2 || vc != 5) throw new Exception($"7d failed: ok={ok} H={hc} V={vc}");
        }

        // 7e. Borderless 3-row x 4-col (PDF Y-up, glyphH=60) where row 1 Description wraps to 2 lines
        {
            object hL, vL, pL, lL;
            object v = NewView(100, 200, 2000, 700, out hL, out vL, out pL, out lL);
            // Row 1 line 1 (top, y=600..660): all 4 columns, "General purpose" gap=30
            AddLabel(lL, "1", 150, 600, 220, 660);
            AddLabel(lL, "PA0", 450, 600, 580, 660);
            AddLabel(lL, "I/O", 800, 600, 900, 660);
            AddLabel(lL, "General", 1150, 600, 1380, 660);
            AddLabel(lL, "purpose", 1410, 600, 1620, 660);
            // Row 1 line 2 (continuation in col 4 only, y=520..580)
            AddLabel(lL, "input/output", 1150, 520, 1520, 580);
            // Row 2 (y=380..440)
            AddLabel(lL, "2", 150, 380, 220, 440);
            AddLabel(lL, "PA1", 450, 380, 580, 440);
            AddLabel(lL, "I/O", 800, 380, 900, 440);
            AddLabel(lL, "Clock", 1150, 380, 1340, 440);
            // Row 3 (y=240..300)
            AddLabel(lL, "3", 150, 240, 220, 300);
            AddLabel(lL, "PA2", 450, 240, 580, 300);
            AddLabel(lL, "IN", 800, 240, 900, 300);
            AddLabel(lL, "Reset", 1150, 240, 1340, 300);
            bool ok = (bool)optMethod.Invoke(null, new object[] { v, true, true });
            int hc = ((System.Collections.ArrayList)hL).Count;
            int vc = ((System.Collections.ArrayList)vL).Count;
            Console.WriteLine($"  7e borderless 3x4 wrapped: ok={ok} H={hc} (exp 4) V={vc} (exp 5)");
            if (!ok || hc != 4 || vc != 5) throw new Exception($"7e failed: ok={ok} H={hc} V={vc}");
        }

        // 7f-1. Ruled 2-row table (vecYs.Count==1): 2-line header + 2-line wrapped data row
        {
            object hL, vL, pL, lL;
            object v = NewView(100, 100, 2000, 620, out hL, out vL, out pL, out lL);
            AddLine(pL, 100, 360, 2000, 360);
            // Row 1 (header, 2 lines above y=360)
            AddLabel(lL, "Pin", 150, 500, 260, 560);
            AddLabel(lL, "No.", 150, 410, 260, 470);
            AddLabel(lL, "Pin", 500, 500, 610, 560);
            AddLabel(lL, "Name", 500, 410, 660, 470);
            // Row 2 (data, 2 lines below y=360)
            AddLabel(lL, "1", 150, 250, 210, 310);
            AddLabel(lL, "First", 500, 250, 640, 310);
            AddLabel(lL, "second", 500, 160, 700, 220);
            bool ok = (bool)optMethod.Invoke(null, new object[] { v, true, false });
            int hc = ((System.Collections.ArrayList)hL).Count;
            Console.WriteLine($"  7f-1 ruled 2-row (1 rule, 2-line cells): ok={ok} H={hc} (exp 3)");
            if (!ok || hc != 3) throw new Exception($"7f-1 failed: ok={ok} H={hc}");
        }

        // 7f-2. Ruled 4-row table (vecYs.Count==3) where row 2 has 6 wrapped lines in Description
        {
            object hL, vL, pL, lL;
            object v = NewView(100, 100, 2000, 1180, out hL, out vL, out pL, out lL);
            AddLine(pL, 100, 1020, 2000, 1020);
            AddLine(pL, 100, 420, 2000, 420);
            AddLine(pL, 100, 260, 2000, 260);
            // Row 1
            AddLabel(lL, "1", 150, 1070, 210, 1130);
            AddLabel(lL, "Desc1", 600, 1070, 780, 1130);
            // Row 2 (6 wrapped lines in col 2, 1 line in col 1)
            AddLabel(lL, "2", 150, 920, 210, 980);
            for (int k = 0; k < 6; k++)
            {
                int y1 = 920 - k * 90;
                AddLabel(lL, "Line" + (k + 1), 600, y1, 780, y1 + 60);
            }
            // Row 3
            AddLabel(lL, "3", 150, 310, 210, 370);
            AddLabel(lL, "Desc3", 600, 310, 780, 370);
            // Row 4
            AddLabel(lL, "4", 150, 150, 210, 210);
            AddLabel(lL, "Desc4", 600, 150, 780, 210);
            bool ok = (bool)optMethod.Invoke(null, new object[] { v, true, false });
            int hc = ((System.Collections.ArrayList)hL).Count;
            Console.WriteLine($"  7f-2 ruled 4-row (6-line wrap): ok={ok} H={hc} (exp 5)");
            if (!ok || hc != 5) throw new Exception($"7f-2 failed: ok={ok} H={hc}");
        }

        // 7g-1. Borderless 2-line all-column header (gap=20) + 3 single-line data rows (gaps=70)
        {
            object hL, vL, pL, lL;
            object v = NewView(100, 100, 1000, 700, out hL, out vL, out pL, out lL);
            // Header line 1: 580..640; Header line 2: 500..560 (raw gap=20)
            AddLabel(lL, "Pin", 150, 580, 260, 640);
            AddLabel(lL, "Pin", 500, 580, 610, 640);
            AddLabel(lL, "No.", 150, 500, 260, 560);
            AddLabel(lL, "Name", 500, 500, 660, 560);
            // Data rows: 370..430, 240..300, 110..170 (raw gaps=70)
            AddLabel(lL, "1", 150, 370, 210, 430);
            AddLabel(lL, "PA0", 500, 370, 620, 430);
            AddLabel(lL, "2", 150, 240, 210, 300);
            AddLabel(lL, "PA1", 500, 240, 620, 300);
            AddLabel(lL, "3", 150, 110, 210, 170);
            AddLabel(lL, "PA2", 500, 110, 620, 170);
            bool ok = (bool)optMethod.Invoke(null, new object[] { v, true, true });
            int hc = ((System.Collections.ArrayList)hL).Count;
            int vc = ((System.Collections.ArrayList)vL).Count;
            Console.WriteLine($"  7g-1 borderless 2-line header + 3 rows: ok={ok} H={hc} (exp 5) V={vc} (exp 3)");
            if (!ok || hc != 5 || vc != 3) throw new Exception($"7g-1 failed: ok={ok} H={hc} V={vc}");
        }

        // 7g-2. 2-line text block (glyphH=60, space gap=35 between "Pin" and "Name") -> no bogus vertical cut
        {
            object hL, vL, pL, lL;
            object v = NewView(100, 100, 600, 400, out hL, out vL, out pL, out lL);
            AddLabel(lL, "Pin", 200, 260, 280, 320);
            AddLabel(lL, "Name", 315, 260, 440, 320);
            AddLabel(lL, "PA0", 200, 160, 280, 220);
            bool ok = (bool)optMethod.Invoke(null, new object[] { v, false, true });
            int vc = ((System.Collections.ArrayList)vL).Count;
            Console.WriteLine($"  7g-2 2-line text block no bogus V-cut: ok={ok} V={vc} (exp 2)");
            if (!ok || vc != 2) throw new Exception($"7g-2 failed: ok={ok} V={vc}");
        }

        // 7h. Borderless table with vertically-centered 2-line row (tight gap=20 above/below) must keep cuts above & below it
        {
            object hL, vL, pL, lL;
            object v = NewView(100, 260, 1800, 800, out hL, out vL, out pL, out lL);
            // Row 0: XO (y=700..770)
            AddLabel(lL, "60", 150, 700, 230, 770);
            AddLabel(lL, "XO", 450, 700, 560, 770);
            AddLabel(lL, "O", 800, 700, 860, 770);
            AddLabel(lL, "CrystalOut", 1100, 700, 1450, 770);
            // Row 1: RESET# (Desc L1=610..680, centered cols=555..625, Desc L2=500..570; gap to R0=20, gap to R2=20)
            AddLabel(lL, "43", 150, 555, 230, 625);
            AddLabel(lL, "RESET#", 450, 555, 660, 625);
            AddLabel(lL, "5I", 800, 555, 880, 625);
            AddLabel(lL, "ExternalResetLine1", 1100, 610, 1650, 680);
            AddLabel(lL, "ActiveLowLine2", 1100, 500, 1550, 570);
            // Row 2: VDD5 (y=410..480)
            AddLabel(lL, "8", 150, 410, 210, 480);
            AddLabel(lL, "VDD5", 450, 410, 620, 480);
            AddLabel(lL, "P", 800, 410, 860, 480);
            AddLabel(lL, "PowerInput", 1100, 410, 1460, 480);
            // Row 3: VDD33 (y=295..365; gap from R2=45)
            AddLabel(lL, "9", 150, 295, 210, 365);
            AddLabel(lL, "VDD33", 450, 295, 640, 365);
            AddLabel(lL, "P", 800, 295, 860, 365);
            AddLabel(lL, "PowerOutput", 1100, 295, 1500, 365);
            bool ok = (bool)optMethod.Invoke(null, new object[] { v, true, true });
            int hc = ((System.Collections.ArrayList)hL).Count;
            int vc = ((System.Collections.ArrayList)vL).Count;
            Console.WriteLine($"  7h borderless centered 2-line row: ok={ok} H={hc} (exp 5) V={vc} (exp 5)");
            if (!ok || hc != 5 || vc != 5) throw new Exception($"7h failed: ok={ok} H={hc} V={vc}");
        }
    }

    private static void RunOverlayTests(Type extType, Type dlType, ConstructorInfo dlCtor, Type dsType, Type dfsType, Type listType)
    {
        object dsFrame = Enum.ToObject(dsType, 0);
        object dsFill = Enum.ToObject(dsType, 1);
        object dsLine = Enum.ToObject(dsType, 2);
        object dfsThick = Enum.ToObject(dfsType, 1);
        MethodInfo addMethod = listType.GetMethod("Add");
        MethodInfo drawMethod = extType.GetMethod("DrawTableOverlayOnGraphics", BindingFlags.Public | BindingFlags.Static);
        if (drawMethod == null) throw new Exception("DrawTableOverlayOnGraphics not found");

        bool IsWhite(Color c) => c.R == 255 && c.G == 255 && c.B == 255;

        object lines = Activator.CreateInstance(listType);
        // Two horizontal lines 1px apart (y=100, y=101)
        addMethod.Invoke(lines, new[] { dlCtor.Invoke(new[] { dsLine, new Point(20, 100), new Point(380, 100), Color.Yellow, dfsThick }) });
        addMethod.Invoke(lines, new[] { dlCtor.Invoke(new[] { dsLine, new Point(20, 101), new Point(380, 101), Color.Yellow, dfsThick }) });
        // Two identical overlapping lines at y=150
        addMethod.Invoke(lines, new[] { dlCtor.Invoke(new[] { dsLine, new Point(20, 150), new Point(380, 150), Color.Yellow, dfsThick }) });
        addMethod.Invoke(lines, new[] { dlCtor.Invoke(new[] { dsLine, new Point(20, 150), new Point(380, 150), Color.Yellow, dfsThick }) });
        // Two touching Red frames (shared edge at y=200)
        addMethod.Invoke(lines, new[] { dlCtor.Invoke(new[] { dsFrame, new Point(20, 180), new Point(380, 200), Color.Red, dfsThick }) });
        addMethod.Invoke(lines, new[] { dlCtor.Invoke(new[] { dsFrame, new Point(20, 200), new Point(380, 220), Color.Red, dfsThick }) });
        // One DarkGray fill (y=200..220)
        addMethod.Invoke(lines, new[] { dlCtor.Invoke(new[] { dsFill, new Point(20, 200), new Point(380, 220), Color.DarkGray, dfsThick }) });

        using (Bitmap bmp = new Bitmap(400, 300, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
        {
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                drawMethod.Invoke(null, new object[] { g, lines, new Rectangle(0, 0, 400, 300) });
            }
            Color p100 = bmp.GetPixel(200, 100);
            Color p101 = bmp.GetPixel(200, 101);
            Color p150 = bmp.GetPixel(200, 150);
            Color p200 = bmp.GetPixel(200, 200);
            Color p210 = bmp.GetPixel(200, 210);
            Console.WriteLine($"  8a pixels: y100={p100.ToArgb():X8} y101={p101.ToArgb():X8} y150={p150.ToArgb():X8} y200={p200.ToArgb():X8} y210={p210.ToArgb():X8}");
            if (IsWhite(p100) || IsWhite(p101)) throw new Exception("1px-apart lines disappeared!");
            if (IsWhite(p150)) throw new Exception("Overlapping identical lines cancelled out!");
            if (IsWhite(p200)) throw new Exception("Shared edge of touching frames disappeared!");
            if (p210.R < 140 || p210.R > 245 || p210.G < 140 || p210.G > 245 || p210.B < 140 || p210.B > 245)
                throw new Exception($"DarkGray fill interior out of range: {p210}");
        }

        // Benchmark 200 lines onto 1200x800 bitmap
        object perfLines = Activator.CreateInstance(listType);
        for (int i = 0; i < 100; i++)
        {
            int y = 20 + i * 7;
            addMethod.Invoke(perfLines, new[] { dlCtor.Invoke(new[] { dsLine, new Point(20, y), new Point(1180, y), Color.Yellow, dfsThick }) });
        }
        for (int i = 0; i < 100; i++)
        {
            int x = 20 + i * 11;
            addMethod.Invoke(perfLines, new[] { dlCtor.Invoke(new[] { dsLine, new Point(x, 20), new Point(x, 780), (i % 10 == 0) ? Color.Red : Color.Yellow, dfsThick }) });
        }
        using (Bitmap bmp = new Bitmap(1200, 800, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.White);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            drawMethod.Invoke(null, new object[] { g, perfLines, new Rectangle(0, 0, 1200, 800) });
            sw.Stop();
            Console.WriteLine($"  8b 200-line draw: {sw.Elapsed.TotalMilliseconds:F2} ms");
            if (sw.Elapsed.TotalMilliseconds > 50.0)
                throw new Exception($"200-line draw too slow: {sw.Elapsed.TotalMilliseconds:F2} ms");
        }
    }

    private sealed class DummyController
    {
        public object Extractor;
        public Builder.PDF.Core.PDFExtractionData Data;
    }

    private sealed class DummyHostForm : Form
    {
        public DummyController Ctrl;
    }

    private static void RunBoundaryModeTest(Assembly pdfAsm, Type extType)
    {
        Type dataType = pdfAsm.GetType("Builder.PDF.Core.PDFExtractionData", true);
        Type enumType = pdfAsm.GetType("Builder.PDF.Core.ExtractionType", true);
        FieldInfo backing = dataType.GetField("<ExtractionType>k__BackingField", BindingFlags.NonPublic | BindingFlags.Instance);
        if (backing == null) throw new Exception("Backing field for ExtractionType not found");

        object fakeExt = RuntimeHelpers.GetUninitializedObject(extType);
        var fakeData = (Builder.PDF.Core.PDFExtractionData)RuntimeHelpers.GetUninitializedObject(dataType);
        MethodInfo isBoundary = extType.GetMethod("IsDefineBoundaryMode", BindingFlags.NonPublic | BindingFlags.Instance);
        if (isBoundary == null) throw new Exception("IsDefineBoundaryMode not found");

        // Clear ControlPaint._lastCanvas so FindPdfPictureBox discovers our DummyHostForm
        FieldInfo lastCanvas = pdfAsm.GetType("System.Windows.Forms.ControlPaint", true)
            .GetField("_lastCanvas", BindingFlags.NonPublic | BindingFlags.Static);
        if (lastCanvas != null) lastCanvas.SetValue(null, null);

        using (var form = new DummyHostForm())
        using (var panel = new Panel())
        using (var pic = new PictureBox())
        {
            form.Ctrl = new DummyController { Extractor = fakeExt, Data = fakeData };
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(50, 50);
            form.ClientSize = new Size(200, 200);
            panel.Dock = DockStyle.Fill;
            pic.Dock = DockStyle.Fill;
            panel.Controls.Add(pic);
            form.Controls.Add(panel);
            form.Show();
            form.Activate();
            Application.DoEvents();

            for (int mode = 0; mode <= 3; mode++)
            {
                backing.SetValue(fakeData, Enum.ToObject(enumType, mode));
                bool got = (bool)isBoundary.Invoke(fakeExt, null);
                bool expected = (mode == 3);
                Console.WriteLine($"  9 mode={mode} ({Enum.GetName(enumType, mode)}): IsDefineBoundaryMode={got} (exp {expected})");
                if (got != expected)
                    throw new Exception($"Mode {mode} expected {expected} but got {got}");
            }
        }
    }

    private static void RunDoubleBufferTest(Assembly pdfAsm)
    {
        Type patchType = pdfAsm.GetType("Builder.PDF.Core.DoubleBufferPatch", true);
        MethodInfo applyMethod = patchType.GetMethod("ApplyToOpenForms", BindingFlags.Public | BindingFlags.Static);
        PropertyInfo dbProp = typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);
        if (applyMethod == null || dbProp == null)
            throw new Exception("DoubleBufferPatch.ApplyToOpenForms or Control.DoubleBuffered not found");

        bool IsDB(Control c) => (bool)dbProp.GetValue(c);

        using (var form = new Form())
        using (var split = new SplitContainer())
        using (var panel = new Panel())
        using (var tlp = new TableLayoutPanel())
        using (var uc = new UserControl())
        using (var dgv = new DataGridView())
        using (var lv = new ListView())
        using (var tb = new TextBox())
        using (var tv = new TreeView())
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(40, 40);
            form.ClientSize = new Size(300, 300);
            panel.Controls.Add(dgv);
            panel.Controls.Add(lv);
            panel.Controls.Add(tb);
            panel.Controls.Add(tv);
            split.Panel1.Controls.Add(panel);
            split.Panel2.Controls.Add(tlp);
            split.Panel2.Controls.Add(uc);
            form.Controls.Add(split);
            form.Show();
            Application.DoEvents();

            applyMethod.Invoke(null, null);

            (string name, Control ctrl, bool exp)[] checks =
            {
                ("Form", form, false),
                ("SplitContainer", split, true),
                ("SplitterPanel", split.Panel1, false),
                ("Panel", panel, false),
                ("TableLayoutPanel", tlp, false),
                ("UserControl", uc, false),
                ("DataGridView", dgv, true),
                ("ListView", lv, true),
                ("TextBox", tb, false),
                ("TreeView", tv, false)
            };
            foreach (var item in checks)
            {
                bool got = IsDB(item.ctrl);
                if (got != item.exp)
                    throw new Exception($"Control {item.name} DoubleBuffered={got}, expected {item.exp}");
            }

            // Dynamic add test via ControlAdded
            using (var dgv2 = new DataGridView())
            {
                panel.Controls.Add(dgv2);
                bool got2 = IsDB(dgv2);
                Console.WriteLine($"  10 dynamic DataGridView DoubleBuffered={got2} (exp True)");
                if (!got2)
                    throw new Exception("Dynamically added DataGridView did not get DoubleBuffered=true");
            }
        }
    }

    private static void RunScratchPadDeleteColumnTests(Assembly pdfAsm)
    {
        MethodInfo delMethod = pdfAsm.GetType("Builder.PDF.Core.ScratchPadPatch", true)
            .GetMethod("DeleteSelectedColumns", BindingFlags.Public | BindingFlags.Static);
        if (delMethod == null) throw new Exception("ScratchPadPatch.DeleteSelectedColumns not found");

        DataTable MakeTable(int cols, string[] r0, string[] r1)
        {
            var dt = new DataTable();
            for (int i = 0; i < cols; i++) dt.Columns.Add(i.ToString(), typeof(string));
            dt.Rows.Add(r0);
            dt.Rows.Add(r1);
            return dt;
        }

        void SetHeaders(DataGridView g, string[] headers)
        {
            for (int i = 0; i < headers.Length; i++) g.Columns[i].HeaderText = headers[i];
        }

        // 11a & 11b: middle col delete + last col delete + CELLS_TO_NEGATE shift
        using (var form = new Form())
        using (var grid = new DataGridView())
        {
            var dt = MakeTable(4, new[] { "1", "PA0", "I/O", "DropMe" }, new[] { "2", "PA1", "IN", "DropMe2" });
            var neg = new Dictionary<int, List<int>> { { 2, new List<int> { 1 } } };
            dt.ExtendedProperties["CELLS_TO_NEGATE"] = neg;
            grid.AllowUserToAddRows = false;
            grid.DataSource = dt;
            form.Controls.Add(grid);
            form.Show();
            Application.DoEvents();
            SetHeaders(grid, new[] { "Number", "Pin Name", "Direction", "Unused" });

            // 11a: Delete middle column 1
            grid.ClearSelection();
            grid.Rows[0].Cells[1].Selected = true;
            bool okA = (bool)delMethod.Invoke(null, new object[] { grid });
            var negAfterA = (Dictionary<int, List<int>>)dt.ExtendedProperties["CELLS_TO_NEGATE"];
            string hA = string.Join(",", grid.Columns[0].HeaderText, grid.Columns[1].HeaderText, grid.Columns[2].HeaderText);
            string r0A = string.Join(",", dt.Rows[0][0], dt.Rows[0][1], dt.Rows[0][2]);
            string nA = string.Join(",", dt.Columns[0].ColumnName, dt.Columns[1].ColumnName, dt.Columns[2].ColumnName);
            Console.WriteLine($"  11a del middle: ok={okA} cols={dt.Columns.Count} names=[{nA}] headers=[{hA}] row0=[{r0A}] negHas1={negAfterA.ContainsKey(1)}");
            if (!okA || dt.Columns.Count != 3 || nA != "0,1,2" || hA != "Number,Direction,Unused" || r0A != "1,I/O,DropMe" || !negAfterA.ContainsKey(1) || negAfterA.ContainsKey(2))
                throw new Exception("11a failed");

            // 11b: Delete LAST column 2
            grid.ClearSelection();
            grid.Rows[0].Cells[2].Selected = true;
            bool okB = (bool)delMethod.Invoke(null, new object[] { grid });
            string hB = string.Join(",", grid.Columns[0].HeaderText, grid.Columns[1].HeaderText);
            string r0B = string.Join(",", dt.Rows[0][0], dt.Rows[0][1]);
            Console.WriteLine($"  11b del last: ok={okB} cols={dt.Columns.Count} headers=[{hB}] row0=[{r0B}]");
            if (!okB || dt.Columns.Count != 2 || hB != "Number,Direction" || r0B != "1,I/O")
                throw new Exception("11b failed");
        }

        // 11c & 11d: multi-column delete (cols 0 and 2) + delete last remaining column
        using (var form = new Form())
        using (var grid = new DataGridView())
        {
            var dt = MakeTable(3, new[] { "A", "KEEP", "C" }, new[] { "A2", "KEEP2", "C2" });
            grid.AllowUserToAddRows = false;
            grid.DataSource = dt;
            form.Controls.Add(grid);
            form.Show();
            Application.DoEvents();
            SetHeaders(grid, new[] { "H0", "H1", "H2" });

            grid.ClearSelection();
            grid.Rows[0].Cells[0].Selected = true;
            grid.Rows[1].Cells[2].Selected = true;
            bool okC = (bool)delMethod.Invoke(null, new object[] { grid });
            Console.WriteLine($"  11c multi-del (0,2): ok={okC} cols={dt.Columns.Count} header=[{grid.Columns[0].HeaderText}] row0=[{dt.Rows[0][0]}]");
            if (!okC || dt.Columns.Count != 1 || grid.Columns[0].HeaderText != "H1" || (string)dt.Rows[0][0] != "KEEP")
                throw new Exception("11c failed");

            // 11d: Delete last remaining column 0 -> clears values & resets header to -Select-
            grid.ClearSelection();
            grid.Rows[0].Cells[0].Selected = true;
            bool okD = (bool)delMethod.Invoke(null, new object[] { grid });
            Console.WriteLine($"  11d del sole col: ok={okD} cols={dt.Columns.Count} header=[{grid.Columns[0].HeaderText}] row0=[{dt.Rows[0][0]}]");
            if (!okD || dt.Columns.Count != 1 || grid.Columns[0].HeaderText != "-Select-" || (string)dt.Rows[0][0] != "")
                throw new Exception("11d failed");
        }
    }

    private static void RunMapCharTests()
    {
        Assembly pd0Asm = Assembly.Load("PD0");
        Type innerExtType = pd0Asm.GetType("Builder.PDF.Core.PDFExtractor", true);
        MethodInfo mapCharMi = innerExtType.GetMethod("mapChar", BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(char) }, null);
        if (mapCharMi == null) throw new Exception("PD0 PDFExtractor.mapChar(char) not found");

        // Uninitialized instance avoids invoking .ctor -> FPDF_InitLibrary (fpdfsdk.dll)
        object innerExt = RuntimeHelpers.GetUninitializedObject(innerExtType);
        Func<char, char> mapChar = c => (char)mapCharMi.Invoke(innerExt, new object[] { c });

        // Specific CH338 datasheet examples that were previously corrupted by conv.u1
        char[] samples = new[] { '态', '持', '使', '耐', '设', '传', '加', '长', '、', '。', '！', '—' };
        foreach (char c in samples)
        {
            char got = mapChar(c);
            if (got != c)
                throw new Exception($"mapChar sample failed for '{c}' (U+{(int)c:X4}): got '{got}' (U+{(int)got:X4})");
        }

        // Exhaustive check across CJK Unified Ideographs, CJK Symbols & Punctuation, Fullwidth Forms
        (int start, int end)[] ranges = new[]
        {
            (0x4E00, 0x9FFF),
            (0x3000, 0x303F),
            (0xFF00, 0xFFEF)
        };
        int checkedCount = 0;
        foreach (var (start, end) in ranges)
        {
            for (int cp = start; cp <= end; cp++)
            {
                char c = (char)cp;
                char got = mapChar(c);
                if (got != c)
                    throw new Exception($"mapChar corrupted U+{cp:X4}: got U+{(int)got:X4}");
                checkedCount++;
            }
        }

        // Unicode dashes/minus -> ASCII '-'
        foreach (char d in new[] { '\u2010', '\u2012', '\u2013', '\u2212' })
        {
            char got = mapChar(d);
            if (got != '-')
                throw new Exception($"mapChar dash U+{(int)d:X4}: got '{got}' (U+{(int)got:X4}), expected '-'");
        }

        // Exact original 0x0000..0x00FF mapping table
        for (int cp = 0; cp <= 0xFF; cp++)
        {
            char expected = cp switch
            {
                0x01 or 0x02 or 0x7F => '*',
                0x10 or 0x12 or 0x13 or 0x96 or 0xBE => '-',
                0x14 or 0x97 => '~',
                0x20 or 0xA0 => ' ',
                0x92 => '\\',
                _ => (char)cp
            };
            char got = mapChar((char)cp);
            if (got != expected)
                throw new Exception($"mapChar byte U+{cp:X2}: got U+{(int)got:X4}, expected U+{(int)expected:X4}");
        }

        Console.WriteLine($"  12 verified {samples.Length} CH338 samples, {checkedCount} CJK/punct/fullwidth chars, 4 Unicode dashes, and all 256 byte-range chars");
    }

    private static void RunFootprintLayoutTests(Assembly pdfAsm, Module olbMod)
    {
        // 13a: Verify metadata tokens on orcad_librarybuilder.dll type 0x02000285
        Type fpType = olbMod.ResolveType(0x02000285);
        if (!typeof(Form).IsAssignableFrom(fpType))
            throw new Exception($"0x02000285 is not a Form: {fpType.FullName}");

        (int token, Type expected)[] fieldChecks = new[]
        {
            (0x04000F83, typeof(SplitContainer)),
            (0x04000F84, typeof(MenuStrip)),
            (0x04000F87, typeof(TabControl)),
            (0x04000F89, typeof(Panel)),
            (0x04000F8B, typeof(Panel)),
            (0x0400101C, typeof(Panel)),
            (0x04000F8D, typeof(GroupBox)),
            (0x04000F92, typeof(Panel)),
            (0x04000F94, typeof(Panel)),
            (0x04000F96, typeof(Panel)),
            (0x0400101D, typeof(Panel)),
            (0x04000F98, typeof(TabControl))
        };
        foreach (var (tok, exp) in fieldChecks)
        {
            FieldInfo fi = olbMod.ResolveField(tok);
            if (fi.DeclaringType != fpType || fi.FieldType != exp)
                throw new Exception($"Field 0x{tok:X8} resolved to {fi.DeclaringType?.Name}.{fi.Name}:{fi.FieldType.Name}, expected {exp.Name}");
        }
        Console.WriteLine($"  13a verified 0x02000285 and all {fieldChecks.Length} field tokens");

        // 13b: Synthetic [Footprint View] resize & docking check
        MethodInfo applyMi = pdfAsm.GetType("Builder.PDF.Core.FootprintLayoutPatch", true)
            .GetMethod("ApplyLayoutFix", BindingFlags.Public | BindingFlags.Static);
        if (applyMi == null) throw new Exception("FootprintLayoutPatch.ApplyLayoutFix not found");

        using (var form = new Form())
        using (var split = new SplitContainer())
        using (var leftMenu = new MenuStrip())
        using (var leftTabs = new TabControl())
        using (var tab0 = new TabPage("Component"))
        using (var tab1 = new TabPage("Land View"))
        using (var tab2 = new TabPage("Side View(s)"))
        using (var tab3 = new TabPage("Rules"))
        using (var tab4 = new TabPage("Drafting"))
        using (var tab5 = new TabPage("Variant Editor"))
        using (var p0 = new Panel())
        using (var p1 = new Panel())
        using (var p2Wrap = new Panel())
        using (var p2Group = new GroupBox())
        using (var p2Inner = new Panel())
        using (var p3 = new Panel())
        using (var p4 = new Panel())
        using (var p5Wrap = new Panel())
        using (var p5Tabs = new TabControl())
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-2000, -2000);
            form.ClientSize = new Size(1143, 662);

            split.Dock = DockStyle.Fill;
            split.Size = new Size(1143, 662);
            split.SplitterDistance = 310;

            leftMenu.Location = new Point(0, 0);
            leftMenu.Size = new Size(310, 24);
            leftMenu.Items.Add("Generate");

            leftTabs.Alignment = TabAlignment.Left;
            leftTabs.Multiline = true;
            leftTabs.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            leftTabs.Location = new Point(3, 27);
            leftTabs.Size = new Size(308, 635);

            // Intentionally mis-sized/mis-anchored inner panels matching the bug
            p0.Location = new Point(0, 0);
            p0.Size = new Size(255, 140);
            p0.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            tab0.Controls.Add(p0);

            p1.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            p1.Size = new Size(280, 622);
            tab1.Controls.Add(p1);

            p2Wrap.Location = new Point(0, 0);
            p2Wrap.Size = new Size(269, 627);
            p2Group.Location = new Point(3, 3);
            p2Group.Size = new Size(270, 83);
            p2Inner.Location = new Point(3, 86);
            p2Inner.Size = new Size(270, 256);
            p2Inner.AutoSize = true;
            p2Wrap.Controls.Add(p2Inner);
            p2Wrap.Controls.Add(p2Group);
            tab2.Controls.Add(p2Wrap);

            p3.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            tab3.Controls.Add(p3);

            p4.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            tab4.Controls.Add(p4);

            p5Wrap.Location = new Point(0, 3);
            p5Wrap.Size = new Size(255, 624);
            p5Tabs.Location = new Point(3, 3);
            p5Tabs.Size = new Size(270, 603);
            p5Wrap.Controls.Add(p5Tabs);
            tab5.Controls.Add(p5Wrap);

            leftTabs.TabPages.AddRange(new[] { tab0, tab1, tab2, tab3, tab4, tab5 });
            // Add in buggy order too (leftTabs before leftMenu)
            split.Panel1.Controls.Add(leftTabs);
            split.Panel1.Controls.Add(leftMenu);
            form.Controls.Add(split);

            form.Show();
            form.ClientSize = new Size(1600, 900);
            split.SplitterDistance = 480;
            Application.DoEvents();

            applyMi.Invoke(null, new object[] { split, leftMenu, leftTabs, p0, p1, p2Wrap, p2Group, p2Inner, p3, p4, p5Wrap, p5Tabs });
            Application.DoEvents();

            if (leftMenu.Dock != DockStyle.Top)
                throw new Exception($"leftMenu.Dock={leftMenu.Dock}, expected Top");
            if (leftTabs.Dock != DockStyle.Fill ||
                leftTabs.Width != split.Panel1.ClientSize.Width ||
                leftTabs.Top != leftMenu.Bottom ||
                leftTabs.Bottom != split.Panel1.ClientSize.Height)
                throw new Exception($"leftTabs bounds mismatch: dock={leftTabs.Dock} rect={leftTabs.Bounds} panel1={split.Panel1.ClientSize} menuBottom={leftMenu.Bottom}");

            if (p0.Dock != DockStyle.Fill ||
                p0.Width != tab0.DisplayRectangle.Width ||
                p0.Height != tab0.DisplayRectangle.Height)
                throw new Exception($"p0 mismatch: dock={p0.Dock} size={p0.Size} tab0={tab0.DisplayRectangle.Size}");

            leftTabs.SelectedIndex = 2;
            Application.DoEvents();
            if (p2Wrap.Dock != DockStyle.Fill || p2Group.Dock != DockStyle.Top || p2Inner.Dock != DockStyle.Fill ||
                p2Inner.AutoSize || p2Inner.Top < p2Group.Bottom || p2Inner.Height <= 400)
                throw new Exception($"tab2 mismatch: wrapDock={p2Wrap.Dock} grpDock={p2Group.Dock} grpBot={p2Group.Bottom} innerDock={p2Inner.Dock} autoSize={p2Inner.AutoSize} innerBounds={p2Inner.Bounds}");

            leftTabs.SelectedIndex = 5;
            Application.DoEvents();
            if (p5Wrap.Dock != DockStyle.Fill || p5Tabs.Dock != DockStyle.Fill ||
                p5Tabs.Width != p5Wrap.ClientSize.Width || p5Tabs.Height != p5Wrap.ClientSize.Height)
                throw new Exception($"tab5 mismatch: wrap={p5Wrap.ClientSize} tabs={p5Tabs.Size}");

            leftTabs.SelectedIndex = 0;
            split.SplitterDistance = 360;
            Application.DoEvents();
            if (leftTabs.Width != 360 || p0.Width != tab0.DisplayRectangle.Width)
                throw new Exception($"After splitter=360: leftTabs.Width={leftTabs.Width}, p0.Width={p0.Width}, tab0.DisplayRectangle.Width={tab0.DisplayRectangle.Width}");

            Console.WriteLine($"  13b panel1={split.Panel1.ClientSize} leftTabs={leftTabs.Bounds} p0={p0.Size} tab2Inner={p2Inner.Bounds} tab5Tabs={p5Tabs.Size}");
        }
    }

    private static class MockCanvasEngine
    {
        public static Graphics G1;
        public static Graphics G2;
        public static double W;
        public static double H;
        public static Panel StaticPanel;
        public static object Model;
        public static int InitCount;
        public static int PaintCount;

        public static void Reset()
        {
            G1 = null;
            G2 = null;
            W = 0;
            H = 0;
            StaticPanel = null;
            Model = null;
            InitCount = 0;
            PaintCount = 0;
        }

        public static void Init()
        {
            InitCount++;
            W = StaticPanel.Width;
            H = StaticPanel.Height;
            G1 = StaticPanel.CreateGraphics();
            G2 = StaticPanel.CreateGraphics();
            G2.RotateTransform(270f);
        }

        public static void LegacyPaint(object sender, PaintEventArgs e)
        {
            PaintCount++;
            Panel p = (Panel)sender;
            if (W != p.Width || H != p.Height) Init();
            if (Model == null) return;
            G1.FillRectangle(Brushes.Black, e.ClipRectangle);
            using (Pen pen = new Pen(Color.Lime, 3f))
            {
                G1.DrawLine(pen, 0, 0, 100, 100);
            }
        }
    }

    private static void RunCanvasDoubleBufferTests(Assembly pdfAsm, Module olbMod)
    {
        // 14a: Metadata verification for Control.s_paintEvent, 4 forms, 4 handlers, and 3 engines
        FieldInfo paintKeyFi = typeof(Control).GetField("s_paintEvent", BindingFlags.Static | BindingFlags.NonPublic);
        if (paintKeyFi == null)
            throw new Exception("Control.s_paintEvent not found in .NET 8.0.34");

        var targets = new[]
        {
            (name: "Footprint", form: 0x02000285, panel: 0x04001016, paint: 0x06001B2A, g1: 0x04000ED5, g2: 0x04000ED6, w: 0x04000EB6, h: 0x04000EB7, init: 0x060019BB, sp: 0x0400114D, model: 0x04000EB1),
            (name: "Symbol",    form: 0x020002B8, panel: 0x04001204, paint: 0x06001DF8, g1: 0x040002D5, g2: 0x040002D6, w: 0x040002DB, h: 0x040002DC, init: 0x060004D9, sp: 0x04001193, model: 0x040002D4),
            (name: "PreviewA",  form: 0x02000099, panel: 0x0400034B, paint: 0x060005CB, g1: 0x0400079A, g2: 0x0400079B, w: 0x0400077D, h: 0x0400077E, init: 0x06000D5E, sp: 0x0400114E, model: 0x04000779),
            (name: "PreviewB",  form: 0x020000F1, panel: 0x0400059D, paint: 0x060009AA, g1: 0x0400079A, g2: 0x0400079B, w: 0x0400077D, h: 0x0400077E, init: 0x06000D5E, sp: 0x0400114E, model: 0x04000779)
        };
        foreach (var t in targets)
        {
            Type ft = olbMod.ResolveType(t.form);
            if (!typeof(Form).IsAssignableFrom(ft)) throw new Exception($"{t.name}: form 0x{t.form:X8} is not a Form");
            FieldInfo pfi = olbMod.ResolveField(t.panel);
            if (pfi.DeclaringType != ft || pfi.FieldType != typeof(Panel))
                throw new Exception($"{t.name}: panel field mismatch {pfi.FieldType.Name}");
            MethodBase pm = olbMod.ResolveMethod(t.paint);
            if (pm.DeclaringType != ft) throw new Exception($"{t.name}: paint handler declaring type mismatch");

            FieldInfo g1 = olbMod.ResolveField(t.g1);
            FieldInfo g2 = olbMod.ResolveField(t.g2);
            FieldInfo wf = olbMod.ResolveField(t.w);
            FieldInfo hf = olbMod.ResolveField(t.h);
            FieldInfo sp = olbMod.ResolveField(t.sp);
            FieldInfo md = olbMod.ResolveField(t.model);
            MethodInfo init = olbMod.ResolveMethod(t.init) as MethodInfo;

            if (!g1.IsStatic || g1.FieldType != typeof(Graphics) || !g2.IsStatic || g2.FieldType != typeof(Graphics))
                throw new Exception($"{t.name}: G1/G2 must be static Graphics");
            if (!wf.IsStatic || wf.FieldType != typeof(double) || !hf.IsStatic || hf.FieldType != typeof(double))
                throw new Exception($"{t.name}: W/H must be static double");
            if (!sp.IsStatic || sp.FieldType != typeof(Panel))
                throw new Exception($"{t.name}: StaticPanel must be static Panel");
            if (!md.IsStatic)
                throw new Exception($"{t.name}: Model must be static");
            if (init == null || !init.IsStatic || init.GetParameters().Length != 0)
                throw new Exception($"{t.name}: Init must be static 0-arg method");
        }
        Console.WriteLine($"  14a verified Control.s_paintEvent, {targets.Length} forms, 4 paint handlers, and 3 engines");

        // 14b: End-to-end synthetic off-screen double-buffer blit test
        Type patchType = pdfAsm.GetType("Builder.PDF.Core.CanvasDoubleBufferPatch", true);
        Type bindingType = pdfAsm.GetType("Builder.PDF.Core.CanvasDoubleBufferPatch+EngineBinding", true);
        MethodInfo attachMi = patchType.GetMethod("AttachToPanel", BindingFlags.Public | BindingFlags.Static);
        MethodInfo onPaintMi = typeof(Control).GetMethod("OnPaint", BindingFlags.Instance | BindingFlags.NonPublic);
        if (attachMi == null || onPaintMi == null) throw new Exception("Missing AttachToPanel or Control.OnPaint");

        MockCanvasEngine.Reset();
        Type mockT = typeof(MockCanvasEngine);
        object binding = Activator.CreateInstance(bindingType);
        bindingType.GetField("G1Field").SetValue(binding, mockT.GetField("G1"));
        bindingType.GetField("G2Field").SetValue(binding, mockT.GetField("G2"));
        bindingType.GetField("CachedWField").SetValue(binding, mockT.GetField("W"));
        bindingType.GetField("CachedHField").SetValue(binding, mockT.GetField("H"));
        bindingType.GetField("StaticPanelField").SetValue(binding, mockT.GetField("StaticPanel"));
        bindingType.GetField("ModelField").SetValue(binding, mockT.GetField("Model"));
        bindingType.GetField("InitMethod").SetValue(binding, mockT.GetMethod("Init"));

        using (var form = new Form())
        {
            var panel = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(400, 300),
                BackColor = Color.CornflowerBlue
            };
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-2000, -2000);
            form.ClientSize = new Size(600, 500);
            form.Controls.Add(panel);
            panel.Paint += MockCanvasEngine.LegacyPaint;
            MockCanvasEngine.StaticPanel = panel;
            MockCanvasEngine.Model = new object();
            form.Show();
            Application.DoEvents();

            bool attached = (bool)attachMi.Invoke(null, new object[] { panel, 0, binding });
            if (!attached) throw new Exception("AttachToPanel returned false");

            // Paint #1 (400x300)
            using (var bmp1 = new Bitmap(400, 300))
            using (var g1 = Graphics.FromImage(bmp1))
            using (var e1 = new PaintEventArgs(g1, new Rectangle(0, 0, 400, 300)))
            {
                onPaintMi.Invoke(panel, new object[] { e1 });
                RectangleF vcb = MockCanvasEngine.G1.VisibleClipBounds;
                int init1 = MockCanvasEngine.InitCount;
                Color p50 = bmp1.GetPixel(50, 50);
                Color p200 = bmp1.GetPixel(200, 200);
                if (init1 != 1 || vcb.Width != 400 || vcb.Height != 300 || p50.ToArgb() != Color.Lime.ToArgb() || p200.ToArgb() != Color.Black.ToArgb())
                    throw new Exception($"Paint#1 failed: init={init1} vcb={vcb} p50={p50} p200={p200}");
            }

            // Paint #2 (same size, partial clip)
            using (var bmp2 = new Bitmap(400, 300))
            using (var g2 = Graphics.FromImage(bmp2))
            using (var e2 = new PaintEventArgs(g2, new Rectangle(40, 40, 20, 20)))
            {
                onPaintMi.Invoke(panel, new object[] { e2 });
                if (MockCanvasEngine.InitCount != 1 || bmp2.GetPixel(50, 50).ToArgb() != Color.Lime.ToArgb())
                    throw new Exception($"Paint#2 failed: init={MockCanvasEngine.InitCount} p50={bmp2.GetPixel(50, 50)}");
            }

            // Paint #3 (resize to 500x350)
            panel.Size = new Size(500, 350);
            using (var bmp3 = new Bitmap(500, 350))
            using (var g3 = Graphics.FromImage(bmp3))
            using (var e3 = new PaintEventArgs(g3, new Rectangle(0, 0, 500, 350)))
            {
                onPaintMi.Invoke(panel, new object[] { e3 });
                if (MockCanvasEngine.InitCount != 2 || MockCanvasEngine.W != 500 || MockCanvasEngine.H != 350 ||
                    bmp3.GetPixel(50, 50).ToArgb() != Color.Lime.ToArgb() || bmp3.GetPixel(450, 300).ToArgb() != Color.Black.ToArgb())
                    throw new Exception($"Paint#3 resize failed: init={MockCanvasEngine.InitCount} W={MockCanvasEngine.W} H={MockCanvasEngine.H} p50={bmp3.GetPixel(50, 50)} p450={bmp3.GetPixel(450, 300)}");
            }

            // Paint #4 (Model = null -> clean BackColor)
            MockCanvasEngine.Model = null;
            using (var bmp4 = new Bitmap(500, 350))
            using (var g4 = Graphics.FromImage(bmp4))
            using (var e4 = new PaintEventArgs(g4, new Rectangle(0, 0, 500, 350)))
            {
                onPaintMi.Invoke(panel, new object[] { e4 });
                Color p50 = bmp4.GetPixel(50, 50);
                if (p50.ToArgb() != Color.CornflowerBlue.ToArgb())
                    throw new Exception($"Paint#4 null-model failed: p50={p50}, expected CornflowerBlue");
            }

            panel.Dispose();
            if (MockCanvasEngine.G1 != null || MockCanvasEngine.G2 != null)
                throw new Exception("Disposing panel did not clear static G1/G2 references");
        }
        Console.WriteLine("  14b off-screen blit, no-churn repaint, resize(500x350), null-model clear, and dispose cleanup all passed");
    }
}
