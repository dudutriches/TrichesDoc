using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace TrichesDoc.Janelas
{
    /// <summary>Ajuda de leitura. O foco continua no botão, inclusive quando o conteúdo abre em outro HWND.</summary>
    internal sealed class AjudaContextual
    {
        private readonly Button _botao;
        private readonly string _titulo;
        private readonly string _texto;
        private Popup _popup;
        private Window _janela;

        internal static Button Botao(string titulo, string texto) =>
            Vincular(new Button(), titulo, texto);

        internal static Button Vincular(Button botao, string titulo, string texto)
        {
            var ajuda = new AjudaContextual(botao, titulo, texto);
            botao.Click += ajuda.Alternar;
            return botao;
        }

        private AjudaContextual(Button botao, string titulo, string texto)
        {
            _botao = botao;
            _titulo = titulo;
            _texto = texto;
            botao.Height = botao.Width = 26;
            botao.MinHeight = botao.MinWidth = 0;
            botao.Padding = new Thickness(0);
            botao.FontWeight = FontWeights.Normal;
            botao.VerticalAlignment = VerticalAlignment.Center;
            botao.HorizontalAlignment = HorizontalAlignment.Left;
            botao.Background = Brushes.Transparent;
            botao.BorderBrush = Brushes.Transparent;
            botao.BorderThickness = new Thickness(1);
            RestaurarCor();
            AutomationProperties.SetName(botao, "Ajuda sobre " + titulo);
            AutomationProperties.SetHelpText(botao, texto);

            var icone = new Path
            {
                Width = 16, Height = 16, StrokeThickness = 1.55, StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                Data = Geometry.Parse("M8,1.25 A6.75,6.75 0 1 1 8,14.75 A6.75,6.75 0 1 1 8,1.25 Z M8,7.25 V11 M8,4.9 V5.05")
            };
            icone.SetBinding(Shape.StrokeProperty, new System.Windows.Data.Binding("Foreground") { Source = botao });
            botao.Content = icone;
        }

        private Brush Cor(string chave, Brush padrao) =>
            (chave == null ? null : _botao.TryFindResource(chave) as Brush) ?? padrao;

        private void RestaurarCor() => _botao.SetResourceReference(Control.ForegroundProperty, "TextoSecundario");

        private FrameworkElement Conteudo()
        {
            var texto = Cor("Texto", SystemColors.WindowTextBrush);
            var painel = new StackPanel();
            painel.Children.Add(new TextBlock
            {
                Text = _titulo, FontFamily = _janela.FontFamily, FontSize = 15.5, FontWeight = FontWeights.Bold,
                Foreground = texto, TextWrapping = TextWrapping.Wrap
            });
            painel.Children.Add(new Border
            {
                Height = 1, Margin = new Thickness(0, 7, 0, 2),
                Background = Cor("Borda", SystemColors.InactiveBorderBrush)
            });
            foreach (string paragrafo in _texto.Split('\n'))
            {
                painel.Children.Add(new TextBlock
                {
                    Text = paragrafo, FontFamily = _janela.FontFamily, FontSize = 13.5, FontWeight = FontWeights.Normal,
                    LineHeight = 19, Margin = new Thickness(0, 6, 0, 0), Foreground = texto, TextWrapping = TextWrapping.Wrap
                });
            }
            var cartao = new Border
            {
                Width = 318, Padding = new Thickness(15, 12, 15, 14), Margin = new Thickness(9, 6, 9, 10),
                Background = Cor("Cartao", SystemColors.WindowBrush),
                BorderBrush = Cor("BordaControle", SystemColors.ActiveBorderBrush),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
                Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 3, Direction = 270, Opacity = .22 },
                Child = painel, UseLayoutRounding = true
            };
            // O Popup do WPF herda FontWeight do PlacementTarget; blindamos o cartão em Normal.
            TextElement.SetFontWeight(cartao, FontWeights.Normal);
            return cartao;
        }

        private CustomPopupPlacement[] Posicionar(Size tamanho, Size alvo, Point deslocamento)
        {
            // O Popup usa pixels do monitor. Meça a área cliente sem a moldura da janela.
            var area = _janela.Content as FrameworkElement ?? _janela;
            var pos = _botao.TranslatePoint(new Point(), area);
            double escala = _botao.ActualWidth > 0 ? alvo.Width / _botao.ActualWidth : 1;
            double x = Math.Max(-pos.X * escala, Math.Min((alvo.Width - tamanho.Width) / 2,
                (area.ActualWidth - pos.X) * escala - tamanho.Width));
            var abaixo = new CustomPopupPlacement(new Point(x, alvo.Height), PopupPrimaryAxis.Horizontal);
            var acima = new CustomPopupPlacement(new Point(x, -tamanho.Height), PopupPrimaryAxis.Horizontal);
            double espacoAbaixo = (area.ActualHeight - pos.Y) * escala - alvo.Height;
            // Preserve o valor do campo que fica logo abaixo do rótulo.
            if (pos.Y * escala >= tamanho.Height) return new[] { acima, abaixo };
            if (espacoAbaixo >= tamanho.Height) return new[] { abaixo, acima };
            double y = Math.Max(-pos.Y * escala, espacoAbaixo + alvo.Height - tamanho.Height);
            if (pos.X * escala >= tamanho.Width)
                return new[] { new CustomPopupPlacement(new Point(-tamanho.Width, y), PopupPrimaryAxis.Vertical), abaixo, acima };
            if ((area.ActualWidth - pos.X) * escala >= alvo.Width + tamanho.Width)
                return new[] { new CustomPopupPlacement(new Point(alvo.Width, y), PopupPrimaryAxis.Vertical), abaixo, acima };
            return espacoAbaixo >= pos.Y * escala ? new[] { abaixo, acima } : new[] { acima, abaixo };
        }

        private void Alternar(object sender, RoutedEventArgs e)
        {
            if (_popup != null) { Fechar(); return; }
            _janela = Window.GetWindow(_botao);
            if (_janela == null || !_botao.IsVisible) return;
            _botao.Focus();
            _popup = new Popup
            {
                PlacementTarget = _botao, Placement = PlacementMode.Custom, CustomPopupPlacementCallback = Posicionar,
                AllowsTransparency = true, StaysOpen = true, Focusable = false, Child = Conteudo()
            };
            _popup.Closed += AoFechar;
            _janela.PreviewKeyDown += AoTeclar;
            _janela.PreviewMouseDown += AoPressionar;
            _janela.Deactivated += AoFechar;
            _janela.LocationChanged += AoFechar;
            _janela.SizeChanged += AoFechar;
            _janela.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(AoRolar), true);
            _botao.LostKeyboardFocus += AoFechar;
            _botao.IsVisibleChanged += AoMudarVisibilidade;
            _botao.Unloaded += AoFechar;
            _janela.Closed += AoFechar;
            _botao.Foreground = Cor("Azul", SystemColors.HighlightBrush);
            _botao.Background = Cor("AzulSuave", Cor("Realce", SystemColors.ControlBrush));
            _popup.IsOpen = true;
        }

        private void AoTeclar(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true; // O primeiro Esc fecha a ajuda, sem acionar o botão IsCancel da janela.
            Fechar();
        }

        private void AoPressionar(object sender, MouseButtonEventArgs e)
        {
            if (!_botao.IsMouseOver) Fechar();
        }

        private void AoRolar(object sender, ScrollChangedEventArgs e)
        {
            if (e.VerticalChange != 0 || e.HorizontalChange != 0) Fechar();
        }

        private void AoMudarVisibilidade(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (!_botao.IsVisible) Fechar();
        }

        private void AoFechar(object sender, EventArgs e) => Fechar();

        private void Fechar()
        {
            if (_popup == null) return;
            _janela.PreviewKeyDown -= AoTeclar;
            _janela.PreviewMouseDown -= AoPressionar;
            _janela.Deactivated -= AoFechar;
            _janela.LocationChanged -= AoFechar;
            _janela.SizeChanged -= AoFechar;
            _janela.Closed -= AoFechar;
            _janela.RemoveHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(AoRolar));
            _botao.LostKeyboardFocus -= AoFechar;
            _botao.IsVisibleChanged -= AoMudarVisibilidade;
            _botao.Unloaded -= AoFechar;
            _botao.Background = Brushes.Transparent;
            RestaurarCor();
            _popup.Closed -= AoFechar;
            _popup.IsOpen = false;
            _popup = null;
            _janela = null;
        }
    }
}
