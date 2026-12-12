using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;

namespace TrichesDoc.Plotagem
{
    // Os controles editam somente a cópia da configuração pertencente ao diálogo.
    internal sealed class FormularioRegras
    {
        private readonly List<Action> _validacoes = new List<Action>();
        internal StackPanel Painel { get; } = new StackPanel();

        internal void Titulo(string texto)
        {
            var titulo = new TextBlock { Text = texto, Margin = new Thickness(0, 14, 0, 8),
                FontSize = 16, FontWeight = FontWeights.SemiBold };
            titulo.SetResourceReference(TextBlock.ForegroundProperty, "Texto");
            Painel.Children.Add(titulo);
        }

        internal void ValidarCampos()
        {
            foreach (var validar in _validacoes) validar();
        }

        internal FormularioRegras Grupo()
        {
            var filho = new FormularioRegras();
            Painel.Children.Add(filho.Painel);
            _validacoes.Add(filho.ValidarCampos);
            return filho;
        }

        internal FormularioRegras SecaoRecolhivel(string nome)
        {
            var filho = new FormularioRegras();
            var cabecalho = new TextBlock { Text = nome, FontWeight = FontWeights.SemiBold, FontSize = 15,
                Margin = new Thickness(3, 3, 0, 3) };
            cabecalho.SetResourceReference(TextBlock.ForegroundProperty, "Texto");
            var secao = new Expander { Header = cabecalho, Content = filho.Painel, Margin = new Thickness(0, 5, 0, 5) };
            secao.SetResourceReference(Control.ForegroundProperty, "Texto");
            AutomationProperties.SetName(secao, nome);
            Painel.Children.Add(secao);
            _validacoes.Add(filho.ValidarCampos);
            return filho;
        }

        internal void Data(string titulo, DateTime? valor, Action<DateTime?> definir)
        {
            var campo = new DatePicker { SelectedDate = valor, SelectedDateFormat = DatePickerFormat.Short,
                Language = System.Windows.Markup.XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag) };
            campo.SetResourceReference(Control.BackgroundProperty, "Campo");
            campo.SetResourceReference(Control.ForegroundProperty, "Texto");
            campo.SetResourceReference(Control.BorderBrushProperty, "BordaControle");
            campo.SelectedDateChanged += (s, e) => definir(campo.SelectedDate?.Date);
            Campo(titulo, campo);
        }

        internal ComboBox Escolha<T>(string titulo, T inicial, Action<T> definir, params (T Valor, string Nome)[] opcoes)
        {
            return Escolha(titulo, opcoes.Select(opcao => opcao.Valor), inicial, definir,
                valor => opcoes.First(opcao => EqualityComparer<T>.Default.Equals(opcao.Valor, valor)).Nome);
        }

        internal ComboBox Escolha<T>(string titulo, IEnumerable<T> valores, T inicial, Action<T> definir,
            Func<T, string> rotulo = null, Button ajuda = null)
        {
            var combo = new ComboBox { MinWidth = 110, IsTextSearchEnabled = true };
            foreach (var valor in valores)
            {
                var item = new ComboBoxItem { Content = rotulo == null ? Convert.ToString(valor) : rotulo(valor), Tag = valor };
                item.SetResourceReference(ContentControl.ContentTemplateProperty, "TextoOpcaoRegra");
                combo.Items.Add(item);
                if (EqualityComparer<T>.Default.Equals(valor, inicial)) combo.SelectedItem = item;
            }
            combo.SelectionChanged += (s, e) =>
            {
                if (e.OriginalSource == combo && combo.SelectedItem is ComboBoxItem selecionado)
                    definir((T)selecionado.Tag);
            };
            Campo(titulo, combo, ajuda: ajuda);
            return combo;
        }

        internal CheckBox Opcao(string titulo, bool inicial, Action<bool> definir, Button ajuda = null)
        {
            var check = new CheckBox { Content = new TextBlock { Text = titulo, TextWrapping = TextWrapping.Wrap }, IsChecked = inicial,
                Margin = new Thickness(0, 3, 0, 4), MinHeight = 26 };
            AutomationProperties.SetName(check, titulo);
            check.Checked += (s, e) => definir(true);
            check.Unchecked += (s, e) => definir(false);
            Painel.Children.Add(ComAjuda(check, ajuda));
            return check;
        }

        internal void Texto(string titulo, string valor, Action<string> definir, bool arquivo = false)
        {
            var campo = new TextBox { Text = valor ?? "" };
            campo.TextChanged += (s, e) => definir(arquivo ? campo.Text.Trim() : campo.Text);
            if (!arquivo) { Campo(titulo, campo); return; }
            var linha = new DockPanel();
            var procurar = new Button { Content = "Procurar…", Margin = new Thickness(8, 0, 0, 0) };
            AutomationProperties.SetName(procurar, "Procurar " + titulo);
            procurar.Click += (s, e) =>
            {
                var dialogo = new OpenFileDialog { Title = titulo, CheckFileExists = true,
                    Filter = "Arquivos de texto (*.txt)|*.txt|Todos os arquivos (*.*)|*.*" };
                if (dialogo.ShowDialog(Window.GetWindow(procurar)) == true) campo.Text = dialogo.FileName;
            };
            DockPanel.SetDock(procurar, Dock.Right);
            linha.Children.Add(procurar);
            linha.Children.Add(campo);
            Campo(titulo, linha, campo);
        }

        internal TextBox Inteiro(string titulo, int valor, Action<int> definir)
        {
            return Numero(titulo, valor.ToString(CultureInfo.CurrentCulture), texto =>
            {
                if (!int.TryParse(texto, NumberStyles.Integer, CultureInfo.CurrentCulture, out int n)) return false;
                definir(n);
                return true;
            });
        }

        internal TextBox Decimal(string titulo, double valor, Action<double> definir)
        {
            return Numero(titulo, valor.ToString(CultureInfo.CurrentCulture), texto =>
            {
                if (!double.TryParse(texto, NumberStyles.Float, CultureInfo.CurrentCulture, out double n) ||
                    double.IsInfinity(n) || double.IsNaN(n)) return false;
                definir(n);
                return true;
            });
        }

        private TextBox Numero(string titulo, string texto, Func<string,bool> ler)
        {
            var campo = new TextBox { Text = texto };
            campo.TextChanged += (s, e) => ler(campo.Text);
            _validacoes.Add(() =>
            {
                if (!campo.IsEnabled || ler(campo.Text)) return;
                throw new ArgumentException("Informe um número válido em “" + titulo + "”.");
            });
            Campo(titulo, campo);
            return campo;
        }

        private static FrameworkElement ComAjuda(FrameworkElement campo, Button ajuda)
        {
            if (ajuda == null) return campo;
            var linha = new DockPanel { HorizontalAlignment = HorizontalAlignment.Left };
            ajuda.Margin = new Thickness(3, 0, 4, 0);
            DockPanel.SetDock(ajuda, Dock.Right);
            linha.Children.Add(ajuda);
            linha.Children.Add(campo);
            return linha;
        }

        private void Campo(string titulo, FrameworkElement controle, FrameworkElement foco = null, Button ajuda = null)
        {
            var grid = new Grid { Margin = new Thickness(0, 3, 0, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) });
            var label = new Label { Target = foco ?? controle, Content = new TextBlock { Text = titulo, TextWrapping = TextWrapping.Wrap },
                VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(0, 0, ajuda == null ? 12 : 0, 0) };
            grid.Children.Add(ComAjuda(label, ajuda));
            Grid.SetColumn(controle, 1);
            grid.Children.Add(controle);
            AutomationProperties.SetName(foco ?? controle, titulo);
            Painel.Children.Add(grid);
        }
    }
}
