using System;
using Autodesk.Revit.DB;
using TrichesDoc.Core.Plotagem;

namespace TrichesDoc.Plotagem
{
    internal static class AplicarRegrasPdf
    {
        internal static PDFExportOptions Criar(RegrasPdf regras, string nome)
        {
            regras.Validar();
            var opcoes = new PDFExportOptions();
            try
            {
                // A fila já separou as pranchas em saídas. Combine permite definir o nome
                // também quando o grupo tem somente uma prancha.
                opcoes.Combine = true;
                opcoes.FileName = nome;
                opcoes.StopOnError = true;
                opcoes.PaperFormat = (ExportPaperFormat)Enum.Parse(typeof(ExportPaperFormat), regras.Papel);
                opcoes.PaperPlacement = PaperPlacementType.Center;
                if (opcoes.PaperFormat != ExportPaperFormat.Default)
                {
                    opcoes.PaperOrientation = regras.Orientacao == OrientacaoPdf.Retrato ? PageOrientationType.Portrait :
                        regras.Orientacao == OrientacaoPdf.Paisagem ? PageOrientationType.Landscape : PageOrientationType.Auto;
                    if (!regras.Centralizar)
                    {
                        opcoes.PaperPlacement = PaperPlacementType.LowerLeft;
                        opcoes.OriginOffsetX = UnitUtils.ConvertToInternalUnits(regras.DeslocamentoXmm, UnitTypeId.Millimeters);
                        opcoes.OriginOffsetY = UnitUtils.ConvertToInternalUnits(regras.DeslocamentoYmm, UnitTypeId.Millimeters);
                    }
                    opcoes.ZoomType = regras.AjustarAPagina ? ZoomType.FitToPage : ZoomType.Zoom;
                    if (!regras.AjustarAPagina) opcoes.ZoomPercentage = regras.Zoom;
                }
                if (!regras.UsarGraficosDoRevit)
                {
                    opcoes.AlwaysUseRaster = regras.Rasterizar;
                    opcoes.RasterQuality = (RasterQualityType)regras.QualidadeRaster;
                    opcoes.ExportQuality = (PDFExportQualityType)regras.Resolucao;
                    opcoes.ColorDepth = regras.Cor == CorPdf.PretoEBranco ? ColorDepthType.BlackLine :
                        regras.Cor == CorPdf.Cinza ? ColorDepthType.GrayScale : ColorDepthType.Color;
                    opcoes.ViewLinksInBlue = regras.LinksEmAzul;
                    opcoes.HideReferencePlane = regras.OcultarPlanosReferencia;
                    opcoes.HideUnreferencedViewTags = regras.OcultarIdentificadores;
                    opcoes.HideScopeBoxes = regras.OcultarCaixasEscopo;
                    opcoes.HideCropBoundaries = regras.OcultarRecortes;
                    opcoes.ReplaceHalftoneWithThinLines = regras.MeioTomLinhasFinas;
                    opcoes.MaskCoincidentLines = regras.MascararLinhas;
                }
                return opcoes;
            }
            catch
            {
                opcoes.Dispose();
                throw;
            }
        }
    }
}
