using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using Microsoft.Win32;
using TrichesDoc.Core.Plotagem;

namespace TrichesDoc.Plotagem
{
    internal sealed class EditorPerfisNome : UserControl
    {
        private readonly BibliotecaPerfisNome _biblioteca;
        private readonly IParametrosNome _parametros;
        private readonly IReadOnlyList<ItemPlotagem> _itens;
        private readonly FrameworkElement _raiz;
        private readonly ComboBox _perfis, _tipo, _parametro;
        private readonly TextBox _nome, _valor, _busca;
        private readonly ListBox _campos;
        private readonly CheckBox _usar;
        private List<CampoNome> _opcoes = new List<CampoNome>();
        private bool _atualizando;

        public EditorPerfisNome(BibliotecaPerfisNome biblioteca, IParametrosNome parametros, IReadOnlyList<ItemPlotagem> itens)
        {
            _biblioteca = biblioteca ?? throw new ArgumentNullException(nameof(biblioteca));
            _parametros = parametros;
            _itens = itens ?? Array.Empty<ItemPlotagem>();
            using (var stream = GetType().Assembly.GetManifestResourceStream("TrichesDoc.Plotagem.EditorPerfisNome.xaml"))
                _raiz = (FrameworkElement)XamlReader.Load(stream ?? throw new InvalidOperationException("O editor de perfis está ausente."));
            Content = _raiz;
            _perfis = Obter<ComboBox>("Perfis");
            _nome = Obter<TextBox>("Nome");
            _campos = Obter<ListBox>("Campos");
            _tipo = Obter<ComboBox>("Tipo");
            _parametro = Obter<ComboBox>("Parametro");
            _valor = Obter<TextBox>("Valor");
            _busca = Obter<TextBox>("Busca");
            _usar = Obter<CheckBox>("Usar");
            _tipo.ItemsSource = new[] { "Texto fixo", "Separador condicional", "Parâmetro geral", "Parâmetro do projeto", "Parâmetro da folha", "Parâmetro da vista" };
            _tipo.SelectedIndex = 0;
            _perfis.ItemsSource = _biblioteca.Perfis;
            _perfis.SelectionChanged += (s, e) => { if (!_atualizando) MostrarPerfil(); };
            _campos.SelectionChanged += (s, e) => { if (!_atualizando) MostrarCampo(); };
            _nome.TextChanged += (s, e) => { if (!_atualizando && Perfil != null) Perfil.Nome = _nome.Text.Trim(); };
            _usar.Click += (s, e) => _biblioteca.AtivoId = _usar.IsChecked == true ? Perfil?.Id : null;
            _tipo.SelectionChanged += (s, e) => { if (!_atualizando) MostrarOpcoes(null); };
            _busca.TextChanged += (s, e) => { if (!_atualizando) FiltrarParametros(null); };
            Obter<Button>("Novo").Click += (s, e) => Novo();
            Obter<Button>("Excluir").Click += (s, e) => Excluir();
            Obter<Button>("Esquerda").Click += (s, e) => Mover(-1);
            Obter<Button>("Direita").Click += (s, e) => Mover(1);
            Obter<Button>("Remover").Click += (s, e) => Remover();
            Obter<Button>("Adicionar").Click += (s, e) => GravarCampo(false);
            Obter<Button>("Substituir").Click += (s, e) => GravarCampo(true);
            Obter<Button>("Importar").Click += (s, e) => Importar();
            Obter<Button>("Exportar").Click += (s, e) => Exportar();
            AtualizarListaPerfis(_biblioteca.Ativo ?? _biblioteca.Perfis.FirstOrDefault());
        }

        private T Obter<T>(string nome) where T : FrameworkElement => (T)_raiz.FindName(nome);
        private PerfilNome Perfil => _perfis.SelectedItem as PerfilNome;
        private TipoCampoNome Tipo => (TipoCampoNome)_tipo.SelectedIndex;
        private void Avisar(string texto) => Obter<TextBlock>("Mensagem").Text = texto;

        public bool Confirmar()
        {
            try { _biblioteca.Validar(); return true; }
            catch (ArgumentException ex) { Avisar(ex.Message); return false; }
        }

        private void Novo()
        {
            var perfil = PerfilNome.Novo(_biblioteca.NomeDisponivel("Novo perfil"));
            _biblioteca.Perfis.Add(perfil);
            if (!_biblioteca.AtivoId.HasValue) _biblioteca.AtivoId = perfil.Id;
            AtualizarListaPerfis(perfil);
            _nome.Focus();
            _nome.SelectAll();
        }

        private void Excluir()
        {
            var selecionado = Perfil;
            if (selecionado == null) return;
            if (_biblioteca.AtivoId == selecionado.Id) _biblioteca.AtivoId = null;
            _biblioteca.Perfis.Remove(selecionado);
            AtualizarListaPerfis(_biblioteca.Ativo ?? _biblioteca.Perfis.FirstOrDefault());
        }

        private void AtualizarListaPerfis(PerfilNome selecionado)
        {
            _atualizando = true;
            _perfis.Items.Refresh();
            _perfis.SelectedItem = selecionado;
            _atualizando = false;
            MostrarPerfil();
        }

        private void MostrarPerfil()
        {
            var perfil = Perfil;
            bool temPerfil = perfil != null;
            Obter<StackPanel>("Editor").Visibility = temPerfil ? Visibility.Visible : Visibility.Collapsed;
            Obter<TextBlock>("Vazio").Visibility = temPerfil ? Visibility.Collapsed : Visibility.Visible;
            Obter<Button>("Excluir").IsEnabled = temPerfil;
            Obter<Button>("Exportar").IsEnabled = _biblioteca.Perfis.Count > 0;
            Avisar("");
            _atualizando = true;
            _usar.IsChecked = temPerfil && _biblioteca.AtivoId == perfil.Id;
            _nome.Text = perfil?.Nome ?? "";
            _campos.ItemsSource = perfil?.Campos;
            _campos.SelectedIndex = -1;
            _atualizando = false;
            MostrarCampo();
            AtualizarPrevia();
        }

        private void MostrarCampo()
        {
            var campo = _campos.SelectedItem as CampoNome;
            _atualizando = true;
            _tipo.SelectedIndex = (int)(campo?.Tipo ?? TipoCampoNome.Texto);
            _valor.Text = campo?.Valor ?? "";
            _busca.Clear();
            _atualizando = false;
            MostrarOpcoes(campo);
            int indice = _campos.SelectedIndex;
            Obter<Button>("Substituir").IsEnabled = indice >= 0;
            Obter<Button>("Remover").IsEnabled = indice >= 0;
            Obter<Button>("Esquerda").IsEnabled = indice > 0;
            Obter<Button>("Direita").IsEnabled = indice >= 0 && indice + 1 < _campos.Items.Count;
        }

        private void MostrarOpcoes(CampoNome campo)
        {
            bool livre = Tipo == TipoCampoNome.Texto || Tipo == TipoCampoNome.Separador;
            Obter<StackPanel>("Livre").Visibility = livre ? Visibility.Visible : Visibility.Collapsed;
            Obter<StackPanel>("Parametros").Visibility = livre ? Visibility.Collapsed : Visibility.Visible;
            if (livre)
            {
                bool separador = Tipo == TipoCampoNome.Separador;
                Obter<Label>("RotuloValor").Content = separador ? "Separador entre valores preenchidos" : "Texto";
                if (campo == null) _valor.Text = separador ? " - " : "";
                return;
            }
            _opcoes = _parametros?.Listar(Tipo, _itens) ??
                (Tipo == TipoCampoNome.Geral ? PerfilNome.ParametrosGerais() : new List<CampoNome>());
            FiltrarParametros(campo);
        }

        private void FiltrarParametros(CampoNome atual)
        {
            string busca = _busca.Text.Trim();
            var opcoes = _opcoes.Where(p => p.Valor.IndexOf(busca, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            var selecionado = atual == null ? null : opcoes.FirstOrDefault(p => p.Chave == atual.Chave && p.Valor == atual.Valor);
            if (atual != null && selecionado == null && busca.Length == 0)
            {
                // Um perfil compartilhado pode usar um parâmetro que falta neste projeto.
                opcoes.Add(atual);
                selecionado = atual;
            }
            _parametro.ItemsSource = opcoes;
            _parametro.SelectedItem = selecionado ?? opcoes.FirstOrDefault();
        }

        private void GravarCampo(bool substituir)
        {
            if (Perfil == null) return;
            CampoNome campo;
            if (Tipo == TipoCampoNome.Texto || Tipo == TipoCampoNome.Separador)
            {
                if (string.IsNullOrEmpty(_valor.Text)) { Avisar("Digite o conteúdo do componente."); _valor.Focus(); return; }
                campo = new CampoNome { Tipo = Tipo, Valor = _valor.Text };
            }
            else
            {
                if (!(_parametro.SelectedItem is CampoNome p)) { Avisar("Escolha um parâmetro disponível."); return; }
                campo = new CampoNome { Tipo = Tipo, Valor = p.Valor, Chave = p.Chave };
            }
            int indice = _campos.SelectedIndex;
            if (substituir && indice >= 0) Perfil.Campos[indice] = campo;
            else
            {
                indice = indice < 0 ? Perfil.Campos.Count : indice + 1;
                Perfil.Campos.Insert(indice, campo);
            }
            AtualizarCampos(indice);
        }

        private void Mover(int passo)
        {
            int de = _campos.SelectedIndex, para = de + passo;
            if (de < 0 || para < 0 || para >= Perfil.Campos.Count) return;
            var campo = Perfil.Campos[de];
            Perfil.Campos.RemoveAt(de);
            Perfil.Campos.Insert(para, campo);
            AtualizarCampos(para);
        }

        private void Remover()
        {
            int indice = _campos.SelectedIndex;
            if (indice < 0) return;
            Perfil.Campos.RemoveAt(indice);
            AtualizarCampos(Math.Min(indice, Perfil.Campos.Count - 1));
        }

        private void AtualizarCampos(int indice)
        {
            _atualizando = true;
            _campos.Items.Refresh();
            _campos.SelectedIndex = indice;
            _atualizando = false;
            MostrarCampo();
            AtualizarPrevia();
            Avisar("");
        }

        private void AtualizarPrevia()
        {
            var perfil = Perfil;
            Obter<ItemsControl>("Previa").ItemsSource = perfil == null ? null : _itens.GroupBy(i => i.Tipo)
                .Select(g => g.FirstOrDefault(i => i.Atual) ?? g.First())
                .Select(i => new { i.Tipo, Original = i.Nome, Arquivo = perfil.Formatar(i, _parametros) }).ToList();
        }

        private void Importar()
        {
            var dialogo = new OpenFileDialog { Title = "Importar perfis de nomenclatura", Filter = "Perfis da Plotter (*.json)|*.json" };
            if (dialogo.ShowDialog(Window.GetWindow(this)) != true) return;
            try
            {
                var perfis = BibliotecaPerfisNome.LerArquivo(dialogo.FileName);
                var selecao = EscolherPerfis("Importar", perfis);
                if (selecao == null) return;
                int total = _biblioteca.Importar(selecao);
                AtualizarListaPerfis(total > 0 ? _biblioteca.Perfis.Last() : Perfil);
                Avisar(total > 0 ? $"Perfis importados: {total}." : "Os perfis selecionados já estão na biblioteca.");
            }
            catch (Exception ex) { Avisar("Falha ao importar os perfis. " + ex.Message); }
        }

        private void Exportar()
        {
            if (!Confirmar()) return;
            var selecao = EscolherPerfis("Exportar", _biblioteca.Perfis);
            if (selecao == null) return;
            var dialogo = new SaveFileDialog
            {
                Title = "Exportar perfis de nomenclatura", FileName = "Perfis da Plotter.json",
                Filter = "Perfis da Plotter (*.json)|*.json", DefaultExt = ".json", AddExtension = true
            };
            if (dialogo.ShowDialog(Window.GetWindow(this)) != true) return;
            try { BibliotecaPerfisNome.Exportar(dialogo.FileName, selecao); Avisar($"Perfis exportados: {selecao.Count}."); }
            catch (Exception ex) { Avisar("Falha ao exportar os perfis. " + ex.Message); }
        }

        private List<PerfilNome> EscolherPerfis(string acao, List<PerfilNome> perfis)
        {
            if (perfis.Count == 1) return perfis.ToList();
            var dono = Window.GetWindow(this);
            var janela = new Window
            {
                Title = acao + " perfis", Owner = dono, Width = 390, Height = 330,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
                FontFamily = FontFamily, FontSize = FontSize
            };
            if (dono != null) janela.Resources.MergedDictionaries.Add(dono.Resources);
            janela.SetResourceReference(BackgroundProperty, "Fundo");
            janela.SetResourceReference(ForegroundProperty, "Texto");
            var painel = new DockPanel { Margin = new Thickness(16) };
            janela.Content = painel;
            var acoes = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
            DockPanel.SetDock(acoes, Dock.Bottom);
            painel.Children.Add(acoes);
            var cancelar = new Button { Content = "Cancelar", IsCancel = true, Margin = new Thickness(0,6,6,0) };
            var aceitar = new Button { Content = acao, IsDefault = true, Margin = new Thickness(0,6,0,0) };
            acoes.Children.Add(cancelar); acoes.Children.Add(aceitar);
            var todos = new CheckBox { Content = "Selecionar todos", IsChecked = true, Margin = new Thickness(0,0,0,8) };
            DockPanel.SetDock(todos, Dock.Top);
            painel.Children.Add(todos);
            var lista = new StackPanel();
            painel.Children.Add(new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var caixas = perfis.Select(p => new CheckBox { Content = p.Nome, Tag = p, IsChecked = true, Margin = new Thickness(2,4,2,4) }).ToList();
            foreach (var caixa in caixas)
            {
                lista.Children.Add(caixa);
                caixa.Click += (s, e) =>
                {
                    int marcados = caixas.Count(c => c.IsChecked == true);
                    todos.IsChecked = marcados == caixas.Count ? true : marcados == 0 ? false : (bool?)null;
                    aceitar.IsEnabled = marcados != 0;
                };
            }
            todos.Click += (s, e) =>
            {
                foreach (var caixa in caixas) caixa.IsChecked = todos.IsChecked == true;
                aceitar.IsEnabled = todos.IsChecked == true;
            };
            aceitar.Click += (s, e) => janela.DialogResult = true;
            return janela.ShowDialog() == true ? caixas.Where(c => c.IsChecked == true).Select(c => (PerfilNome)c.Tag).ToList() : null;
        }
    }
}
