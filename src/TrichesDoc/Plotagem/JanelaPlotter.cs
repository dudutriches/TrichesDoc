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

namespace TrichesDoc.Plotagem
{
    internal sealed partial class JanelaPlotter
    {
        private readonly Window _janela;
        private readonly DataGrid _tabela;
        private readonly DataGrid _nomes;
        private readonly DataGrid _fila;
        private readonly TabControl _etapas;
        private readonly ComboBox _filtro;
        private readonly TextBox _busca;
        private readonly ObservableCollection<Linha> _linhas;
        private readonly ICollectionView _visiveis;
        private readonly ListCollectionView _marcados;
        private readonly string[] _configuracoesDwg;
        private readonly int _filtroInicial;
        private FormatoPlotagem _formatosAtivos;
        private PedidoPlotagem _pedido;
        private bool _alterandoVisiveis;

        public static PedidoPlotagem Escolher(IntPtr owner, List<ItemPlotagem> itens,
            string[] configuracoesDwg, string nomeProjeto, IParametrosNome parametros = null,
            IReadOnlyDictionary<string, RegrasIfc> setupsIfc = null, Action<ResourceDictionary> obterEstilo = null)
        {
            var plotter = new JanelaPlotter(itens, configuracoesDwg, nomeProjeto, parametros, setupsIfc);
            if (owner != IntPtr.Zero)
                new WindowInteropHelper(plotter._janela).Owner = owner;
            if (plotter._janela.ShowDialog() != true) return null;
            obterEstilo?.Invoke(plotter._janela.Resources);
            return plotter._pedido;
        }

        private JanelaPlotter(List<ItemPlotagem> itens, string[] configuracoesDwg, string nomeProjeto,
            IParametrosNome parametros, IReadOnlyDictionary<string, RegrasIfc> setupsIfc)
        {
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
            const string padraoRevit = "Padrão do Revit";
            configuracao.Items.Add(padraoRevit);
            foreach (string nome in _configuracoesDwg)
                configuracao.Items.Add(nome);
            Controle<TextBox>("NomePdf").Text = ArquivosPlotagem.NomeSeguro(
                string.IsNullOrWhiteSpace(nomeProjeto) ? "Pranchas" : nomeProjeto);

            Controle<TextBox>("PadraoPranchas").TextChanged += (s, e) => AtualizarNomesDasPranchas();
            _linhaIfc = new Linha(new ItemPlotagem { Tipo = "IFC do projeto", Nome = nomeProjeto,
                Arquivo = Controle<TextBox>("NomePdf").Text }, true);
            Controle<TextBox>("NomeIfc").Text = _linhaIfc.Arquivo;
            InicializarOpcoes(itens);
            _filtro.SelectionChanged += (s, e) => AtualizarFiltro();
            _busca.TextChanged += (s, e) => AtualizarFiltro();
            _fila.SelectionChanged += (s, e) => AtualizarOrdem();
            _etapas.SelectionChanged += (s, e) =>
            {
                if (e.OriginalSource != _etapas) return;
                EncerrarEdicao();
                if (_etapas.SelectedIndex == 3) MostrarAtualizacoesIfc();
                AtualizarContagem();
            };
            Controle<Button>("Anterior").Click += (s, e) => _etapas.SelectedIndex--;
            Controle<Button>("Avancar").Click += (s, e) => _etapas.SelectedIndex++;
            Controle<Button>("Subir").Click += (s, e) => Mover(-1);
            Controle<Button>("Descer").Click += (s, e) => Mover(1);
            Controle<Button>("Marcar").Click += (s, e) => MarcarVisiveis(true);
            Controle<Button>("Desmarcar").Click += (s, e) => MarcarVisiveis(false);
            foreach (string nome in new[] { "Pdf", "Dwg", "Ifc", "Imagem", "Excel", "IfcGlobal", "Combinar", "AmbosPdf" })
                Controle<CheckBox>(nome).Click += (s, e) => AtualizarFormatos();
            Controle<Button>("Procurar").Click += (s, e) => EscolherPasta();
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

        private bool ExibirLinha(object objeto)
        {
            var linha = (Linha)objeto;
            int filtro = _filtro.SelectedIndex;
            if ((filtro == 0 && linha.Item.Tipo != "Folha") ||
                (filtro == 1 && linha.Item.Tipo != "Vista") ||
                (filtro == 3 && !linha.Marcado) || (filtro == 4 && linha.Item.Tipo != "Tabela") ||
                (filtro == 5 && !linha.Item.Vista3D) || _tiposOcultos.Contains(TipoDaLinha(linha.Item)))
                return false;

            string busca = _busca.Text.Trim();
            return string.IsNullOrEmpty(busca) ||
                (linha.Item.Numero ?? "").IndexOf(busca, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                (linha.Item.Nome ?? "").IndexOf(busca, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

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
            if (erro != null) return;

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
            var ativos = new List<string>();
            var mascara = FormatoPlotagem.Nenhum;
            foreach (var par in _colunasFormatos)
            {
                var nome = par.Key.ToString();
                bool ativo = Marcado(nome);
                Controle<ContentControl>("Icone" + nome).Content = IconesPlotter.CriarIcone(par.Key, 38, ativo);
                par.Value.Visibility = ativo ? Visibility.Visible : Visibility.Collapsed;
                if (ativo) { ativos.Add(RotuloFormato(par.Key)); mascara |= par.Key; }
            }
            if (_formatosAtivos != mascara) AplicarFormatos(mascara);
            Controle<TextBlock>("IfcNaFila").Visibility = visibilidadeIfc;
            Controle<TextBlock>("FilaSemLinhas").Text = visibilidadeIfc == Visibility.Visible
                ? "O IFC do projeto inteiro está incluído." : "Marque itens em Conteúdo para montar a fila de exportação.";
            Controle<Button>("Exportar").IsEnabled = ativos.Count > 0;
            Controle<TextBlock>("FormatosFila").Text = string.Join(" + ", ativos);
            if (_etapas.SelectedIndex == 3) MostrarAtualizacoesIfc();
        }

        private void MostrarAtualizacoesIfc()
        {
            var aviso = Controle<TextBlock>("AtualizacoesIfc");
            var alteracoes = new List<string>();
            if (Marcado("Ifc") && (Marcado("IfcGlobal") || _linhas.Any(l => l.UsaIfc)))
            {
                if (_regras.Ifc.ArmazenarGuidsNoProjeto) alteracoes.Add("os GUIDs dos elementos");
                if (_regras.Ifc.AtualizarEnderecoDoProjeto) alteracoes.Add("o endereço do projeto");
            }
            aviso.Visibility = alteracoes.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            aviso.Text = "Após exportar o IFC, a Plotter atualizará " + string.Join(" e ", alteracoes) + " no Revit.";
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
                if (Directory.Exists(pasta.Text))
                    dialogo.SelectedPath = pasta.Text;
                var owner = new DonoDialogo(new WindowInteropHelper(_janela).Handle);
                if (dialogo.ShowDialog(owner) == Forms.DialogResult.OK)
                    pasta.Text = dialogo.SelectedPath;
            }
        }

        private void Confirmar()
        {
            EncerrarEdicao();
            int configuracao = Controle<ComboBox>("Configuracao").SelectedIndex;
            var pedido = new PedidoPlotagem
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
                ConfiguracaoDwg = configuracao > 0 ? _configuracoesDwg[configuracao - 1] : null,
                Pasta = Controle<TextBox>("Pasta").Text.Trim(),
                NomePdf = Controle<TextBox>("NomePdf").Text.Trim()
            };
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

        private sealed partial class Linha : INotifyPropertyChanged
        {
            private bool _marcado;
            private string _arquivoAntesDoPadrao;
            public Linha(ItemPlotagem item, bool marcado)
            {
                Item = item;
                _marcado = marcado;
                _nomeOriginal = item.Arquivo;
            }

            public ItemPlotagem Item { get; }
            public void AplicarPadrao(string nome)
            {
                if (nome != null)
                {
                    if (_arquivoAntesDoPadrao == null) _arquivoAntesDoPadrao = Arquivo ?? "";
                    Arquivo = nome;
                }
                else if (_arquivoAntesDoPadrao != null)
                {
                    Arquivo = _arquivoAntesDoPadrao;
                    _arquivoAntesDoPadrao = null;
                }
            }

            public string Arquivo
            {
                get => Item.Arquivo;
                set
                {
                    if (Item.Arquivo == value) return;
                    Item.Arquivo = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Arquivo)));
                }
            }
            public bool Marcado
            {
                get => _marcado && FormatosAtivos != FormatoPlotagem.Nenhum;
                set
                {
                    if (Marcado == value || !PodeIncluir) return;
                    if (value && FormatosAtivos == FormatoPlotagem.Nenhum) Item.Formatos = null;
                    _marcado = value;
                    NotificarSelecao();
                }
            }
            private void NotificarSelecao() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
            public event PropertyChangedEventHandler PropertyChanged;
        }

        private sealed class DonoDialogo : Forms.IWin32Window
        {
            public DonoDialogo(IntPtr handle) => Handle = handle;
            public IntPtr Handle { get; }
        }
    }
}
