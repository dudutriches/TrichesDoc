using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using TrichesDoc.Core.Documentacao;
using TrichesDoc.Core.Infra;

namespace TrichesDoc.Revit.Documentacao
{
    internal readonly struct AlvoRasterDetalhamento
    {
        internal AlvoRasterDetalhamento(XYZ inicio, XYZ fim, bool horizontal)
        {
            Inicio = inicio;
            Fim = fim;
            Horizontal = horizontal;
        }

        internal XYZ Inicio { get; }
        internal XYZ Fim { get; }
        internal bool Horizontal { get; }
    }

    internal sealed class DetalhamentoRaster
    {
        private readonly BitArray _ink;
        private readonly double _scaleX;
        private readonly double _scaleY;

        private DetalhamentoRaster(Bitmap bitmap, CaixaPapel bounds)
        {
            Bounds = bounds;
            Width = bitmap.Width;
            Height = bitmap.Height;
            _scaleX = Width / (bounds.MaxX - bounds.MinX);
            _scaleY = Height / (bounds.MaxY - bounds.MinY);
            _ink = new BitArray(checked(Width * Height));

            BitmapData data = bitmap.LockBits(new System.Drawing.Rectangle(0, 0, Width, Height), ImageLockMode.ReadOnly,
                PixelFormat.Format24bppRgb);
            try
            {
                var row = new byte[Width * 3];
                for (int y = 0; y < Height; y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length);
                    int offset = y * Width;
                    for (int x = 0, i = 0; x < Width; x++, i += 3)
                    {
                        if (row[i] < 240 || row[i + 1] < 240 || row[i + 2] < 240)
                            _ink[offset + x] = true;
                    }
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }

        internal CaixaPapel Bounds { get; }
        internal int Width { get; }
        internal int Height { get; }

        internal bool Drawn(CaixaPapel box)
        {
            // Fora da área comprovada, a imagem não autoriza colocar o identificador.
            if (!Contains(box))
                return true;

            int left = (int)Math.Floor((box.MinX - Bounds.MinX) * _scaleX);
            int right = (int)Math.Ceiling((box.MaxX - Bounds.MinX) * _scaleX);
            int top = (int)Math.Floor((Bounds.MaxY - box.MaxY) * _scaleY);
            int bottom = (int)Math.Ceiling((Bounds.MaxY - box.MinY) * _scaleY);
            if (left < 0 || top < 0 || right > Width || bottom > Height)
                return true;

            for (int y = top; y < bottom; y++)
            {
                int row = y * Width;
                for (int x = left; x < right; x++)
                    if (_ink[row + x])
                        return true;
            }
            return false;
        }

        private bool Contains(CaixaPapel box) => Bounds.MinX <= box.MinX && Bounds.MinY <= box.MinY &&
            Bounds.MaxX >= box.MaxX && Bounds.MaxY >= box.MaxY;

        internal string CalibrationProblem(DetalhamentoFrame frame, IReadOnlyList<AlvoRasterDetalhamento> targets)
        {
            int seen = 0, filled = 0, free = 0;
            foreach (AlvoRasterDetalhamento target in targets)
            {
                PontoPapel a = frame.Paper(target.Inicio);
                PontoPapel b = frame.Paper(target.Fim);
                PontoPapel middle = (a + b) * 0.5;
                var center = new CaixaPapel(middle.X - 0.4, middle.Y - 0.4, middle.X + 0.4, middle.Y + 0.4);
                if (Contains(center) && Drawn(center))
                    seen++;

                double dx = b.X - a.X;
                double dy = b.Y - a.Y;
                double length = Math.Sqrt(dx * dx + dy * dy);
                if (!target.Horizontal || length <= 1e-7)
                    continue;
                foreach (double distance in new[] { -9.0, -5.0, 5.0, 9.0 })
                {
                    double x = middle.X - dy / length * distance;
                    double y = middle.Y + dx / length * distance;
                    var probe = new CaixaPapel(x - 3, y - 1.5, x + 3, y + 1.5);
                    if (!Contains(probe))
                        continue;
                    if (Drawn(probe))
                        filled++;
                    else
                        free++;
                }
            }
            if (seen < 0.8 * targets.Count)
                return "Imagem da vista desalinhada dos hospedeiros; textos do CAD/vínculos não foram conferidos.";
            if (filled >= 12 && free == 0)
                return "Fundo da vista preenchido (hachura, cor ou imagem); textos do CAD/vínculos não foram conferidos.";
            return null;
        }

        internal static DetalhamentoRaster Capture(UIDocument uidoc, ViewPlan view, DetalhamentoFrame frame = null)
        {
            Document doc = uidoc.Document;
            if (doc.IsModifiable || uidoc.ActiveGraphicalView?.Id != view.Id)
                return null;
            UIView[] windows = uidoc.GetOpenUIViews().Where(window => window.ViewId == view.Id).ToArray();
            if (windows.Length != 1)
                return null;

            UIView ui = windows[0];
            IList<XYZ> before = null;
            string temp = null;
            try
            {
                before = ui.GetZoomCorners();
                if (before.Count != 2 || before[0].IsAlmostEqualTo(before[1]))
                    return null;
                ui.ZoomToFit();

                frame = frame ?? new DetalhamentoFrame(view);
                IList<XYZ> corners = ui.GetZoomCorners();
                if (corners.Count != 2)
                    return null;
                CaixaPapel bounds = CaixaPapel.Envolver(corners.Select(frame.Paper));
                double widthMm = bounds.MaxX - bounds.MinX;
                double heightMm = bounds.MaxY - bounds.MinY;
                if (widthMm <= 0 || heightMm <= 0)
                    return null;
                int size = (int)Math.Min(12000, widthMm * 5.0);
                if (size < widthMm * 2.5 || size < 1)
                    return null;

                temp = Path.Combine(Path.GetTempPath(), "triches-view-raster-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(temp);
                using (var options = new ImageExportOptions())
                {
                    options.FilePath = Path.Combine(temp, "view");
                    options.ExportRange = ExportRange.VisibleRegionOfCurrentView;
                    options.ZoomType = ZoomFitType.FitToPage;
                    options.FitDirection = FitDirectionType.Horizontal;
                    options.PixelSize = size;
                    options.ImageResolution = ImageResolution.DPI_150;
                    options.HLRandWFViewsFileType = ImageFileType.PNG;
                    options.ShadowViewsFileType = ImageFileType.PNG;
                    doc.ExportImage(options);
                }

                string[] images = Directory.GetFiles(temp, "*.png");
                if (images.Length != 1)
                    return null;
                using (var bitmap = new Bitmap(images[0]))
                {
                    if (Math.Abs(bitmap.Width * heightMm - bitmap.Height * widthMm) > 2 * Math.Max(widthMm, heightMm))
                        return null;
                    return new DetalhamentoRaster(bitmap, bounds);
                }
            }
            catch (Exception ex)
            {
                // Sem imagem comprovada, a coleta mantém os obstáculos nativos conservadores.
                Log.Erro($"Detalhamento sem imagem da vista {view.Name}. Usando obstáculos nativos.", ex);
                return null;
            }
            finally
            {
                if (before?.Count == 2)
                {
                    try { ui.ZoomAndCenterRectangle(before[0], before[1]); }
                    catch (Autodesk.Revit.Exceptions.InvalidOperationException) { }
                    catch (Autodesk.Revit.Exceptions.ArgumentException) { }
                }
                if (temp != null && Directory.Exists(temp))
                {
                    try
                    {
                        foreach (string file in Directory.EnumerateFiles(temp))
                            File.Delete(file);
                        Directory.Delete(temp);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }
    }
}
