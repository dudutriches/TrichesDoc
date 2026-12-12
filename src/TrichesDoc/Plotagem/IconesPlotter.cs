using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using TrichesDoc.Core.Plotagem;

namespace TrichesDoc.Plotagem
{
    internal static class IconesPlotter
    {
        internal static FrameworkElement CriarIcone(FormatoPlotagem formato, double tamanho, bool selecionado)
        {
            string simbolo;
            switch (formato)
            {
                case FormatoPlotagem.Pdf: simbolo = "M6,18 H17 M6,15 C10,14 12,6 10,6 C8,7 11,15 17,14"; break;
                case FormatoPlotagem.Dwg: simbolo = "M5,18 L11,7 17,18 Z M8,16 L11,11 14,16 Z"; break;
                case FormatoPlotagem.Ifc: simbolo = "M5,11 L11,8 17,11 17,17 11,20 5,17 Z M5,11 L11,14 17,11 M11,14 V20"; break;
                case FormatoPlotagem.Imagem: simbolo = "M5,10 H17 V19 H5 Z M5,17 L9,13 12,16 14,14 17,17 M14,12 H14.2"; break;
                case FormatoPlotagem.Excel: simbolo = "M5,9 H17 V19 H5 Z M5,12 H17 M5,15.5 H17 M9,12 V19"; break;
                default: throw new ArgumentOutOfRangeException(nameof(formato));
            }
            var path = new Path
            {
                Data = Geometry.Parse("M3,1 H14 L20,7 V23 H3 Z M14,1 V7 H20 " + simbolo),
                Stretch = Stretch.Uniform, StrokeThickness = 1.25, StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 21, Height = 24
            };
            path.SetResourceReference(Shape.StrokeProperty, selecionado ? "Cor" + formato : "TextoSecundario");
            return new Viewbox { Width = tamanho, Height = tamanho, Child = path };
        }
    }
}
