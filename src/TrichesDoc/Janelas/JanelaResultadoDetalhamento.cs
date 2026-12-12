using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using Autodesk.Revit.DB;
using Newtonsoft.Json.Linq;
using TrichesDoc.Core.Config;
using TrichesDoc.Core.Documentacao;
using TrichesDoc.Core.Infra;
using TrichesDoc.Core.Servicos;
using TrichesDoc.Revit;
using TrichesDoc.Revit.Documentacao;
using UIDocument = Autodesk.Revit.UI.UIDocument;

namespace TrichesDoc.Janelas
{
    internal sealed class JanelaResultadoDetalhamento : Window
    {
        private const string Titulo = "Prévia do Detalhamento Automático";

        internal static bool Mostrar(IntPtr dono, UIDocument uidoc, ResultadoDetalhamentoPadrao resultado,
            ConfiguracaoDetalhamentoPadrao configuracao)
        {
            var ignorados = configuracao.Coleta.Ignorados;
            string disciplina = configuracao.Disciplina == DisciplinaDetalhamento.Ppci ? "PPCI" : "Hidrossanitário";
            string escopo = configuracao.ApenasSelecao ? $"Seleção atual ({configuracao.QuantidadeSelecao})" : "Toda a vista ativa";
            string contexto = $"{disciplina} · {configuracao.NomeVista} · 1:{configuracao.Escala} · {escopo}";
            if (!JanelaWeb.Disponivel())
                return new JanelaResultadoDetalhamento(dono, uidoc, resultado, ignorados, contexto).ShowDialog() == true;

            var ids = new HashSet<long>();
            JArray Linhas(IEnumerable<PendenciaDetalhamento> ocorrencias) => new JArray(ocorrencias.Select(linha =>
            {
                if (linha.Id.HasValue) ids.Add(linha.Id.Value);
                return new JObject
                {
                    ["id"] = linha.Id?.ToString(CultureInfo.InvariantCulture),
                    ["motivo"] = linha.Motivo
                };
            }));
            var dados = new JObject
            {
                ["contexto"] = contexto,
                ["criadas"] = resultado.Criadas.Count,
                ["pendencias"] = resultado.Pendencias.Count,
                ["ignorados"] = ignorados.Count,
                ["avisos"] = new JArray(resultado.Avisos),
                ["linhas"] = Linhas(resultado.Pendencias),
                ["linhasIgnoradas"] = Linhas(ignorados)
            };
            bool aplicar = false;
            bool fechar = false;
            bool falhouAoAbrir = false;
            var roteador = new RoteadorMensagens();
            roteador.Registrar("descartar", _ => { fechar = true; return ResultadoOperacao.Sucesso(); });
            roteador.Registrar("aplicar", _ =>
            {
                if (resultado.Criadas.Count == 0) return ResultadoOperacao.Falha("A prévia não tem tags para aplicar.");
                if (!fechar) aplicar = true;
                fechar = true;
                return ResultadoOperacao.Sucesso();
            });
            roteador.Registrar("localizar", mensagem =>
            {
                if (mensagem["id"]?.Type != JTokenType.String ||
                    !long.TryParse((string)mensagem["id"], NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) ||
                    !ids.Contains(id))
                    return ResultadoOperacao.Falha("O elemento não consta nesta prévia.");
                return Localizar(uidoc, id);
            });
            try
            {
                JanelaWeb.Modal(dono, Titulo, "detalhamento/previa.html", 700, 480, roteador, dados,
                    () => fechar, aoFalharAoAbrir: () => falhouAoAbrir = true);
            }
            catch (Exception ex)
            {
                Log.Erro("Falha ao abrir a prévia no WebView2.", ex);
                falhouAoAbrir = true;
            }

            return falhouAoAbrir
                ? new JanelaResultadoDetalhamento(dono, uidoc, resultado, ignorados, contexto).ShowDialog() == true
                : aplicar;
        }

        private JanelaResultadoDetalhamento(IntPtr dono, UIDocument uidoc, ResultadoDetalhamentoPadrao resultado,
            IReadOnlyList<PendenciaDetalhamento> ignorados, string contexto)
        {
            Title = Titulo;
            FontFamily = FonteDasJanelas.Familia;
            Width = 770;
            Height = 480;
            MinWidth = 610;
            MinHeight = 360;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            if (dono != IntPtr.Zero) new WindowInteropHelper(this).Owner = dono;
            var painel = new DockPanel { Margin = new Thickness(18) };
            var topo = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            topo.Children.Add(new TextBlock { Text = contexto, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = contexto });
            topo.Children.Add(new TextBlock { Text = resultado.Criadas.Count + " tags novas · " + resultado.Pendencias.Count +
                " pendências · " + ignorados.Count + " ignorados na coleta", FontSize = 17, TextWrapping = TextWrapping.Wrap });
            DockPanel.SetDock(topo, Dock.Top);
            painel.Children.Add(topo);

            var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 10, 0, 0) };
            var fechar = new Button { Content = resultado.Criadas.Count > 0 ? "Descartar prévia" : "Fechar",
                IsCancel = true, Padding = new Thickness(12, 6, 12, 6) };
            botoes.Children.Add(fechar);
            if (resultado.Criadas.Count > 0)
            {
                var aplicar = new Button { Content = resultado.Criadas.Count == 1 ? "Aplicar 1 tag" : $"Aplicar {resultado.Criadas.Count} tags",
                    Padding = new Thickness(12, 6, 12, 6),
                    Margin = new Thickness(8, 0, 0, 0) };
                aplicar.Click += (_, __) => DialogResult = true;
                botoes.Children.Add(aplicar);
            }
            DockPanel.SetDock(botoes, Dock.Bottom);
            painel.Children.Add(botoes);

            var linhas = new StackPanel();
            foreach (string aviso in resultado.Avisos)
                linhas.Children.Add(new TextBlock { Text = aviso, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
            if (resultado.Pendencias.Count > 0)
            {
                linhas.Children.Add(new TextBlock { Text = "Pendências", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
                AdicionarOcorrencias(linhas, resultado.Pendencias, uidoc);
            }
            if (ignorados.Count > 0)
            {
                var itens = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
                AdicionarOcorrencias(itens, ignorados, uidoc);
                string titulo = $"Ignorados na coleta ({ignorados.Count})";
                var cabecalho = new StackPanel { Orientation = Orientation.Horizontal };
                cabecalho.Children.Add(new TextBlock { Text = titulo, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
                cabecalho.Children.Add(AjudaContextual.Botao("Ignorados na coleta",
                    "Estes itens ficaram fora da geração de tags. Expanda a lista para consultar o motivo e use Localizar quando o elemento tiver um ID."));
                var expansor = new Expander { Header = cabecalho, Content = itens };
                AutomationProperties.SetName(expansor, titulo);
                linhas.Children.Add(expansor);
            }
            painel.Children.Add(new ScrollViewer { Content = linhas, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Content = painel;
        }

        private static void AdicionarOcorrencias(StackPanel linhas, IEnumerable<PendenciaDetalhamento> ocorrencias, UIDocument uidoc)
        {
            foreach (var linha in ocorrencias)
            {
                var linhaPainel = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                if (linha.Id.HasValue)
                {
                    var botao = new Button { Content = "Localizar " + linha.Id.Value.ToString(CultureInfo.InvariantCulture), MinWidth = 90,
                        Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Top };
                    botao.Click += (_, __) =>
                    {
                        ResultadoOperacao localizacao = Localizar(uidoc, linha.Id.Value);
                        if (!localizacao.Ok) Dialogos.Aviso(localizacao.Mensagem);
                    };
                    DockPanel.SetDock(botao, Dock.Left);
                    linhaPainel.Children.Add(botao);
                }
                linhaPainel.Children.Add(new TextBlock { Text = linha.Motivo, TextWrapping = TextWrapping.Wrap });
                linhas.Children.Add(linhaPainel);
            }
        }

        private static ResultadoOperacao Localizar(UIDocument uidoc, long id)
        {
            try
            {
                ElementId elemento = ElementIdCompat.DeValor(id);
                if (uidoc.Document.GetElement(elemento) == null)
                    return ResultadoOperacao.Falha("O elemento não está mais disponível no modelo.");
                uidoc.Selection.SetElementIds(new List<ElementId> { elemento });
                uidoc.ShowElements(elemento);
                return ResultadoOperacao.Sucesso();
            }
            catch (Exception ex) { return ResultadoOperacao.Falha("O Revit não conseguiu localizar o elemento. " + ex.Message); }
        }
    }
}
