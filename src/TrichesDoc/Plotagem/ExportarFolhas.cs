using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using TrichesDoc.Core.Infra;
using TrichesDoc.Revit;
using TrichesDoc.Core.Plotagem;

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
                var setups = BaseExportOptions.GetPredefinedSetupNames(doc).OrderBy(n => n).ToArray();
                var presetsIfc = ExportadoresAdicionais.ConfiguracoesIfc(doc);
                bool algumSucesso = false;
                string referenciaPasta = CaminhoReferencia(doc);
                while (true)
                {
                    System.Windows.ResourceDictionary estilo = null;
                    var pedido = JanelaPlotter.Escolher(ui.MainWindowHandle, ListarItens(doc), setups, doc.Title,
                        new ParametrosNomeRevit(doc), presetsIfc, recursos => estilo = recursos, referenciaPasta);
                    if (pedido == null) return algumSucesso ? Result.Succeeded : Result.Cancelled;
                    referenciaPasta = pedido.Pasta;
                    JanelaFilaPlotter fila;
                    using (var cad = new IncorporarImagensDwg())
                    {
                        fila = new JanelaFilaPlotter(ui.MainWindowHandle, estilo, pedido, saida => Gerar(doc, pedido, saida, cad));
                        fila.FilaParada += cad.Encerrar;
                        fila.Mostrar();
                    }
                    var lote = fila.Resultado();
                    Registrar(doc, pedido, lote);
                    algumSucesso |= lote.Sucessos > 0;
                    if (fila.NovoLote) continue;
                    if (algumSucesso) return Result.Succeeded;
                    if (lote.Falhas == 0 || lote.Cancelado) return Result.Cancelled;
                    message = lote.PrimeiraFalha + "\nRegistro: " + Log.ArquivoDeHoje;
                    return Result.Failed;
                }
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException) { return Result.Cancelled; }
            catch (Exception ex)
            {
                Log.Erro("Falha ao executar o Plotter.", ex);
                message = ex.Message;
                return Result.Failed;
            }
        }

        private static string CaminhoReferencia(Document doc)
        {
            if (!string.IsNullOrWhiteSpace(doc.PathName)) return doc.PathName;
            if (!doc.IsWorkshared) return null;
            try
            {
                var central = doc.GetWorksharingCentralModelPath();
                return central == null || central.ServerPath ? null : ModelPathUtils.ConvertModelPathToUserVisiblePath(central);
            }
            catch (Exception) { return null; }
        }

        private static List<ItemPlotagem> ListarItens(Document doc)
        {
            long atual = ElementIdCompat.Valor(doc.ActiveView?.Id);
            var itens = new List<ItemPlotagem>();
            using (var coletor = new FilteredElementCollector(doc))
            {
                foreach (var vista in coletor.OfClass(typeof(View)).Cast<View>())
                {
                    var folha = vista as ViewSheet;
                    var tabela = vista as ViewSchedule;
                    if (vista.IsTemplate || folha?.IsPlaceholder == true || tabela?.IsTitleblockRevisionSchedule == true ||
                        tabela?.IsInternalKeynoteSchedule == true || (tabela == null && !vista.CanBePrinted && !(vista is View3D))) continue;
                    long id = ElementIdCompat.Valor(vista.Id);
                    itens.Add(new ItemPlotagem
                    {
                        Id = checked((int)id),
                        Atual = id == atual,
                        Tipo = folha != null ? "Folha" : tabela != null ? "Tabela" : "Vista",
                        TipoVista = folha != null ? "Folha" : tabela != null ? "Tabela" :
                            vista.get_Parameter(BuiltInParameter.VIEW_FAMILY)?.AsValueString() ?? vista.ViewType.ToString(),
                        Imprimivel = vista.CanBePrinted, Vista3D = vista is View3D,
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
            internal int Pdfs;
            internal int Dwgs;
            internal int Ifcs, Imagens, Planilhas;
            internal int Sucessos => Pdfs + Dwgs + Ifcs + Imagens + Planilhas;
            internal int Falhas;
            internal string PrimeiraFalha;
            internal bool Cancelado;

            internal void Incluir(FormatoPlotagem formato, string saida)
            {
                Detalhes.Add("Gerado: " + saida);
                switch (formato)
                {
                    case FormatoPlotagem.Pdf: Pdfs++; break;
                    case FormatoPlotagem.Dwg: Dwgs++; break;
                    case FormatoPlotagem.Ifc: Ifcs++; break;
                    case FormatoPlotagem.Imagem: Imagens++; break;
                    case FormatoPlotagem.Excel: Planilhas++; break;
                }
            }

            internal void Falhou(string erro)
            {
                if (Falhas == 0) PrimeiraFalha = erro;
                Falhas++;
                Detalhes.Add(erro);
            }
        }

        internal static Resultado Exportar(Document doc, PedidoPlotagem pedido)
        {
            pedido.Validar();
            var lote = new Resultado();
            using (var cad = new IncorporarImagensDwg())
            {
                foreach (var saida in pedido.Planejar())
                {
                    try { lote.Incluir(saida.Formato, Gerar(doc, pedido, saida, cad)); }
                    catch (IfcPublicadoComAvisoException ex) { lote.Incluir(saida.Formato, ex.Arquivo); lote.Detalhes.Add(ex.Message); }
                    catch (Autodesk.Revit.Exceptions.OperationCanceledException) { lote.Cancelado = true; break; }
                    catch (Exception ex) { lote.Falhou(saida.Nome + " (" + saida.Formato + "): " + ex.Message); }
                }
            }
            Registrar(doc, pedido, lote);
            return lote;
        }

        private static void Registrar(Document doc, PedidoPlotagem pedido, Resultado lote)
        {
            string resumo = $"TrichesDoc Plotter | PDF={lote.Pdfs} | DWG={lote.Dwgs} | IFC={lote.Ifcs} | imagens={lote.Imagens} | Excel={lote.Planilhas} | falhas={lote.Falhas} | cancelado={lote.Cancelado} | destino={pedido.Pasta}";
            Log.Info(resumo);
            doc.Application.WriteJournalComment(resumo + (lote.Falhas > 0 ? " | " + lote.PrimeiraFalha + " | log=" + Log.ArquivoDeHoje : ""), true);
        }

        private static string Gerar(Document doc, PedidoPlotagem pedido, SaidaPlotagem saida, IncorporarImagensDwg cad)
        {
            string nome = saida.Nome;
            var ids = saida.Itens.Select(i => ElementIdCompat.DeValor(i.Id)).ToList();
            string subpasta = pedido.SubpastaDestino(saida.Formato);
            string pastaDestino = subpasta == null ? pedido.Pasta : Path.Combine(pedido.Pasta, subpasta);
            string arquivo;
            try
            {
                switch (saida.Formato)
                {
                    case FormatoPlotagem.Pdf:
                        arquivo = ArquivosPlotagem.Exportar(pastaDestino, nome, ".pdf", pasta =>
                        {
                            using (var opcoes = AplicarRegrasPdf.Criar(pedido.Regras.Pdf, nome)) return doc.Export(pasta, ids, opcoes);
                        });
                        break;
                    case FormatoPlotagem.Dwg:
                        saida.DwgRecuperado = false;
                        arquivo = ArquivosPlotagem.Exportar(pastaDestino, nome, ".dwg", pasta =>
                        {
                            var escolha = pedido.ConfiguracaoDwg;
                            using (var opcoes = string.IsNullOrEmpty(escolha.Preset)
                                ? new DWGExportOptions() : DWGExportOptions.GetPredefinedOptions(doc, escolha.Preset))
                            {
                                if (opcoes == null) throw new InvalidOperationException("Configuração DWG indisponível.");
                                if (escolha.CoresDaVista)
                                {
                                    opcoes.Colors = ExportColorMode.TrueColorPerView;
                                    opcoes.PropOverrides = PropOverrideMode.ByEntity;
                                }
                                opcoes.MergedViews = pedido.MesclarDwg;
                                Log.Info($"Plotter: DWG {nome} · {escolha} · cores={opcoes.Colors} · sobreposições={opcoes.PropOverrides}");
                                if (!doc.Export(pasta, nome, ids, opcoes)) return false;
                                if (pedido.Regras.Dwg.IncorporarImagens) saida.DwgRecuperado = cad.Processar(pasta);
                                return true;
                            }
                        });
                        break;
                    case FormatoPlotagem.Ifc:
                        arquivo = ExportadoresAdicionais.Ifc(doc, saida.Itens.FirstOrDefault()?.Id, pastaDestino, nome, pedido.Regras.Ifc);
                        break;
                    case FormatoPlotagem.Imagem:
                        arquivo = ExportadoresAdicionais.Imagem(doc, saida.Itens[0].Id, pastaDestino, nome, pedido.Regras.Imagem);
                        break;
                    case FormatoPlotagem.Excel:
                        arquivo = ExportadoresAdicionais.Excel(doc, saida.Itens[0].Id, pastaDestino, nome, pedido.Regras.Excel);
                        break;
                    default: throw new InvalidOperationException("Formato indisponível.");
                }
                string relativo = subpasta == null ? arquivo : Path.Combine(subpasta, arquivo);
                Log.Info("Plotter: gerado " + Path.Combine(pedido.Pasta, relativo));
                return relativo;
            }
            catch (IfcPublicadoComAvisoException ex) { Log.Info("Plotter: " + ex.Message); throw; }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException) { throw; }
            catch (Exception ex) { Log.Erro("Plotter: " + saida.Formato + " / " + nome, ex); throw; }
        }
    }
}
