using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Newtonsoft.Json;
using TrichesDoc.Janelas;
using TrichesDoc.Core.Plotagem;

namespace TrichesDoc.Plotagem
{
    internal sealed partial class JanelaRegrasPlotter
    {
        private readonly Window _janela;
        private readonly RegrasPlotter _regras;
        private readonly Func<bool> _confirmarPerfis;
        private readonly Func<FormatoPlotagem, double, bool, FrameworkElement> _icone;
        private readonly Grid _area = new Grid();
        private readonly Grid _areaRegras = new Grid();
        private readonly Grid _paineis = new Grid();
        private readonly StackPanel _menu = new StackPanel();
        private readonly Dictionary<FormatoPlotagem, FormularioRegras> _formularios = new Dictionary<FormatoPlotagem, FormularioRegras>();
        private readonly Dictionary<FormatoPlotagem, ScrollViewer> _paginas = new Dictionary<FormatoPlotagem, ScrollViewer>();
        private readonly Dictionary<FormatoPlotagem, Button> _categorias = new Dictionary<FormatoPlotagem, Button>();
        private readonly FrameworkElement _editorPerfis;
        private readonly Button _abaRegras;
        private readonly Button _abaPerfis;
        private readonly string[] _presetsDwg;
        private readonly IReadOnlyDictionary<string, RegrasIfc> _presetsIfc;

        internal static RegrasPlotter Editar(Window owner, RegrasPlotter regras, IEnumerable<string> presetsDwg,
            FrameworkElement editorPerfis, Func<bool> confirmarPerfis,
            Func<FormatoPlotagem, double, bool, FrameworkElement> criarIcone,
            IReadOnlyDictionary<string, RegrasIfc> presetsIfc = null)
        {
            var editor = new JanelaRegrasPlotter(owner, regras, presetsDwg, editorPerfis, confirmarPerfis, criarIcone, presetsIfc);
            return editor._janela.ShowDialog() == true ? regras : null;
        }

        private JanelaRegrasPlotter(Window owner, RegrasPlotter regras, IEnumerable<string> presetsDwg,
            FrameworkElement editorPerfis, Func<bool> confirmarPerfis, Func<FormatoPlotagem,double,bool,FrameworkElement> criarIcone,
            IReadOnlyDictionary<string,RegrasIfc> presetsIfc)
        {
            _presetsDwg = (presetsDwg ?? Enumerable.Empty<string>()).Where(p => !string.IsNullOrWhiteSpace(p)).ToArray();
            _presetsIfc = presetsIfc ?? new Dictionary<string, RegrasIfc>();
            _regras = regras;
            _editorPerfis = editorPerfis;
            _confirmarPerfis = confirmarPerfis;
            _icone = criarIcone;
            var area = SystemParameters.WorkArea;
            _janela = new Window {
                Owner = owner, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false,
                Title = "TrichesDoc · Configurações da Plotter", FontFamily = owner.FontFamily, FontSize = owner.FontSize,
                Width = Math.Min(900,area.Width), Height = Math.Min(675,area.Height),
                MinWidth = Math.Min(585,area.Width), MinHeight = Math.Min(415,area.Height), UseLayoutRounding = true
            };
            _janela.Resources.MergedDictionaries.Add(owner.Resources);
            _janela.SetResourceReference(Control.BackgroundProperty, "Fundo");
            _janela.SetResourceReference(Control.ForegroundProperty, "Texto");
            _janela.SourceInitialized += (s, e) => TemaDasJanelas.AplicarNaBarra(_janela, TemaDasJanelas.Escuro);
            var estrutura = new DockPanel();
            _janela.Content = estrutura;

            var cabecalho = new StackPanel { Margin = new Thickness(22, 18, 22, 10) };
            var titulo = new TextBlock { Text = "Configurações da Plotter", FontSize = 24, FontWeight = FontWeights.SemiBold };
            cabecalho.Children.Add(titulo);
            var abas = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0,12,0,0) };
            _abaRegras = Botao("Regras de exportação", () => MostrarSecao(false));
            _abaPerfis = Botao("Padrões de nome", () => MostrarSecao(true));
            abas.Children.Add(_abaRegras);
            abas.Children.Add(_abaPerfis);
            cabecalho.Children.Add(abas);
            DockPanel.SetDock(cabecalho,Dock.Top);
            estrutura.Children.Add(cabecalho);

            var rodape = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(16,10,16,12) };
            var cancelar = Botao("Cancelar", () => _janela.DialogResult = false);
            cancelar.IsCancel = true;
            rodape.Children.Add(cancelar);
            var salvar = Botao("Salvar", Salvar);
            salvar.SetResourceReference(FrameworkElement.StyleProperty, "Primario");
            rodape.Children.Add(salvar);
            DockPanel.SetDock(rodape,Dock.Bottom);
            estrutura.Children.Add(rodape);

            _area.Margin = new Thickness(22,3,22,0);
            estrutura.Children.Add(_area);
            _area.Children.Add(_areaRegras);
            _area.Children.Add(_editorPerfis);
            _areaRegras.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _areaRegras.ColumnDefinitions.Add(new ColumnDefinition());
            _menu.MinWidth = 112;
            _menu.Margin = new Thickness(0,0,12,0);
            _areaRegras.Children.Add(_menu);
            var fundo = new Border { Padding = new Thickness(16,8,8,8), CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1), Child = _paineis };
            fundo.SetResourceReference(Border.BackgroundProperty, "Cartao");
            fundo.SetResourceReference(Border.BorderBrushProperty, "Borda");
            Grid.SetColumn(fundo,1);
            _areaRegras.Children.Add(fundo);
            foreach (FormatoPlotagem formato in new[]{FormatoPlotagem.Pdf,FormatoPlotagem.Dwg,FormatoPlotagem.Ifc,
                FormatoPlotagem.Imagem,FormatoPlotagem.Excel})
            {
                var botao = Botao(Nome(formato), () => MostrarFormato(formato));
                botao.SetResourceReference(FrameworkElement.StyleProperty, "CategoriaFormato");
                botao.HorizontalContentAlignment = HorizontalAlignment.Left;
                botao.Margin = new Thickness(0,0,0,4);
                _menu.Children.Add(botao);
                _categorias.Add(formato,botao);
                ConstruirPagina(formato);
            }
            MostrarFormato(FormatoPlotagem.Pdf);
            MostrarSecao(false);
        }

        private static string Nome(FormatoPlotagem formato)
        {
            return formato == FormatoPlotagem.Excel || formato == FormatoPlotagem.Imagem ? formato.ToString() :
                formato.ToString().ToUpperInvariant();
        }

        private static Button Botao(string texto, Action aoClicar)
        {
            var botao = new Button { Content = texto, Margin = new Thickness(0,0,6,0), Padding = new Thickness(12,6,12,6) };
            AutomationProperties.SetName(botao, texto);
            botao.Click += (s,e) => aoClicar();
            return botao;
        }

        private static void Realcar(Button botao, bool ativo)
        {
            botao.SetResourceReference(Control.BackgroundProperty, ativo ? "AzulSuave" : "Cartao");
            botao.SetResourceReference(Control.BorderBrushProperty, ativo ? "Azul" : "BordaControle");
        }

        private void MostrarSecao(bool perfis)
        {
            _areaRegras.Visibility = perfis ? Visibility.Collapsed : Visibility.Visible;
            _editorPerfis.Visibility = perfis ? Visibility.Visible : Visibility.Collapsed;
            Realcar(_abaRegras,!perfis);
            Realcar(_abaPerfis,perfis);
        }

        private void MostrarFormato(FormatoPlotagem formato)
        {
            foreach (var par in _categorias)
            {
                bool ativo = formato == par.Key;
                var conteudo = new StackPanel { Orientation = Orientation.Horizontal };
                conteudo.Children.Add(_icone(par.Key,26,ativo));
                conteudo.Children.Add(new TextBlock { Text = Nome(par.Key), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6,0,0,0) });
                par.Value.Content = conteudo;
                var cor = "Cor" + par.Key;
                par.Value.SetResourceReference(Control.BackgroundProperty, ativo ? cor : "Cartao");
                par.Value.SetResourceReference(Control.BorderBrushProperty, ativo ? cor : "BordaControle");
                AutomationProperties.SetItemStatus(par.Value, ativo ? "Selecionado" : "");
                _paginas[par.Key].Visibility = ativo ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void ConstruirPagina(FormatoPlotagem formato)
        {
            var form = new FormularioRegras();
            _formularios[formato] = form;
            switch (formato)
            {
                case FormatoPlotagem.Pdf: PainelPdf(form); break;
                case FormatoPlotagem.Dwg: PainelDwg(form); break;
                case FormatoPlotagem.Imagem: PainelImagem(form); break;
                case FormatoPlotagem.Excel: PainelExcel(form); break;
                case FormatoPlotagem.Ifc: PainelIfc(form); break;
            }
            var pagina = new ScrollViewer { Content = form.Painel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0,0,8,0),
                Visibility = Visibility.Collapsed };
            if (_paginas.TryGetValue(formato, out var anterior)) _paineis.Children.Remove(anterior);
            _paginas[formato] = pagina;
            _paineis.Children.Add(pagina);
        }

        private void Salvar()
        {
            try
            {
                foreach (var par in _formularios)
                {
                    try
                    {
                        par.Value.ValidarCampos();
                        switch (par.Key)
                        {
                            case FormatoPlotagem.Pdf: _regras.Pdf.Validar(); break;
                            case FormatoPlotagem.Ifc: _regras.Ifc.Validar(false); break;
                            case FormatoPlotagem.Excel: _regras.Excel.Validar(); break;
                            case FormatoPlotagem.Imagem: _regras.Imagem.Validar(); break;
                        }
                    }
                    catch (ArgumentException) { MostrarSecao(false); MostrarFormato(par.Key); throw; }
                }
                if (_confirmarPerfis != null && !_confirmarPerfis()) { MostrarSecao(true); return; }
                string backup = _regras.Salvar();
                if (backup != null)
                    MessageBox.Show(_janela, "Configurações salvas. A cópia do arquivo original está em\n\n" + backup,
                        "Configurações da Plotter", MessageBoxButton.OK, MessageBoxImage.Information);
                _janela.DialogResult = true;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is InvalidOperationException ||
                ex is UnauthorizedAccessException || ex is JsonException)
            {
                MessageBox.Show(_janela,ex.Message,"Configurações da Plotter",MessageBoxButton.OK,MessageBoxImage.Information);
            }
        }
    }
}
