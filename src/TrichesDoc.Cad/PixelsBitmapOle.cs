using System;
using System.Collections.Generic;
using System.Drawing;

namespace TrichesDoc.Cad
{
    internal static class PixelsBitmapOle
    {
        // O servidor OLE do Windows deixa de apresentar DIBs grandes. O cache usa
        // quatro bytes por pixel. Cada faixa admite até 16 MiB de pixels e mantém a resolução.
        internal static IEnumerable<Rectangle> Faixas(Size tamanho)
        {
            const int maxPixels = 4 * 1024 * 1024;
            bool vertical = tamanho.Width >= tamanho.Height;
            int maior = Math.Max(tamanho.Width, tamanho.Height);
            int menor = Math.Min(tamanho.Width, tamanho.Height);
            int limite = Math.Max(1, maxPixels / menor);
            int quantidade = (int)(((long)maior + limite - 1) / limite);
            for (int i = 0; i < quantidade; i++)
            {
                int inicio = (int)((long)i * maior / quantidade);
                int fim = (int)((long)(i + 1) * maior / quantidade);
                yield return vertical ? new Rectangle(inicio, 0, fim - inicio, menor)
                    : new Rectangle(0, inicio, menor, fim - inicio);
            }
        }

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
