using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace TrichesDoc.Plotagem
{
    internal sealed partial class JanelaPlotter
    {
        private RegrasPlotter _regras;
        private readonly IParametrosNome _parametros;
        private readonly IReadOnlyDictionary<string, RegrasIfc> _setupsIfc;
        private readonly Dictionary<FormatoPlotagem, DataGridColumn> _colunasFormatos = new Dictionary<FormatoPlotagem, DataGridColumn>();
        private readonly HashSet<string> _tiposOcultos = new HashSet<string>();
        private bool _carregandoPerfil;
        private string _chavePerfil;
        private readonly Linha _linhaIfc;
        private int _ordem;
        private Linha _origemArraste;
        private Point _inicioArraste;

        private static string RotuloFormato(FormatoPlotagem formato) =>
            formato == FormatoPlotagem.Imagem || formato == FormatoPlotagem.Excel ? formato.ToString() : formato.ToString().ToUpperInvariant();

        private void InicializarOpcoes(List<ItemPlotagem> itens)
        {
            foreach (FormatoPlotagem formato in Enum.GetValues(typeof(FormatoPlotagem)))
            {
                if (formato == FormatoPlotagem.Nenhum) continue;
                var nome = RotuloFormato(formato);
                var fabrica = new FrameworkElementFactory(typeof(CheckBox));
                fabrica.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
                fabrica.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                fabrica.SetResourceReference(Control.BackgroundProperty, "Cor" + formato);
                fabrica.SetResourceReference(Control.ForegroundProperty, "MarcaSobreFormato");
                fabrica.SetBinding(AutomationProperties.NameProperty, new Binding("Item.Nome") { StringFormat = nome + " · {0}" });
                fabrica.SetBinding(UIElement.IsEnabledProperty, new Binding("Pode" + formato));
                fabrica.SetBinding(ToggleButton.IsCheckedProperty, new Binding("Usa" + formato)
                    { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });
                // O WPF pode conservar só a largura da caixa ao reexibir uma coluna oculta.
                var titulo = new TextBlock { Text = nome, FontFamily = _janela.FontFamily, FontSize = 13, FontWeight = FontWeights.SemiBold };
                titulo.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                var coluna = new DataGridTemplateColumn { Header = nome, Width = DataGridLength.Auto,
                    MinWidth = Math.Ceiling(titulo.DesiredSize.Width) + 12,
                    IsReadOnly = true, CellTemplate = new DataTemplate { VisualTree = fabrica } };
                _colunasFormatos.Add(formato, coluna);
                _tabela.Columns.Add(coluna);
            }
            ConfigurarTipos(itens);
            ConfigurarOrdem();
            CarregarRegrasNaJanela();
            Controle<Button>("AbrirRegras").Click += (s, e) => AbrirConfiguracoes(itens);
            Controle<ComboBox>("PerfilAtivo").SelectionChanged += (s, e) =>
            {
                if (_carregandoPerfil) return;
                var escolha = Controle<ComboBox>("PerfilAtivo").SelectedItem as ComboBoxItem;
                _regras.PerfisNome.AtivoId = (escolha?.Tag as PerfilNome)?.Id;
                AtualizarEditorNome();
            };
            Controle<Button>("RestaurarNome").Click += (s, e) =>
            {
                EncerrarEdicao();
                if (_nomes.SelectedItem is Linha linha)
                {
                    linha.Arquivo = linha.NomeOriginal;
                    AplicarNomeAtual(linha, true);
                }
            };
            _nomes.SelectionChanged += (s,e) => Controle<Button>("RestaurarNome").IsEnabled = _nomes.SelectedItem is Linha;
            Controle<Button>("RestaurarNome").IsEnabled = false;
        }

        private static string TipoDaLinha(ItemPlotagem i) => i.TipoVista ?? i.Tipo ?? "";
        private void ConfigurarTipos(List<ItemPlotagem> itens)
        {
            var menu = new ContextMenu { FontFamily = _janela.FontFamily, FontSize = _janela.FontSize };
            menu.Resources.MergedDictionaries.Add(_janela.Resources);
            menu.SetResourceReference(FrameworkElement.StyleProperty, "MenuTipos");
            var botao = Controle<Button>("TiposVisiveis");
            foreach (var tipo in itens.Select(TipoDaLinha).Distinct().OrderBy(t => t))
            {
                var opcao = new MenuItem { Header = tipo, IsCheckable = true, IsChecked = true, StaysOpenOnClick = true };
                opcao.SetResourceReference(FrameworkElement.StyleProperty, "OpcaoTipo");
                opcao.Click += (s,e) =>
                {
                    if (opcao.IsChecked) _tiposOcultos.Remove(tipo); else _tiposOcultos.Add(tipo);
                    botao.Content = _tiposOcultos.Count == 0 ? "Filtrar tipos…" : "Tipos filtrados…";
                    AtualizarFiltro();
                };
                menu.Items.Add(opcao);
            }
            menu.PlacementTarget = botao;
            menu.Placement = PlacementMode.Bottom;
            botao.Click += (s,e) => menu.IsOpen = true;
        }

        private void CarregarRegrasNaJanela()
        {
            var preset = _regras.Dwg.EscolherPreset(_configuracoesDwg);
            Controle<ComboBox>("Configuracao").SelectedIndex = Array.IndexOf(_configuracoesDwg, preset) + 1;
            Controle<CheckBox>("Mesclar").IsChecked = _regras.Dwg.MesclarVistas;
            Controle<CheckBox>("Combinar").IsChecked = _regras.Pdf.Modo != SaidaPdf.Individuais;
            Controle<CheckBox>("AmbosPdf").IsChecked = _regras.Pdf.Modo == SaidaPdf.Ambos;
            var lista = Controle<ComboBox>("PerfilAtivo");
            _carregandoPerfil = true;
            try
            {
                lista.Items.Clear();
                lista.Items.Add(new ComboBoxItem { Content = "Modelo livre" });
                lista.SelectedIndex = 0;
                foreach (var perfil in _regras.PerfisNome.Perfis)
                {
                    var opcao = new ComboBoxItem { Content = perfil.Nome, Tag = perfil };
                    lista.Items.Add(opcao);
                    if (perfil.Id == _regras.PerfisNome.AtivoId) lista.SelectedItem = opcao;
                }
            }
            finally { _carregandoPerfil = false; }
            AtualizarEditorNome();
        }

        private void AbrirConfiguracoes(List<ItemPlotagem> itens)
        {
            try
            {
                var copia = _regras.Copiar();
                copia.Pdf.Modo = !Marcado("Combinar") ? SaidaPdf.Individuais : Marcado("AmbosPdf") ? SaidaPdf.Ambos : SaidaPdf.Combinado;
                copia.Dwg.MesclarVistas = Marcado("Mesclar");
                var combo = Controle<ComboBox>("Configuracao");
                var selecionado = combo.SelectedIndex > 0 ? _configuracoesDwg[combo.SelectedIndex - 1] : null;
                if (!string.Equals(selecionado, copia.Dwg.EscolherPreset(_configuracoesDwg), StringComparison.OrdinalIgnoreCase))
                    copia.Dwg.Preset = selecionado ?? "";
                var editor = new EditorPerfisNome(copia.PerfisNome, _parametros, itens.Concat(new[] { _linhaIfc.Item }).ToList());
                var salvas = JanelaRegrasPlotter.Editar(_janela, copia, _configuracoesDwg, editor,
                    editor.Confirmar, IconesPlotter.CriarIcone, _setupsIfc);
                if (salvas == null) return;
                _regras = salvas;
                CarregarRegrasNaJanela();
                AtualizarFormatos();
            }
            catch (Exception erro) { MessageBox.Show(_janela, erro.Message, "Configurações", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        private void AtualizarEditorNome()
        {
            var perfil = _regras.PerfisNome.Ativo;
            bool livre = perfil == null;
            _chavePerfil = livre ? null : perfil.Id + Newtonsoft.Json.JsonConvert.SerializeObject(perfil.Campos);
            Controle<TextBox>("PadraoPranchas").IsEnabled = livre;
            var nomeIfc = Controle<TextBox>("NomeIfc");
            _linhaIfc.Arquivo = nomeIfc.Text;
            AplicarNomeAtual(_linhaIfc, false);
            nomeIfc.Text = _linhaIfc.Arquivo;
            AtualizarNomesDasPranchas();
        }

        private void AplicarNomeAtual(Linha linha, bool forcar)
        {
            var perfil = _regras.PerfisNome.Ativo;
            var modelo = perfil == null && linha.Item.Tipo == "Folha" ? Controle<TextBox>("PadraoPranchas").Text : "";
            if (!forcar && linha.ChavePerfil == _chavePerfil && modelo == linha.ModeloAplicado) return;
            if (perfil == null && PadraoNomePrancha.Validar(modelo) != null) return;
            var nome = perfil != null ? perfil.Formatar(linha.Item, _parametros) :
                string.IsNullOrWhiteSpace(modelo) ? null : PadraoNomePrancha.Formatar(modelo, linha.Item);
            linha.AplicarPadrao(nome);
            linha.ChavePerfil = _chavePerfil;
            linha.ModeloAplicado = modelo;
        }

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int StrCmpLogicalW(string a, string b);

        private void ConfigurarOrdem()
        {
            var original = _linhas.ToList();
            var botao = Controle<Button>("Ordenar");
            botao.Click += (s,e) =>
            {
                _ordem = (_ordem + 1) % 3;
                var comparar = Comparer<string>.Create((a,b) => StrCmpLogicalW(a ?? "", b ?? ""));
                var ordenadas = original.OrderBy(l => l.Item.Numero, comparar).ThenBy(l => l.Item.Nome, comparar);
                var destino = _ordem == 0 ? original : (_ordem == 1 ? ordenadas.AsEnumerable() : ordenadas.Reverse()).ToList();
                for (int i = 0; i < destino.Count; i++)
                    if (_linhas[i] != destino[i]) _linhas.Move(_linhas.IndexOf(destino[i]), i);
                botao.Content = new[] { "Ordenar", "Número ↑", "Número ↓" }[_ordem];
            };
            _fila.AllowDrop = true;
            _fila.PreviewMouseLeftButtonDown += (s,e) =>
            {
                _inicioArraste = e.GetPosition(_fila);
                _origemArraste = LinhaNoPonto(e.OriginalSource as DependencyObject);
            };
            _fila.MouseMove += (s,e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed || _origemArraste == null) return;
                var dist = e.GetPosition(_fila) - _inicioArraste;
                if (Math.Abs(dist.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(dist.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                var origem = _origemArraste;
                _origemArraste = null;
                DragDrop.DoDragDrop(_fila, new DataObject(typeof(Linha), origem), DragDropEffects.Move);
            };
            _fila.Drop += (s,e) =>
            {
                var origem = e.Data.GetData(typeof(Linha)) as Linha;
                var alvo = LinhaNoPonto(e.OriginalSource as DependencyObject);
                if (origem == null || alvo == null || origem == alvo || !_linhas.Contains(origem)) return;
                _linhas.Move(_linhas.IndexOf(origem), _linhas.IndexOf(alvo));
                _fila.SelectedItem = origem;
                OrdemManual();
            };
        }

        private Linha LinhaNoPonto(DependencyObject origem) =>
            origem == null ? null : (ItemsControl.ContainerFromElement(_fila, origem) as DataGridRow)?.Item as Linha;

        private void OrdemManual()
        {
            _ordem = 0;
            Controle<Button>("Ordenar").Content = "Ordenar";
        }

        private sealed partial class Linha
        {
            private readonly string _nomeOriginal;
            internal string NomeOriginal => _nomeOriginal;
            internal string ChavePerfil { get; set; }
            private FormatoPlotagem _ativos;
            private FormatoPlotagem FormatosAtivos => _ativos & Item.Disponiveis & (Item.Formatos ?? Item.Disponiveis);
            public bool PodeIncluir => (_ativos & Item.Disponiveis) != 0;
            public string ResumoFormatos => string.Join(" · ", Enum.GetValues(typeof(FormatoPlotagem)).Cast<FormatoPlotagem>()
                .Where(Usa).Select(RotuloFormato));
            internal void ExibirFormatos(FormatoPlotagem ativos)
            {
                if (_ativos == ativos) return;
                _ativos = ativos;
                NotificarSelecao();
            }
            internal string ModeloAplicado { get; set; }
            private bool Pode(FormatoPlotagem formato) => (Item.Disponiveis & formato) != 0;
            private bool Usa(FormatoPlotagem formato) => _marcado && (FormatosAtivos & formato) != 0;
            private void Usar(FormatoPlotagem formato, bool usar)
            {
                if (!Pode(formato) || Usa(formato) == usar) return;
                var formatos = Marcado ? Item.Formatos ?? Item.Disponiveis : FormatoPlotagem.Nenhum;
                Item.Formatos = usar ? formatos | formato : formatos & ~formato;
                _marcado = FormatosAtivos != FormatoPlotagem.Nenhum;
                NotificarSelecao();
            }
            public bool PodePdf => Pode(FormatoPlotagem.Pdf);
            public bool PodeDwg => Pode(FormatoPlotagem.Dwg);
            public bool PodeIfc => Pode(FormatoPlotagem.Ifc);
            public bool PodeImagem => Pode(FormatoPlotagem.Imagem);
            public bool PodeExcel => Pode(FormatoPlotagem.Excel);
            public bool UsaPdf { get => Usa(FormatoPlotagem.Pdf); set => Usar(FormatoPlotagem.Pdf, value); }
            public bool UsaDwg { get => Usa(FormatoPlotagem.Dwg); set => Usar(FormatoPlotagem.Dwg, value); }
            public bool UsaIfc { get => Usa(FormatoPlotagem.Ifc); set => Usar(FormatoPlotagem.Ifc, value); }
            public bool UsaImagem { get => Usa(FormatoPlotagem.Imagem); set => Usar(FormatoPlotagem.Imagem, value); }
            public bool UsaExcel { get => Usa(FormatoPlotagem.Excel); set => Usar(FormatoPlotagem.Excel, value); }
        }
    }
}
