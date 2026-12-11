using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace TrichesDoc.Plotagem
{
    internal sealed class JanelaPlotter
    {
        private readonly Window _janela;
        private readonly DataGrid _tabela;
        private readonly ComboBox _filtro;
        private readonly TextBox _busca;
        private readonly ObservableCollection<Linha> _linhas;
        private readonly ICollectionView _visiveis;
        private readonly string[] _configuracoesDwg;
        private PedidoPlotagem _pedido;
        private bool _alterandoVisiveis;

        public static PedidoPlotagem Escolher(IntPtr owner, List<ItemPlotagem> itens,
            string[] configuracoesDwg, string nomeProjeto)
        {
            var plotter = new JanelaPlotter(itens, configuracoesDwg, nomeProjeto);
            if (owner != IntPtr.Zero)
                new WindowInteropHelper(plotter._janela).Owner = owner;
            return plotter._janela.ShowDialog() == true ? plotter._pedido : null;
        }

        private JanelaPlotter(List<ItemPlotagem> itens, string[] configuracoesDwg, string nomeProjeto)
        {
            using (var recurso = typeof(JanelaPlotter).Assembly.GetManifestResourceStream(
                "TrichesDoc.Plotagem.JanelaPlotter.xaml"))
            {
                if (recurso == null)
                    throw new InvalidOperationException("O recurso da janela do Plotter está ausente.");
                _janela = (Window)XamlReader.Load(recurso);
            }

            _configuracoesDwg = configuracoesDwg ?? Array.Empty<string>();
            _tabela = Controle<DataGrid>("Tabela");
            _filtro = Controle<ComboBox>("FiltroTipo");
            _busca = Controle<TextBox>("Busca");
            bool temFolhas = itens.Any(i => i.Tipo == "Folha");
            _filtro.SelectedIndex = temFolhas ? 0 : 1;
            _linhas = new ObservableCollection<Linha>(itens.Select(i =>
                new Linha(i, i.Atual && (!temFolhas || i.Tipo == "Folha"))));
            foreach (var linha in _linhas)
                linha.PropertyChanged += AoMarcar;

            _visiveis = CollectionViewSource.GetDefaultView(_linhas);
            _visiveis.Filter = ExibirLinha;
            _tabela.ItemsSource = _visiveis;

            var configuracao = Controle<ComboBox>("Configuracao");
            configuracao.Items.Add("Padrão do Revit");
            foreach (string nome in _configuracoesDwg)
                configuracao.Items.Add(nome);
            configuracao.SelectedIndex = 0;
            Controle<TextBox>("NomePdf").Text = ArquivosPlotagem.NomeSeguro(
                string.IsNullOrWhiteSpace(nomeProjeto) ? "Pranchas" : nomeProjeto);

            _filtro.SelectionChanged += (s, e) => AtualizarFiltro();
            _busca.TextChanged += (s, e) => AtualizarFiltro();
            _tabela.SelectionChanged += (s, e) => AtualizarOrdem();
            Controle<Button>("Subir").Click += (s, e) => Mover(-1);
            Controle<Button>("Descer").Click += (s, e) => Mover(1);
            Controle<Button>("Marcar").Click += (s, e) => MarcarVisiveis(true);
            Controle<Button>("Desmarcar").Click += (s, e) => MarcarVisiveis(false);
            foreach (string nome in new[] { "Pdf", "Dwg", "Combinar" })
                Controle<CheckBox>(nome).Click += (s, e) => AtualizarFormatos();
            Controle<Button>("Procurar").Click += (s, e) => EscolherPasta();
            Controle<Button>("Exportar").Click += (s, e) => Confirmar();
            AtualizarFiltro();
            AtualizarFormatos();
        }

        private T Controle<T>(string nome) where T : FrameworkElement =>
            (T)_janela.FindName(nome);

        private bool Marcado(string nome) => Controle<CheckBox>(nome).IsChecked == true;

        private bool ExibirLinha(object objeto)
        {
            var linha = (Linha)objeto;
            int filtro = _filtro.SelectedIndex;
            if ((filtro == 0 && linha.Item.Tipo != "Folha") ||
                (filtro == 1 && linha.Item.Tipo == "Folha") ||
                (filtro == 3 && !linha.Marcado))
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
            int total = _linhas.Count(l => l.Marcado);
            int ocultos = total - _visiveis.Cast<Linha>().Count(l => l.Marcado);
            string sufixo = ocultos == 0 ? "" : $" ({ocultos} fora do filtro)";
            Controle<TextBlock>("Contagem").Text =
                $"{total} marcados para exportação{sufixo} · {_tabela.Items.Count} em exibição";
        }

        private void AoMarcar(object sender, PropertyChangedEventArgs e)
        {
            if (_alterandoVisiveis) return;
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
                    linha.Marcado = marcar;
            }
            finally
            {
                _alterandoVisiveis = false;
            }
            AtualizarFiltro();
        }

        private void AtualizarOrdem()
        {
            int indice = _tabela.SelectedIndex;
            Controle<Button>("Subir").IsEnabled = indice > 0;
            Controle<Button>("Descer").IsEnabled = indice >= 0 && indice + 1 < _tabela.Items.Count;
        }

        private void Mover(int passo)
        {
            EncerrarEdicao();
            var atual = _tabela.SelectedItem as Linha;
            int destino = _tabela.SelectedIndex + passo;
            if (atual == null || destino < 0 || destino >= _tabela.Items.Count) return;

            var vizinha = (Linha)_tabela.Items[destino];
            _linhas.Move(_linhas.IndexOf(atual), _linhas.IndexOf(vizinha));
            _tabela.SelectedItem = atual;
            _tabela.ScrollIntoView(atual);
            AtualizarOrdem();
        }

        private void AtualizarFormatos()
        {
            bool pdf = Marcado("Pdf");
            bool dwg = Marcado("Dwg");
            Controle<CheckBox>("Combinar").IsEnabled = pdf;
            Controle<TextBox>("NomePdf").IsEnabled = pdf && Marcado("Combinar");
            Controle<Label>("RotuloNomePdf").IsEnabled = pdf && Marcado("Combinar");
            Controle<CheckBox>("Mesclar").IsEnabled = dwg;
            Controle<ComboBox>("Configuracao").IsEnabled = dwg;
            Controle<Label>("RotuloConfiguracao").IsEnabled = dwg;
            Controle<Button>("Exportar").IsEnabled = pdf || dwg;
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
                CombinarPdf = Marcado("Pdf") && Marcado("Combinar"),
                MesclarDwg = Marcado("Mesclar"),
                ConfiguracaoDwg = configuracao > 0 ? _configuracoesDwg[configuracao - 1] : null,
                Pasta = Controle<TextBox>("Pasta").Text.Trim(),
                NomePdf = Controle<TextBox>("NomePdf").Text.Trim()
            };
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

        private sealed class Linha : INotifyPropertyChanged
        {
            private bool _marcado;
            public Linha(ItemPlotagem item, bool marcado)
            {
                Item = item;
                _marcado = marcado;
            }

            public ItemPlotagem Item { get; }
            public bool Marcado
            {
                get => _marcado;
                set
                {
                    if (_marcado == value) return;
                    _marcado = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Marcado)));
                }
            }
            public event PropertyChangedEventHandler PropertyChanged;
        }

        private sealed class DonoDialogo : Forms.IWin32Window
        {
            public DonoDialogo(IntPtr handle) => Handle = handle;
            public IntPtr Handle { get; }
        }
    }
}
