using System.Drawing;
using System.Drawing.Imaging;
using TrichesDoc.Cad;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public class PixelsBitmapOleTests
    {
        [Theory]
        [InlineData(72)]
        [InlineData(300)]
        public void CopiaOsPixelsAteAsBordasComDpiDiferenteDoDestino(int dpi)
        {
            using (var origem = new Bitmap(100, 40, PixelFormat.Format32bppArgb))
            using (var dib = new Bitmap(100, 40, PixelFormat.Format24bppRgb))
            {
                origem.SetResolution(dpi, dpi);
                dib.SetResolution(96, 96);
                using (var grafico = Graphics.FromImage(origem))
                {
                    grafico.PageUnit = GraphicsUnit.Pixel;
                    grafico.Clear(Color.Transparent);
                    grafico.FillRectangle(Brushes.Red, 0, 0, 37, 40);
                    grafico.FillRectangle(Brushes.Blue, 80, 17, 20, 23);
                }
                PixelsBitmapOle.CopiarSobrePapel(origem, dib);
                for (int y = 0; y < origem.Height; y++)
                for (int x = 0; x < origem.Width; x++)
                {
                    var cor = origem.GetPixel(x, y);
                    int esperado = cor.A == 0 ? Color.White.ToArgb() : cor.ToArgb();
                    Assert.Equal(esperado, dib.GetPixel(x, y).ToArgb());
                }
            }
        }
    }
}
