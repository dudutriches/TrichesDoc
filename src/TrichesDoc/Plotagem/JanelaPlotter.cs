using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using TrichesDoc.Core.Infra;
using TrichesDoc.Janelas;
using Forms = System.Windows.Forms;
using TrichesDoc.Core.Plotagem;
using Linha = TrichesDoc.Core.Plotagem.LinhaPlotagem;

namespace TrichesDoc.Plotagem
{
    internal sealed partial class JanelaPlotter
    {
        private readonly Window _janela;
        private readonly DataGrid _tabela;
        private readonly DataGrid _nomes;
        private readonly DataGrid _fila;
        private readonly DataGrid _arquivos;
        private readonly TabControl _etapas;
        private readonly ComboBox _filtro;
        private readonly TextBox _busca;
        private readonly ObservableCollection<Linha> _linhas;
        private readonly ICollectionView _visiveis;
        private readonly ListCollectionView _marcados;
        private readonly string[] _configuracoesDwg;
        private readonly int _filtroInicial;
        private readonly string _referenciaPasta;
        private FormatoPlotagem _formatosAtivos;
        private PedidoPlotagem _pedido;
        private bool _alterandoVisiveis;

        public static PedidoPlotagem Escolher(IntPtr owner, List<ItemPlotagem> itens,
            string[] configuracoesDwg, string nomeProjeto, IParametrosNome parametros = null,
            IReadOnlyDictionary<string, RegrasIfc> setupsIfc = null, Action<ResourceDictionary> obterEstilo = null,
            string referenciaPasta = null)
        {
            var plotter = new JanelaPlotter(itens, configuracoesDwg, nomeProjeto, parametros, setupsIfc, referenciaPasta);
            if (owner != IntPtr.Zero)
                new WindowInteropHelper(plotter._janela).Owner = owner;
            if (plotter._janela.ShowDialog() != true) return null;
            obterEstilo?.Invoke(plotter._janela.Resources);
            return plotter._pedido;
        }

        private JanelaPlotter(List<ItemPlotagem> itens, string[] configuracoesDwg, string nomeProjeto,
            IParametrosNome parametros, IReadOnlyDictionary<string, RegrasIfc> setupsIfc, string referenciaPasta)
        {
            _referenciaPasta = referenciaPasta;
            using (var recurso = typeof(JanelaPlotter).Assembly.GetManifestResourceStream(
                "TrichesDoc.Plotagem.JanelaPlotter.xaml"))
            {
                if (recurso == null)
                    throw new InvalidOperationException("O recurso da janela do Plotter está ausente.");
                _janela = (Window)XamlReader.Load(recurso);
            }

            _parametros = parametros;
            _setupsIfc = setupsIfc;
            _regras = RegrasPlotter.Carregar();
            if (_regras.AvisoLeitura != null)
                _janela.ContentRendered += (s, e) => MessageBox.Show(_janela, _regras.AvisoLeitura,
                    "Configurações da Plotter", MessageBoxButton.OK, MessageBoxImage.Warning);
            _janela.FontFamily = FonteDasJanelas.Familia;
            _janela.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var area = SystemParameters.WorkArea;
            _janela.MinWidth = Math.Min(_janela.MinWidth, area.Width);
            _janela.MinHeight = Math.Min(_janela.MinHeight, area.Height);
            _janela.Width = Math.Min(_janela.Width, area.Width);
            _janela.Height = Math.Min(_janela.Height, area.Height);
            Controle<Image>("IconePlotter").Source = new BitmapImage(
                new Uri(Path.Combine(Caminhos.PastaVersao, "Icons", "plotter_32.png")));
            Controle<TextBlock>("Projeto").Text = nomeProjeto;
            var alternarTema = Controle<ToggleButton>("AlternarTema");
            AplicarTema(TemaDasJanelas.Escuro);
            _janela.SourceInitialized += (s, e) => TemaDasJanelas.AplicarNaBarra(_janela, alternarTema.IsChecked == true);
            alternarTema.Click += (s, e) =>
            {
                bool escuro = alternarTema.IsChecked == true;
                AplicarTema(escuro);
                TemaDasJanelas.Escuro = escuro;
            };

            _configuracoesDwg = configuracoesDwg ?? Array.Empty<string>();
            _tabela = Controle<DataGrid>("Tabela");
            _nomes = Controle<DataGrid>("Nomenclatura");
            _fila = Controle<DataGrid>("Fila");
            _arquivos = Controle<DataGrid>("ArquivosPrevistos");
            _etapas = Controle<TabControl>("Etapas");
            _filtro = Controle<ComboBox>("FiltroTipo");
            _busca = Controle<TextBox>("Busca");
            bool temFolhas = itens.Any(i => i.Tipo == "Folha");
            bool mostrarTabelas = itens.Any(i => i.Tipo == "Tabela" && i.Atual) ||
                (!temFolhas && itens.Count > 0 && itens.All(i => i.Tipo == "Tabela"));
            _filtroInicial = mostrarTabelas ? 4 : temFolhas ? 0 : 1;
            _filtro.SelectedIndex = _filtroInicial;
            _linhas = new ObservableCollection<Linha>(itens.Select(i =>
                new Linha(i, i.Atual && (!temFolhas || mostrarTabelas || i.Tipo == "Folha"))));
            foreach (var linha in _linhas)
                linha.PropertyChanged += AoMarcar;

            _visiveis = CollectionViewSource.GetDefaultView(_linhas);
            _visiveis.Filter = ExibirLinha;
            _tabela.ItemsSource = _visiveis;
            _marcados = new ListCollectionView(_linhas) { Filter = item => ((Linha)item).Marcado };
            _nomes.ItemsSource = _marcados;
            _fila.ItemsSource = _marcados;

            var configuracao = Controle<ComboBox>("Configuracao");
            configuracao.ItemsSource = OpcaoDwg.Listar(_configuracoesDwg);
            Controle<TextBox>("NomePdf").Text = ArquivosPlotagem.NomeSeguro(
                string.IsNullOrWhiteSpace(nomeProjeto) ? "Pranchas" : nomeProjeto);

            Controle<TextBox>("PadraoPranchas").TextChanged += (s, e) => AtualizarNomesDasPranchas();
            _linhaIfc = new Linha(new ItemPlotagem { Tipo = "IFC do projeto", Nome = nomeProjeto,
                Arquivo = Controle<TextBox>("NomePdf").Text }, true);
            Controle<TextBox>("NomeIfc").Text = _linhaIfc.Arquivo;
            ConfigurarAjuda();
            InicializarOpcoes(itens);
            _filtro.SelectionChanged += (s, e) => AtualizarFiltro();
            _busca.TextChanged += (s, e) => AtualizarFiltro();
            _fila.SelectionChanged += (s, e) => AtualizarOrdem();
            _etapas.SelectionChanged += (s, e) =>
            {
                if (e.OriginalSource != _etapas) return;
                EncerrarEdicao();
                AtualizarContagem();
            };
            Controle<Button>("VerArquivos").Click += (s, e) => MostrarPlano(_arquivos.Visibility != Visibility.Visible);
            Controle<Button>("Anterior").Click += (s, e) => _etapas.SelectedIndex--;
            Controle<Button>("Avancar").Click += (s, e) => _etapas.SelectedIndex++;
            Controle<Button>("Subir").Click += (s, e) => Mover(-1);
            Controle<Button>("Descer").Click += (s, e) => Mover(1);
            Controle<Button>("Marcar").Click += (s, e) => MarcarVisiveis(true);
            Controle<Button>("Desmarcar").Click += (s, e) => MarcarVisiveis(false);
            foreach (string nome in new[] { "Pdf", "Dwg", "Ifc", "Imagem", "Excel", "IfcGlobal", "Combinar", "AmbosPdf" })
                Controle<CheckBox>(nome).Click += (s, e) => AtualizarFormatos();
            Controle<Button>("Procurar").Click += (s, e) => EscolherPasta();
            Controle<TextBox>("Pasta").TextChanged += (s, e) => AoMudarPasta();
            Controle<CheckBox>("UsarSubpastas").Click += (s, e) => MostrarPlano(_arquivos.Visibility == Visibility.Visible);
            Controle<Button>("Exportar").Click += (s, e) => Confirmar();
            AtualizarFiltro();
            AtualizarFormatos();
        }

        private T Controle<T>(string nome) where T : FrameworkElement =>
            (T)_janela.FindName(nome);

        private void AplicarTema(bool escuro)
        {
            var recursos = _janela.Resources;
            var paleta = (ResourceDictionary)recursos[escuro ? "PaletaEscura" : "PaletaClara"];
            var anterior = (ResourceDictionary)recursos[escuro ? "PaletaClara" : "PaletaEscura"];
            recursos.MergedDictionaries.Remove(anterior);
            if (!recursos.MergedDictionaries.Contains(paleta))
                recursos.MergedDictionaries.Add(paleta);
            var botao = Controle<ToggleButton>("AlternarTema");
            botao.IsChecked = escuro;
            string acao = escuro ? "Ativar tema claro" : "Ativar tema escuro";
            botao.ToolTip = acao;
            AutomationProperties.SetName(botao, acao);
            TemaDasJanelas.AplicarNaBarra(_janela, escuro);
        }

        private bool Marcado(string nome) => Controle<CheckBox>(nome).IsChecked == true;

        private bool ExibirLinha(object objeto) =>
            ((Linha)objeto).Visivel((FiltroPlotagem)_filtro.SelectedIndex, _busca.Text, _tiposOcultos);

        private void EncerrarEdicao()
        {
            _tabela.CommitEdit(DataGridEditingUnit.Cell, true);
            _tabela.CommitEdit(DataGridEditingUnit.Row, true);
            _nomes.CommitEdit(DataGridEditingUnit.Cell, true);
            _nomes.CommitEdit(DataGridEditingUnit.Row, true);
        }

        private void AtualizarFiltro()
        {
            EncerrarEdicao();
            _visiveis.Refresh();
            AtualizarContagem();
            AtualizarOrdem();
        }

        private void AtualizarContagem()
        {
            Controle<TextBlock>("FormatosFila").Visibility = Visibility.Collapsed;
            if (_etapas.SelectedIndex == 3)
            {
                MostrarPlano(_arquivos.Visibility == Visibility.Visible);
                return;
            }
            int total = _marcados.Count;
            var contagem = Controle<TextBlock>("Contagem");
            string resumo = total == 1 ? "1 item marcado" : $"{total} itens marcados";
            if (_etapas.SelectedIndex != 1)
            {
                contagem.Text = resumo;
                return;
            }
            int ocultos = total - _visiveis.Cast<Linha>().Count(l => l.Marcado);
            string sufixo = ocultos == 0 ? "" : $" ({ocultos} fora do filtro)";
            contagem.Text = $"{resumo}{sufixo} · {_tabela.Items.Count} em exibição";
        }

        private void AoMarcar(object sender, PropertyChangedEventArgs e)
        {
            if (_alterandoVisiveis || e.PropertyName != nameof(Linha.Marcado) && !string.IsNullOrEmpty(e.PropertyName)) return;
            var linha = (Linha)sender;
            if (linha.Marcado) AplicarNomeAtual(linha, false);
            _marcados.Refresh();
            if (_filtro.SelectedIndex == 3)
                _janela.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(AtualizarFiltro));
            else
                AtualizarContagem();
        }

        private void MarcarVisiveis(bool marcar)
        {
            _alterandoVisiveis = true;
            try
            {
                foreach (var linha in _visiveis.Cast<Linha>().ToList())
                {
                    if (!linha.PodeIncluir) continue;
                    if (marcar && !linha.Marcado) AplicarNomeAtual(linha, false);
                    linha.Marcado = marcar;
                }
            }
            finally
            {
                _alterandoVisiveis = false;
            }
            _marcados.Refresh();
            AtualizarFiltro();
        }

        private void AtualizarOrdem()
        {
            int indice = _fila.SelectedIndex;
            Controle<Button>("Subir").IsEnabled = indice > 0;
            Controle<Button>("Descer").IsEnabled = indice >= 0 && indice + 1 < _fila.Items.Count;
        }

        private void AtualizarNomesDasPranchas()
        {
            string padrao = Controle<TextBox>("PadraoPranchas").Text;
            string erro = _regras.PerfisNome.Ativo == null ? PadraoNomePrancha.Validar(padrao) : null;
            var aviso = Controle<TextBlock>("ErroPadraoPranchas");
            aviso.Text = erro;
            aviso.Visibility = erro == null ? Visibility.Collapsed : Visibility.Visible;

            foreach (var linha in _linhas.Where(l => l.Marcado))
                AplicarNomeAtual(linha, false);
        }

        private void Mover(int passo)
        {
            EncerrarEdicao();
            var atual = _fila.SelectedItem as Linha;
            int destino = _fila.SelectedIndex + passo;
            if (atual == null || destino < 0 || destino >= _fila.Items.Count) return;

            var vizinha = (Linha)_fila.Items[destino];
            _linhas.Move(_linhas.IndexOf(atual), _linhas.IndexOf(vizinha));
            _fila.SelectedItem = atual;
            _fila.ScrollIntoView(atual);
            OrdemManual();
            AtualizarOrdem();
        }

        private void AtualizarFormatos()
        {
            bool pdf = Marcado("Pdf");
            bool dwg = Marcado("Dwg");
            bool combinado = pdf && Marcado("Combinar");
            Controle<CheckBox>("Combinar").IsEnabled = pdf;
            Controle<CheckBox>("AmbosPdf").IsEnabled = combinado;
            Controle<TextBox>("NomePdf").IsEnabled = combinado;
            Controle<Label>("RotuloNomePdf").IsEnabled = combinado;
            Controle<CheckBox>("IfcGlobal").IsEnabled = Marcado("Ifc");
            var visibilidadeIfc = Marcado("Ifc") && Marcado("IfcGlobal") ? Visibility.Visible : Visibility.Collapsed;
            Controle<TextBox>("NomeIfc").Visibility = visibilidadeIfc;
            Controle<Label>("RotuloNomeIfc").Visibility = visibilidadeIfc;
            Controle<CheckBox>("Mesclar").IsEnabled = dwg;
            Controle<ComboBox>("Configuracao").IsEnabled = dwg;
            Controle<Label>("RotuloConfiguracao").IsEnabled = dwg;
            var mascara = FormatoPlotagem.Nenhum;
            foreach (var par in _colunasFormatos)
            {
                var nome = par.Key.ToString();
                bool ativo = Marcado(nome);
                Controle<ContentControl>("Icone" + nome).Content = IconesPlotter.CriarIcone(par.Key, 38, ativo);
                par.Value.Visibility = ativo ? Visibility.Visible : Visibility.Collapsed;
                if (ativo) mascara |= par.Key;
            }
            if (_formatosAtivos != mascara) AplicarFormatos(mascara);
            else if (_etapas.SelectedIndex == 3) AtualizarContagem();
        }

        private void AoMudarPasta()
        {
            if (_etapas.SelectedIndex == 3) MostrarPlano(_arquivos.Visibility == Visibility.Visible);
            else AtualizarSubpastas();
        }

        private void AtualizarSubpastas()
        {
            string pasta = Controle<TextBox>("Pasta").Text.Trim();
            var encontradas = new List<string>();
            if (Marcado("Pdf") && PedidoPlotagem.SubpastaFormato(pasta, FormatoPlotagem.Pdf) is string pdf) encontradas.Add(pdf);
            if (Marcado("Dwg") && PedidoPlotagem.SubpastaFormato(pasta, FormatoPlotagem.Dwg) is string dwg) encontradas.Add(dwg);
            var opcao = Controle<CheckBox>("UsarSubpastas");
            if (encontradas.Count == 0)
            {
                opcao.Visibility = Visibility.Collapsed;
                return;
            }
            string texto = encontradas.Count == 1
                ? $"Direcionar para a subpasta existente ({encontradas[0]})"
                : $"Direcionar para as subpastas existentes ({string.Join(" e ", encontradas)})";
            opcao.Content = texto;
            AutomationProperties.SetName(opcao, texto);
            opcao.Visibility = Visibility.Visible;
        }

        private void MostrarPlano(bool verArquivos)
        {
            AtualizarSubpastas();
            // A lista segue o mesmo plano da exportação, inclusive depois de reordenar os itens.
            var pedido = CriarPedido();
            var saidas = pedido.Planejar();
            var formatos = Controle<TextBlock>("FormatosFila");
            formatos.Visibility = saidas.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            formatos.Text = string.Join(" · ", saidas.GroupBy(s => s.Formato).OrderBy(g => g.Key).Select(g =>
            {
                int total = g.Count();
                string nome = g.Key == FormatoPlotagem.Imagem ? (total == 1 ? "imagem" : "imagens") : Linha.RotuloFormato(g.Key);
                return $"{total}\u00A0{nome}";
            }));
            Controle<TextBlock>("Contagem").Text = saidas.Count == 0 ? "Nenhum arquivo previsto" :
                saidas.Count == 1 ? "1 arquivo previsto" : $"{saidas.Count} arquivos previstos";
            Controle<Button>("Exportar").IsEnabled = saidas.Count > 0;

            bool apenasProjeto = pedido.Itens.Count == 0 && saidas.Count > 0;
            verArquivos = apenasProjeto || (verArquivos && saidas.Count > 0);
            var alternar = Controle<Button>("VerArquivos");
            alternar.Content = verArquivos ? "Ver ordem dos itens" : "Ver arquivos";
            alternar.Visibility = apenasProjeto || saidas.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            Controle<TextBlock>("TituloFila").Text = verArquivos ? "Arquivos previstos" : "Ordem dos itens";
            Controle<StackPanel>("AcoesOrdem").Visibility = verArquivos || saidas.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            Controle<Grid>("OrdemItens").Visibility = verArquivos ? Visibility.Collapsed : Visibility.Visible;
            _arquivos.Visibility = verArquivos ? Visibility.Visible : Visibility.Collapsed;
            _arquivos.ItemsSource = verArquivos ? saidas.Select((saida, indice) => new
            {
                Formato = Linha.RotuloFormato(saida.Formato),
                Arquivo = NomePrevisto(pedido, saida),
                Origem = OrigemPrevista(saida, indice == 0 && pedido.CombinarPdf)
            }).ToList() : null;
            MostrarAtualizacoesIfc(saidas.Any(s => s.Formato == FormatoPlotagem.Ifc));
        }

        private void MostrarAtualizacoesIfc(bool exportaIfc)
        {
            var aviso = Controle<TextBlock>("AtualizacoesIfc");
            var alteracoes = new List<string>();
            string endereco = exportaIfc ? _regras.Ifc.EnderecoDoLote : "";
            if (exportaIfc)
            {
                if (_regras.Ifc.ArmazenarGuidsNoProjeto) alteracoes.Add("os GUIDs dos elementos");
                if (_regras.Ifc.AtualizarEnderecoDoProjeto) alteracoes.Add("o endereço do projeto");
            }
            aviso.Text = alteracoes.Count == 0 ? "" :
                "Após exportar o IFC, a Plotter atualizará " + string.Join(" e ", alteracoes) + " no Revit.";
            if (endereco.Length > 0)
                aviso.Text += (aviso.Text.Length > 0 ? "\n" : "") + "Endereço deste lote — " + endereco.Replace(Environment.NewLine, ", ");
            else if (exportaIfc && _regras.Ifc.TemAlteracaoEndereco)
                aviso.Text += (aviso.Text.Length > 0 ? "\n" : "") + "Finalidade/descrição do endereço ajustada para este lote.";
            aviso.Visibility = aviso.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        private static string OrigemPrevista(SaidaPlotagem saida, bool combinado)
        {
            if (saida.Itens.Count == 0) return "Projeto inteiro";
            if (combinado && saida.Formato == FormatoPlotagem.Pdf)
                return saida.Itens.Count == 1 ? "Combinado · 1 item" : $"Combinado · {saida.Itens.Count} itens";
            var item = saida.Itens[0];
            return item.Tipo + " " + (string.IsNullOrEmpty(item.Numero) ? item.Nome : item.Numero);
        }

        private string NomePrevisto(PedidoPlotagem pedido, SaidaPlotagem saida)
        {
            if (string.IsNullOrWhiteSpace(saida.Nome)) return "Nome em branco";
            string nomeArquivo;
            switch (saida.Formato)
            {
                case FormatoPlotagem.Pdf: nomeArquivo = saida.Nome + ".pdf"; break;
                case FormatoPlotagem.Dwg: nomeArquivo = saida.Nome + ".dwg"; break;
                case FormatoPlotagem.Excel: nomeArquivo = saida.Nome + ".xlsx"; break;
                case FormatoPlotagem.Ifc: nomeArquivo = saida.Nome + _regras.Ifc.Extensao; break;
                case FormatoPlotagem.Imagem:
                    // Quando há duas extensões possíveis, a vista determina qual o Revit gerará.
                    var extensoes = _regras.Imagem.Extensoes().ToArray();
                    nomeArquivo = saida.Nome + (extensoes.Length == 1 ? extensoes[0] : " (" + string.Join(" ou ", extensoes) + ")");
                    break;
                default: nomeArquivo = saida.Nome; break;
            }
            string subpasta = pedido.SubpastaDestino(saida.Formato);
            return subpasta == null ? nomeArquivo : Path.Combine(subpasta, nomeArquivo);
        }

        private void AplicarFormatos(FormatoPlotagem formatos)
        {
            _formatosAtivos = formatos;
            _alterandoVisiveis = true;
            try
            {
                foreach (var linha in _linhas)
                {
                    linha.ExibirFormatos(formatos);
                    if (linha.Marcado) AplicarNomeAtual(linha, false);
                }
            }
            finally { _alterandoVisiveis = false; }
            _marcados.Refresh();
            switch (formatos)
            {
                case FormatoPlotagem.Excel: _filtro.SelectedIndex = 4; break;
                case FormatoPlotagem.Ifc: _filtro.SelectedIndex = 5; break;
                case FormatoPlotagem.Ifc | FormatoPlotagem.Excel: _filtro.SelectedIndex = 2; break;
                default: _filtro.SelectedIndex = _filtroInicial; break;
            }
            AtualizarFiltro();
        }

        private void EscolherPasta()
        {
            var pasta = Controle<TextBox>("Pasta");
            using (var dialogo = new Forms.FolderBrowserDialog())
            {
                dialogo.Description = "Selecione a pasta dos arquivos exportados";
                string inicial = ArquivosPlotagem.PastaInicial(pasta.Text, _referenciaPasta);
                if (inicial != null) dialogo.SelectedPath = inicial;
                var owner = new DonoDialogo(new WindowInteropHelper(_janela).Handle);
                if (dialogo.ShowDialog(owner) == Forms.DialogResult.OK)
                    pasta.Text = dialogo.SelectedPath;
            }
        }

        private PedidoPlotagem CriarPedido()
        {
            return new PedidoPlotagem
            {
                Itens = _linhas.Where(l => l.Marcado).Select(l => l.Item).ToList(),
                Pdf = Marcado("Pdf"),
                Dwg = Marcado("Dwg"),
                Ifc = Marcado("Ifc"), Imagem = Marcado("Imagem"), Excel = Marcado("Excel"),
                IfcGlobal = Marcado("IfcGlobal"), NomeIfc = Controle<TextBox>("NomeIfc").Text.Trim(),
                PdfIndividualTambem = Marcado("AmbosPdf"),
                Regras = _regras,
                CombinarPdf = Marcado("Pdf") && Marcado("Combinar"),
                MesclarDwg = Marcado("Mesclar"),
                ConfiguracaoDwg = ConfiguracaoSelecionada(),
                Pasta = Controle<TextBox>("Pasta").Text.Trim(),
                UsarSubpastas = Marcado("UsarSubpastas"),
                NomePdf = Controle<TextBox>("NomePdf").Text.Trim()
            };
        }

        private void Confirmar()
        {
            EncerrarEdicao();
            var pedido = CriarPedido();
            var campoPadrao = Controle<TextBox>("PadraoPranchas");
            if (_regras.PerfisNome.Ativo == null && pedido.Planejar().Any(saida =>
                saida.Itens.Any(i => i.Tipo == "Folha") && (saida.Formato != FormatoPlotagem.Pdf || !pedido.CombinarPdf || pedido.PdfIndividualTambem)) &&
                PadraoNomePrancha.Validar(campoPadrao.Text) != null)
            {
                _etapas.SelectedIndex = 2;
                campoPadrao.Focus();
                return;
            }
            try
            {
                pedido.Validar();
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(_janela, ex.Message, "Plotter", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            _pedido = pedido;
            _janela.DialogResult = true;
        }

        private sealed class DonoDialogo : Forms.IWin32Window
        {
            public DonoDialogo(IntPtr handle) => Handle = handle;
            public IntPtr Handle { get; }
        }
    }
}
