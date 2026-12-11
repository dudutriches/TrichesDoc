using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace TrichesDoc.Plotagem
{
    [Transaction(TransactionMode.Manual)]
    public sealed class ExportarFolhas : IExternalCommand
    {
        public Result Execute(ExternalCommandData dados, ref string message, ElementSet elements)
        {
            var ui = dados.Application;
            var doc = ui.ActiveUIDocument?.Document;
            if (doc == null || doc.IsFamilyDocument)
            {
                TaskDialog.Show("TrichesDoc", "Abra um projeto para exportar folhas ou vistas.");
                return Result.Cancelled;
            }
            try
            {
                var itens = ListarItens(doc);
                if (itens.Count == 0)
                {
                    TaskDialog.Show("TrichesDoc", "O projeto não tem folhas ou vistas imprimíveis.");
                    return Result.Cancelled;
                }
                var setups = BaseExportOptions.GetPredefinedSetupNames(doc).OrderBy(n => n).ToArray();
                var pedido = JanelaPlotter.Escolher(ui.MainWindowHandle, itens, setups, doc.Title);
                if (pedido == null) return Result.Cancelled;
                var lote = Exportar(doc, pedido);
                if (lote.Sucessos == 0 && lote.Falhas > 0 && !lote.Cancelado)
                {
                    message = "Nenhum arquivo gerado.\n" + string.Join("\n", lote.Detalhes);
                    return Result.Failed;
                }
                new TaskDialog("Plotter · TrichesDoc")
                {
                    MainInstruction = lote.Cancelado ? "Exportação interrompida" : "Exportação concluída",
                    MainContent = $"Arquivos principais gerados: {lote.Sucessos}\nFalhas: {lote.Falhas}\n\n{pedido.Pasta}",
                    ExpandedContent = string.Join("\n", lote.Detalhes)
                }.Show();
                return lote.Sucessos > 0 ? Result.Succeeded : Result.Cancelled;
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException) { return Result.Cancelled; }
            catch (Exception ex)
            {
                message = ex.Message;
                return Result.Failed;
            }
        }

        private static List<ItemPlotagem> ListarItens(Document doc)
        {
            int atual = doc.ActiveView.Id.IntegerValue;
            var itens = new List<ItemPlotagem>();
            using (var coletor = new FilteredElementCollector(doc))
            {
                foreach (var vista in coletor.OfClass(typeof(View)).Cast<View>())
                {
                    var folha = vista as ViewSheet;
                    if (vista.IsTemplate || folha?.IsPlaceholder == true || !vista.CanBePrinted) continue;
                    itens.Add(new ItemPlotagem
                    {
                        Id = vista.Id.IntegerValue,
                        Atual = vista.Id.IntegerValue == atual,
                        Tipo = folha == null ? "Vista" : "Folha",
                        Numero = folha?.SheetNumber ?? "",
                        Nome = vista.Name,
                        Arquivo = ArquivosPlotagem.NomeSeguro(folha == null ? vista.Name : folha.SheetNumber + " - " + vista.Name)
                    });
                }
            }
            return itens.OrderBy(i => i.Tipo).ThenBy(i => i.Numero).ThenBy(i => i.Nome).ToList();
        }

        internal sealed class Resultado
        {
            internal readonly List<string> Detalhes = new List<string>();
            internal int Sucessos;
            internal int Falhas;
            internal bool Cancelado;
        }

        internal static Resultado Exportar(Document doc, PedidoPlotagem pedido)
        {
            pedido.Validar();
            var lote = new Resultado();

            void Gravar(string nome, string extensao, Func<string, bool> gravar)
            {
                try
                {
                    string saida = ArquivosPlotagem.Exportar(pedido.Pasta, nome, extensao, gravar);
                    lote.Detalhes.Add("Gerado: " + saida);
                    lote.Sucessos++;
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    lote.Detalhes.Add(nome + extensao + " — " + ex.Message);
                    lote.Falhas++;
                }
            }

            try
            {
                if (pedido.Pdf && pedido.CombinarPdf)
                {
                    var ids = pedido.Itens.Select(i => new ElementId(i.Id)).ToList();
                    Gravar(pedido.NomePdf, ".pdf", pasta => ExportarPdf(doc, pasta, pedido.NomePdf, ids));
                }
                foreach (var item in pedido.Itens)
                {
                    var ids = new List<ElementId> { new ElementId(item.Id) };
                    if (pedido.Pdf && !pedido.CombinarPdf)
                        Gravar(item.Arquivo, ".pdf", pasta => ExportarPdf(doc, pasta, item.Arquivo, ids));
                    if (pedido.Dwg)
                        Gravar(item.Arquivo, ".dwg", pasta =>
                        {
                            using (var opcoes = string.IsNullOrEmpty(pedido.ConfiguracaoDwg)
                                ? new DWGExportOptions()
                                : DWGExportOptions.GetPredefinedOptions(doc, pedido.ConfiguracaoDwg))
                            {
                                if (opcoes == null) throw new InvalidOperationException("Configuração DWG indisponível.");
                                opcoes.MergedViews = pedido.MesclarDwg;
                                if (!doc.Export(pasta, item.Arquivo, ids, opcoes)) return false;
                                IncorporarImagensDwg.Processar(pasta);
                                return true;
                            }
                        });
                }
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException) { lote.Cancelado = true; }
            return lote;
        }

        private static bool ExportarPdf(Document doc, string pasta, string nome, IList<ElementId> ids)
        {
            using (var opcoes = new PDFExportOptions
            {
                Combine = true,
                FileName = nome,
                PaperFormat = ExportPaperFormat.Default,
                PaperPlacement = PaperPlacementType.Center,
                StopOnError = true
            })
                return doc.Export(pasta, ids, opcoes);
        }
    }
}
