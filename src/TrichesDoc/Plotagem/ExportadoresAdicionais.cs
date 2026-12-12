using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Autodesk.Revit.DB;
using Microsoft.VisualBasic.FileIO;
using TrichesDoc.Core.Infra;
using TrichesDoc.Revit;
using TrichesDoc.Core.Plotagem;

namespace TrichesDoc.Plotagem
{
    internal sealed class IfcPublicadoComAvisoException : Exception
    {
        internal string Arquivo { get; }

        internal IfcPublicadoComAvisoException(string arquivo, Exception causa)
            : base("IFC publicado em " + arquivo + ". O Revit não conseguiu aplicar as alterações solicitadas ao projeto: " + causa.Message, causa)
        {
            Arquivo = arquivo;
        }
    }

    internal static class ExportadoresAdicionais
    {
        internal static IReadOnlyDictionary<string, RegrasIfc> ConfiguracoesIfc(Document doc)
        {
            try { return CarregarPresetsIfc(doc); }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                // A leitura das configurações do RVT é opcional para abrir a Plotter.
                Log.Erro("Plotter: não foi possível listar as configurações IFC do projeto.", ex);
                return new Dictionary<string, RegrasIfc>();
            }
        }

        // O CLR só resolve o configurador opcional quando a chamada ocorre dentro do try.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static IReadOnlyDictionary<string, RegrasIfc> CarregarPresetsIfc(Document doc) => ExportadorIfc.Listar(doc);

        private static bool ComponenteIfcIndisponivel(Exception erro) =>
            erro is FileNotFoundException || erro is FileLoadException || erro is TypeLoadException || erro is MissingMethodException;

        internal static string Ifc(Document doc, int? idVista3D, string pastaDestino, string nome, RegrasIfc regras)
        {
            regras.Validar();
            try
            {
                Action atualizarProjeto = null;
                var arquivo = ArquivosPlotagem.Exportar(pastaDestino, nome, regras.Extensao,
                    pasta => ExportadorIfc.Gravar(doc, idVista3D, pasta, nome, regras, out atualizarProjeto),
                    regras.IncluirVinculos ? nome + " - IFC" : null);
                try { atualizarProjeto?.Invoke(); }
                catch (Exception ex) { throw new IfcPublicadoComAvisoException(arquivo, ex); }
                return arquivo;
            }
            catch (Exception ex) when (ComponenteIfcIndisponivel(ex))
            {
                throw new InvalidOperationException("Verifique a instalação do componente de exportação IFC do Revit 2023.", ex);
            }
        }

        internal static string Imagem(Document doc, int id, string pastaDestino, string nome, RegrasImagem regras)
        {
            regras.Validar();
            return ArquivosPlotagem.Publicar(pastaDestino, nome, pasta =>
            {
                using (var opcoes = new ImageExportOptions
                {
                    FilePath = Path.Combine(pasta, "imagem"),
                    HLRandWFViewsFileType = TipoImagem(regras.Linhas),
                    ShadowViewsFileType = TipoImagem(regras.Sombreadas),
                    ImageResolution = (ImageResolution)Enum.Parse(typeof(ImageResolution), "DPI_" + regras.Dpi.ToString(CultureInfo.InvariantCulture)),
                    ExportRange = ExportRange.SetOfViews,
                    ZoomType = regras.AjustarAosPixels ? ZoomFitType.FitToPage : ZoomFitType.Zoom
                })
                {
                    if (regras.AjustarAosPixels)
                    {
                        opcoes.PixelSize = regras.Pixels;
                        opcoes.FitDirection = regras.Vertical ? FitDirectionType.Vertical : FitDirectionType.Horizontal;
                    }
                    else opcoes.Zoom = regras.Zoom;
                    opcoes.SetViewsAndSheets(new List<ElementId> { ElementIdCompat.DeValor(id) });
                    doc.ExportImage(opcoes);
                }
                var arquivos = Directory.GetFiles(pasta);
                if (arquivos.Length != 1) throw new IOException("O Revit não produziu uma única imagem da vista.");
                string extensao = Path.GetExtension(arquivos[0]).ToLowerInvariant();
                if (extensao == ".jpeg") extensao = ".jpg";
                if (extensao == ".tiff") extensao = ".tif";
                if (!regras.Extensoes().Contains(extensao)) throw new IOException("A extensão de imagem retornada pelo Revit diverge das regras.");
                string destino = Path.Combine(pasta, nome + extensao);
                if (!string.Equals(arquivos[0], destino, StringComparison.OrdinalIgnoreCase)) File.Move(arquivos[0], destino);
                return extensao;
            });
        }

        private static ImageFileType TipoImagem(FormatoImagem formato)
        {
            switch (formato)
            {
                case FormatoImagem.JPEGPequeno: return ImageFileType.JPEGSmallest;
                case FormatoImagem.JPEGMedio: return ImageFileType.JPEGMedium;
                case FormatoImagem.JPEGAltaQualidade: return ImageFileType.JPEGLossless;
                default: return (ImageFileType)Enum.Parse(typeof(ImageFileType), formato.ToString());
            }
        }

        internal static string Excel(Document doc, int id, string pastaDestino, string nome, RegrasExcel regras)
        {
            regras.Validar();
            var tabela = doc.GetElement(ElementIdCompat.DeValor(id)) as ViewSchedule;
            if (tabela == null || tabela.IsTemplate || tabela.IsTitleblockRevisionSchedule || tabela.IsInternalKeynoteSchedule)
                throw new ArgumentException("Selecione uma tabela de projeto para exportar em Excel.");
            return ArquivosPlotagem.Exportar(pastaDestino, nome, ".xlsx", pasta =>
            {
                // O exportador nativo já aplica filtros, ordenação, totais, unidades e campos calculados.
                using (var opcoes = new ViewScheduleExportOptions
                {
                    Title = false, ColumnHeaders = ExportColumnHeaders.None, HeadersFootersBlanks = true,
                    FieldDelimiter = "\t", TextQualifier = ExportTextQualifier.DoubleQuote
                })
                    tabela.Export(pasta, "dados.txt", opcoes);
                var campos = tabela.Definition.GetFieldOrder().Select(tabela.Definition.GetField).Where(c => !c.IsHidden).ToList();
                string[] colunas = campos.Select(c => c.ColumnHeading).ToArray();
                using (var leitor = new TextFieldParser(Path.Combine(pasta, "dados.txt"), System.Text.Encoding.UTF8, true))
                {
                    leitor.SetDelimiters("\t");
                    leitor.HasFieldsEnclosedInQuotes = true;
                    leitor.TrimWhiteSpace = false;
                    PlanilhaPlotter.Gravar(Path.Combine(pasta, nome + ".xlsx"), tabela.Name, colunas, LerLinhas(leitor), regras);
                }
                return true;
            });
        }

        private static IEnumerable<string[]> LerLinhas(TextFieldParser leitor)
        {
            while (!leitor.EndOfData) yield return leitor.ReadFields();
        }
    }
}
