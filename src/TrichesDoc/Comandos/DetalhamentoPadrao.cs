using System;
using System.Diagnostics;
using System.Linq;
using System.Windows.Input;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using TrichesDoc.Core.Documentacao;
using TrichesDoc.Core.Infra;
using TrichesDoc.Janelas;
using TrichesDoc.Revit.Documentacao;

namespace TrichesDoc.Comandos
{
    [Transaction(TransactionMode.Manual)]
    public sealed class DetalhamentoPadrao : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
        {
            Log.Configurar(Caminhos.PastaLogs);
            string execucao = Guid.NewGuid().ToString("N").Substring(0, 8);
            void Registrar(string etapa) => Log.Info($"Detalhamento Automático [{execucao}] · {etapa}");

            var app = commandData.Application;
            var uidoc = app.ActiveUIDocument;
            var doc = uidoc?.Document;
            var vista = uidoc?.ActiveGraphicalView as ViewPlan;
            if (doc == null || doc.IsReadOnly || doc.IsModifiable || doc.IsFamilyDocument)
            {
                Registrar("decisão=documento_incompatível");
                Dialogos.Aviso("Abra uma planta de um projeto editável para usar o Detalhamento Automático.");
                return Result.Cancelled;
            }
            try
            {
                DetalhamentoFrame.ValidateView(doc, vista);
                var configuracao = JanelaDetalhamentoPadrao.Mostrar(app.MainWindowHandle, doc, vista,
                    uidoc.Selection.GetElementIds().ToArray());
                if (configuracao == null)
                {
                    Registrar("decisão=disciplina_cancelada");
                    return Result.Cancelled;
                }
                Registrar($"coleta · disciplina={configuracao.Disciplina} execuções={configuracao.QuantidadeColetas} tempo_total_ms={configuracao.TempoColetaMs} " +
                    $"candidatos={configuracao.Coleta.Alvos.Count} grupos={configuracao.Coleta.Grupos.Count} " +
                    $"ignorados={configuracao.Coleta.Ignorados.Count} grupos_selecionados={configuracao.Opcoes?.Tipos.Count ?? 0}");
                if (configuracao.Opcoes == null)
                {
                    Registrar("decisão=configuração_cancelada");
                    return Result.Cancelled;
                }
                if (!doc.Equals(app.ActiveUIDocument?.Document) || uidoc.ActiveGraphicalView?.Id != vista.Id)
                    throw new InvalidOperationException("A planta ativa mudou durante a configuração.");

                LoteMedicaoEtiquetas lote;
                System.Collections.Generic.IReadOnlyList<MedidaTintaDetalhamento> medidas;
                DetalhamentoRaster raster;
                var relogioPrevia = Stopwatch.StartNew();
                var relogio = new Stopwatch();
                var cursor = Mouse.OverrideCursor;
                try
                {
                    Mouse.OverrideCursor = Cursors.Wait;
                    relogio.Start();
                    lote = MedicaoEtiquetas.Medir(app, doc, vista, configuracao.Coleta, configuracao.Opcoes.Tipos);
                    medidas = lote.Obtidas;
                    relogio.Stop();
                    Registrar($"medição · tempo_ms={relogio.ElapsedMilliseconds} pedidos={lote.Total} " +
                        $"tinta_obtida={medidas.Count} tinta_indisponível={lote.Indisponiveis} " +
                        $"reutilizadas={lote.Reutilizadas} fora_do_limite={lote.ForaDoLimite}");
                    relogio.Restart();
                    raster = DetalhamentoRaster.Capture(uidoc, vista);
                    relogio.Stop();
                    Registrar($"captura · tempo_ms={relogio.ElapsedMilliseconds} imagem={(raster == null ? "ausente" : "capturada")}");
                }
                finally { Mouse.OverrideCursor = cursor; }

                using (var grupo = new TransactionGroup(doc, "Detalhamento Automático"))
                {
                    if (grupo.Start() != TransactionStatus.Started)
                        throw new InvalidOperationException("O Revit recusou iniciar a prévia.");
                    int? tagsDescartadas = null;
                    try
                    {
                        ResultadoDetalhamentoPadrao resultado;
                        long tempoMotorMs;
                        using (var transacao = new Transaction(doc, "Prévia do Detalhamento Automático"))
                        {
                            if (transacao.Start() != TransactionStatus.Started)
                                throw new InvalidOperationException("O Revit recusou a transação da prévia.");
                            relogio.Restart();
                            resultado = DetalhamentoPadraoMotor.Executar(doc, vista, configuracao.Coleta,
                                configuracao.Opcoes, raster, medidas);
                            tempoMotorMs = relogio.ElapsedMilliseconds;
                            if (transacao.Commit() != TransactionStatus.Committed)
                                throw new InvalidOperationException("O Revit não confirmou a transação da prévia.");
                            relogio.Stop();
                        }
                        if (lote.Indisponiveis > 0)
                            resultado.Avisos.Add($"Amostras de tinta indisponíveis na medição: {lote.Indisponiveis}.");
                        if (lote.ForaDoLimite > 0)
                            resultado.Avisos.Add($"Amostras além do limite de {LoteMedicaoEtiquetas.Limite} por prévia: {lote.ForaDoLimite}.");
                        Registrar($"motor · tempo_ms={tempoMotorMs} commit_ms={relogio.ElapsedMilliseconds - tempoMotorMs} " +
                            $"imagem_calibrada={resultado.RasterCalibrado} " +
                            $"tags={resultado.Criadas.Count} pendências={resultado.Pendencias.Count} avisos={resultado.Avisos.Count}");
                        relogio.Restart();
                        uidoc.RefreshActiveView();
                        relogio.Stop();
                        relogioPrevia.Stop();
                        Registrar($"prévia · atualização_vista_ms={relogio.ElapsedMilliseconds} tempo_total_ms={relogioPrevia.ElapsedMilliseconds}");
                        if (JanelaResultadoDetalhamento.Mostrar(app.MainWindowHandle, uidoc, resultado, configuracao.Coleta.Ignorados) &&
                            resultado.Criadas.Count > 0)
                        {
                            if (grupo.Assimilate() != TransactionStatus.Committed)
                                throw new InvalidOperationException("O Revit não confirmou o Detalhamento Automático.");
                            Registrar($"decisão=aplicada tags={resultado.Criadas.Count}");
                            return Result.Succeeded;
                        }
                        tagsDescartadas = resultado.Criadas.Count;
                        return resultado.Criadas.Count == 0 ? Result.Succeeded : Result.Cancelled;
                    }
                    finally
                    {
                        TransactionStatus estado = grupo.GetStatus();
                        if (estado == TransactionStatus.Started)
                        {
                            estado = grupo.RollBack();
                            if (estado != TransactionStatus.RolledBack)
                                throw new InvalidOperationException("O Revit não desfez a prévia.");
                        }
                        if (estado == TransactionStatus.RolledBack && tagsDescartadas.HasValue)
                        {
                            // O commit da prévia invalida o cache. Só a reversão confirmada restitui o modelo medido.
                            MedicaoEtiquetas.GuardarAposReversao(lote);
                            Registrar(tagsDescartadas.Value == 0 ? "decisão=sem_tags" : $"decisão=descartada tags={tagsDescartadas.Value}");
                        }
                    }
                }
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                Registrar("decisão=cancelada_pelo_Revit");
                return Result.Cancelled;
            }
            catch (Exception ex)
            {
                Registrar("decisão=falha");
                Log.Erro("Erro no comando Detalhamento Automático.", ex);
                Dialogos.Erro("Detalhamento Automático", ex.Message);
                return Result.Failed;
            }
        }
    }
}
