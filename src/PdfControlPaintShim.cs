extern alias pd0;

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("PDF")]
[assembly: AssemblyProduct("PDF")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: TargetFramework(".NETCoreApp,Version=v8.0", FrameworkDisplayName = ".NET 8.0")]

[assembly: TypeForwardedTo(typeof(pd0::Builder.PDF.UI.AskPassword))]
[assembly: TypeForwardedTo(typeof(pd0::Builder.PDF.Foxit.FPDFDoc))]
[assembly: TypeForwardedTo(typeof(pd0::Builder.PDF.Foxit.FPDFEdit))]
[assembly: TypeForwardedTo(typeof(pd0::Builder.PDF.Foxit.FPDFText))]
[assembly: TypeForwardedTo(typeof(pd0::Builder.PDF.Foxit.FPDFView))]
[assembly: TypeForwardedTo(typeof(pd0::Builder.PDF.Core.Extraction))]
[assembly: TypeForwardedTo(typeof(pd0::Builder.PDF.Core.MyWinApi))]
[assembly: TypeForwardedTo(typeof(pd0::Builder.PDF.Core.PDFExtractionData))]
[assembly: TypeForwardedTo(typeof(pd0::Builder.PDF.Core.ExtractionType))]
[assembly: TypeForwardedTo(typeof(pd0::Builder.PDF.Core.BGAQuadrant))]
[assembly: TypeForwardedTo(typeof(pd0::Builder.PDF.Core.DrawLine))]
[assembly: TypeForwardedTo(typeof(pd0::Builder.PDF.Core.PDFFindInfo))]
[assembly: TypeForwardedTo(typeof(pd0::Builder.PDF.Core.Template))]
#if !PATCH_PDF_RENDER_AND_ZOOM && !PATCH_PDF_AUTO_TABLE
[assembly: TypeForwardedTo(typeof(pd0::Builder.PDF.Core.PDFExtractor))]
#endif

#if PATCH_PDF_MULTI_MONITOR
namespace System.Windows.Forms
{
    public static class ControlPaint
    {
        private const int R2_NOT = 6;
        private const int R2_XORPEN = 7;
        private const int R2_NOTXORPEN = 10;
        private const uint PS_SOLID = 0u;
        private const int PS_DOT = 2;
        private const uint PS_GEOMETRIC = 0x00010000u;
        private const uint PS_ENDCAP_FLAT = 0x00000200u;
        private const uint PS_JOIN_MITER = 0x00000000u;
        private const uint BS_SOLID = 0u;
        private const int NULL_BRUSH = 5;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LOGBRUSH
        {
            public uint lbStyle;
            public uint lbColor;
            public IntPtr lbHatch;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetCapture();

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);

        [DllImport("gdi32.dll")]
        private static extern int SetROP2(IntPtr hdc, int fnDrawMode);

        [DllImport("gdi32.dll")]
        private static extern uint SetBkColor(IntPtr hdc, uint crColor);

        [DllImport("gdi32.dll")]
        private static extern IntPtr GetStockObject(int fnObject);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreatePen(int fnPenStyle, int nWidth, uint crColor);

        [DllImport("gdi32.dll")]
        private static extern IntPtr ExtCreatePen(uint iStyle, uint cWidth, ref LOGBRUSH plbrush, uint cStyle, IntPtr pstyle);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateSolidBrush(uint crColor);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll", EntryPoint = "Rectangle")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GdiRectangle(IntPtr hdc, int nLeftRect, int nTopRect, int nRightRect, int nBottomRect);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveToEx(IntPtr hdc, int x, int y, IntPtr lpPoint);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool LineTo(IntPtr hdc, int nXEnd, int nYEnd);

        [DllImport("gdi32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PatBlt(IntPtr hdc, int nXLeft, int nYLeft, int nWidth, int nHeight, uint dwRop);

        public static void DrawReversibleFrame(Rectangle rectangle, Color backColor, FrameStyle style)
        {
            int x1 = rectangle.X;
            int y1 = rectangle.Y;
            int x2 = rectangle.Right;
            int y2 = rectangle.Bottom;

            IntPtr hwnd = ResolveTargetHwnd(x1, y1, x2, y2);
            if (hwnd == IntPtr.Zero) return;

            IntPtr hdc = GetDC(hwnd);
            if (hdc == IntPtr.Zero) return;

            IntPtr pen = IntPtr.Zero;
            IntPtr oldBrush = IntPtr.Zero;
            IntPtr oldPen = IntPtr.Zero;
            int oldRop = 0;
            uint oldBk = 0;
            bool ropSet = false;
            bool bkSet = false;

            try
            {
                POINT p1 = new POINT { X = x1, Y = y1 };
                POINT p2 = new POINT { X = x2, Y = y2 };
                ScreenToClient(hwnd, ref p1);
                ScreenToClient(hwnd, ref p2);

                bool dark = backColor.GetBrightness() < 0.5f;
                int rop2 = dark ? R2_NOTXORPEN : R2_XORPEN;
                Color bk = dark ? Color.White : Color.Black;
                uint winColor = (uint)ColorTranslator.ToWin32(backColor);

                if (style == FrameStyle.Dashed)
                {
                    pen = CreatePen(PS_DOT, 1, winColor);
                }
                else
                {
                    LOGBRUSH lb = new LOGBRUSH { lbStyle = BS_SOLID, lbColor = winColor, lbHatch = IntPtr.Zero };
                    pen = ExtCreatePen(PS_GEOMETRIC | PS_SOLID | PS_ENDCAP_FLAT | PS_JOIN_MITER, 3u, ref lb, 0u, IntPtr.Zero);
                }

                oldRop = SetROP2(hdc, rop2);
                ropSet = true;
                oldBrush = SelectObject(hdc, GetStockObject(NULL_BRUSH));
                oldPen = SelectObject(hdc, pen);
                oldBk = SetBkColor(hdc, (uint)ColorTranslator.ToWin32(bk));
                bkSet = true;

                GdiRectangle(hdc, p1.X, p1.Y, p2.X, p2.Y);
            }
            finally
            {
                if (bkSet) SetBkColor(hdc, oldBk);
                if (oldPen != IntPtr.Zero) SelectObject(hdc, oldPen);
                if (oldBrush != IntPtr.Zero) SelectObject(hdc, oldBrush);
                if (ropSet) SetROP2(hdc, oldRop);
                if (pen != IntPtr.Zero) DeleteObject(pen);
                ReleaseDC(hwnd, hdc);
            }
        }

        public static void DrawReversibleLine(Point start, Point end, Color backColor)
        {
            IntPtr hwnd = ResolveTargetHwnd(start.X, start.Y, end.X, end.Y);
            if (hwnd == IntPtr.Zero) return;

            IntPtr hdc = GetDC(hwnd);
            if (hdc == IntPtr.Zero) return;

            IntPtr pen = IntPtr.Zero;
            IntPtr oldBrush = IntPtr.Zero;
            IntPtr oldPen = IntPtr.Zero;
            int oldRop = 0;
            bool ropSet = false;

            try
            {
                POINT p1 = new POINT { X = start.X, Y = start.Y };
                POINT p2 = new POINT { X = end.X, Y = end.Y };
                ScreenToClient(hwnd, ref p1);
                ScreenToClient(hwnd, ref p2);

                int rop2 = (backColor.GetBrightness() < 0.5f) ? R2_NOTXORPEN : R2_XORPEN;
                uint winColor = (uint)ColorTranslator.ToWin32(backColor);
                LOGBRUSH lb = new LOGBRUSH { lbStyle = BS_SOLID, lbColor = winColor, lbHatch = IntPtr.Zero };
                pen = ExtCreatePen(PS_GEOMETRIC | PS_SOLID | PS_ENDCAP_FLAT | PS_JOIN_MITER, 2u, ref lb, 0u, IntPtr.Zero);

                oldRop = SetROP2(hdc, rop2);
                ropSet = true;
                oldBrush = SelectObject(hdc, GetStockObject(NULL_BRUSH));
                oldPen = SelectObject(hdc, pen);

                MoveToEx(hdc, p1.X, p1.Y, IntPtr.Zero);
                LineTo(hdc, p2.X, p2.Y);
            }
            finally
            {
                if (oldPen != IntPtr.Zero) SelectObject(hdc, oldPen);
                if (oldBrush != IntPtr.Zero) SelectObject(hdc, oldBrush);
                if (ropSet) SetROP2(hdc, oldRop);
                if (pen != IntPtr.Zero) DeleteObject(pen);
                ReleaseDC(hwnd, hdc);
            }
        }

        public static void FillReversibleRectangle(Rectangle rectangle, Color backColor)
        {
            int x1 = rectangle.X;
            int y1 = rectangle.Y;
            int x2 = rectangle.Right;
            int y2 = rectangle.Bottom;

            IntPtr hwnd = ResolveTargetHwnd(x1, y1, x2, y2);
            if (hwnd == IntPtr.Zero) return;

            IntPtr hdc = GetDC(hwnd);
            if (hdc == IntPtr.Zero) return;

            IntPtr brush = IntPtr.Zero;
            IntPtr oldBrush = IntPtr.Zero;
            int oldRop = 0;
            bool ropSet = false;

            try
            {
                POINT p1 = new POINT { X = x1, Y = y1 };
                POINT p2 = new POINT { X = x2, Y = y2 };
                ScreenToClient(hwnd, ref p1);
                ScreenToClient(hwnd, ref p2);

                int left = Math.Min(p1.X, p2.X);
                int top = Math.Min(p1.Y, p2.Y);
                int width = Math.Abs(p2.X - p1.X);
                int height = Math.Abs(p2.Y - p1.Y);
                if (width == 0 || height == 0) return;

                uint rop3 = (backColor.GetBrightness() < 0.5f) ? 0x00A50065u : 0x005A0049u;
                brush = CreateSolidBrush((uint)ColorTranslator.ToWin32(backColor));
                oldRop = SetROP2(hdc, R2_NOT);
                ropSet = true;
                oldBrush = SelectObject(hdc, brush);

                PatBlt(hdc, left, top, width, height, rop3);
            }
            finally
            {
                if (oldBrush != IntPtr.Zero) SelectObject(hdc, oldBrush);
                if (ropSet) SetROP2(hdc, oldRop);
                if (brush != IntPtr.Zero) DeleteObject(brush);
                ReleaseDC(hwnd, hdc);
            }
        }

        private struct Candidate
        {
            public IntPtr Hwnd;
            public Control Control;
            public int Priority; // 4=preferred canvas, 3=other canvas, 2=preferred ctrl, 1=other ctrl, 0=owned dialog
            public int Depth;
            public long Area;
        }

        internal static void DrawTableOverlay(PictureBox pic, List<pd0::Builder.PDF.Core.DrawLine> lines)
        {
            if (pic == null || pic.IsDisposed || !pic.Visible || lines == null || lines.Count == 0) return;

            Control clipParent = pic.Parent;
            Rectangle clipScreen = Rectangle.Empty;
            bool hasClip = false;
            if (clipParent != null && clipParent.IsHandleCreated && clipParent.Visible)
            {
                clipScreen = clipParent.RectangleToScreen(clipParent.ClientRectangle);
                hasClip = true;
            }

            for (int i = 0; i < lines.Count; i++)
            {
                pd0::Builder.PDF.Core.DrawLine dl = lines[i];
                if (dl == null) continue;

                Point sp1 = pic.PointToScreen(dl.Point1);
                Point sp2 = pic.PointToScreen(dl.Point2);
                if (hasClip)
                {
                    sp1 = ClampPoint(sp1, clipScreen);
                    sp2 = ClampPoint(sp2, clipScreen);
                }

                int style = (int)dl.Style;
                if (style == 0)
                {
                    FrameStyle fs = ((int)dl.FrameStyle == 0) ? FrameStyle.Dashed : FrameStyle.Thick;
                    DrawReversibleFrame(Rectangle.FromLTRB(sp1.X, sp1.Y, sp2.X, sp2.Y), dl.Color, fs);
                }
                else if (style == 1)
                {
                    FillReversibleRectangle(Rectangle.FromLTRB(sp1.X, sp1.Y, sp2.X, sp2.Y), dl.Color);
                }
                else if (style == 2)
                {
                    DrawReversibleLine(sp1, sp2, dl.Color);
                }
            }
        }

        private static Point ClampPoint(Point p, Rectangle bounds)
        {
            int x = p.X;
            int y = p.Y;
            if (x < bounds.Left) x = bounds.Left;
            if (x > bounds.Right) x = bounds.Right;
            if (y < bounds.Top) y = bounds.Top;
            if (y > bounds.Bottom) y = bounds.Bottom;
            return new Point(x, y);
        }

        private static int GetPriority(Control c, bool inPreferred, bool isOwnedDialog)
        {
            bool isCanvas = (c is PictureBox || c is UserControl);
            if (inPreferred) return isCanvas ? 4 : 2;
            if (!isOwnedDialog) return isCanvas ? 3 : 1;
            return 0;
        }

        private static IntPtr ResolveTargetHwnd(int x1, int y1, int x2, int y2)
        {
            IntPtr cap = GetCapture();
            if (cap != IntPtr.Zero && IsWindowVisible(cap))
            {
                uint pid;
                GetWindowThreadProcessId(cap, out pid);
                if (pid == (uint)Environment.ProcessId)
                {
                    return cap;
                }
            }

            Rectangle target = Rectangle.FromLTRB(
                Math.Min(x1, x2),
                Math.Min(y1, y2),
                Math.Max(x1, x2),
                Math.Max(y1, y2));
            target.Inflate(2, 2);

            Form preferred = Builder.PDF.Core.PdfUiLookup.GetPreferredForm();

            Control cached = Builder.PDF.Core.PdfUiLookup._lastCanvas;
            if (cached != null && !cached.IsDisposed && cached.Visible && cached.IsHandleCreated)
            {
                Form topForm = cached.FindForm();
                if ((preferred == null || topForm == preferred) &&
                    cached.RectangleToScreen(cached.ClientRectangle).IntersectsWith(target))
                {
                    return cached.Handle;
                }
            }

            Candidate best = default(Candidate);
            FormCollection forms = Application.OpenForms;

            if (preferred != null && preferred.Visible && preferred.IsHandleCreated)
            {
                SearchForm(preferred, target, true, false, ref best);
                if (best.Priority >= 4 && best.Hwnd != IntPtr.Zero)
                {
                    if (best.Control != null && (best.Control is PictureBox || best.Control is UserControl || best.Control.Controls.Count == 0))
                    {
                        Builder.PDF.Core.PdfUiLookup._lastCanvas = best.Control;
                    }
                    return best.Hwnd;
                }
            }

            for (int i = forms.Count - 1; i >= 0; i--)
            {
                Form f = forms[i];
                if (f == null || f == preferred || !f.Visible || !f.IsHandleCreated) continue;
                SearchForm(f, target, false, f.Owner != null, ref best);
            }

            if (best.Control != null && (best.Control is PictureBox || best.Control is UserControl || best.Control.Controls.Count == 0))
            {
                Builder.PDF.Core.PdfUiLookup._lastCanvas = best.Control;
            }

            return best.Hwnd;
        }

        private static void SearchForm(Form form, Rectangle target, bool inPreferred, bool isOwnedDialog, ref Candidate best)
        {
            if (form.IsMdiContainer && form.ActiveMdiChild != null)
            {
                Form mdiChild = form.ActiveMdiChild;
                if (mdiChild.Visible && mdiChild.IsHandleCreated)
                {
                    IntPtr prev = best.Hwnd;
                    SearchControl(mdiChild, target, inPreferred, isOwnedDialog, 1, ref best);
                    if (best.Hwnd != prev)
                    {
                        return;
                    }
                }
            }

            SearchControl(form, target, inPreferred, isOwnedDialog, 0, ref best);
        }

        private static void SearchControl(Control c, Rectangle target, bool inPreferred, bool isOwnedDialog, int depth, ref Candidate best)
        {
            if (!c.Visible || !c.IsHandleCreated || c.Width <= 0 || c.Height <= 0) return;

            Rectangle screenRect = c.RectangleToScreen(c.ClientRectangle);
            Rectangle inter = Rectangle.Intersect(screenRect, target);
            if (inter.Width <= 0 || inter.Height <= 0) return;

            int priority = GetPriority(c, inPreferred, isOwnedDialog);
            long area = (long)inter.Width * inter.Height;
            if (IsBetter(priority, depth, area, best))
            {
                best.Hwnd = c.Handle;
                best.Control = c;
                best.Priority = priority;
                best.Depth = depth;
                best.Area = area;
            }

            MdiClient mdi = c as MdiClient;
            Form activeChild = null;
            if (mdi != null)
            {
                Form container = mdi.FindForm();
                if (container != null) activeChild = container.ActiveMdiChild;
                if (activeChild != null && activeChild.Visible && activeChild.IsHandleCreated)
                {
                    SearchControl(activeChild, target, inPreferred, isOwnedDialog, depth + 1, ref best);
                }
            }

            Control.ControlCollection children = c.Controls;
            for (int i = 0; i < children.Count; i++)
            {
                Control child = children[i];
                if (child == null || child == activeChild) continue;
                SearchControl(child, target, inPreferred, isOwnedDialog, depth + 1, ref best);
            }
        }

        private static bool IsBetter(int priority, int depth, long area, Candidate current)
        {
            if (current.Hwnd == IntPtr.Zero) return true;
            if (priority != current.Priority) return priority > current.Priority;
            if (depth != current.Depth) return depth > current.Depth;
            return area > current.Area;
        }
    }
}
#endif

namespace Builder.PDF.Core
{
#if PATCH_PDF_MULTI_MONITOR || PATCH_PDF_RENDER_AND_ZOOM || PATCH_PDF_AUTO_TABLE
    internal static class PdfUiLookup
    {
        internal static Control _lastCanvas;

        internal static Form GetPreferredForm()
        {
            Form f = Form.ActiveForm;
            while (f != null && f.Owner != null) f = f.Owner;
            if (f != null && f.IsMdiContainer && f.ActiveMdiChild != null) f = f.ActiveMdiChild;
            return f;
        }

        internal static PictureBox FindPdfPictureBox()
        {
            PictureBox cached = _lastCanvas as PictureBox;
            if (cached != null && !cached.IsDisposed && cached.Visible && cached.IsHandleCreated && cached.Parent is Panel)
            {
                return cached;
            }

            Form preferred = GetPreferredForm();
            PictureBox found = FindPictureBoxInForm(preferred);
            if (found != null)
            {
                _lastCanvas = found;
                return found;
            }

            FormCollection forms = Application.OpenForms;
            for (int i = forms.Count - 1; i >= 0; i--)
            {
                Form f = forms[i];
                if (f == null || f == preferred || !f.Visible || !f.IsHandleCreated || f.Owner != null) continue;
                found = FindPictureBoxInForm(f);
                if (found != null)
                {
                    _lastCanvas = found;
                    return found;
                }
            }

            return null;
        }

        private static PictureBox FindPictureBoxInForm(Control root)
        {
            if (root == null || !root.Visible || !root.IsHandleCreated) return null;

            Form f = root as Form;
            if (f != null && f.IsMdiContainer && f.ActiveMdiChild != null)
            {
                PictureBox inMdi = FindPictureBoxInForm(f.ActiveMdiChild);
                if (inMdi != null) return inMdi;
            }

            PictureBox pb = root as PictureBox;
            if (pb != null && pb.Parent is Panel) return pb;

            Control.ControlCollection children = root.Controls;
            for (int i = 0; i < children.Count; i++)
            {
                Control child = children[i];
                if (child == null || !child.Visible) continue;
                PictureBox found = FindPictureBoxInForm(child);
                if (found != null) return found;
            }

            return null;
        }
    }
#endif

#if PATCH_PDF_RENDER_AND_ZOOM || PATCH_PDF_AUTO_TABLE
    public class PDFExtractor
    {
        private static readonly FieldInfo _fpdfPageField =
            typeof(pd0::Builder.PDF.Core.PDFExtractor).GetField("fpdf_page", BindingFlags.NonPublic | BindingFlags.Instance);

        private readonly pd0::Builder.PDF.Core.PDFExtractor _inner;
#if PATCH_PDF_RENDER_AND_ZOOM
        private Bitmap _cacheBmp;
        private int _cacheW;
        private int _cacheH;
        private int _cachePage = -1;
        private Rectangle _cacheTileRect;
        private Bitmap _previewBmp;
        private int _previewPage = -1;
        private int _viewW;
        private int _viewH;
        private bool _zoomPending;
        private System.Windows.Forms.Timer _zoomTimer;
#endif

        public PDFExtractor(Builder.Base.db.dbTop pTop)
        {
            _inner = new pd0::Builder.PDF.Core.PDFExtractor(pTop);
        }

        public int PageCount => _inner.PageCount;
        public int CurrentPage => _inner.CurrentPage;
        public Builder.Base.Utils.HierarchyNode BookmarkRoot => _inner.BookmarkRoot;
        public double PdfWidth => _inner.PdfWidth;
        public double PdfHeight => _inner.PdfHeight;

#if PATCH_PDF_RENDER_AND_ZOOM
        private void InvalidateCache()
        {
            _zoomPending = false;
            if (_zoomTimer != null) _zoomTimer.Stop();
            if (_cacheBmp != null)
            {
                _cacheBmp.Dispose();
                _cacheBmp = null;
            }
            if (_previewBmp != null)
            {
                _previewBmp.Dispose();
                _previewBmp = null;
            }
            _cacheW = 0;
            _cacheH = 0;
            _cachePage = -1;
            _cacheTileRect = Rectangle.Empty;
            _previewPage = -1;
        }

        public static void NormalizeTableLines(List<pd0::Builder.PDF.Core.DrawLine> lines)
        {
            if (lines == null || lines.Count == 0) return;

            int minX = int.MaxValue, maxX = int.MinValue, vCount = 0;
            int minY = int.MaxValue, maxY = int.MinValue, hCount = 0;

            for (int i = 0; i < lines.Count; i++)
            {
                pd0::Builder.PDF.Core.DrawLine dl = lines[i];
                if (dl == null || (int)dl.Style != 2) continue;

                Point p1 = dl.Point1;
                Point p2 = dl.Point2;
                if (Math.Abs(p1.X - p2.X) <= 1)
                {
                    int x = p1.X;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    vCount++;
                }
                else if (Math.Abs(p1.Y - p2.Y) <= 1)
                {
                    int y = p1.Y;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                    hCount++;
                }
            }

            bool snapX = (vCount >= 2 && minX < maxX);
            bool snapY = (hCount >= 2 && minY < maxY);
            if (!snapX && !snapY) return;

            for (int i = 0; i < lines.Count; i++)
            {
                pd0::Builder.PDF.Core.DrawLine dl = lines[i];
                if (dl == null || (int)dl.Style != 2) continue;

                Point p1 = dl.Point1;
                Point p2 = dl.Point2;
                if (snapX && Math.Abs(p1.Y - p2.Y) <= 1)
                {
                    if (p1.X != minX || p2.X != maxX)
                    {
                        lines[i] = new pd0::Builder.PDF.Core.DrawLine(
                            dl.Style, new Point(minX, p1.Y), new Point(maxX, p2.Y), dl.Color, dl.FrameStyle);
                    }
                }
                else if (snapY && Math.Abs(p1.X - p2.X) <= 1)
                {
                    if (p1.Y != minY || p2.Y != maxY)
                    {
                        lines[i] = new pd0::Builder.PDF.Core.DrawLine(
                            dl.Style, new Point(p1.X, minY), new Point(p2.X, maxY), dl.Color, dl.FrameStyle);
                    }
                }
            }
        }

        public List<pd0::Builder.PDF.Core.DrawLine> CreateGraphicLinesForTable()
        {
            List<pd0::Builder.PDF.Core.DrawLine> lines = _inner.CreateGraphicLinesForTable();
#if PATCH_PDF_RENDER_AND_ZOOM
            NormalizeTableLines(lines);
#endif
            return lines;
        }
#endif

#if !PATCH_PDF_RENDER_AND_ZOOM
        public List<pd0::Builder.PDF.Core.DrawLine> CreateGraphicLinesForTable()
            => _inner.CreateGraphicLinesForTable();
#endif

        public void SelectArea(Point point) => _inner.SelectArea(point);
        public bool DeleteArea(Point point) => _inner.DeleteArea(point);
        public bool ExcludeArea(Point point) => _inner.ExcludeArea(point);
        public bool TagRow(Point point) => _inner.TagRow(point);
        public bool handleMoveObject(Point point) => _inner.handleMoveObject(point);
        public bool handleDoneMoveObject() => _inner.handleDoneMoveObject();
        public bool ClearTableContent() => _inner.ClearTableContent();
        public bool ClearTableContent(string pageName) => _inner.ClearTableContent(pageName);
        public bool ClearTable(string pageName) => _inner.ClearTable(pageName);
        public bool ClearTable() => _inner.ClearTable();
        public string handleSelectText(Point start, Point end) => _inner.handleSelectText(start, end);
#if PATCH_PDF_AUTO_TABLE
        private object _ownerHolder;
        private FieldInfo _ownerDataField;

        public static bool TryFindOwnerExtractionData(Control startControl, object extractorInstance, out object holder, out FieldInfo dataField)
        {
            holder = null;
            dataField = null;
            if (startControl == null || extractorInstance == null) return false;

            Control cur = startControl;
            while (cur != null)
            {
                FieldInfo[] fields = cur.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                for (int i = 0; i < fields.Length; i++)
                {
                    FieldInfo f = fields[i];
                    if (f.FieldType.IsValueType || f.FieldType == typeof(string) || typeof(Control).IsAssignableFrom(f.FieldType))
                        continue;

                    object candidate = null;
                    try { candidate = f.GetValue(cur); } catch { continue; }
                    if (candidate == null) continue;

                    bool matchesThis = false;
                    FieldInfo foundData = null;
                    FieldInfo[] subFields = candidate.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    for (int k = 0; k < subFields.Length; k++)
                    {
                        FieldInfo sf = subFields[k];
                        if (sf.FieldType.IsValueType || sf.FieldType == typeof(string)) continue;
                        if (!matchesThis)
                        {
                            object sv = null;
                            try { sv = sf.GetValue(candidate); } catch { continue; }
                            if (object.ReferenceEquals(sv, extractorInstance))
                            {
                                matchesThis = true;
                                continue;
                            }
                        }
                        if (foundData == null && typeof(pd0::Builder.PDF.Core.PDFExtractionData).IsAssignableFrom(sf.FieldType))
                        {
                            foundData = sf;
                        }
                    }

                    if (matchesThis && foundData != null)
                    {
                        holder = candidate;
                        dataField = foundData;
                        return true;
                    }
                }
                cur = cur.Parent;
            }
            return false;
        }

        internal bool IsDefineBoundaryMode()
        {
            if (_ownerHolder == null || _ownerDataField == null)
            {
                Control start = PdfUiLookup.FindPdfPictureBox();
                if (start != null)
                {
                    TryFindOwnerExtractionData(start, this, out _ownerHolder, out _ownerDataField);
                }
            }
            if (_ownerHolder != null && _ownerDataField != null)
            {
                pd0::Builder.PDF.Core.PDFExtractionData data = _ownerDataField.GetValue(_ownerHolder) as pd0::Builder.PDF.Core.PDFExtractionData;
                if (data != null)
                {
                    return (int)data.ExtractionType == 3;
                }
            }
            return false;
        }

        public bool CreateTable(Point start, Point end, bool manual)
        {
            if (!_inner.CreateTable(start, end, manual)) return false;
            if (manual && IsDefineBoundaryMode())
            {
                OptimizeRowsAndColsInTable(true, true);
            }
            return true;
        }
#else
        public bool CreateTable(Point start, Point end, bool manual) => _inner.CreateTable(start, end, manual);
#endif
        public bool handleHorizontalCut(Point start) => _inner.handleHorizontalCut(start);
        public bool handleVerticalCut(Point start) => _inner.handleVerticalCut(start);
        public void FindClose() => _inner.FindClose();
        public List<pd0::Builder.PDF.Core.DrawLine> FindText(string value, bool matchCase, bool wholeWord, bool forward)
            => _inner.FindText(value, matchCase, wholeWord, forward);

        public bool openPdfFile(string fileName)
        {
#if PATCH_PDF_RENDER_AND_ZOOM
            InvalidateCache();
#endif
            return _inner.openPdfFile(fileName);
        }

        public void selectPage(int pageIndex)
        {
#if PATCH_PDF_RENDER_AND_ZOOM
            InvalidateCache();
#endif
            _inner.selectPage(pageIndex);
        }

        public bool nextPage()
        {
#if PATCH_PDF_RENDER_AND_ZOOM
            InvalidateCache();
#endif
            return _inner.nextPage();
        }

        public bool prevPage()
        {
#if PATCH_PDF_RENDER_AND_ZOOM
            InvalidateCache();
#endif
            return _inner.prevPage();
        }

        public bool goToPage(int page)
        {
#if PATCH_PDF_RENDER_AND_ZOOM
            InvalidateCache();
#endif
            return _inner.goToPage(page);
        }

        public int GetCurrentPage() => _inner.GetCurrentPage();

        public bool GenerateRowsAndColsInTable(bool bySpacing, bool byNumber, string rows, string cols)
            => _inner.GenerateRowsAndColsInTable(bySpacing, byNumber, rows, cols);

#if PATCH_PDF_AUTO_TABLE
        private static readonly FieldInfo _pageDBViewField =
            typeof(pd0::Builder.PDF.Core.PDFExtractor).GetField("pageDBView", BindingFlags.NonPublic | BindingFlags.Instance);

        public bool OptimizeRowsAndColsInTable(bool optimizeHorizontal, bool optimizeVertical)
        {
            if (!optimizeHorizontal && !optimizeVertical) return true;
            Builder.Base.db.dbView view = _pageDBViewField != null
                ? _pageDBViewField.GetValue(_inner) as Builder.Base.db.dbView
                : null;
            IntPtr fpdfPage = IntPtr.Zero;
            if (_fpdfPageField != null)
            {
                object val = _fpdfPageField.GetValue(_inner);
                if (val is IntPtr p) fpdfPage = p;
            }
            if (view != null && AutoTableOptimizer.Optimize(view, optimizeHorizontal, optimizeVertical, fpdfPage))
            {
                return true;
            }
            return _inner.OptimizeRowsAndColsInTable(optimizeHorizontal, optimizeVertical);
        }
#else
        public bool OptimizeRowsAndColsInTable(bool optimizeHorizontal, bool optimizeVertical)
            => _inner.OptimizeRowsAndColsInTable(optimizeHorizontal, optimizeVertical);
#endif

        public string GetWaterMarkText() => _inner.GetWaterMarkText();
        public void BuildWaterMarkTable(string watermarkText, Builder.Base.db.dbTop pTop)
            => _inner.BuildWaterMarkTable(watermarkText, pTop);
        public void extractData(pd0::Builder.PDF.Core.PDFExtractionData pdfData) => _inner.extractData(pdfData);

#if PATCH_PDF_RENDER_AND_ZOOM
        public void UpdateViewPixelSize(int x, int y)
        {
            int oldW = _viewW;
            int oldH = _viewH;
            _viewW = x;
            _viewH = y;
            _inner.UpdateViewPixelSize(x, y);

            if (x <= 0 || y <= 0) return;

            PictureBox pic = PdfUiLookup.FindPdfPictureBox();
            Panel panel = pic != null ? pic.Parent as Panel : null;
            if (pic != null && panel != null)
            {
                int vw = panel.ClientSize.Width;
                int vh = panel.ClientSize.Height;
                int newLeft = pic.Left;
                int newTop = pic.Top;

                if (oldW <= 0 || oldH <= 0 || (y == panel.Height && x <= vw))
                {
                    newLeft = Math.Max(0, (vw - x) / 2);
                    newTop = Math.Max(0, (vh - y) / 2);
                }
                else if (x != oldW || y != oldH)
                {
                    Point cursorLocal = panel.PointToClient(Cursor.Position);
                    int ax = panel.ClientRectangle.Contains(cursorLocal) ? cursorLocal.X : vw / 2;
                    int ay = panel.ClientRectangle.Contains(cursorLocal) ? cursorLocal.Y : vh / 2;

                    newLeft = (int)Math.Round(ax - (ax - pic.Left) * ((double)x / oldW));
                    newTop = (int)Math.Round(ay - (ay - pic.Top) * ((double)y / oldH));

                    int minL = (x <= vw) ? 0 : vw - x;
                    int maxL = (x <= vw) ? vw - x : 0;
                    int minT = (y <= vh) ? 0 : vh - y;
                    int maxT = (y <= vh) ? vh - y : 0;
                    if (newLeft < minL) newLeft = minL;
                    if (newLeft > maxL) newLeft = maxL;
                    if (newTop < minT) newTop = minT;
                    if (newTop > maxT) newTop = maxT;
                }

                if (pic.Left != newLeft || pic.Top != newTop)
                {
                    pic.Location = new Point(newLeft, newTop);
                }
            }

            bool hasZoomSource = (_cacheBmp != null && _cachePage == _inner.CurrentPage)
                || (_previewBmp != null && _previewPage == _inner.CurrentPage);
            if (hasZoomSource && (x != _cacheW || y != _cacheH))
            {
                _zoomPending = true;
                if (_zoomTimer == null)
                {
                    _zoomTimer = new System.Windows.Forms.Timer();
                    _zoomTimer.Interval = 120;
                    _zoomTimer.Tick += OnZoomDebounceTick;
                }
                _zoomTimer.Stop();
                _zoomTimer.Start();
            }
        }

        private void OnZoomDebounceTick(object sender, EventArgs e)
        {
            if (_zoomTimer != null) _zoomTimer.Stop();
            _zoomPending = false;
            PictureBox pic = PdfUiLookup.FindPdfPictureBox();
            if (pic != null && !pic.IsDisposed && pic.Visible)
            {
                pic.Invalidate();
            }
        }

        private static void BlitPdfClip(Graphics g, Bitmap src, Rectangle srcBounds, Rectangle dstClip)
        {
            CompositingMode prevComp = g.CompositingMode;
            InterpolationMode prevInterp = g.InterpolationMode;
            try
            {
                g.CompositingMode = CompositingMode.SourceCopy;
                if (srcBounds.Width == dstClip.Width && srcBounds.Height == dstClip.Height)
                {
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.DrawImage(src, dstClip, srcBounds, GraphicsUnit.Pixel);
                }
                else
                {
                    g.InterpolationMode = InterpolationMode.Low;
                    g.DrawImage(src, (RectangleF)dstClip, (RectangleF)srcBounds, GraphicsUnit.Pixel);
                }
            }
            finally
            {
                g.CompositingMode = prevComp;
                g.InterpolationMode = prevInterp;
            }
        }

        private Bitmap RenderPdfToBitmap(IntPtr fpdfPage, int tileX, int tileY, int tileW, int tileH, int fullW, int fullH)
        {
            Bitmap bmp = new Bitmap(tileW, tileH, PixelFormat.Format32bppRgb);
            try
            {
                using (Graphics gBmp = Graphics.FromImage(bmp))
                {
                    gBmp.Clear(Color.White);
                    if (fpdfPage != IntPtr.Zero)
                    {
                        IntPtr hdc = gBmp.GetHdc();
                        try
                        {
                            pd0::Builder.PDF.Foxit.FPDFView.FPDF_RenderPage(hdc, fpdfPage, -tileX, -tileY, fullW, fullH, 0, 0);
                        }
                        finally
                        {
                            gBmp.ReleaseHdc(hdc);
                        }
                    }
                    else if (tileX == 0 && tileY == 0 && tileW == fullW && tileH == fullH)
                    {
                        _inner.renderPage(gBmp);
                    }
                }
                return bmp;
            }
            catch
            {
                bmp.Dispose();
                throw;
            }
        }

        private static Color MapOverlayColor(Color c, bool isFill)
        {
            int argb = c.ToArgb();
            if (isFill)
            {
                if (argb == Color.DarkGray.ToArgb()) return Color.FromArgb(100, 120, 120, 120);
                if (argb == Color.Cyan.ToArgb()) return Color.FromArgb(80, 0, 180, 220);
                return Color.FromArgb(90, c);
            }
            if (argb == Color.Yellow.ToArgb()) return Color.FromArgb(235, 0, 102, 220);
            if (argb == Color.Red.ToArgb()) return Color.FromArgb(240, 220, 38, 38);
            if (argb == Color.Cyan.ToArgb()) return Color.FromArgb(235, 0, 150, 200);
            if (c.GetBrightness() > 0.75f)
            {
                return Color.FromArgb(235, 255 - c.R, 255 - c.G, 255 - c.B);
            }
            return Color.FromArgb(235, c);
        }

        public static void DrawTableOverlayOnGraphics(Graphics graphics, List<pd0::Builder.PDF.Core.DrawLine> lines, Rectangle clip)
        {
            if (graphics == null || lines == null || lines.Count == 0) return;

            Rectangle cull = Rectangle.Inflate(clip, 4, 4);
            CompositingMode prevComp = graphics.CompositingMode;
            SmoothingMode prevSmooth = graphics.SmoothingMode;
            Dictionary<int, SolidBrush> brushes = new Dictionary<int, SolidBrush>();
            Dictionary<long, Pen> pens = new Dictionary<long, Pen>();

            try
            {
                graphics.CompositingMode = CompositingMode.SourceOver;
                graphics.SmoothingMode = SmoothingMode.None;

                SolidBrush GetBrush(Color raw)
                {
                    int key = raw.ToArgb();
                    SolidBrush b;
                    if (!brushes.TryGetValue(key, out b))
                    {
                        b = new SolidBrush(MapOverlayColor(raw, true));
                        brushes[key] = b;
                    }
                    return b;
                }

                Pen GetPen(Color raw, int kind)
                {
                    // kind: 0=dashed frame, 1=thick frame, 2=cut line, 3=selected cut line
                    long key = ((long)kind << 32) | (uint)raw.ToArgb();
                    Pen p;
                    if (!pens.TryGetValue(key, out p))
                    {
                        Color mapped = MapOverlayColor(raw, false);
                        if (kind == 0)
                        {
                            p = new Pen(mapped, 1.5f);
                            p.DashStyle = DashStyle.Dot;
                        }
                        else if (kind == 1)
                        {
                            p = new Pen(mapped, 2f);
                            p.LineJoin = LineJoin.Miter;
                        }
                        else if (kind == 3)
                        {
                            p = new Pen(mapped, 2.5f);
                            p.StartCap = LineCap.Flat;
                            p.EndCap = LineCap.Flat;
                        }
                        else
                        {
                            p = new Pen(mapped, 2f);
                            p.StartCap = LineCap.Flat;
                            p.EndCap = LineCap.Flat;
                        }
                        pens[key] = p;
                    }
                    return p;
                }

                // Pass 1: fills
                for (int i = 0; i < lines.Count; i++)
                {
                    pd0::Builder.PDF.Core.DrawLine dl = lines[i];
                    if (dl == null || (int)dl.Style != 1) continue;
                    Point p1 = dl.Point1;
                    Point p2 = dl.Point2;
                    Rectangle rect = Rectangle.FromLTRB(Math.Min(p1.X, p2.X), Math.Min(p1.Y, p2.Y), Math.Max(p1.X, p2.X), Math.Max(p1.Y, p2.Y));
                    if (rect.Width <= 0 || rect.Height <= 0 || !rect.IntersectsWith(cull)) continue;
                    graphics.FillRectangle(GetBrush(dl.Color), rect);
                }

                // Pass 2: frames
                for (int i = 0; i < lines.Count; i++)
                {
                    pd0::Builder.PDF.Core.DrawLine dl = lines[i];
                    if (dl == null || (int)dl.Style != 0) continue;
                    Point p1 = dl.Point1;
                    Point p2 = dl.Point2;
                    Rectangle rect = Rectangle.FromLTRB(Math.Min(p1.X, p2.X), Math.Min(p1.Y, p2.Y), Math.Max(p1.X, p2.X), Math.Max(p1.Y, p2.Y));
                    if (rect.Width <= 0 || rect.Height <= 0 || !rect.IntersectsWith(cull)) continue;
                    int kind = ((int)dl.FrameStyle == 0) ? 0 : 1;
                    graphics.DrawRectangle(GetPen(dl.Color, kind), rect);
                }

                // Pass 3a: unselected cut lines
                int redArgb = Color.Red.ToArgb();
                for (int i = 0; i < lines.Count; i++)
                {
                    pd0::Builder.PDF.Core.DrawLine dl = lines[i];
                    if (dl == null || (int)dl.Style != 2 || dl.Color.ToArgb() == redArgb) continue;
                    Point p1 = dl.Point1;
                    Point p2 = dl.Point2;
                    Rectangle segBounds = Rectangle.FromLTRB(Math.Min(p1.X, p2.X), Math.Min(p1.Y, p2.Y), Math.Max(p1.X, p2.X) + 1, Math.Max(p1.Y, p2.Y) + 1);
                    if (!segBounds.IntersectsWith(cull)) continue;
                    graphics.DrawLine(GetPen(dl.Color, 2), p1, p2);
                }

                // Pass 3b: selected (red) cut lines on top
                for (int i = 0; i < lines.Count; i++)
                {
                    pd0::Builder.PDF.Core.DrawLine dl = lines[i];
                    if (dl == null || (int)dl.Style != 2 || dl.Color.ToArgb() != redArgb) continue;
                    Point p1 = dl.Point1;
                    Point p2 = dl.Point2;
                    Rectangle segBounds = Rectangle.FromLTRB(Math.Min(p1.X, p2.X), Math.Min(p1.Y, p2.Y), Math.Max(p1.X, p2.X) + 1, Math.Max(p1.Y, p2.Y) + 1);
                    if (!segBounds.IntersectsWith(cull)) continue;
                    graphics.DrawLine(GetPen(dl.Color, 3), p1, p2);
                }
            }
            finally
            {
                foreach (SolidBrush b in brushes.Values) b.Dispose();
                foreach (Pen p in pens.Values) p.Dispose();
                graphics.CompositingMode = prevComp;
                graphics.SmoothingMode = prevSmooth;
            }
        }

        public void renderPage(Graphics graphics)
        {
            int w = _viewW;
            int h = _viewH;
            int page = _inner.CurrentPage;

            if (w <= 0 || h <= 0)
            {
                _inner.renderPage(graphics);
                return;
            }

            Rectangle fullRect = new Rectangle(0, 0, w, h);
            Rectangle clip = Rectangle.Ceiling(graphics.VisibleClipBounds);
            clip = Rectangle.Intersect(clip, fullRect);
            if (clip.Width <= 0 || clip.Height <= 0) clip = fullRect;

            if (_zoomPending)
            {
                Bitmap zoomSrc = (_cacheBmp != null && _cachePage == page
                    && _cacheTileRect.X == 0 && _cacheTileRect.Y == 0
                    && _cacheTileRect.Width == _cacheW && _cacheTileRect.Height == _cacheH)
                    ? _cacheBmp
                    : ((_previewBmp != null && _previewPage == page) ? _previewBmp : null);

                if (zoomSrc != null)
                {
                    float sx = (float)zoomSrc.Width / w;
                    float sy = (float)zoomSrc.Height / h;
                    float rx = Math.Max(0f, clip.X * sx);
                    float ry = Math.Max(0f, clip.Y * sy);
                    float rw = Math.Min(zoomSrc.Width - rx, clip.Width * sx);
                    float rh = Math.Min(zoomSrc.Height - ry, clip.Height * sy);
                    if (rw > 0f && rh > 0f)
                    {
                        CompositingMode prevComp = graphics.CompositingMode;
                        InterpolationMode prevInterp = graphics.InterpolationMode;
                        try
                        {
                            graphics.CompositingMode = CompositingMode.SourceCopy;
                            graphics.InterpolationMode = InterpolationMode.Low;
                            graphics.DrawImage(zoomSrc, (RectangleF)clip, new RectangleF(rx, ry, rw, rh), GraphicsUnit.Pixel);
                        }
                        finally
                        {
                            graphics.CompositingMode = prevComp;
                            graphics.InterpolationMode = prevInterp;
                        }
                        DrawTableOverlayOnGraphics(graphics, CreateGraphicLinesForTable(), clip);
                        return;
                    }
                }
            }

            if (_cacheBmp != null && _cacheW == w && _cacheH == h && _cachePage == page && _cacheTileRect.Contains(clip))
            {
                Rectangle srcRect = new Rectangle(clip.X - _cacheTileRect.X, clip.Y - _cacheTileRect.Y, clip.Width, clip.Height);
                BlitPdfClip(graphics, _cacheBmp, srcRect, clip);
                DrawTableOverlayOnGraphics(graphics, CreateGraphicLinesForTable(), clip);
                return;
            }

            IntPtr fpdfPage = IntPtr.Zero;
            if (_fpdfPageField != null)
            {
                object val = _fpdfPageField.GetValue(_inner);
                if (val is IntPtr p) fpdfPage = p;
            }

            Rectangle tileRect;
            if ((long)w * h <= 4000000L || fpdfPage == IntPtr.Zero)
            {
                if (w > 12000 || h > 12000)
                {
                    _inner.renderPage(graphics);
                    DrawTableOverlayOnGraphics(graphics, CreateGraphicLinesForTable(), clip);
                    return;
                }
                tileRect = fullRect;
            }
            else
            {
                if (_previewBmp == null || _previewPage != page)
                {
                    double scale = 1024.0 / Math.Max(w, h);
                    int pw = Math.Max(1, (int)Math.Round(w * scale));
                    int ph = Math.Max(1, (int)Math.Round(h * scale));
                    Bitmap pBmp = RenderPdfToBitmap(fpdfPage, 0, 0, pw, ph, pw, ph);
                    Bitmap oldPrev = _previewBmp;
                    _previewBmp = pBmp;
                    _previewPage = page;
                    if (oldPrev != null) oldPrev.Dispose();
                }

                Rectangle vis = clip;
                PictureBox pic = PdfUiLookup.FindPdfPictureBox();
                Panel panel = pic != null ? pic.Parent as Panel : null;
                if (pic != null && panel != null)
                {
                    Rectangle vp = new Rectangle(
                        Math.Max(0, -pic.Left),
                        Math.Max(0, -pic.Top),
                        Math.Max(1, panel.ClientSize.Width),
                        Math.Max(1, panel.ClientSize.Height));
                    Rectangle vpInter = Rectangle.Intersect(vp, fullRect);
                    if (vpInter.Width > 0 && vpInter.Height > 0)
                    {
                        vis = Rectangle.Union(vis, vpInter);
                    }
                }

                tileRect = Rectangle.Intersect(Rectangle.Inflate(vis, 320, 320), fullRect);
                if ((long)tileRect.Width * tileRect.Height > 6000000L)
                {
                    tileRect = clip;
                }
            }

            try
            {
                Bitmap bmp = RenderPdfToBitmap(fpdfPage, tileRect.X, tileRect.Y, tileRect.Width, tileRect.Height, w, h);
                Bitmap old = _cacheBmp;
                _cacheBmp = bmp;
                _cacheW = w;
                _cacheH = h;
                _cachePage = page;
                _cacheTileRect = tileRect;
                if (old != null) old.Dispose();

                Rectangle srcRect = new Rectangle(clip.X - tileRect.X, clip.Y - tileRect.Y, clip.Width, clip.Height);
                BlitPdfClip(graphics, _cacheBmp, srcRect, clip);
            }
            catch
            {
                _inner.renderPage(graphics);
            }

            DrawTableOverlayOnGraphics(graphics, CreateGraphicLinesForTable(), clip);
        }
#else
        public void UpdateViewPixelSize(int x, int y) => _inner.UpdateViewPixelSize(x, y);
        public void renderPage(Graphics graphics) => _inner.renderPage(graphics);
#endif

        public static void manualTable(Builder.Base.db.dbView pPage, int x1, int y1, int x2, int y2)
            => pd0::Builder.PDF.Core.PDFExtractor.manualTable(pPage, x1, y1, x2, y2);

        public static Builder.Base.db.dbPath createHorizontalCut(int x1, int y1, Builder.Base.db.dbView pPage)
            => pd0::Builder.PDF.Core.PDFExtractor.createHorizontalCut(x1, y1, pPage);
    }
#endif

#if PATCH_PDF_AUTO_TABLE
    public static class AutoTableOptimizer
    {
        private struct LabelBox
        {
            public int X1, Y1, X2, Y2, CX, CY;
        }

        private struct RulingSeg
        {
            public int Coord;
            public int Start;
            public int End;
        }

        private struct Interval
        {
            public int Min;
            public int Max;
        }

        private struct SweepEvent
        {
            public int X;
            public int Delta;
        }

        private struct RowBand
        {
            public int Min;
            public int Max;
            public ulong ColMask;
            public int ColCount;
        }

        public static bool Optimize(Builder.Base.db.dbView view, bool optimizeHorizontal, bool optimizeVertical)
            => Optimize(view, optimizeHorizontal, optimizeVertical, IntPtr.Zero);

        public static bool Optimize(Builder.Base.db.dbView view, bool optimizeHorizontal, bool optimizeVertical, IntPtr fpdfPage)
        {
            if (view == null || (!optimizeHorizontal && !optimizeVertical)) return false;
            if (view.lTable == null || view.lTable.Count == 0 || view.lLabel == null) return false;

            Builder.Base.db.dbTable table = Builder.Base.db.dbTable.Find("default", view.lTable);
            if (table == null) table = view.lTable[0] as Builder.Base.db.dbTable;
            if (table == null) return false;

            if (table.lHCut == null || table.lVCut == null) return false;
            Builder.Base.db.dbHCut hCut = table.lHCut.Count > 0
                ? table.lHCut[0] as Builder.Base.db.dbHCut
                : Builder.Base.db.dbHCut.Create(table.lHCut);
            Builder.Base.db.dbVCut vCut = table.lVCut.Count > 0
                ? table.lVCut[0] as Builder.Base.db.dbVCut
                : Builder.Base.db.dbVCut.Create(table.lVCut);
            if (hCut == null || vCut == null || hCut.lPath == null || vCut.lPath == null) return false;

            int minX = Math.Min(table.bBox.xy1.x, table.bBox.xy2.x);
            int maxX = Math.Max(table.bBox.xy1.x, table.bBox.xy2.x);
            int minY = Math.Min(table.bBox.xy1.y, table.bBox.xy2.y);
            int maxY = Math.Max(table.bBox.xy1.y, table.bBox.xy2.y);

            if (vCut.lPath.Count >= 2)
            {
                int vxMin = int.MaxValue, vxMax = int.MinValue;
                for (int i = 0; i < vCut.lPath.Count; i++)
                {
                    Builder.Base.db.dbPath p = vCut.lPath[i] as Builder.Base.db.dbPath;
                    if (p == null || p.lPoints == null || p.lPoints.Count == 0) continue;
                    Builder.Base.db.dbPoints pt = p.lPoints[0] as Builder.Base.db.dbPoints;
                    if (pt == null || pt.xy == null) continue;
                    if (pt.xy.x < vxMin) vxMin = pt.xy.x;
                    if (pt.xy.x > vxMax) vxMax = pt.xy.x;
                }
                if (vxMax > vxMin) { minX = vxMin; maxX = vxMax; }
            }

            if (hCut.lPath.Count >= 2)
            {
                int hyMin = int.MaxValue, hyMax = int.MinValue;
                for (int i = 0; i < hCut.lPath.Count; i++)
                {
                    Builder.Base.db.dbPath p = hCut.lPath[i] as Builder.Base.db.dbPath;
                    if (p == null || p.lPoints == null || p.lPoints.Count == 0) continue;
                    Builder.Base.db.dbPoints pt = p.lPoints[0] as Builder.Base.db.dbPoints;
                    if (pt == null || pt.xy == null) continue;
                    if (pt.xy.y < hyMin) hyMin = pt.xy.y;
                    if (pt.xy.y > hyMax) hyMax = pt.xy.y;
                }
                if (hyMax > hyMin) { minY = hyMin; maxY = hyMax; }
            }

            if (maxX <= minX || maxY <= minY) return false;

            table.bBox.xy1.x = minX;
            table.bBox.xy1.y = minY;
            table.bBox.xy2.x = maxX;
            table.bBox.xy2.y = maxY;

            List<LabelBox> labels = new List<LabelBox>();
            List<int> heights = new List<int>();
            for (int i = 0; i < view.lLabel.Count; i++)
            {
                Builder.Base.db.dbLabel lbl = view.lLabel[i] as Builder.Base.db.dbLabel;
                if (lbl == null || string.IsNullOrWhiteSpace(lbl.label) || lbl.bBox == null) continue;
                int x1 = Math.Min(lbl.bBox.xy1.x, lbl.bBox.xy2.x);
                int x2 = Math.Max(lbl.bBox.xy1.x, lbl.bBox.xy2.x);
                int y1 = Math.Min(lbl.bBox.xy1.y, lbl.bBox.xy2.y);
                int y2 = Math.Max(lbl.bBox.xy1.y, lbl.bBox.xy2.y);
                int cx = (x1 + x2) / 2;
                int cy = (y1 + y2) / 2;
                if (cx < minX || cx > maxX || cy < minY || cy > maxY) continue;
                labels.Add(new LabelBox { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, CX = cx, CY = cy });
                int h = y2 - y1;
                if (h > 0) heights.Add(h);
            }
            if (labels.Count == 0) return false;

            int medianH = 80;
            if (heights.Count > 0)
            {
                heights.Sort();
                medianH = heights[heights.Count / 2];
                if (medianH < 20) medianH = 20;
                if (medianH > 500) medianH = 500;
            }

            int vecTol = Math.Max(15, medianH / 4);
            int flatTol = Math.Max(10, medianH / 6);
            int edgeMargin = Math.Max(20, medianH / 2);
            int dedupTol = Math.Max(15, medianH / 3);
            int vecDedupTol = Math.Max(20, medianH / 2);

            List<RulingSeg> hSegs = new List<RulingSeg>();
            List<RulingSeg> vSegs = new List<RulingSeg>();
            if (fpdfPage != IntPtr.Zero)
            {
                try
                {
                    CollectFoxitPageSegments(fpdfPage, minX, maxX, minY, maxY, flatTol, edgeMargin, hSegs, vSegs);
                }
                catch
                {
                    hSegs.Clear();
                    vSegs.Clear();
                }
            }
            if (hSegs.Count == 0 && vSegs.Count == 0 && view.lPath != null)
            {
                for (int i = 0; i < view.lPath.Count; i++)
                {
                    Builder.Base.db.dbPath path = view.lPath[i] as Builder.Base.db.dbPath;
                    if (path == null || path.lPoints == null || path.lPoints.Count < 2) continue;
                    int count = path.lPoints.Count;
                    for (int k = 0; k < count - 1; k++)
                    {
                        AddPathSegment(path.lPoints[k] as Builder.Base.db.dbPoints,
                            path.lPoints[k + 1] as Builder.Base.db.dbPoints,
                            minX, maxX, minY, maxY, flatTol, edgeMargin, hSegs, vSegs);
                    }
                    if (count >= 4)
                    {
                        AddPathSegment(path.lPoints[count - 1] as Builder.Base.db.dbPoints,
                            path.lPoints[0] as Builder.Base.db.dbPoints,
                            minX, maxX, minY, maxY, flatTol, edgeMargin, hSegs, vSegs);
                    }
                }
            }

            List<int> colBounds = null;
            if (optimizeVertical)
            {
                List<int> vecXs = ExtractVectorRulings(vSegs, maxY - minY, vecTol, vecDedupTol, 0.50);
                List<int> interiorXs = ComputeVerticalCuts(labels, vecXs, minX, maxX, minY, maxY, medianH);
                List<int> finalXs = BuildFinalCoords(minX, maxX, interiorXs, dedupTol);
                finalXs = StripEmptyBands(finalXs, labels, false);
                RebuildVerticalCuts(vCut, minY, maxY, finalXs);
                colBounds = finalXs;
            }
            else if (optimizeHorizontal)
            {
                if (vCut.lPath.Count > 2)
                {
                    colBounds = ExtractExistingCutCoords(vCut.lPath, false, minX, maxX, dedupTol);
                }
                else
                {
                    List<int> vecXs = ExtractVectorRulings(vSegs, maxY - minY, vecTol, vecDedupTol, 0.50);
                    List<int> interiorXs = ComputeVerticalCuts(labels, vecXs, minX, maxX, minY, maxY, medianH);
                    colBounds = BuildFinalCoords(minX, maxX, interiorXs, dedupTol);
                    colBounds = StripEmptyBands(colBounds, labels, false);
                }
            }

            if (optimizeHorizontal)
            {
                List<int> vecYs = ExtractVectorRulings(hSegs, maxX - minX, vecTol, vecDedupTol, 0.50);
                List<int> interiorYs = ComputeHorizontalCuts(labels, vecYs, colBounds, minY, maxY, medianH);
                List<int> finalYs = BuildFinalCoords(minY, maxY, interiorYs, dedupTol);
                finalYs = StripEmptyBands(finalYs, labels, true);
                RebuildHorizontalCuts(hCut, minX, maxX, finalYs);
            }

            return true;
        }

        private static void CollectFoxitPageSegments(
            IntPtr fpdfPage,
            int minX, int maxX, int minY, int maxY,
            int flatTol, int edgeMargin,
            List<RulingSeg> hSegs, List<RulingSeg> vSegs)
        {
            int objCount = pd0::Builder.PDF.Foxit.FPDFEdit.FPDFPage_CountObject(fpdfPage);
            for (int i = 0; i < objCount; i++)
            {
                IntPtr obj = pd0::Builder.PDF.Foxit.FPDFEdit.FPDFPage_GetObject(fpdfPage, i);
                if (obj == IntPtr.Zero) continue;
                CollectFoxitObjectSegments(obj, 1.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0, minX, maxX, minY, maxY, flatTol, edgeMargin, hSegs, vSegs);
            }
        }

        private static void CollectFoxitObjectSegments(
            IntPtr obj,
            double pa, double pb, double pc, double pd, double pe, double pf,
            int depth,
            int minX, int maxX, int minY, int maxY,
            int flatTol, int edgeMargin,
            List<RulingSeg> hSegs, List<RulingSeg> vSegs)
        {
            int objType = (int)pd0::Builder.PDF.Foxit.FPDFEdit.FPDFPageObj_GetType(obj);
            if (objType == 2)
            {
                double a = 1.0, b = 0.0, c = 0.0, d = 1.0, e = 0.0, f = 0.0;
                pd0::Builder.PDF.Foxit.FPDFEdit.FPDFPathObj_GetMatrix(obj, ref a, ref b, ref c, ref d, ref e, ref f);
                double ma = a * pa + b * pc;
                double mb = a * pb + b * pd;
                double mc = c * pa + d * pc;
                double md = c * pb + d * pd;
                double me = e * pa + f * pc + pe;
                double mf = e * pb + f * pd + pf;

                int count = pd0::Builder.PDF.Foxit.FPDFEdit.FPDFPathObj_CountPoints(obj);
                if (count < 2 || count > 2000) return;

                int[] xs = new int[count];
                int[] ys = new int[count];
                for (int k = 0; k < count; k++)
                {
                    double lx = pd0::Builder.PDF.Foxit.FPDFEdit.FPDFPathObj_GetPointX(obj, k);
                    double ly = pd0::Builder.PDF.Foxit.FPDFEdit.FPDFPathObj_GetPointY(obj, k);
                    xs[k] = (int)Math.Round((ma * lx + mc * ly + me) * 10.0);
                    ys[k] = (int)Math.Round((mb * lx + md * ly + mf) * 10.0);
                }
                for (int k = 0; k < count - 1; k++)
                {
                    AddSegmentCoords(xs[k], ys[k], xs[k + 1], ys[k + 1], minX, maxX, minY, maxY, flatTol, edgeMargin, hSegs, vSegs);
                }
                if (count >= 4)
                {
                    AddSegmentCoords(xs[count - 1], ys[count - 1], xs[0], ys[0], minX, maxX, minY, maxY, flatTol, edgeMargin, hSegs, vSegs);
                }
            }
            else if (objType == 5 && depth < 4)
            {
                double a = 1.0, b = 0.0, c = 0.0, d = 1.0, e = 0.0, f = 0.0;
                pd0::Builder.PDF.Foxit.FPDFEdit.FPDFFormObj_GetMatrix(obj, ref a, ref b, ref c, ref d, ref e, ref f);
                double ma = a * pa + b * pc;
                double mb = a * pb + b * pd;
                double mc = c * pa + d * pc;
                double md = c * pb + d * pd;
                double me = e * pa + f * pc + pe;
                double mf = e * pb + f * pd + pf;

                int subCount = pd0::Builder.PDF.Foxit.FPDFEdit.FPDFFormObj_CountSubObjects(obj);
                for (int i = 0; i < subCount; i++)
                {
                    IntPtr sub = pd0::Builder.PDF.Foxit.FPDFEdit.FPDFFormObj_GetSubObject(obj, i);
                    if (sub == IntPtr.Zero) continue;
                    CollectFoxitObjectSegments(sub, ma, mb, mc, md, me, mf, depth + 1, minX, maxX, minY, maxY, flatTol, edgeMargin, hSegs, vSegs);
                }
            }
        }

        private static void AddPathSegment(
            Builder.Base.db.dbPoints a, Builder.Base.db.dbPoints b,
            int minX, int maxX, int minY, int maxY,
            int flatTol, int edgeMargin,
            List<RulingSeg> hSegs, List<RulingSeg> vSegs)
        {
            if (a == null || b == null || a.xy == null || b.xy == null) return;
            AddSegmentCoords(a.xy.x, a.xy.y, b.xy.x, b.xy.y, minX, maxX, minY, maxY, flatTol, edgeMargin, hSegs, vSegs);
        }

        private static void AddSegmentCoords(
            int x1, int y1, int x2, int y2,
            int minX, int maxX, int minY, int maxY,
            int flatTol, int edgeMargin,
            List<RulingSeg> hSegs, List<RulingSeg> vSegs)
        {
            if (x1 == x2 && y1 == y2) return;

            if (Math.Abs(y1 - y2) <= flatTol)
            {
                int midY = (y1 + y2) / 2;
                if (midY > minY + edgeMargin && midY < maxY - edgeMargin)
                {
                    int s = Math.Max(minX, Math.Min(x1, x2));
                    int e = Math.Min(maxX, Math.Max(x1, x2));
                    if (e > s) hSegs.Add(new RulingSeg { Coord = midY, Start = s, End = e });
                }
            }
            else if (Math.Abs(x1 - x2) <= flatTol)
            {
                int midX = (x1 + x2) / 2;
                if (midX > minX + edgeMargin && midX < maxX - edgeMargin)
                {
                    int s = Math.Max(minY, Math.Min(y1, y2));
                    int e = Math.Min(maxY, Math.Max(y1, y2));
                    if (e > s) vSegs.Add(new RulingSeg { Coord = midX, Start = s, End = e });
                }
            }
        }

        private static List<int> ExtractVectorRulings(
            List<RulingSeg> segs, int totalSpan, int clusterTol, int dedupTol, double minCoverage)
        {
            List<int> result = new List<int>();
            if (segs.Count == 0 || totalSpan <= 0) return result;

            segs.Sort((a, b) => a.Coord.CompareTo(b.Coord));

            int i = 0;
            while (i < segs.Count)
            {
                List<RulingSeg> cluster = new List<RulingSeg>();
                double sumW = 0, sumCW = 0;
                double mean = segs[i].Coord;

                while (i < segs.Count && Math.Abs(segs[i].Coord - mean) <= clusterTol)
                {
                    RulingSeg seg = segs[i];
                    cluster.Add(seg);
                    double w = Math.Max(1, seg.End - seg.Start);
                    sumW += w;
                    sumCW += seg.Coord * w;
                    mean = sumCW / sumW;
                    i++;
                }

                cluster.Sort((a, b) => a.Start.CompareTo(b.Start));
                int curS = cluster[0].Start;
                int curE = cluster[0].End;
                long covered = 0;
                for (int k = 1; k < cluster.Count; k++)
                {
                    if (cluster[k].Start <= curE + clusterTol)
                    {
                        if (cluster[k].End > curE) curE = cluster[k].End;
                    }
                    else
                    {
                        covered += (curE - curS);
                        curS = cluster[k].Start;
                        curE = cluster[k].End;
                    }
                }
                covered += (curE - curS);

                if (covered >= totalSpan * minCoverage)
                {
                    result.Add((int)Math.Round(mean));
                }
            }

            result.Sort();
            List<int> dedup = new List<int>();
            for (int k = 0; k < result.Count; k++)
            {
                if (dedup.Count == 0 || result[k] - dedup[dedup.Count - 1] >= dedupTol)
                {
                    dedup.Add(result[k]);
                }
                else
                {
                    dedup[dedup.Count - 1] = (dedup[dedup.Count - 1] + result[k]) / 2;
                }
            }
            return dedup;
        }

        private static List<Interval> BuildTextRowBands(List<LabelBox> labels, int bandMinY, int bandMaxY)
        {
            List<Interval> raw = new List<Interval>();
            for (int i = 0; i < labels.Count; i++)
            {
                LabelBox lb = labels[i];
                if (lb.CY < bandMinY || lb.CY > bandMaxY) continue;
                int h = lb.Y2 - lb.Y1;
                int shrink = Math.Max(1, (int)Math.Round(0.12 * h));
                int sy1 = lb.Y1 + shrink;
                int sy2 = lb.Y2 - shrink;
                if (sy2 < sy1) { sy1 = lb.CY; sy2 = lb.CY; }
                raw.Add(new Interval { Min = sy1, Max = sy2 });
            }

            List<Interval> merged = new List<Interval>();
            if (raw.Count == 0) return merged;
            raw.Sort((a, b) => a.Min.CompareTo(b.Min));

            Interval cur = raw[0];
            for (int i = 1; i < raw.Count; i++)
            {
                if (raw[i].Min <= cur.Max)
                {
                    if (raw[i].Max > cur.Max) cur.Max = raw[i].Max;
                }
                else
                {
                    merged.Add(cur);
                    cur = raw[i];
                }
            }
            merged.Add(cur);
            return merged;
        }

        private static List<int> ExtractExistingCutCoords(System.Collections.ArrayList pathList, bool isHorizontal, int minBound, int maxBound, int dedupTol)
        {
            List<int> interior = new List<int>();
            for (int i = 0; i < pathList.Count; i++)
            {
                Builder.Base.db.dbPath p = pathList[i] as Builder.Base.db.dbPath;
                if (p == null || p.lPoints == null || p.lPoints.Count == 0) continue;
                Builder.Base.db.dbPoints pt = p.lPoints[0] as Builder.Base.db.dbPoints;
                if (pt == null || pt.xy == null) continue;
                interior.Add(isHorizontal ? pt.xy.y : pt.xy.x);
            }
            return BuildFinalCoords(minBound, maxBound, interior, dedupTol);
        }

        private static int BandGap(RowBand upper, RowBand lower)
        {
            return Math.Max(0, upper.Min - lower.Max);
        }

        private static bool IsContinuationOf(RowBand child, RowBand parent)
        {
            return child.ColCount > 0
                && child.ColCount < parent.ColCount
                && (child.ColMask & ~parent.ColMask) == 0UL
                && (child.ColCount == 1 || child.ColCount * 2 <= parent.ColCount);
        }

        private static List<RowBand> GroupLogicalRows(
            List<LabelBox> labels, List<int> colBounds, int bandMinY, int bandMaxY, int medianH)
        {
            List<Interval> raw = BuildTextRowBands(labels, bandMinY, bandMaxY);
            List<RowBand> bands = new List<RowBand>(raw.Count);
            if (raw.Count == 0) return bands;

            // Visual top-to-bottom order (descending Y in PDF Y-up coordinates)
            raw.Sort((a, b) => b.Max.CompareTo(a.Max));

            int numCols = (colBounds != null && colBounds.Count >= 2) ? colBounds.Count - 1 : 0;
            for (int r = 0; r < raw.Count; r++)
            {
                ulong mask = 0UL;
                int count = 0;
                int rMin = int.MaxValue;
                int rMax = int.MinValue;
                for (int i = 0; i < labels.Count; i++)
                {
                    LabelBox lb = labels[i];
                    if (lb.CY < bandMinY || lb.CY > bandMaxY) continue;
                    if (lb.CY < raw[r].Min || lb.CY > raw[r].Max) continue;
                    if (lb.Y1 < rMin) rMin = lb.Y1;
                    if (lb.Y2 > rMax) rMax = lb.Y2;
                    if (numCols >= 1 && numCols <= 64)
                    {
                        for (int c = 0; c < numCols; c++)
                        {
                            bool inCol = lb.CX >= colBounds[c] && (c == numCols - 1 ? lb.CX <= colBounds[c + 1] : lb.CX < colBounds[c + 1]);
                            if (inCol)
                            {
                                ulong bit = 1UL << c;
                                if ((mask & bit) == 0UL)
                                {
                                    mask |= bit;
                                    count++;
                                }
                                break;
                            }
                        }
                    }
                }
                bands.Add(new RowBand
                {
                    Min = (rMin <= rMax) ? rMin : raw[r].Min,
                    Max = (rMin <= rMax) ? rMax : raw[r].Max,
                    ColMask = mask,
                    ColCount = count
                });
            }

            if (numCols >= 2 && numCols <= 64 && bands.Count >= 2)
            {
                int maxWrapGap = Math.Max(30, (int)Math.Round(medianH * 1.50));

                // Pass 1: top-to-bottom continuation merge
                List<RowBand> pass1 = new List<RowBand>(bands.Count);
                pass1.Add(bands[0]);
                for (int i = 1; i < bands.Count; i++)
                {
                    RowBand prev = pass1[pass1.Count - 1];
                    RowBand cur = bands[i];
                    int gapPrev = BandGap(prev, cur);
                    bool canPrev = IsContinuationOf(cur, prev) && gapPrev <= maxWrapGap;
                    bool preferNext = false;
                    if (canPrev && i + 1 < bands.Count)
                    {
                        RowBand next = bands[i + 1];
                        int gapNext = BandGap(cur, next);
                        if (IsContinuationOf(cur, next) && gapNext <= maxWrapGap && gapNext * 100 < gapPrev * 80)
                        {
                            preferNext = true;
                        }
                    }
                    if (canPrev && !preferNext)
                    {
                        prev.Min = Math.Min(prev.Min, cur.Min);
                        prev.Max = Math.Max(prev.Max, cur.Max);
                        pass1[pass1.Count - 1] = prev;
                    }
                    else
                    {
                        pass1.Add(cur);
                    }
                }

                // Pass 2: bottom-to-top continuation merge
                List<RowBand> pass2 = new List<RowBand>(pass1.Count);
                pass2.Add(pass1[pass1.Count - 1]);
                for (int i = pass1.Count - 2; i >= 0; i--)
                {
                    RowBand below = pass2[pass2.Count - 1];
                    RowBand cur = pass1[i];
                    int gapBelow = BandGap(cur, below);
                    if (IsContinuationOf(cur, below) && gapBelow <= maxWrapGap)
                    {
                        below.Min = Math.Min(below.Min, cur.Min);
                        below.Max = Math.Max(below.Max, cur.Max);
                        pass2[pass2.Count - 1] = below;
                    }
                    else
                    {
                        pass2.Add(cur);
                    }
                }
                pass2.Reverse();
                bands = pass2;
            }

            // Pass 3: gap-bimodality merge (tight intra-cell leading vs wider inter-row gap)
            if (bands.Count >= 3)
            {
                int[] gaps = new int[bands.Count - 1];
                int[] sorted = new int[bands.Count - 1];
                for (int i = 0; i < gaps.Length; i++)
                {
                    int g = BandGap(bands[i], bands[i + 1]);
                    gaps[i] = g;
                    sorted[i] = g;
                }
                Array.Sort(sorted);

                int maxTight = (int)Math.Round(medianH * 0.55);
                int maxNormal = (int)Math.Round(medianH * 2.20);
                int minJump = Math.Max(15, (int)Math.Round(medianH * 0.25));
                int bestJ = -1;
                int bestJump = 0;
                for (int j = 0; j < sorted.Length - 1; j++)
                {
                    if (sorted[j] > maxTight) continue;
                    if (sorted[j + 1] > maxNormal) continue;
                    int jump = sorted[j + 1] - sorted[j];
                    if (jump < minJump) continue;
                    if (sorted[j + 1] * 100 < Math.Max(1, sorted[j]) * 165) continue;
                    if (jump > bestJump)
                    {
                        bestJump = jump;
                        bestJ = j;
                    }
                }

                if (bestJ >= 0)
                {
                    double threshold = (sorted[bestJ] + sorted[bestJ + 1]) / 2.0;
                    int maxSingleLineH = (int)Math.Round(medianH * 1.65);
                    List<RowBand> merged = new List<RowBand>(bands.Count);
                    RowBand cur = bands[0];
                    for (int i = 0; i < gaps.Length; i++)
                    {
                        RowBand next = bands[i + 1];
                        if (gaps[i] < threshold
                            && (cur.Max - cur.Min) <= maxSingleLineH
                            && (next.Max - next.Min) <= maxSingleLineH)
                        {
                            cur.Min = Math.Min(cur.Min, next.Min);
                            cur.Max = Math.Max(cur.Max, next.Max);
                            cur.ColMask |= next.ColMask;
                        }
                        else
                        {
                            merged.Add(cur);
                            cur = next;
                        }
                    }
                    merged.Add(cur);
                    bands = merged;
                }
            }

            return bands;
        }

        private static List<int> ComputeHorizontalCuts(
            List<LabelBox> labels, List<int> vecYs, List<int> colBounds, int minY, int maxY, int medianH)
        {
            List<Interval> allRows = BuildTextRowBands(labels, minY, maxY);
            List<int> keptVecYs = new List<int>();
            for (int i = 0; i < vecYs.Count; i++)
            {
                int vy = vecYs[i];
                bool bisects = false;
                for (int k = 0; k < allRows.Count; k++)
                {
                    if (vy > allRows[k].Min && vy < allRows[k].Max)
                    {
                        bisects = true;
                        break;
                    }
                }
                if (!bisects) keptVecYs.Add(vy);
            }

            List<int> secBounds = new List<int>(keptVecYs.Count + 2);
            secBounds.Add(minY);
            secBounds.AddRange(keptVecYs);
            secBounds.Add(maxY);

            int secCount = secBounds.Count - 1;
            List<RowBand>[] secLogical = new List<RowBand>[secCount];
            for (int i = 0; i < secCount; i++)
            {
                secLogical[i] = GroupLogicalRows(labels, colBounds, secBounds[i], secBounds[i + 1], medianH);
            }

            List<int> cuts = new List<int>(keptVecYs);
            if (keptVecYs.Count == 0)
            {
                List<RowBand> rows = secLogical[0];
                for (int k = 0; k < rows.Count - 1; k++)
                {
                    cuts.Add((rows[k].Min + rows[k + 1].Max) / 2);
                }
                return cuts;
            }

            int maxLogical = 0;
            List<int> nonEmptyCounts = new List<int>();
            List<int> nonEmptyHeights = new List<int>();
            for (int i = 0; i < secCount; i++)
            {
                int rc = secLogical[i].Count;
                if (rc > 0)
                {
                    if (rc > maxLogical) maxLogical = rc;
                    nonEmptyCounts.Add(rc);
                    nonEmptyHeights.Add(secBounds[i + 1] - secBounds[i]);
                }
            }

            int medianLogical = 0;
            if (nonEmptyCounts.Count > 0)
            {
                nonEmptyCounts.Sort();
                medianLogical = nonEmptyCounts[nonEmptyCounts.Count / 2];
            }

            int medianSecH = 0;
            if (nonEmptyHeights.Count > 0)
            {
                nonEmptyHeights.Sort();
                medianSecH = nonEmptyHeights[nonEmptyHeights.Count / 2];
            }

            bool isRowRuled = (keptVecYs.Count >= 2 && medianLogical <= 2) || (keptVecYs.Count == 1 && maxLogical <= 2);
            int twoRowMinGap = (int)Math.Round(medianH * 0.65);

            for (int i = 0; i < secCount; i++)
            {
                List<RowBand> rows = secLogical[i];
                if (rows.Count <= 1) continue;

                bool shouldSplit;
                if (isRowRuled)
                {
                    shouldSplit = (rows.Count >= 4 && medianSecH > 0 && (secBounds[i + 1] - secBounds[i]) >= medianSecH * 3);
                }
                else
                {
                    if (rows.Count >= 3) shouldSplit = true;
                    else shouldSplit = (BandGap(rows[0], rows[1]) > twoRowMinGap);
                }

                if (shouldSplit)
                {
                    for (int k = 0; k < rows.Count - 1; k++)
                    {
                        cuts.Add((rows[k].Min + rows[k + 1].Max) / 2);
                    }
                }
            }
            return cuts;
        }

        private static List<int> ComputeVerticalCuts(
            List<LabelBox> labels, List<int> vecXs, int minX, int maxX, int minY, int maxY, int medianH)
        {
            if (vecXs.Count >= 2)
            {
                return new List<int>(vecXs);
            }

            List<int> cuts = new List<int>(vecXs);
            List<int> bounds = new List<int>(vecXs.Count + 2);
            bounds.Add(minX);
            bounds.AddRange(vecXs);
            bounds.Add(maxX);

            int wordMergeGap = Math.Max(25, (int)Math.Round(medianH * 0.72));
            int baseMinGutter = Math.Max(35, (int)Math.Round(medianH * 0.75));
            int fewRowMinGutter = Math.Max(45, (int)Math.Round(medianH * 0.90));
            int relaxMinGutter = Math.Max(55, (int)Math.Round(medianH * 1.00));

            for (int b = 0; b < bounds.Count - 1; b++)
            {
                int bMinX = bounds[b];
                int bMaxX = bounds[b + 1];
                List<LabelBox> bandLabels = new List<LabelBox>();
                for (int i = 0; i < labels.Count; i++)
                {
                    if (labels[i].CX >= bMinX && labels[i].CX <= bMaxX)
                    {
                        bandLabels.Add(labels[i]);
                    }
                }
                if (bandLabels.Count == 0) continue;

                List<Interval> rows = BuildTextRowBands(bandLabels, minY, maxY);
                int strictMinGutter = (rows.Count <= 3) ? fewRowMinGutter : baseMinGutter;
                List<SweepEvent> events = new List<SweepEvent>();
                int textMinX = int.MaxValue;
                int textMaxX = int.MinValue;

                for (int r = 0; r < rows.Count; r++)
                {
                    List<LabelBox> rowLabels = new List<LabelBox>();
                    for (int i = 0; i < bandLabels.Count; i++)
                    {
                        if (bandLabels[i].CY >= rows[r].Min && bandLabels[i].CY <= rows[r].Max)
                        {
                            rowLabels.Add(bandLabels[i]);
                        }
                    }
                    if (rowLabels.Count == 0) continue;
                    rowLabels.Sort((a, c) => a.X1.CompareTo(c.X1));

                    int px1 = Math.Max(bMinX, rowLabels[0].X1);
                    int px2 = Math.Min(bMaxX, rowLabels[0].X2);
                    for (int i = 1; i < rowLabels.Count; i++)
                    {
                        int nx1 = Math.Max(bMinX, rowLabels[i].X1);
                        int nx2 = Math.Min(bMaxX, rowLabels[i].X2);
                        if (nx2 < nx1) continue;
                        if (nx1 <= px2 + wordMergeGap)
                        {
                            if (nx2 > px2) px2 = nx2;
                        }
                        else
                        {
                            if (px2 > px1)
                            {
                                events.Add(new SweepEvent { X = px1, Delta = 1 });
                                events.Add(new SweepEvent { X = px2, Delta = -1 });
                                if (px1 < textMinX) textMinX = px1;
                                if (px2 > textMaxX) textMaxX = px2;
                            }
                            px1 = nx1;
                            px2 = nx2;
                        }
                    }
                    if (px2 > px1)
                    {
                        events.Add(new SweepEvent { X = px1, Delta = 1 });
                        events.Add(new SweepEvent { X = px2, Delta = -1 });
                        if (px1 < textMinX) textMinX = px1;
                        if (px2 > textMaxX) textMaxX = px2;
                    }
                }

                if (events.Count == 0 || textMaxX <= textMinX) continue;
                events.Sort((a, c) =>
                {
                    int cmp = a.X.CompareTo(c.X);
                    return cmp != 0 ? cmp : c.Delta.CompareTo(a.Delta);
                });

                List<int> bandCuts = FindGutters(events, textMinX, textMaxX, 0, strictMinGutter);
                if (bandCuts.Count == 0 && rows.Count >= 4)
                {
                    bandCuts = FindGutters(events, textMinX, textMaxX, 1, relaxMinGutter);
                }
                cuts.AddRange(bandCuts);
            }

            return cuts;
        }

        private static List<int> FindGutters(List<SweepEvent> events, int textMinX, int textMaxX, int maxOcc, int minWidth)
        {
            List<int> result = new List<int>();
            int occ = 0;
            bool inGutter = false;
            int gStart = 0;

            for (int i = 0; i < events.Count; i++)
            {
                int x = events[i].X;
                if (inGutter && x > gStart)
                {
                    // still inside same span until next state change
                }
                occ += events[i].Delta;
                bool isGapNow = (occ <= maxOcc && x > textMinX && x < textMaxX);
                if (!inGutter && isGapNow)
                {
                    inGutter = true;
                    gStart = x;
                }
                else if (inGutter && !isGapNow)
                {
                    int gEnd = x;
                    inGutter = false;
                    if (gEnd > gStart && (gEnd - gStart) >= minWidth)
                    {
                        result.Add((gStart + gEnd) / 2);
                    }
                }
            }
            return result;
        }

        private static List<int> BuildFinalCoords(int minBound, int maxBound, List<int> interior, int dedupTol)
        {
            interior.Sort();
            List<int> finalList = new List<int>();
            finalList.Add(minBound);
            for (int i = 0; i < interior.Count; i++)
            {
                int c = interior[i];
                if (c <= minBound + dedupTol || c >= maxBound - dedupTol) continue;
                if (c - finalList[finalList.Count - 1] < dedupTol) continue;
                finalList.Add(c);
            }
            finalList.Add(maxBound);
            return finalList;
        }

        private static List<int> StripEmptyBands(List<int> coords, List<LabelBox> labels, bool isHorizontal)
        {
            bool changed = true;
            while (changed && coords.Count > 2)
            {
                changed = false;
                for (int i = 0; i < coords.Count - 1; i++)
                {
                    int lo = coords[i];
                    int hi = coords[i + 1];
                    bool hasLabel = false;
                    for (int k = 0; k < labels.Count; k++)
                    {
                        int c = isHorizontal ? labels[k].CY : labels[k].CX;
                        if (c >= lo && c < hi)
                        {
                            hasLabel = true;
                            break;
                        }
                    }
                    if (!hasLabel)
                    {
                        if (i > 0) coords.RemoveAt(i);
                        else coords.RemoveAt(i + 1);
                        changed = true;
                        break;
                    }
                }
            }
            return coords;
        }

        private static void RebuildHorizontalCuts(Builder.Base.db.dbHCut hCut, int minX, int maxX, List<int> ys)
        {
            hCut.lPath.Clear();
            for (int i = 0; i < ys.Count; i++)
            {
                Builder.Base.db.dbPath p = Builder.Base.db.dbPath.Create(hCut.lPath);
                Builder.Base.db.dbPoints p1 = Builder.Base.db.dbPoints.Create(p.lPoints);
                p1.xy.x = minX;
                p1.xy.y = ys[i];
                Builder.Base.db.dbPoints p2 = Builder.Base.db.dbPoints.Create(p.lPoints);
                p2.xy.x = maxX;
                p2.xy.y = ys[i];
            }
        }

        private static void RebuildVerticalCuts(Builder.Base.db.dbVCut vCut, int minY, int maxY, List<int> xs)
        {
            vCut.lPath.Clear();
            for (int i = 0; i < xs.Count; i++)
            {
                Builder.Base.db.dbPath p = Builder.Base.db.dbPath.Create(vCut.lPath);
                Builder.Base.db.dbPoints p1 = Builder.Base.db.dbPoints.Create(p.lPoints);
                p1.xy.x = xs[i];
                p1.xy.y = minY;
                Builder.Base.db.dbPoints p2 = Builder.Base.db.dbPoints.Create(p.lPoints);
                p2.xy.x = xs[i];
                p2.xy.y = maxY;
            }
        }
    }
#endif

#if PATCH_GRID_DOUBLE_BUFFER || PATCH_SCRATCHPAD_DELETE_COL || PATCH_SCRATCHPAD_HIDE_PINGROUP || PATCH_TABLE_AUTO_WIDTH || PATCH_FOOTPRINT_LAYOUT || PATCH_CANVAS_DOUBLE_BUFFER || PATCH_LOCALIZATION
    public static class DoubleBufferPatch
    {
#if PATCH_GRID_DOUBLE_BUFFER
        private static readonly PropertyInfo _doubleBufferedProp =
            typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic);
#endif
        private static readonly ConditionalWeakTable<Control, object> _seen =
            new ConditionalWeakTable<Control, object>();
        private static readonly object _marker = new object();
        private static int _installed;

        [ModuleInitializer]
        public static void Install()
        {
            if (Interlocked.Exchange(ref _installed, 1) != 0) return;
            try
            {
#if PATCH_LOCALIZATION
                LocalizationPatch.Initialize();
#endif
                Application.Idle += OnApplicationIdle;
                ApplyToOpenForms();
            }
            catch { }
        }

        private static void OnApplicationIdle(object sender, EventArgs e)
        {
            ApplyToOpenForms();
#if PATCH_LOCALIZATION
            LocalizationPatch.FlushMissingIfDirty();
#endif
        }

        public static void ApplyToOpenForms()
        {
            try
            {
                FormCollection forms = Application.OpenForms;
                for (int i = 0; i < forms.Count; i++)
                {
                    Form f = forms[i];
                    if (f == null || f.IsDisposed) continue;
                    if (f.MainMenuStrip != null)
                    {
#if PATCH_SCRATCHPAD_DELETE_COL
                        ScratchPadPatch.PatchToolStrip(f.MainMenuStrip);
#endif
#if PATCH_LOCALIZATION
                        LocalizationPatch.TranslateToolStrip(f.MainMenuStrip);
#endif
                    }
                    EnsurePatched(f);
#if PATCH_SCRATCHPAD_HIDE_PINGROUP || PATCH_TABLE_AUTO_WIDTH
                    ScratchPadPatch.EnsurePatched(f);
#endif
#if PATCH_FOOTPRINT_LAYOUT
                    FootprintLayoutPatch.EnsurePatched(f);
#endif
#if PATCH_CANVAS_DOUBLE_BUFFER
                    CanvasDoubleBufferPatch.EnsurePatched(f);
#endif
                    if (f.IsMdiContainer)
                    {
                        Form[] children = f.MdiChildren;
                        for (int k = 0; k < children.Length; k++)
                        {
                            Form child = children[k];
                            if (child != null && !child.IsDisposed)
                            {
                                if (child.MainMenuStrip != null)
                                {
#if PATCH_SCRATCHPAD_DELETE_COL
                                    ScratchPadPatch.PatchToolStrip(child.MainMenuStrip);
#endif
#if PATCH_LOCALIZATION
                                    LocalizationPatch.TranslateToolStrip(child.MainMenuStrip);
#endif
                                }
                                EnsurePatched(child);
#if PATCH_SCRATCHPAD_HIDE_PINGROUP || PATCH_TABLE_AUTO_WIDTH
                                ScratchPadPatch.EnsurePatched(child);
#endif
#if PATCH_FOOTPRINT_LAYOUT
                                FootprintLayoutPatch.EnsurePatched(child);
#endif
#if PATCH_CANVAS_DOUBLE_BUFFER
                                CanvasDoubleBufferPatch.EnsurePatched(child);
#endif
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private static void EnsurePatched(Control root)
        {
            if (root == null || root.IsDisposed) return;
            object dummy;
            if (_seen.TryGetValue(root, out dummy)) return;
            _seen.Add(root, _marker);

#if PATCH_LOCALIZATION
            LocalizationPatch.TranslateControl(root);
#endif
            try { root.ControlAdded += OnControlAdded; } catch { }
            try
            {
                if (root.ContextMenuStrip != null)
                {
#if PATCH_SCRATCHPAD_DELETE_COL
                    ScratchPadPatch.PatchToolStrip(root.ContextMenuStrip);
#endif
#if PATCH_LOCALIZATION
                    LocalizationPatch.TranslateToolStrip(root.ContextMenuStrip);
#endif
                }
                root.ContextMenuStripChanged += OnContextMenuStripChanged;
                ToolStrip ts = root as ToolStrip;
                if (ts != null)
                {
#if PATCH_SCRATCHPAD_DELETE_COL
                    ScratchPadPatch.PatchToolStrip(ts);
#endif
#if PATCH_LOCALIZATION
                    LocalizationPatch.TranslateToolStrip(ts);
#endif
                }
            }
            catch { }

#if PATCH_GRID_DOUBLE_BUFFER
            if (_doubleBufferedProp != null && ShouldDoubleBuffer(root))
            {
                try
                {
                    if (!(bool)_doubleBufferedProp.GetValue(root))
                    {
                        _doubleBufferedProp.SetValue(root, true);
                    }
                }
                catch { }
            }
#endif

            try
            {
                Control.ControlCollection children = root.Controls;
                for (int i = 0; i < children.Count; i++)
                {
                    EnsurePatched(children[i]);
                }
            }
            catch { }
        }

        private static void OnControlAdded(object sender, ControlEventArgs e)
        {
            if (e != null && e.Control != null)
            {
                EnsurePatched(e.Control);
            }
        }

        private static void OnContextMenuStripChanged(object sender, EventArgs e)
        {
            Control c = sender as Control;
            if (c != null && c.ContextMenuStrip != null)
            {
#if PATCH_SCRATCHPAD_DELETE_COL
                ScratchPadPatch.PatchToolStrip(c.ContextMenuStrip);
#endif
#if PATCH_LOCALIZATION
                LocalizationPatch.TranslateToolStrip(c.ContextMenuStrip);
#endif
            }
        }

#if PATCH_GRID_DOUBLE_BUFFER
        private static bool ShouldDoubleBuffer(Control c)
        {
            return (c is DataGridView) || (c is ListView);
        }
#endif
    }
#endif

#if PATCH_SCRATCHPAD_DELETE_COL || PATCH_SCRATCHPAD_HIDE_PINGROUP || PATCH_TABLE_AUTO_WIDTH
    public static class ScratchPadPatch
    {
        private const int ScratchPadTypeToken = 0x020001DD;
        private const int ScratchPadGridFieldToken = 0x04000AC0;
        private static readonly object _marker = new object();

#if PATCH_TABLE_AUTO_WIDTH
        private const int SymbolViewTypeToken = 0x020002B8;
        private const int SymbolViewGridFieldToken = 0x04001203;
#endif
#if PATCH_SCRATCHPAD_DELETE_COL || PATCH_SCRATCHPAD_HIDE_PINGROUP
        private const string PinGroupPropertyName = "PDF_PinGroup";
        private static readonly string[] NegatePropKeys = new string[] { "CellsToNegate", "CELLS_TO_NEGATE" };
#endif
#if PATCH_SCRATCHPAD_DELETE_COL
        private const int SaveUndoMethodToken = 0x0600134C;
        private const int AfterChangeMethodToken = 0x06001345;
        private const int DeleteColHandlerA = 0x060011E6;
        private const int DeleteColHandlerB = 0x0600135F;
        private const int DeleteColHandlerC = 0x06001DE9;

        private static readonly PropertyInfo _eventsProp =
            typeof(Component).GetProperty("Events", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo _clickEventKeyField =
            typeof(ToolStripItem).GetField("s_clickEvent", BindingFlags.Static | BindingFlags.NonPublic)
            ?? typeof(ToolStripItem).GetField("EventClick", BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly ConditionalWeakTable<ToolStripItem, object> _patchedItems =
            new ConditionalWeakTable<ToolStripItem, object>();
#endif
#if PATCH_SCRATCHPAD_HIDE_PINGROUP
        private static bool AlignScratchPadTableColumns(DataGridView grid)
        {
            if (grid == null || grid.IsDisposed || grid.AutoGenerateColumns || grid.Columns.Count == 0)
                return false;
            if (!string.Equals(grid.Columns[0].DataPropertyName, PinGroupPropertyName, StringComparison.OrdinalIgnoreCase))
                return false;

            DataTable dt = grid.DataSource as DataTable;
            if (dt == null || dt.Columns.Count == 0)
                return false;

            int boundCount = 0;
            while (boundCount < grid.Columns.Count && !string.IsNullOrEmpty(grid.Columns[boundCount].DataPropertyName))
            {
                boundCount++;
            }
            if (boundCount == 0) return false;

            bool aligned = dt.Columns.Count >= boundCount;
            if (aligned)
            {
                for (int i = 0; i < boundCount; i++)
                {
                    if (!string.Equals(dt.Columns[i].ColumnName, grid.Columns[i].DataPropertyName, StringComparison.OrdinalIgnoreCase))
                    {
                        aligned = false;
                        break;
                    }
                }
            }
            if (aligned) return false;

            bool anyMatch = false;
            for (int i = 0; i < boundCount; i++)
            {
                if (dt.Columns.Contains(grid.Columns[i].DataPropertyName))
                {
                    anyMatch = true;
                    break;
                }
            }
            if (!anyMatch) return false;

            Dictionary<string, int> oldOrd = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < dt.Columns.Count; i++)
            {
                oldOrd[dt.Columns[i].ColumnName] = i;
            }

            for (int i = 0; i < boundCount; i++)
            {
                string prop = grid.Columns[i].DataPropertyName;
                DataColumn dc = dt.Columns.Contains(prop) ? dt.Columns[prop] : dt.Columns.Add(prop, typeof(string));
                if (dc.Ordinal != i) dc.SetOrdinal(i);
            }

            Dictionary<int, int> ordMap = new Dictionary<int, int>();
            foreach (KeyValuePair<string, int> kv in oldOrd)
            {
                DataColumn dc = dt.Columns[kv.Key];
                if (dc != null) ordMap[kv.Value] = dc.Ordinal;
            }

            for (int k = 0; k < NegatePropKeys.Length; k++)
            {
                string key = NegatePropKeys[k];
                Dictionary<int, List<int>> neg = dt.ExtendedProperties[key] as Dictionary<int, List<int>>;
                if (neg == null) continue;
                Dictionary<int, List<int>> updated = new Dictionary<int, List<int>>();
                foreach (KeyValuePair<int, List<int>> kv in neg)
                {
                    int newKey;
                    if (ordMap.TryGetValue(kv.Key, out newKey))
                        updated[newKey] = kv.Value;
                }
                dt.ExtendedProperties[key] = updated;
            }

            return true;
        }
#endif

#if PATCH_SCRATCHPAD_HIDE_PINGROUP || PATCH_TABLE_AUTO_WIDTH
        private sealed class GridLayoutState
        {
#if PATCH_TABLE_AUTO_WIDTH
            public object LastSizedDataSource;
            public int LastSizedRowCount;
            public bool HasSizedOnce;
            public bool Applying;
            public bool ApplyMinHeaderFloor;
            public readonly HashSet<int> ExpandedHiddenCols = new HashSet<int>();
#endif
            public bool IsScratchPad;
        }

        private static readonly ConditionalWeakTable<Form, object> _patchedForms =
            new ConditionalWeakTable<Form, object>();
        private static readonly ConditionalWeakTable<DataGridView, GridLayoutState> _gridStates =
            new ConditionalWeakTable<DataGridView, GridLayoutState>();

        public static void EnsurePatched(Form form)
        {
            if (form == null || form.IsDisposed) return;
            try
            {
                int tok = form.GetType().MetadataToken;
                bool isScratchPad;
                int fieldToken;
                if (tok == ScratchPadTypeToken)
                {
                    isScratchPad = true;
                    fieldToken = ScratchPadGridFieldToken;
                }
#if PATCH_TABLE_AUTO_WIDTH
                else if (tok == SymbolViewTypeToken)
                {
                    isScratchPad = false;
                    fieldToken = SymbolViewGridFieldToken;
                }
#endif
                else
                {
                    return;
                }

                object dummy;
                if (_patchedForms.TryGetValue(form, out dummy)) return;
                _patchedForms.Add(form, _marker);

                DataGridView grid = GetGridByToken(form, fieldToken);
                if (grid == null || grid.IsDisposed) return;

                GridLayoutState state = _gridStates.GetOrCreateValue(grid);
                state.IsScratchPad = isScratchPad;
#if PATCH_TABLE_AUTO_WIDTH
                state.ApplyMinHeaderFloor = true;
#endif

                grid.DataSourceChanged += OnGridDataChanged;
                grid.DataBindingComplete += OnGridDataBindingComplete;
#if PATCH_TABLE_AUTO_WIDTH
                grid.ColumnStateChanged += OnGridColumnStateChanged;
                if (isScratchPad)
                {
                    HookHeaderDropdownCombos(grid);
                    grid.ControlAdded += OnGridControlAdded;
                }
#endif
                ApplyGridLayout(grid, false, isScratchPad);
            }
            catch { }
        }

        private static DataGridView GetGridByToken(Form form, int fieldToken)
        {
            try
            {
                FieldInfo gridField = form.GetType().Module.ResolveField(fieldToken);
                return gridField != null ? gridField.GetValue(form) as DataGridView : null;
            }
            catch
            {
                return null;
            }
        }

        private static void OnGridDataChanged(object sender, EventArgs e)
        {
            DataGridView grid = sender as DataGridView;
            if (grid != null && !grid.IsDisposed)
            {
                GridLayoutState state = _gridStates.GetOrCreateValue(grid);
                ApplyGridLayout(grid, false, state.IsScratchPad);
            }
        }

        private static void OnGridDataBindingComplete(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            DataGridView grid = sender as DataGridView;
            if (grid != null && !grid.IsDisposed)
            {
                GridLayoutState state = _gridStates.GetOrCreateValue(grid);
                ApplyGridLayout(grid, false, state.IsScratchPad);
            }
        }

#if PATCH_TABLE_AUTO_WIDTH
        private static readonly ConditionalWeakTable<ComboBox, object> _hookedHeaderCombos =
            new ConditionalWeakTable<ComboBox, object>();

        private static void OnGridControlAdded(object sender, ControlEventArgs e)
        {
            DataGridView grid = sender as DataGridView;
            ComboBox cb = e != null ? e.Control as ComboBox : null;
            if (grid != null && !grid.IsDisposed && cb != null && !cb.IsDisposed)
            {
                HookSingleHeaderCombo(grid, cb);
            }
        }

        private static void HookHeaderDropdownCombos(DataGridView grid)
        {
            if (grid == null || grid.IsDisposed) return;
            try
            {
                Control.ControlCollection ctrls = grid.Controls;
                for (int i = 0; i < ctrls.Count; i++)
                {
                    ComboBox cb = ctrls[i] as ComboBox;
                    if (cb != null && !cb.IsDisposed) HookSingleHeaderCombo(grid, cb);
                }
            }
            catch { }
        }

        private static void HookSingleHeaderCombo(DataGridView grid, ComboBox cb)
        {
            object dummy;
            if (_hookedHeaderCombos.TryGetValue(cb, out dummy)) return;
            _hookedHeaderCombos.Add(cb, _marker);
            cb.DropDownClosed += (s, e) =>
            {
                try { ExpandHeadersOnly(grid); } catch { }
            };
        }

        private static void ExpandHeadersOnly(DataGridView grid)
        {
            if (grid == null || grid.IsDisposed || grid.Columns.Count == 0) return;
            GridLayoutState state = _gridStates.GetOrCreateValue(grid);
            if (state.Applying) return;

            state.Applying = true;
            try
            {
                Font headerFont = (grid.ColumnHeadersDefaultCellStyle != null ? grid.ColumnHeadersDefaultCellStyle.Font : null)
                    ?? grid.Font ?? Control.DefaultFont;
                for (int i = 0; i < grid.Columns.Count; i++)
                {
                    DataGridViewColumn col = grid.Columns[i];
                    if (string.IsNullOrEmpty(col.HeaderText)) continue;
                    int headerPad = col.SortMode != DataGridViewColumnSortMode.NotSortable ? SortableHeaderPad : NonSortableHeaderPad;
                    int hw = Math.Min(MaxColWidth, MeasureWidth(col.HeaderText, headerFont) + headerPad);
                    if (hw > col.Width) col.Width = hw;
                }
            }
            finally
            {
                state.Applying = false;
            }
        }

        private static void OnGridColumnStateChanged(object sender, DataGridViewColumnStateChangedEventArgs e)
        {
            if (e == null || e.StateChanged != DataGridViewElementStates.Visible || e.Column == null || !e.Column.Visible)
                return;
            DataGridView grid = sender as DataGridView;
            if (grid == null || grid.IsDisposed) return;
            GridLayoutState state = _gridStates.GetOrCreateValue(grid);
            if (state.Applying) return;
            if (!state.ExpandedHiddenCols.Add(e.Column.Index)) return;
            try
            {
                ExpandSingleColumn(grid, e.Column, state.ApplyMinHeaderFloor);
            }
            catch { }
        }
#endif

        private static void ApplyGridLayout(DataGridView grid, bool forceResize, bool isScratchPad)
        {
#if PATCH_SCRATCHPAD_HIDE_PINGROUP
            if (isScratchPad)
            {
                try { SyncPinGroupVisibility(grid); } catch { }
            }
#endif
#if PATCH_TABLE_AUTO_WIDTH
            try { AutoFitColumnWidths(grid, forceResize, true); } catch { }
#endif
        }
#endif

#if PATCH_SCRATCHPAD_HIDE_PINGROUP
        public static void SyncPinGroupVisibility(DataGridView grid)
        {
            if (grid == null || grid.IsDisposed || grid.Columns.Count == 0) return;
            AlignScratchPadTableColumns(grid);
            DataGridViewColumn col0 = grid.Columns[0];
            if (!string.Equals(col0.DataPropertyName, PinGroupPropertyName, StringComparison.OrdinalIgnoreCase))
                return;

            bool shouldShow = false;
            DataTable dt = grid.DataSource as DataTable;
            if (dt != null && dt.Columns.Contains(PinGroupPropertyName))
            {
                DataColumn pgCol = dt.Columns[PinGroupPropertyName];
                DataRowCollection rows = dt.Rows;
                for (int r = 0; r < rows.Count; r++)
                {
                    object val = rows[r][pgCol];
                    if (val != null && val != DBNull.Value && !string.IsNullOrWhiteSpace(val.ToString()))
                    {
                        shouldShow = true;
                        break;
                    }
                }
            }

            if (col0.Visible == shouldShow) return;

            if (!shouldShow && grid.CurrentCell != null && grid.CurrentCell.ColumnIndex == 0)
            {
                int rowIdx = grid.CurrentCell.RowIndex;
                int targetCol = -1;
                for (int c = 1; c < grid.Columns.Count; c++)
                {
                    if (grid.Columns[c].Visible)
                    {
                        targetCol = c;
                        break;
                    }
                }
                try
                {
                    if (targetCol >= 0 && rowIdx >= 0 && rowIdx < grid.Rows.Count)
                        grid.CurrentCell = grid.Rows[rowIdx].Cells[targetCol];
                    else
                        grid.CurrentCell = null;
                }
                catch { }
            }

            col0.Visible = shouldShow;
        }
#endif

#if PATCH_TABLE_AUTO_WIDTH
        private const string MinHeaderFloorSample = "Pin Group";
        private const int NonSortableHeaderPad = 12;
        private const int SortableHeaderPad = 24;
        private const int CellPad = 10;
        private const int NativePad = 2;
        private const int MaxColWidth = 300;

        private static int MeasureWidth(string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return TextRenderer.MeasureText(
                text,
                font,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        }

        private static int GetEffectiveRowCount(DataGridView grid, DataTable dt)
        {
            if (dt != null) return dt.Rows.Count;
            return grid.AllowUserToAddRows ? Math.Max(0, grid.Rows.Count - 1) : grid.Rows.Count;
        }

        private static void ExpandSingleColumn(DataGridView grid, DataGridViewColumn col, bool applyMinHeaderFloor)
        {
            if (grid == null || grid.IsDisposed || col == null) return;
            GridLayoutState state = _gridStates.GetOrCreateValue(grid);
            if (state.Applying) return;

            state.Applying = true;
            try
            {
                DataTable dt = grid.DataSource as DataTable;
                int rowCount = GetEffectiveRowCount(grid, dt);
                int sampleRows = Math.Min(rowCount, 200);
                Font headerFont = (grid.ColumnHeadersDefaultCellStyle != null ? grid.ColumnHeadersDefaultCellStyle.Font : null)
                    ?? grid.Font ?? Control.DefaultFont;
                Font cellFont = (grid.DefaultCellStyle != null ? grid.DefaultCellStyle.Font : null)
                    ?? grid.Font ?? Control.DefaultFont;
                int minHeaderW = applyMinHeaderFloor
                    ? MeasureWidth(MinHeaderFloorSample, headerFont) + NonSortableHeaderPad
                    : 0;
                ComputeAndExpandColumnWidth(grid, col, dt, rowCount, sampleRows, headerFont, cellFont, minHeaderW);
            }
            finally
            {
                state.Applying = false;
            }
        }

        private static void ComputeAndExpandColumnWidth(
            DataGridView grid,
            DataGridViewColumn col,
            DataTable dt,
            int rowCount,
            int sampleRows,
            Font headerFont,
            Font cellFont,
            int minHeaderWidth)
        {
            col.Resizable = DataGridViewTriState.True;

            int headerPad = col.SortMode != DataGridViewColumnSortMode.NotSortable ? SortableHeaderPad : NonSortableHeaderPad;
            int desired = minHeaderWidth;

            if (!string.IsNullOrEmpty(col.HeaderText))
            {
                int hw = MeasureWidth(col.HeaderText, headerFont) + headerPad;
                if (hw > desired) desired = hw;
            }

            if (col.Visible && grid.IsHandleCreated)
            {
                try
                {
                    DataGridViewAutoSizeColumnMode mode = rowCount <= 300
                        ? DataGridViewAutoSizeColumnMode.AllCells
                        : DataGridViewAutoSizeColumnMode.DisplayedCells;
                    int nativeW = col.GetPreferredWidth(mode, true);
                    if (nativeW > 0)
                    {
                        int padded = nativeW + NativePad;
                        if (padded > desired) desired = padded;
                    }
                }
                catch { }
            }

            if (sampleRows > 0 && desired < MaxColWidth)
            {
                DataColumn dc = null;
                if (dt != null)
                {
                    if (!string.IsNullOrEmpty(col.DataPropertyName))
                    {
                        if (dt.Columns.Contains(col.DataPropertyName))
                            dc = dt.Columns[col.DataPropertyName];
                    }
                    else if (col.Index < dt.Columns.Count)
                    {
                        dc = dt.Columns[col.Index];
                    }
                }

                for (int r = 0; r < sampleRows; r++)
                {
                    string s = null;
                    if (dc != null)
                    {
                        object v = dt.Rows[r][dc];
                        if (v != null && v != DBNull.Value) s = v.ToString();
                    }
                    else if (r < grid.Rows.Count)
                    {
                        DataGridViewRow row = grid.Rows[r];
                        if (row.IsNewRow || col.Index >= row.Cells.Count) continue;
                        object fv = row.Cells[col.Index].FormattedValue;
                        if (fv != null && fv != DBNull.Value) s = fv.ToString();
                    }

                    if (string.IsNullOrEmpty(s)) continue;
                    int nl = s.IndexOfAny(new char[] { '\r', '\n' });
                    if (nl >= 0) s = s.Substring(0, nl);
                    if (s.Length > 80) s = s.Substring(0, 80);
                    int w = MeasureWidth(s, cellFont) + CellPad;
                    if (w > desired)
                    {
                        desired = w;
                        if (desired >= MaxColWidth)
                        {
                            desired = MaxColWidth;
                            break;
                        }
                    }
                }
            }

            int clamped = Math.Min(MaxColWidth, desired);
            int finalW = Math.Max(col.Width, clamped);
            if (col.Width != finalW) col.Width = finalW;
        }

        public static void AutoFitColumnWidths(DataGridView grid, bool force = false, bool applyMinHeaderFloor = true)
        {
            if (grid == null || grid.IsDisposed || grid.Columns.Count == 0) return;
            GridLayoutState state = _gridStates.GetOrCreateValue(grid);
            if (state.Applying) return;

            DataTable dt = grid.DataSource as DataTable;
            int rowCount = GetEffectiveRowCount(grid, dt);
            bool needSize = force
                || !state.HasSizedOnce
                || !ReferenceEquals(state.LastSizedDataSource, grid.DataSource)
                || (state.LastSizedRowCount == 0 && rowCount > 0);
            if (!needSize) return;

            state.Applying = true;
            try
            {
                state.HasSizedOnce = true;
                state.LastSizedDataSource = grid.DataSource;
                state.LastSizedRowCount = rowCount;

                Font headerFont = (grid.ColumnHeadersDefaultCellStyle != null ? grid.ColumnHeadersDefaultCellStyle.Font : null)
                    ?? grid.Font ?? Control.DefaultFont;
                Font cellFont = (grid.DefaultCellStyle != null ? grid.DefaultCellStyle.Font : null)
                    ?? grid.Font ?? Control.DefaultFont;

                int minHeaderW = applyMinHeaderFloor
                    ? MeasureWidth(MinHeaderFloorSample, headerFont) + NonSortableHeaderPad
                    : 0;
                int sampleRows = Math.Min(rowCount, 200);

                for (int i = 0; i < grid.Columns.Count; i++)
                {
                    DataGridViewColumn col = grid.Columns[i];
                    ComputeAndExpandColumnWidth(grid, col, dt, rowCount, sampleRows, headerFont, cellFont, minHeaderW);
                    if (col.Visible) state.ExpandedHiddenCols.Add(col.Index);
                }
            }
            finally
            {
                state.Applying = false;
            }
        }
#endif

#if PATCH_SCRATCHPAD_DELETE_COL
        public static void PatchToolStrip(ToolStrip strip)
        {
            if (strip == null || strip.IsDisposed) return;
            try
            {
                ToolStripItemCollection items = strip.Items;
                for (int i = 0; i < items.Count; i++)
                {
                    PatchToolStripItem(items[i]);
                }
            }
            catch { }
        }

        private static void PatchToolStripItem(ToolStripItem item)
        {
            if (item == null || item.IsDisposed) return;
            object dummy;
            if (_patchedItems.TryGetValue(item, out dummy)) return;
            _patchedItems.Add(item, _marker);

            try
            {
                EventHandlerList events = _eventsProp != null ? _eventsProp.GetValue(item) as EventHandlerList : null;
                object key = _clickEventKeyField != null ? _clickEventKeyField.GetValue(null) : null;
                if (events != null && key != null)
                {
                    Delegate existing = events[key];
                    if (existing != null)
                    {
                        Delegate[] list = existing.GetInvocationList();
                        for (int i = 0; i < list.Length; i++)
                        {
                            Delegate d = list[i];
                            if (d == null || d.Method == null) continue;
                            int tok = d.Method.MetadataToken;
                            if (tok == DeleteColHandlerA || tok == DeleteColHandlerB || tok == DeleteColHandlerC)
                            {
                                Delegate orig = existing;
                                int matchedTok = tok;
                                object matchedTarget = d.Target;
                                events.RemoveHandler(key, existing);
                                item.Click += (sender, e) => OnDeleteColumnClick(sender, e, orig, matchedTok, matchedTarget);
                                break;
                            }
                        }
                    }
                }
            }
            catch { }

            ToolStripDropDownItem ddi = item as ToolStripDropDownItem;
            if (ddi != null)
            {
                try
                {
                    ddi.DropDownOpening += OnDropDownOpening;
                    ToolStripItemCollection sub = ddi.DropDownItems;
                    for (int k = 0; k < sub.Count; k++)
                    {
                        PatchToolStripItem(sub[k]);
                    }
                }
                catch { }
            }
        }

        private static void OnDropDownOpening(object sender, EventArgs e)
        {
            ToolStripDropDownItem ddi = sender as ToolStripDropDownItem;
            if (ddi == null || ddi.IsDisposed) return;
            try
            {
                ToolStripItemCollection sub = ddi.DropDownItems;
                for (int k = 0; k < sub.Count; k++)
                {
                    PatchToolStripItem(sub[k]);
                }
            }
            catch { }
        }

        private static Form FindActiveScratchPadForm(int matchedTok, object matchedTarget)
        {
            if (matchedTok == DeleteColHandlerB)
            {
                Form directForm = matchedTarget as Form;
                if (directForm != null && !directForm.IsDisposed) return directForm;
            }

            Form active = Form.ActiveForm;
            if (active != null && !active.IsDisposed)
            {
                if (active.IsMdiContainer && active.ActiveMdiChild != null && !active.ActiveMdiChild.IsDisposed
                    && active.ActiveMdiChild.GetType().MetadataToken == ScratchPadTypeToken)
                {
                    return active.ActiveMdiChild;
                }
                if (active.GetType().MetadataToken == ScratchPadTypeToken)
                {
                    return active;
                }
            }

            FormCollection forms = Application.OpenForms;
            for (int i = forms.Count - 1; i >= 0; i--)
            {
                Form f = forms[i];
                if (f == null || f.IsDisposed || !f.Visible) continue;
                if (f.IsMdiContainer && f.ActiveMdiChild != null && !f.ActiveMdiChild.IsDisposed
                    && f.ActiveMdiChild.GetType().MetadataToken == ScratchPadTypeToken)
                {
                    return f.ActiveMdiChild;
                }
            }
            return null;
        }

        private static DataGridView FindScratchPadGrid(Form scratchForm)
        {
            try
            {
                FieldInfo gridField = scratchForm.GetType().Module.ResolveField(ScratchPadGridFieldToken);
                if (gridField != null)
                {
                    DataGridView g = gridField.GetValue(scratchForm) as DataGridView;
                    if (g != null && !g.IsDisposed) return g;
                }
            }
            catch { }

            return FindFirstBoundGrid(scratchForm);
        }

        private static DataGridView FindFirstBoundGrid(Control root)
        {
            if (root == null || root.IsDisposed) return null;
            DataGridView g = root as DataGridView;
            if (g != null && g.DataSource is DataTable) return g;
            Control.ControlCollection children = root.Controls;
            for (int i = 0; i < children.Count; i++)
            {
                DataGridView found = FindFirstBoundGrid(children[i]);
                if (found != null) return found;
            }
            return null;
        }

        private static void OnDeleteColumnClick(object sender, EventArgs e, Delegate orig, int matchedTok, object matchedTarget)
        {
            Form scratchForm = FindActiveScratchPadForm(matchedTok, matchedTarget);
            if (scratchForm == null)
            {
                orig.DynamicInvoke(sender, e);
                return;
            }

            DataGridView grid = FindScratchPadGrid(scratchForm);
            if (grid == null || grid.ReadOnly || !(grid.DataSource is DataTable))
            {
                orig.DynamicInvoke(sender, e);
                return;
            }

            if (grid.SelectedCells.Count == 0) return;

            Module mod = scratchForm.GetType().Module;
            try
            {
                MethodBase saveUndo = mod.ResolveMethod(SaveUndoMethodToken);
                if (saveUndo != null) saveUndo.Invoke(scratchForm, null);
            }
            catch { }

            DeleteSelectedColumns(grid);

            try
            {
                MethodBase afterChange = mod.ResolveMethod(AfterChangeMethodToken);
                if (afterChange != null) afterChange.Invoke(scratchForm, null);
            }
            catch { }
        }

        private static void UpdateNegateProperties(DataTable dt, int delCol, bool clearAll, bool onlyDropKey)
        {
            for (int k = 0; k < NegatePropKeys.Length; k++)
            {
                string key = NegatePropKeys[k];
                Dictionary<int, List<int>> neg = dt.ExtendedProperties[key] as Dictionary<int, List<int>>;
                if (neg == null) continue;
                if (clearAll)
                {
                    dt.ExtendedProperties[key] = new Dictionary<int, List<int>>();
                }
                else
                {
                    Dictionary<int, List<int>> updated = new Dictionary<int, List<int>>();
                    foreach (KeyValuePair<int, List<int>> kv in neg)
                    {
                        if (kv.Key == delCol) continue;
                        if (onlyDropKey || kv.Key < delCol) updated[kv.Key] = kv.Value;
                        else updated[kv.Key - 1] = kv.Value;
                    }
                    dt.ExtendedProperties[key] = updated;
                }
            }
        }

        private static void ClearGridColumnForeColor(DataGridView grid, int gridColIdx)
        {
            if (gridColIdx < 0 || gridColIdx >= grid.Columns.Count) return;
            for (int r = 0; r < grid.Rows.Count; r++)
            {
                DataGridViewRow row = grid.Rows[r];
                if (row.IsNewRow || gridColIdx >= row.Cells.Count) continue;
                DataGridViewCell cell = row.Cells[gridColIdx];
                if (cell.HasStyle) cell.Style.ForeColor = Color.Empty;
            }
        }

        private static Dictionary<int, Color> SnapshotGridForeColors(DataGridView grid, int[] gridColByDt, int delCol, int colCount, bool onlyDropDelCol)
        {
            Dictionary<int, Color> map = null;
            for (int r = 0; r < grid.Rows.Count; r++)
            {
                DataGridViewRow row = grid.Rows[r];
                if (row.IsNewRow) continue;
                for (int c = 0; c < colCount; c++)
                {
                    if (c == delCol) continue;
                    int srcG = gridColByDt[c];
                    if (srcG < 0 || srcG >= row.Cells.Count) continue;
                    DataGridViewCell cell = row.Cells[srcG];
                    if (!cell.HasStyle) continue;
                    Color fc = cell.Style.ForeColor;
                    if (fc.IsEmpty) continue;
                    int dstDt = (onlyDropDelCol || c < delCol) ? c : c - 1;
                    int dstG = gridColByDt[dstDt];
                    if (dstG < 0) continue;
                    if (map == null) map = new Dictionary<int, Color>();
                    map[(r << 16) ^ dstG] = fc;
                }
            }
            return map;
        }

        private static void RestoreGridForeColors(DataGridView grid, Dictionary<int, Color> map)
        {
            for (int r = 0; r < grid.Rows.Count; r++)
            {
                DataGridViewRow row = grid.Rows[r];
                if (row.IsNewRow) continue;
                for (int g = 0; g < row.Cells.Count; g++)
                {
                    Color fc;
                    if (map != null && map.TryGetValue((r << 16) ^ g, out fc))
                    {
                        row.Cells[g].Style.ForeColor = fc;
                    }
                    else if (row.Cells[g].HasStyle)
                    {
                        row.Cells[g].Style.ForeColor = Color.Empty;
                    }
                }
            }
        }

        public static bool DeleteSelectedColumns(DataGridView grid)
        {
            if (grid == null || grid.IsDisposed || grid.ReadOnly || grid.SelectedCells.Count == 0)
                return false;

#if PATCH_SCRATCHPAD_HIDE_PINGROUP
            AlignScratchPadTableColumns(grid);
#endif

            DataTable dt = grid.DataSource as DataTable;
            if (dt == null || dt.Columns.Count == 0)
                return false;

            HashSet<int> uniqueDtCols = new HashSet<int>();
            DataGridViewSelectedCellCollection cells = grid.SelectedCells;
            for (int i = 0; i < cells.Count; i++)
            {
                int colIdx = cells[i].ColumnIndex;
                if (colIdx < 0 || colIdx >= grid.Columns.Count) continue;
                string prop = grid.Columns[colIdx].DataPropertyName;
                if (!string.IsNullOrEmpty(prop))
                {
                    int dtIdx = dt.Columns.IndexOf(prop);
                    if (dtIdx >= 0) uniqueDtCols.Add(dtIdx);
                }
                else if (colIdx < dt.Columns.Count)
                {
                    uniqueDtCols.Add(colIdx);
                }
            }
            if (uniqueDtCols.Count == 0) return false;

            List<int> colsToDelete = new List<int>(uniqueDtCols);
            colsToDelete.Sort((a, b) => b.CompareTo(a));

            try { grid.EndEdit(); } catch { }

            for (int d = 0; d < colsToDelete.Count; d++)
            {
                int delCol = colsToDelete[d];
                int colCount = dt.Columns.Count;
                if (delCol >= colCount) continue;

                // Map each DataTable column ordinal to its current grid column index (handles missing PDF_PinGroup)
                int[] gridColByDt = new int[colCount];
                for (int i = 0; i < colCount; i++) gridColByDt[i] = -1;
                for (int g = 0; g < grid.Columns.Count; g++)
                {
                    string prop = grid.Columns[g].DataPropertyName;
                    int dtIdx = !string.IsNullOrEmpty(prop) ? dt.Columns.IndexOf(prop) : (g < colCount ? g : -1);
                    if (dtIdx >= 0 && dtIdx < colCount) gridColByDt[dtIdx] = g;
                }

                if (delCol == 0 && string.Equals(dt.Columns[0].ColumnName, PinGroupPropertyName, StringComparison.OrdinalIgnoreCase))
                {
                    for (int r = 0; r < dt.Rows.Count; r++)
                    {
                        dt.Rows[r][0] = string.Empty;
                    }
                    ClearGridColumnForeColor(grid, gridColByDt[0]);
                    UpdateNegateProperties(dt, 0, false, true);
#if PATCH_SCRATCHPAD_HIDE_PINGROUP
                    try { SyncPinGroupVisibility(grid); } catch { }
#endif
                    continue;
                }

                if (colCount == 1)
                {
                    for (int r = 0; r < dt.Rows.Count; r++)
                    {
                        dt.Rows[r][0] = string.Empty;
                    }
                    int soleG = gridColByDt[0] >= 0 ? gridColByDt[0] : 0;
                    if (soleG < grid.Columns.Count)
                    {
                        grid.Columns[soleG].HeaderText = "-Select-";
                        ClearGridColumnForeColor(grid, soleG);
                    }
                    UpdateNegateProperties(dt, 0, true, false);
                }
                else
                {
                    string[] headers = new string[grid.Columns.Count];
                    for (int i = 0; i < headers.Length; i++)
                    {
                        headers[i] = grid.Columns[i].HeaderText;
                    }

                    Dictionary<int, Color> savedColors = SnapshotGridForeColors(grid, gridColByDt, delCol, colCount, false);

                    for (int c = delCol; c < colCount - 1; c++)
                    {
                        for (int r = 0; r < dt.Rows.Count; r++)
                        {
                            dt.Rows[r][c] = dt.Rows[r][c + 1];
                        }
                    }

                    UpdateNegateProperties(dt, delCol, false, false);

                    if (!grid.AutoGenerateColumns)
                    {
                        for (int r = 0; r < dt.Rows.Count; r++)
                        {
                            dt.Rows[r][colCount - 1] = string.Empty;
                        }
                    }
                    else
                    {
                        dt.Columns.RemoveAt(colCount - 1);
                    }

                    for (int c = delCol; c < colCount - 1; c++)
                    {
                        int dstG = gridColByDt[c];
                        int srcG = gridColByDt[c + 1];
                        if (dstG >= 0 && dstG < grid.Columns.Count && srcG >= 0 && srcG < headers.Length)
                        {
                            grid.Columns[dstG].HeaderText = headers[srcG];
                        }
                    }
                    int lastG = gridColByDt[colCount - 1];
                    if (lastG >= 0 && lastG < grid.Columns.Count)
                    {
                        grid.Columns[lastG].HeaderText = "-Select-";
                    }
                    RestoreGridForeColors(grid, savedColors);
                }
            }

            grid.ClearSelection();
            grid.Refresh();
            return true;
        }
#endif
    }
#endif

#if PATCH_FOOTPRINT_LAYOUT
    public static class FootprintLayoutPatch
    {
        private const int FootprintViewTypeToken = 0x02000285;
        private const int SplitFieldToken = 0x04000F83;
        private const int LeftMenuFieldToken = 0x04000F84;
        private const int LeftTabsFieldToken = 0x04000F87;
        private const int Tab0PanelToken = 0x04000F89;
        private const int Tab1PanelToken = 0x04000F8B;
        private const int Tab2WrapPanelToken = 0x0400101C;
        private const int Tab2GroupBoxToken = 0x04000F8D;
        private const int Tab2InnerPanelToken = 0x04000F92;
        private const int Tab3PanelToken = 0x04000F94;
        private const int Tab4PanelToken = 0x04000F96;
        private const int Tab5WrapPanelToken = 0x0400101D;
        private const int Tab5InnerTabsToken = 0x04000F98;

        private static readonly ConditionalWeakTable<Form, object> _patched =
            new ConditionalWeakTable<Form, object>();
        private static readonly object _marker = new object();

        public static void EnsurePatched(Form form)
        {
            if (form == null || form.IsDisposed) return;
            try
            {
                if (form.GetType().MetadataToken != FootprintViewTypeToken) return;
                object dummy;
                if (_patched.TryGetValue(form, out dummy)) return;
                _patched.Add(form, _marker);

                SplitContainer split = GetField<SplitContainer>(form, SplitFieldToken);
                MenuStrip leftMenu = GetField<MenuStrip>(form, LeftMenuFieldToken);
                TabControl leftTabs = GetField<TabControl>(form, LeftTabsFieldToken);
                Panel p0 = GetField<Panel>(form, Tab0PanelToken);
                Panel p1 = GetField<Panel>(form, Tab1PanelToken);
                Panel p2Wrap = GetField<Panel>(form, Tab2WrapPanelToken);
                GroupBox p2Group = GetField<GroupBox>(form, Tab2GroupBoxToken);
                Panel p2Inner = GetField<Panel>(form, Tab2InnerPanelToken);
                Panel p3 = GetField<Panel>(form, Tab3PanelToken);
                Panel p4 = GetField<Panel>(form, Tab4PanelToken);
                Panel p5Wrap = GetField<Panel>(form, Tab5WrapPanelToken);
                TabControl p5Tabs = GetField<TabControl>(form, Tab5InnerTabsToken);

                ApplyLayoutFix(split, leftMenu, leftTabs, p0, p1, p2Wrap, p2Group, p2Inner, p3, p4, p5Wrap, p5Tabs);
            }
            catch { }
        }

        private static T GetField<T>(Form form, int token) where T : Control
        {
            try
            {
                FieldInfo fi = form.GetType().Module.ResolveField(token);
                return fi != null ? fi.GetValue(form) as T : null;
            }
            catch
            {
                return null;
            }
        }

        public static void ApplyLayoutFix(
            SplitContainer split,
            MenuStrip leftMenu,
            TabControl leftTabs,
            Panel p0,
            Panel p1,
            Panel p2Wrap,
            GroupBox p2Group,
            Panel p2Inner,
            Panel p3,
            Panel p4,
            Panel p5Wrap,
            TabControl p5Tabs)
        {
            if (split != null && !split.IsDisposed && split.Panel1 != null && !split.Panel1.IsDisposed)
            {
                SplitterPanel panel1 = split.Panel1;
                panel1.SuspendLayout();
                if (leftMenu != null && !leftMenu.IsDisposed)
                {
                    leftMenu.Dock = DockStyle.Top;
                }
                if (leftTabs != null && !leftTabs.IsDisposed)
                {
                    leftTabs.Dock = DockStyle.Fill;
                }
                // Dock Top first (highest index), Fill last (index 0) so TabControl sits below MenuStrip.
                if (leftMenu != null && !leftMenu.IsDisposed && leftMenu.Parent == panel1)
                {
                    panel1.Controls.SetChildIndex(leftMenu, panel1.Controls.Count - 1);
                }
                if (leftTabs != null && !leftTabs.IsDisposed && leftTabs.Parent == panel1)
                {
                    panel1.Controls.SetChildIndex(leftTabs, 0);
                }
                panel1.ResumeLayout(true);
                panel1.PerformLayout();
            }

            Panel[] fillPanels = new Panel[] { p0, p1, p3, p4 };
            for (int i = 0; i < fillPanels.Length; i++)
            {
                Panel p = fillPanels[i];
                if (p != null && !p.IsDisposed)
                {
                    p.Dock = DockStyle.Fill;
                    p.AutoScroll = true;
                }
            }

            if (p2Wrap != null && !p2Wrap.IsDisposed)
            {
                p2Wrap.SuspendLayout();
                p2Wrap.Dock = DockStyle.Fill;
                p2Wrap.AutoScroll = true;
                if (p2Group != null && !p2Group.IsDisposed && p2Inner != null && !p2Inner.IsDisposed &&
                    p2Group.Parent == p2Wrap && p2Inner.Parent == p2Wrap)
                {
                    p2Group.Dock = DockStyle.Top;
                    p2Inner.AutoSize = false;
                    p2Inner.AutoScroll = true;
                    p2Inner.Dock = DockStyle.Fill;
                    p2Wrap.Controls.SetChildIndex(p2Group, p2Wrap.Controls.Count - 1);
                    p2Wrap.Controls.SetChildIndex(p2Inner, 0);
                }
                p2Wrap.ResumeLayout(true);
                p2Wrap.PerformLayout();
            }

            if (p5Wrap != null && !p5Wrap.IsDisposed)
            {
                p5Wrap.Dock = DockStyle.Fill;
            }
            if (p5Tabs != null && !p5Tabs.IsDisposed)
            {
                p5Tabs.Dock = DockStyle.Fill;
            }

            if (leftTabs != null && !leftTabs.IsDisposed)
            {
                leftTabs.PerformLayout();
                if (leftTabs.SelectedTab != null && !leftTabs.SelectedTab.IsDisposed)
                {
                    leftTabs.SelectedTab.PerformLayout();
                }
                leftTabs.SelectedIndexChanged += (s, e) =>
                {
                    try
                    {
                        TabControl tc = s as TabControl;
                        if (tc != null && !tc.IsDisposed && tc.SelectedTab != null && !tc.SelectedTab.IsDisposed)
                        {
                            tc.SelectedTab.PerformLayout();
                        }
                    }
                    catch { }
                };
            }
        }
    }
#endif

#if PATCH_CANVAS_DOUBLE_BUFFER
    public static class CanvasDoubleBufferPatch
    {
        private static readonly PropertyInfo _eventsProp =
            typeof(Component).GetProperty("Events", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo _paintEventKeyField =
            typeof(Control).GetField("s_paintEvent", BindingFlags.Static | BindingFlags.NonPublic)
            ?? typeof(Control).GetField("EventPaint", BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly MethodInfo _setStyleMethod =
            typeof(Control).GetMethod("SetStyle", BindingFlags.Instance | BindingFlags.NonPublic, null,
                new Type[] { typeof(ControlStyles), typeof(bool) }, null);

        private static readonly ConditionalWeakTable<Panel, object> _patchedPanels =
            new ConditionalWeakTable<Panel, object>();
        private static readonly object _marker = new object();

        public sealed class EngineBinding
        {
            public FieldInfo G1Field;
            public FieldInfo G2Field;
            public FieldInfo CachedWField;
            public FieldInfo CachedHField;
            public FieldInfo StaticPanelField;
            public FieldInfo ModelField;
            public MethodInfo InitMethod;
        }

        private sealed class BufferedCanvasState
        {
            private Bitmap _bmp;
            private Graphics _gNormal;
            private Graphics _gRotated;
            private int _w;
            private int _h;
            private bool _disposed;

            public void OnPaint(Panel panel, PaintEventArgs e, Delegate origPaint, EngineBinding binding)
            {
                if (_disposed || panel == null || panel.IsDisposed || e == null || e.Graphics == null) return;

                int w = panel.Width;
                int h = panel.Height;
                if (w <= 0 || h <= 0) return;

                try
                {
                    if (_bmp == null || _w != w || _h != h)
                    {
                        ReleaseBuffer(binding);
                        _bmp = new Bitmap(w, h, PixelFormat.Format32bppRgb);
                        _w = w;
                        _h = h;
                        _gNormal = Graphics.FromImage(_bmp);
                        _gRotated = Graphics.FromImage(_bmp);
                        _gNormal.Clear(panel.BackColor);
                    }

                    _gNormal.ResetTransform();
                    _gNormal.ResetClip();
                    _gRotated.ResetTransform();
                    _gRotated.RotateTransform(270f);
                    _gRotated.ResetClip();

                    object sp = binding.StaticPanelField != null ? binding.StaticPanelField.GetValue(null) : panel;
                    if (sp == null)
                    {
                        e.Graphics.Clear(panel.BackColor);
                        origPaint.DynamicInvoke(panel, e);
                        return;
                    }

                    double cw = Convert.ToDouble(binding.CachedWField.GetValue(null));
                    double ch = Convert.ToDouble(binding.CachedHField.GetValue(null));
                    if (cw != (double)w || ch != (double)h)
                    {
                        binding.InitMethod.Invoke(null, null);
                    }

                    Graphics prevG1 = binding.G1Field.GetValue(null) as Graphics;
                    Graphics prevG2 = binding.G2Field.GetValue(null) as Graphics;
                    if (prevG1 != null && !ReferenceEquals(prevG1, _gNormal))
                    {
                        try { prevG1.Dispose(); } catch { }
                    }
                    if (prevG2 != null && !ReferenceEquals(prevG2, _gRotated))
                    {
                        try { prevG2.Dispose(); } catch { }
                    }

                    binding.G1Field.SetValue(null, _gNormal);
                    binding.G2Field.SetValue(null, _gRotated);

                    if (binding.ModelField != null && binding.ModelField.GetValue(null) == null)
                    {
                        _gNormal.Clear(panel.BackColor);
                    }

                    using (PaintEventArgs offArgs = new PaintEventArgs(_gNormal, new Rectangle(0, 0, w, h)))
                    {
                        origPaint.DynamicInvoke(panel, offArgs);
                    }

                    Rectangle clip = e.ClipRectangle;
                    if (clip.Width <= 0 || clip.Height <= 0)
                    {
                        clip = new Rectangle(0, 0, w, h);
                    }
                    clip.Intersect(new Rectangle(0, 0, w, h));
                    if (clip.Width > 0 && clip.Height > 0)
                    {
                        Graphics gOut = e.Graphics;
                        CompositingMode oldCm = gOut.CompositingMode;
                        CompositingQuality oldCq = gOut.CompositingQuality;
                        InterpolationMode oldIm = gOut.InterpolationMode;
                        try
                        {
                            gOut.CompositingMode = CompositingMode.SourceCopy;
                            gOut.CompositingQuality = CompositingQuality.HighSpeed;
                            gOut.InterpolationMode = InterpolationMode.NearestNeighbor;
                            gOut.DrawImage(_bmp, clip, clip, GraphicsUnit.Pixel);
                        }
                        finally
                        {
                            gOut.CompositingMode = oldCm;
                            gOut.CompositingQuality = oldCq;
                            gOut.InterpolationMode = oldIm;
                        }
                    }
                }
                catch
                {
                    // Avoid crashing the UI loop if a legacy handler throws while closing/reloading.
                }
            }

            private void ReleaseBuffer(EngineBinding binding)
            {
                if (binding != null)
                {
                    try
                    {
                        if (binding.G1Field != null && ReferenceEquals(binding.G1Field.GetValue(null), _gNormal))
                            binding.G1Field.SetValue(null, null);
                    }
                    catch { }
                    try
                    {
                        if (binding.G2Field != null && ReferenceEquals(binding.G2Field.GetValue(null), _gRotated))
                            binding.G2Field.SetValue(null, null);
                    }
                    catch { }
                }
                if (_gNormal != null) { try { _gNormal.Dispose(); } catch { } _gNormal = null; }
                if (_gRotated != null) { try { _gRotated.Dispose(); } catch { } _gRotated = null; }
                if (_bmp != null) { try { _bmp.Dispose(); } catch { } _bmp = null; }
                _w = 0;
                _h = 0;
            }

            public void Dispose(EngineBinding binding)
            {
                if (_disposed) return;
                _disposed = true;
                ReleaseBuffer(binding);
            }
        }

        public static void EnsurePatched(Form form)
        {
            if (form == null || form.IsDisposed) return;
            try
            {
                int typeTok = form.GetType().MetadataToken;
                int panelTok;
                int paintTok;
                int g1Tok, g2Tok, wTok, hTok, initTok, staticPanelTok, modelTok;

                if (typeTok == 0x02000285) // Footprint View (T026D)
                {
                    panelTok = 0x04001016;
                    paintTok = 0x06001B2A;
                    g1Tok = 0x04000ED5;
                    g2Tok = 0x04000ED6;
                    wTok = 0x04000EB6;
                    hTok = 0x04000EB7;
                    initTok = 0x060019BB;
                    staticPanelTok = 0x0400114D;
                    modelTok = 0x04000EB1;
                }
                else if (typeTok == 0x020002B8) // Symbol Editor (T0086)
                {
                    panelTok = 0x04001204;
                    paintTok = 0x06001DF8;
                    g1Tok = 0x040002D5;
                    g2Tok = 0x040002D6;
                    wTok = 0x040002DB;
                    hTok = 0x040002DC;
                    initTok = 0x060004D9;
                    staticPanelTok = 0x04001193;
                    modelTok = 0x040002D4;
                }
                else if (typeTok == 0x02000099) // Preview A (T0150)
                {
                    panelTok = 0x0400034B;
                    paintTok = 0x060005CB;
                    g1Tok = 0x0400079A;
                    g2Tok = 0x0400079B;
                    wTok = 0x0400077D;
                    hTok = 0x0400077E;
                    initTok = 0x06000D5E;
                    staticPanelTok = 0x0400114E;
                    modelTok = 0x04000779;
                }
                else if (typeTok == 0x020000F1) // Preview B (T0150)
                {
                    panelTok = 0x0400059D;
                    paintTok = 0x060009AA;
                    g1Tok = 0x0400079A;
                    g2Tok = 0x0400079B;
                    wTok = 0x0400077D;
                    hTok = 0x0400077E;
                    initTok = 0x06000D5E;
                    staticPanelTok = 0x0400114E;
                    modelTok = 0x04000779;
                }
                else
                {
                    return;
                }

                Module mod = form.GetType().Module;
                FieldInfo panelField = mod.ResolveField(panelTok);
                Panel panel = panelField != null ? panelField.GetValue(form) as Panel : null;
                if (panel == null || panel.IsDisposed) return;

                object dummy;
                if (_patchedPanels.TryGetValue(panel, out dummy)) return;

                EngineBinding binding = new EngineBinding
                {
                    G1Field = mod.ResolveField(g1Tok),
                    G2Field = mod.ResolveField(g2Tok),
                    CachedWField = mod.ResolveField(wTok),
                    CachedHField = mod.ResolveField(hTok),
                    StaticPanelField = mod.ResolveField(staticPanelTok),
                    ModelField = mod.ResolveField(modelTok),
                    InitMethod = mod.ResolveMethod(initTok) as MethodInfo
                };

                AttachToPanel(panel, paintTok, binding);
            }
            catch { }
        }

        public static bool AttachToPanel(Panel panel, int expectedPaintHandlerToken, EngineBinding binding)
        {
            if (panel == null || panel.IsDisposed || binding == null) return false;
            if (binding.G1Field == null || binding.G2Field == null ||
                binding.CachedWField == null || binding.CachedHField == null ||
                binding.InitMethod == null)
                return false;
            if (_eventsProp == null || _paintEventKeyField == null) return false;

            object dummy;
            if (_patchedPanels.TryGetValue(panel, out dummy)) return false;

            EventHandlerList events = _eventsProp.GetValue(panel) as EventHandlerList;
            object paintKey = _paintEventKeyField.GetValue(null);
            if (events == null || paintKey == null) return false;

            Delegate existing = events[paintKey];
            if (existing == null) return false;

            if (expectedPaintHandlerToken != 0)
            {
                bool matched = false;
                Delegate[] list = existing.GetInvocationList();
                for (int i = 0; i < list.Length; i++)
                {
                    Delegate d = list[i];
                    if (d != null && d.Method != null && d.Method.MetadataToken == expectedPaintHandlerToken)
                    {
                        matched = true;
                        break;
                    }
                }
                if (!matched) return false;
            }

            _patchedPanels.Add(panel, _marker);

            if (_setStyleMethod != null)
            {
                try
                {
                    _setStyleMethod.Invoke(panel, new object[]
                    {
                        ControlStyles.Opaque | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint,
                        true
                    });
                    _setStyleMethod.Invoke(panel, new object[] { ControlStyles.OptimizedDoubleBuffer, false });
                }
                catch { }
            }

            events.RemoveHandler(paintKey, existing);
            BufferedCanvasState state = new BufferedCanvasState();
            panel.Paint += (s, e) => state.OnPaint(panel, e, existing, binding);
            panel.Disposed += (s, e) => state.Dispose(binding);
            return true;
        }
    }
#endif

#if PATCH_LOCALIZATION
    public static class LocalizationPatch
    {
        private static bool _enabled;
        private static bool _dumpMissing;
        private static Dictionary<string, string> _map = new Dictionary<string, string>(StringComparer.Ordinal);
        private static Dictionary<string, string> _mapNoAmp = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly ConditionalWeakTable<Control, object> _hookedControls =
            new ConditionalWeakTable<Control, object>();
        private static readonly ConditionalWeakTable<ToolStripItem, object> _hookedItems =
            new ConditionalWeakTable<ToolStripItem, object>();
        private static readonly HashSet<object> _inProgress = new HashSet<object>();
        private static readonly HashSet<string> _missing = new HashSet<string>(StringComparer.Ordinal);
        private static bool _missingDirty;
        private static long _lastFlushTicks;
        private static string _dictDir;
        private static readonly object _marker = new object();

        public static bool IsEnabled => _enabled;

        public static void Initialize()
        {
            try
            {
                string cand = Path.Combine(AppContext.BaseDirectory ?? "", "zh-CN.po");
                if (!File.Exists(cand))
                {
                    string asmDir = Path.GetDirectoryName(typeof(LocalizationPatch).Assembly.Location) ?? "";
                    cand = Path.Combine(asmDir, "zh-CN.po");
                }
                if (File.Exists(cand))
                {
                    LoadFromPoFile(cand);
                }
            }
            catch { }
        }

        public static bool LoadFromPoFile(string path)
        {
            _map = new Dictionary<string, string>(StringComparer.Ordinal);
            _mapNoAmp = new Dictionary<string, string>(StringComparer.Ordinal);
            _missing.Clear();
            _missingDirty = false;
            _enabled = false;
            _dumpMissing = false;
            _dictDir = null;

            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;

            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            bool sawHeader = false;
            bool isFuzzy = false;
            bool hasContext = false;
            StringBuilder curId = new StringBuilder();
            StringBuilder curStr = new StringBuilder();
            int mode = 0; // 0=none, 1=msgid, 2=msgstr, 3=other (msgctxt/plural)
            bool hasId = false;

            void Commit()
            {
                if (!hasId)
                {
                    isFuzzy = false;
                    hasContext = false;
                    curId.Clear();
                    curStr.Clear();
                    mode = 0;
                    return;
                }

                string id = curId.ToString();
                string val = curStr.ToString();
                if (id.Length == 0 && val.Length > 0 && !hasContext)
                {
                    sawHeader = true;
                    _enabled = true;
                    _dumpMissing = false;
                    string[] hLines = val.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    for (int h = 0; h < hLines.Length; h++)
                    {
                        string hl = hLines[h].Trim();
                        if (string.Equals(hl, "X-OLB-Enabled: false", StringComparison.OrdinalIgnoreCase))
                        {
                            _enabled = false;
                        }
                        else if (string.Equals(hl, "X-OLB-Dump-Missing: true", StringComparison.OrdinalIgnoreCase))
                        {
                            _dumpMissing = true;
                        }
                    }
                }
                else if (!isFuzzy && !hasContext && id.Length > 0 && val.Length > 0 && val != id)
                {
                    _map[id] = val;
                    if (id.IndexOf('&') >= 0)
                    {
                        string noAmp = id.Replace("&", "");
                        if (noAmp.Length > 0 && !_mapNoAmp.ContainsKey(noAmp))
                        {
                            _mapNoAmp[noAmp] = val;
                        }
                    }
                }

                isFuzzy = false;
                hasContext = false;
                hasId = false;
                curId.Clear();
                curStr.Clear();
                mode = 0;
            }

            for (int i = 0; i < lines.Length; i++)
            {
                string rawLine = lines[i];
                if (i == 0 && rawLine.Length > 0 && rawLine[0] == '\uFEFF')
                {
                    rawLine = rawLine.Substring(1);
                }
                string line = rawLine.Trim();
                if (line.Length == 0)
                {
                    Commit();
                    continue;
                }
                if (line[0] == '#')
                {
                    if (line.StartsWith("#,") && line.IndexOf("fuzzy", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        isFuzzy = true;
                    }
                    continue;
                }
                if (line.StartsWith("msgctxt ", StringComparison.Ordinal) || line.StartsWith("msgctxt\"", StringComparison.Ordinal))
                {
                    if (mode == 2) Commit();
                    hasContext = true;
                    mode = 3;
                    continue;
                }
                if (line.StartsWith("msgid_plural ", StringComparison.Ordinal) || line.StartsWith("msgid_plural\"", StringComparison.Ordinal))
                {
                    mode = 3;
                    continue;
                }
                if (line.StartsWith("msgid ", StringComparison.Ordinal) || line.StartsWith("msgid\"", StringComparison.Ordinal))
                {
                    if (mode == 2) Commit();
                    hasId = true;
                    curId.Clear();
                    curId.Append(UnescapePoQuoted(line));
                    mode = 1;
                    continue;
                }
                if (line.StartsWith("msgstr[0]", StringComparison.Ordinal) ||
                    line.StartsWith("msgstr ", StringComparison.Ordinal) ||
                    line.StartsWith("msgstr\"", StringComparison.Ordinal))
                {
                    curStr.Clear();
                    curStr.Append(UnescapePoQuoted(line));
                    mode = 2;
                    continue;
                }
                if (line.StartsWith("msgstr[", StringComparison.Ordinal))
                {
                    mode = 3;
                    continue;
                }
                if (line[0] == '"')
                {
                    string chunk = UnescapePoQuoted(line);
                    if (mode == 1) curId.Append(chunk);
                    else if (mode == 2) curStr.Append(chunk);
                }
            }
            Commit();

            if (!sawHeader && _map.Count > 0)
            {
                _enabled = true;
            }
            if (Environment.GetEnvironmentVariable("OLB_I18N") == "0")
            {
                _enabled = false;
            }
            if (Environment.GetEnvironmentVariable("OLB_I18N_DUMP") == "1")
            {
                _dumpMissing = true;
            }

            _dictDir = Path.GetDirectoryName(path);
            return true;
        }

        private static string UnescapePoQuoted(string line)
        {
            int first = line.IndexOf('"');
            int last = line.LastIndexOf('"');
            if (first < 0 || last <= first) return "";
            StringBuilder sb = new StringBuilder(last - first);
            for (int i = first + 1; i < last; i++)
            {
                char c = line[i];
                if (c == '\\' && i + 1 < last)
                {
                    char next = line[++i];
                    switch (next)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        default: sb.Append(next); break;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        private static string EscapePoString(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder(s.Length + 8);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\t': sb.Append("\\t"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        public static string TranslateText(string raw, bool isFormTitle = false, bool recordMissing = true)
        {
            if (!_enabled && !_dumpMissing) return raw;
            if (string.IsNullOrEmpty(raw)) return raw;

            string hit;
            if (_enabled && _map.TryGetValue(raw, out hit)) return hit;

            if (_enabled && isFormTitle)
            {
                string updated = raw;
                if (updated.EndsWith("]", StringComparison.Ordinal))
                {
                    int lb = updated.LastIndexOf('[');
                    if (lb >= 0)
                    {
                        string bracketKey = updated.Substring(lb);
                        string bracketVal;
                        if (_map.TryGetValue(bracketKey, out bracketVal))
                        {
                            updated = updated.Substring(0, lb) + bracketVal;
                        }
                    }
                }
                string brandVal;
                if (_map.TryGetValue(" - OrCAD Library Builder", out brandVal) &&
                    updated.IndexOf(" - OrCAD Library Builder", StringComparison.Ordinal) >= 0)
                {
                    updated = updated.Replace(" - OrCAD Library Builder", brandVal);
                }
                if (updated != raw) return updated;
            }

            int start = 0;
            while (start < raw.Length && raw[start] == ' ') start++;
            int end = raw.Length;
            while (end > start && raw[end - 1] == ' ') end--;
            if (end <= start) return raw;

            string lead = start > 0 ? raw.Substring(0, start) : "";
            string core = (start == 0 && end == raw.Length) ? raw : raw.Substring(start, end - start);
            string trail = end < raw.Length ? raw.Substring(end) : "";

            if (_enabled)
            {
                if (_map.TryGetValue(core, out hit)) return lead + hit + trail;

                string suffix = null;
                string zhSuffix = null;
                if (core.EndsWith("...", StringComparison.Ordinal) && core.Length > 3)
                {
                    suffix = "...";
                    zhSuffix = "...";
                }
                else if (core.EndsWith(" :", StringComparison.Ordinal) && core.Length > 2)
                {
                    suffix = " :";
                    zhSuffix = "：";
                }
                else if (core.EndsWith(":", StringComparison.Ordinal) && core.Length > 1)
                {
                    suffix = ":";
                    zhSuffix = "：";
                }

                if (suffix != null)
                {
                    string baseText = core.Substring(0, core.Length - suffix.Length);
                    if (_map.TryGetValue(baseText, out hit)) return lead + hit + zhSuffix + trail;
                    if (baseText.IndexOf('&') >= 0 && _mapNoAmp.TryGetValue(baseText.Replace("&", ""), out hit))
                    {
                        return lead + hit + zhSuffix + trail;
                    }
                }

                if (core.IndexOf('&') >= 0 && _mapNoAmp.TryGetValue(core.Replace("&", ""), out hit))
                {
                    return lead + hit + trail;
                }
            }

            if (_dumpMissing && recordMissing && !isFormTitle && LooksTranslatable(core))
            {
                if (_missing.Add(core))
                {
                    _missingDirty = true;
                }
            }
            return raw;
        }

        private static bool LooksTranslatable(string s)
        {
            if (s.Length < 2 || s.Length > 120) return false;
            if (s.IndexOf(":\\", StringComparison.Ordinal) >= 0 ||
                s.IndexOf("http://", StringComparison.OrdinalIgnoreCase) >= 0 ||
                s.IndexOf("https://", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }
            bool hasAsciiLetter = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= 0x4E00 && c <= 0x9FFF) return false;
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z')) hasAsciiLetter = true;
            }
            return hasAsciiLetter;
        }

        private static bool ShouldTranslateControl(Control c)
        {
            // Strict whitelist: never touch TextBoxBase, ComboBox, ListBox, DataGridView, TreeView, ListView, etc.
            return (c is Form) || (c is Label) || (c is LinkLabel) || (c is Button) ||
                   (c is CheckBox) || (c is RadioButton) || (c is GroupBox) || (c is TabPage);
        }

        public static void TranslateControl(Control c)
        {
            if ((!_enabled && !_dumpMissing) || c == null || c.IsDisposed || !ShouldTranslateControl(c)) return;

            object dummy;
            if (!_hookedControls.TryGetValue(c, out dummy))
            {
                _hookedControls.Add(c, _marker);
                try { c.TextChanged += OnControlTextChanged; } catch { }
            }

            if (!_inProgress.Add(c)) return;
            try
            {
                string raw = c.Text;
                if (!string.IsNullOrEmpty(raw))
                {
                    bool isForm = c is Form;
                    string translated = TranslateText(raw, isForm, !isForm);
                    if (translated != raw)
                    {
                        c.Text = translated;
                    }
                }
            }
            catch { }
            finally
            {
                _inProgress.Remove(c);
            }
        }

        private static void OnControlTextChanged(object sender, EventArgs e)
        {
            Control c = sender as Control;
            if (c != null && !c.IsDisposed)
            {
                TranslateControl(c);
            }
        }

        public static void TranslateToolStrip(ToolStrip strip)
        {
            if ((!_enabled && !_dumpMissing) || strip == null || strip.IsDisposed) return;
            try
            {
                ToolStripItemCollection items = strip.Items;
                for (int i = 0; i < items.Count; i++)
                {
                    TranslateToolStripItem(items[i]);
                }
            }
            catch { }
        }

        public static void TranslateToolStripItem(ToolStripItem item)
        {
            if ((!_enabled && !_dumpMissing) || item == null || item.IsDisposed) return;
            if ((item is ToolStripSeparator) || (item is ToolStripControlHost)) return;

            object dummy;
            if (!_hookedItems.TryGetValue(item, out dummy))
            {
                _hookedItems.Add(item, _marker);
                try { item.TextChanged += OnToolStripItemTextChanged; } catch { }
                ToolStripDropDownItem ddiHook = item as ToolStripDropDownItem;
                if (ddiHook != null)
                {
                    try { ddiHook.DropDownOpening += OnDropDownOpening; } catch { }
                }
            }

            if (_inProgress.Add(item))
            {
                try
                {
                    bool recordMissing = !(item is ToolStripStatusLabel);
                    string rawText = item.Text;
                    if (!string.IsNullOrEmpty(rawText))
                    {
                        string tText = TranslateText(rawText, false, recordMissing);
                        if (tText != rawText) item.Text = tText;
                    }
                    string rawTip = item.ToolTipText;
                    if (!string.IsNullOrEmpty(rawTip))
                    {
                        string tTip = TranslateText(rawTip, false, recordMissing);
                        if (tTip != rawTip) item.ToolTipText = tTip;
                    }
                }
                catch { }
                finally
                {
                    _inProgress.Remove(item);
                }
            }

            ToolStripDropDownItem ddi = item as ToolStripDropDownItem;
            if (ddi != null)
            {
                try
                {
                    ToolStripItemCollection sub = ddi.DropDownItems;
                    for (int i = 0; i < sub.Count; i++)
                    {
                        TranslateToolStripItem(sub[i]);
                    }
                }
                catch { }
            }
        }

        private static void OnToolStripItemTextChanged(object sender, EventArgs e)
        {
            ToolStripItem item = sender as ToolStripItem;
            if (item != null && !item.IsDisposed)
            {
                TranslateToolStripItem(item);
            }
        }

        private static void OnDropDownOpening(object sender, EventArgs e)
        {
            ToolStripDropDownItem ddi = sender as ToolStripDropDownItem;
            if (ddi == null || ddi.IsDisposed) return;
            try
            {
                ToolStripItemCollection sub = ddi.DropDownItems;
                for (int i = 0; i < sub.Count; i++)
                {
                    TranslateToolStripItem(sub[i]);
                }
            }
            catch { }
        }

        public static void FlushMissingIfDirty(bool force = false)
        {
            if (!_dumpMissing || !_missingDirty || _missing.Count == 0) return;
            long now = Environment.TickCount64;
            if (!force && now - _lastFlushTicks < 2000) return;
            _lastFlushTicks = now;
            _missingDirty = false;

            try
            {
                List<string> sorted = new List<string>(_missing);
                sorted.Sort(StringComparer.Ordinal);

                StringBuilder sb = new StringBuilder(sorted.Count * 48 + 256);
                sb.AppendLine("msgid \"\"");
                sb.AppendLine("msgstr \"\"");
                sb.AppendLine("\"Content-Type: text/plain; charset=UTF-8\\n\"");
                sb.AppendLine("\"Language: zh_CN\\n\"");
                sb.AppendLine();

                for (int i = 0; i < sorted.Count; i++)
                {
                    sb.Append("msgid \"").Append(EscapePoString(sorted[i])).AppendLine("\"");
                    sb.AppendLine("msgstr \"\"");
                    sb.AppendLine();
                }

                string content = sb.ToString();
                string primaryPath = Path.Combine(_dictDir ?? AppContext.BaseDirectory ?? "", "zh-CN.missing.po");
                try
                {
                    File.WriteAllText(primaryPath, content, new UTF8Encoding(false));
                }
                catch
                {
                    string fallbackDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "OrCAD_LibraryBuilder_Patch");
                    Directory.CreateDirectory(fallbackDir);
                    File.WriteAllText(Path.Combine(fallbackDir, "zh-CN.missing.po"), content, new UTF8Encoding(false));
                }
            }
            catch { }
        }
    }
#endif
}
