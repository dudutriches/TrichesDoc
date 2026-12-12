using System;
using System.Collections.Generic;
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

namespace TrichesDoc.Janelas
{
    internal sealed class JanelaDetalhamentoPadrao : Window
    {
        private const string Titulo = "Detalhamento Automático";
        private ConfiguracaoDetalhamentoPadrao configuracao;
        private readonly Dictionary<string, ComboBox> caixas = new Dictionary<string, ComboBox>();
        private readonly ComboBox escopo = new ComboBox { Width = 216 };
        private readonly ComboBox modo = new ComboBox { Width = 216 };
        private readonly TextBox afastamento = new TextBox { Text = "2,0", Width = 68 };
        private readonly TextBox folga = new TextBox { Text = "1,0", Width = 68 };
        private readonly TextBox limite = new TextBox { Text = "100", Width = 68 };
        private readonly TextBlock resumo = new TextBlock();
        private readonly TextBlock erro = new TextBlock { TextWrapping = TextWrapping.Wrap };
        private readonly StackPanel grupos = new StackPanel();
        private readonly Button prever = Botao("Calcular prévia", true);
        private bool repondoFiltros;

        internal static ConfiguracaoDetalhamentoPadrao Mostrar(IntPtr dono, Document doc, ViewPlan vista,
            IReadOnlyCollection<ElementId> selecao)
        {
            ConfiguracaoDetalhamentoPadrao Criar(DisciplinaDetalhamento disciplina) =>
                new ConfiguracaoDetalhamentoPadrao(doc, vista, selecao, disciplina);

            if (JanelaWeb.Disponivel())
            {
                var resultado = MostrarWeb(dono, vista, Criar);
                if (resultado.Abriu) return resultado.Configuracao;
            }
            var janela = new JanelaDetalhamentoPadrao(dono, vista, selecao.Count, Criar);
            janela.ShowDialog();
            return janela.configuracao;
        }

        private static (bool Abriu, ConfiguracaoDetalhamentoPadrao Configuracao) MostrarWeb(IntPtr dono, ViewPlan vista,
            Func<DisciplinaDetalhamento, ConfiguracaoDetalhamentoPadrao> criar)
        {
            bool fechar = false;
            bool falhouAoAbrir = false;
            ConfiguracaoDetalhamentoPadrao configuracao = null;
            JObject DadosIniciais() => new JObject { ["vista"] = vista.Name, ["escala"] = vista.Scale, ["disciplina"] = JValue.CreateNull() };
            var roteador = new RoteadorMensagens();
            roteador.Registrar("cancelar", _ => { fechar = true; return ResultadoOperacao.Sucesso(); });
            roteador.Registrar("selecionarDisciplina", mensagem =>
            {
                if (fechar || configuracao != null)
                    return ResultadoOperacao.Falha("Volte à escolha do tipo de detalhamento primeiro.");
                switch (Texto(mensagem["disciplina"]))
                {
                    case "ppci": configuracao = criar(DisciplinaDetalhamento.Ppci); break;
                    case "hidrossanitario": configuracao = criar(DisciplinaDetalhamento.Hidrossanitario); break;
                    default: return ResultadoOperacao.Falha("Escolha PPCI ou Hidrossanitário.");
                }
                return ResultadoOperacao.Sucesso(dados: configuracao.DadosDaJanela());
            });
            roteador.Registrar("voltarDisciplina", _ =>
            {
                if (fechar) return ResultadoOperacao.Falha("A configuração já foi encerrada.");
                configuracao = null;
                return ResultadoOperacao.Sucesso(dados: DadosIniciais());
            });
            roteador.Registrar("filtrar", mensagem =>
            {
                if (fechar) return ResultadoOperacao.Falha("A configuração já foi encerrada.");
                if (configuracao == null) return ResultadoOperacao.Falha("Escolha o tipo de detalhamento primeiro.");
                string modo = Texto(mensagem["modo"]);
                if (mensagem["apenasSelecao"]?.Type != JTokenType.Boolean ||
                    !PapeisAlvo.ModoValido(modo))
                    return ResultadoOperacao.Falha("Escolha um escopo e um modo de detalhamento válidos.");
                bool apenasSelecao = (bool)mensagem["apenasSelecao"];
                if (apenasSelecao && configuracao.QuantidadeSelecao == 0)
                    return ResultadoOperacao.Falha("A seleção atual está vazia.");
                if (!configuracao.TentarLerEscolhas(mensagem["escolhas"], out var escolhas))
                    return ResultadoOperacao.Falha("As escolhas de identificadores não correspondem aos grupos atuais.");
                configuracao.Filtrar(apenasSelecao, modo, escolhas);
                return ResultadoOperacao.Sucesso(dados: configuracao.DadosDaJanela());
            });
            roteador.Registrar("confirmar", mensagem =>
            {
                if (fechar) return ResultadoOperacao.Falha("A configuração já foi encerrada.");
                if (configuracao == null) return ResultadoOperacao.Falha("Escolha o tipo de detalhamento primeiro.");
                if (!configuracao.TentarLerEscolhas(mensagem["escolhas"], out var escolhas))
                    return ResultadoOperacao.Falha("As escolhas de identificadores não correspondem aos grupos atuais.");
                var resultado = configuracao.Confirmar(Texto(mensagem["afastamento"]), Texto(mensagem["folga"]),
                    Texto(mensagem["limite"]), escolhas);
                if (resultado.Ok) fechar = true;
                return resultado;
            });

            try
            {
                JanelaWeb.Modal(dono, Titulo, "detalhamento/configuracao.html", 730, 590, roteador,
                    DadosIniciais(), () => fechar, aoFalharAoAbrir: () => falhouAoAbrir = true);
            }
            catch (Exception ex)
            {
                Log.Erro("Falha ao abrir a configuração do Detalhamento Automático no WebView2.", ex);
                falhouAoAbrir = true;
            }
            return (!falhouAoAbrir, configuracao);
        }

        private JanelaDetalhamentoPadrao(IntPtr dono, ViewPlan vista, int quantidadeSelecao,
            Func<DisciplinaDetalhamento, ConfiguracaoDetalhamentoPadrao> criar)
        {
            Title = Titulo;
            FontFamily = FonteDasJanelas.Familia;
            Width = 730;
            Height = 590;
            MinWidth = 640;
            MinHeight = 420;
            ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            if (dono != IntPtr.Zero) new WindowInteropHelper(this).Owner = dono;

            var estrutura = new DockPanel { Margin = new Thickness(18), LastChildFill = true };
            var topo = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            var cabecalho = new TextBlock { FontSize = 18,
                Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
            topo.Children.Add(cabecalho);
            var filtros = new WrapPanel();
            if (quantidadeSelecao > 0)
                escopo.Items.Add(new ComboBoxItem { Content = "Seleção atual (" + quantidadeSelecao + ")", Tag = true });
            escopo.Items.Add(new ComboBoxItem { Content = "Toda a vista ativa", Tag = false });
            escopo.SelectedValuePath = nameof(ComboBoxItem.Tag);
            modo.Items.Add(new ComboBoxItem { Content = "Prumadas e tubulações", Tag = PapeisAlvo.Ambos });
            modo.Items.Add(new ComboBoxItem { Content = "Somente prumadas", Tag = PapeisAlvo.Prumada });
            modo.Items.Add(new ComboBoxItem { Content = "Somente trechos", Tag = PapeisAlvo.Trecho });
            modo.SelectedValuePath = nameof(ComboBoxItem.Tag);
            filtros.Children.Add(Campo("Escopo", escopo,
                "Para detalhar só parte da planta, selecione os elementos no Revit antes de abrir o comando. " +
                "Sem seleção, a coleta usa toda a vista ativa."));
            filtros.Children.Add(Campo("Identificar", modo));
            topo.Children.Add(filtros);
            topo.Children.Add(resumo);
            DockPanel.SetDock(topo, Dock.Top);
            estrutura.Children.Add(topo);

            var rodape = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            var medidas = new WrapPanel();
            medidas.Children.Add(Campo("Afastamento no papel", afastamento,
                "Nos trechos, define a distância inicial entre a tag e o eixo do tubo na impressão. " +
                "Na escala 1:50, 2 mm no papel equivalem a 10 cm no modelo.", "0,5 a 30 mm"));
            medidas.Children.Add(Campo("Folga no papel", folga,
                "Reserva espaço livre ao redor da tag. Aumente a folga para separar os textos. " +
                "Em áreas densas, isso pode deixar mais tags pendentes.", "0,5 a 5 mm"));
            medidas.Children.Add(Campo("Máximo de tags", limite,
                "Limita as tags novas desta execução. Use um valor baixo para testar os ajustes na prévia antes de detalhar a planta inteira.",
                "1 a 250"));
            rodape.Children.Add(medidas);
            rodape.Children.Add(erro);
            var botoes = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var voltar = Botao("Voltar");
            var cancelar = Botao("Cancelar");
            cancelar.IsCancel = true;
            botoes.Children.Add(voltar);
            botoes.Children.Add(cancelar);
            botoes.Children.Add(prever);
            rodape.Children.Add(botoes);
            DockPanel.SetDock(rodape, Dock.Bottom);
            estrutura.Children.Add(rodape);
            estrutura.Children.Add(new ScrollViewer { Content = grupos, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

            var selecao = new DockPanel { Margin = new Thickness(18), LastChildFill = true };
            var cancelarSelecao = Botao("Cancelar");
            cancelarSelecao.IsCancel = true;
            cancelarSelecao.HorizontalAlignment = HorizontalAlignment.Right;
            DockPanel.SetDock(cancelarSelecao, Dock.Bottom);
            selecao.Children.Add(cancelarSelecao);
            var opcoes = new StackPanel();
            opcoes.Children.Add(new TextBlock { Text = vista.Name + "  ·  1:" + vista.Scale, TextWrapping = TextWrapping.Wrap });
            opcoes.Children.Add(new TextBlock { Text = "Qual detalhamento você quer fazer?", FontSize = 18,
                Margin = new Thickness(0, 14, 0, 8), TextWrapping = TextWrapping.Wrap });
            var ppci = Botao("PPCI");
            var hidrossanitario = Botao("Hidrossanitário");
            var disciplinas = new WrapPanel();
            disciplinas.Children.Add(ppci);
            disciplinas.Children.Add(hidrossanitario);
            opcoes.Children.Add(disciplinas);
            var erroSelecao = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0) };
            opcoes.Children.Add(erroSelecao);
            selecao.Children.Add(opcoes);

            void Abrir(DisciplinaDetalhamento disciplina, string nome)
            {
                try { configuracao = criar(disciplina); }
                catch (Exception ex)
                {
                    Log.Erro("Falha ao abrir a disciplina do Detalhamento Automático.", ex);
                    erroSelecao.Text = "Não foi possível preparar o detalhamento. Tente novamente.";
                    return;
                }
                erroSelecao.Text = "";
                cabecalho.Text = nome + "  ·  " + vista.Name + "  ·  1:" + vista.Scale;
                afastamento.Text = "2,0";
                folga.Text = "1,0";
                limite.Text = "100";
                ReporFiltros();
                AtualizarGrupos();
                Content = estrutura;
                escopo.Focus();
            }
            ppci.Click += (_, __) => Abrir(DisciplinaDetalhamento.Ppci, "PPCI");
            hidrossanitario.Click += (_, __) => Abrir(DisciplinaDetalhamento.Hidrossanitario, "Hidrossanitário");
            voltar.Click += (_, __) =>
            {
                var foco = configuracao.Disciplina == DisciplinaDetalhamento.Ppci ? ppci : hidrossanitario;
                configuracao = null;
                Content = selecao;
                foco.Focus();
            };

            escopo.SelectionChanged += (_, __) => Filtrar();
            modo.SelectionChanged += (_, __) => Filtrar();
            prever.Click += (_, __) => Confirmar();
            Content = selecao;
        }

        private void ReporFiltros()
        {
            repondoFiltros = true;
            escopo.SelectedValue = configuracao.ApenasSelecao;
            modo.SelectedValue = configuracao.Modo;
            repondoFiltros = false;
        }

        private void Filtrar()
        {
            if (repondoFiltros || configuracao == null) return;
            try
            {
                configuracao.Filtrar(escopo.SelectedValue is true, modo.SelectedValue as string ?? PapeisAlvo.Ambos, EscolhasAtuais());
            }
            catch (Exception ex)
            {
                Log.Erro("Falha ao filtrar a configuração do Detalhamento Automático.", ex);
                ReporFiltros();
                erro.Text = "Não foi possível atualizar os filtros. Tente novamente.";
                return;
            }
            AtualizarGrupos();
        }

        private void AtualizarGrupos()
        {
            caixas.Clear();
            grupos.Children.Clear();
            resumo.Text = configuracao.Coleta.Alvos.Count + " elementos candidatos · " +
                configuracao.Coleta.Ignorados.Count + " ignorados na coleta";
            foreach (var grupo in configuracao.Grupos)
            {
                var caixa = new ComboBox { Margin = new Thickness(0, 3, 10, 10), HorizontalContentAlignment = HorizontalAlignment.Left };
                caixa.Items.Add(new ComboBoxItem { Content = "Não incluir", Tag = null });
                caixa.SelectedIndex = 0;
                foreach (var tipo in grupo.Tipos)
                {
                    var opcao = new ComboBoxItem { Content = tipo.Familia + " / " + tipo.Nome, Tag = tipo.Id };
                    caixa.Items.Add(opcao);
                    if (tipo.Id == grupo.Escolhido) caixa.SelectedItem = opcao;
                }
                grupos.Children.Add(new TextBlock { Text = grupo.Rotulo, TextWrapping = TextWrapping.Wrap });
                grupos.Children.Add(caixa);
                caixas.Add(grupo.Chave, caixa);
            }
            erro.Text = configuracao.Aviso;
            prever.IsEnabled = configuracao.Grupos.Count > 0;
        }

        private Dictionary<string, ElementId> EscolhasAtuais() => caixas.ToDictionary(par => par.Key,
            par => (par.Value.SelectedItem as ComboBoxItem)?.Tag as ElementId);

        private void Confirmar()
        {
            var resultado = configuracao.Confirmar(afastamento.Text, folga.Text, limite.Text, EscolhasAtuais());
            if (resultado.Ok) { DialogResult = true; return; }
            erro.Text = resultado.Mensagem;
            switch (resultado.Erros.FirstOrDefault()?.Campo)
            {
                case nameof(afastamento): afastamento.Focus(); break;
                case nameof(folga): folga.Focus(); break;
                case nameof(limite): limite.Focus(); break;
            }
        }

        private static string Texto(JToken token) => token?.Type == JTokenType.String ? (string)token : null;

        private static StackPanel Campo(string nome, FrameworkElement controle, string ajuda = null, string intervalo = null)
        {
            var painel = new StackPanel { Margin = new Thickness(0, 0, 14, 8) };
            var rotulo = new StackPanel { Orientation = Orientation.Horizontal, MinHeight = 26 };
            rotulo.Children.Add(new TextBlock { Text = nome, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
            if (ajuda != null) rotulo.Children.Add(AjudaContextual.Botao(nome, ajuda));
            painel.Children.Add(rotulo);
            AutomationProperties.SetName(controle, intervalo == null ? nome : $"{nome} ({intervalo})");
            var entrada = new StackPanel { Orientation = Orientation.Horizontal };
            entrada.Children.Add(controle);
            if (intervalo != null)
                entrada.Children.Add(new TextBlock { Text = intervalo, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
            painel.Children.Add(entrada);
            return painel;
        }

        private static Button Botao(string texto, bool padrao = false) => new Button
        {
            Content = texto, MinWidth = 106, Padding = new Thickness(12, 6, 12, 6),
            Margin = new Thickness(8, 6, 0, 0), IsDefault = padrao,
        };
    }
}
