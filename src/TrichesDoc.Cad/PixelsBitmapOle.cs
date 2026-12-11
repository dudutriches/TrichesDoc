using System.Drawing;

namespace TrichesDoc.Cad
{
    internal static class PixelsBitmapOle
    {
        internal static void CopiarSobrePapel(Image origem, Bitmap destino)
        {
            // O enquadramento vem dos cantos em WCS. O DPI do raster não altera os pixels do DIB.
            var pixels = new Rectangle(0, 0, origem.Width, origem.Height);
            using (var desenho = Graphics.FromImage(destino))
            {
                desenho.PageUnit = GraphicsUnit.Pixel;
                desenho.Clear(Color.White);
                desenho.DrawImage(origem, pixels, pixels, GraphicsUnit.Pixel);
            }
        }
    }
}
