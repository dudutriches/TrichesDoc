using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using TrichesDoc.Cad;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public class PixelsBitmapOleTests
    {
        [Theory]
        [InlineData(800, 600, 1)]
        [InlineData(2048, 2048, 1)]
        [InlineData(2049, 2048, 2)]
        [InlineData(4801, 1201, 2)]
        [InlineData(1201, 4801, 2)]
        [InlineData(6031, 4999, 8)]
        public void DivideImagensGrandesSemOmitirOuRepetirPixels(int largura, int altura, int quantidade)
        {
            var faixas = PixelsBitmapOle.Faixas(new Size(largura, altura)).ToArray();
            Assert.Equal(quantidade, faixas.Length);
            int proximo = 0;
            foreach (var faixa in faixas)
            {
                Assert.InRange((long)faixa.Width * faixa.Height, 1, 4 * 1024 * 1024);
                if (largura >= altura)
                {
                    Assert.Equal(new Rectangle(proximo, 0, faixa.Width, altura), faixa);
                    proximo = faixa.Right;
                }
                else
                {
                    Assert.Equal(new Rectangle(0, proximo, largura, faixa.Height), faixa);
                    proximo = faixa.Bottom;
                }
            }
            Assert.Equal(System.Math.Max(largura, altura), proximo);
        }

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
