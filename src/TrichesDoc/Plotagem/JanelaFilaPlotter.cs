using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Interop;
using System.Windows.Threading;
using TrichesDoc.Core.Infra;
using TrichesDoc.Janelas;
using TrichesDoc.Core.Plotagem;

namespace TrichesDoc.Plotagem
{
    internal sealed class JanelaFilaPlotter
    {
        private enum EstadoSaida { Aguardando, Exportando, Concluído, Falhou, Interrompido }
        private sealed class Entrada : INotifyPropertyChanged
        {
            private EstadoSaida _estado;
            public event PropertyChangedEventHandler PropertyChanged;
            public SaidaPlotagem Saida { get; set; }
            public EstadoSaida Estado
            {
                get => _estado;
                set
                {
                    _estado = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Estado)));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(MarcaEstado)));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ComAviso)));
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Informacao)));
                }
            }
            public string Detalhe { get; set; }
            public string Aviso { get; set; }
            public bool ComAviso => Estado == EstadoSaida.Concluído && Aviso != null;
            public string Informacao => Aviso ?? Detalhe;
            public string Formato => Saida.Formato.ToString().ToUpperInvariant();
            public string MarcaEstado
            {
                get
                {
                    switch (Estado)
                    {
                        case EstadoSaida.Concluído:
                            if (Saida.DwgRecuperado) return "Recuperado";
                            return Aviso == null ? "Concluído" : "Com aviso";
                        case EstadoSaida.Falhou: return "Falhou";
                        case EstadoSaida.Interrompido: return "Interrompido";
                        case EstadoSaida.Exportando: return "Exportando";
                        default: return "Aguardando";
                    }
                }
            }
        }

        private readonly Window _janela;
        private readonly List<Entrada> _entradas;
        private readonly Func<SaidaPlotagem, string> _gerar;
        private readonly PedidoPlotagem _pedido;
        private readonly DataGrid _grade;
        private readonly TextBlock _resumo;
        private readonly TextBox _motivo;
        private readonly Button _verLog;
        private readonly Button _interromper, _retomar, _tentar, _novo, _abrirArquivo;
        private bool _pausada, _processando, _fechada;
        private Queue<Entrada> _aExecutar;
        internal bool NovoLote { get; private set; }
        internal event Action FilaParada;

        internal JanelaFilaPlotter(IntPtr dono, ResourceDictionary estilo, PedidoPlotagem pedido, Func<SaidaPlotagem,string> gerar)
        {
            _pedido = pedido;
            _gerar = gerar;
            _entradas = pedido.Planejar().Select(saida => new Entrada { Saida = saida }).ToList();
            _aExecutar = new Queue<Entrada>(_entradas);
            var area = SystemParameters.WorkArea;
            _janela = new Window
            {
                Title = "TrichesDoc · Exportação", FontFamily = FonteDasJanelas.Familia, FontSize = 14,
                Width = Math.Min(900, area.Width), Height = Math.Min(540, area.Height),
                MinWidth = Math.Min(570, area.Width), MinHeight = Math.Min(350, area.Height),
                WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, UseLayoutRounding = true
            };
            if (dono != IntPtr.Zero) new WindowInteropHelper(_janela).Owner = dono;
            _janela.Resources.MergedDictionaries.Add(estilo);
            _janela.SetResourceReference(Control.BackgroundProperty, "Fundo");
            _janela.SetResourceReference(Control.ForegroundProperty, "Texto");
            _janela.SourceInitialized += (s,e) => TemaDasJanelas.AplicarNaBarra(_janela, TemaDasJanelas.Escuro);
            var baseJanela = new DockPanel { Margin = new Thickness(16, 12, 16, 10) };
            _janela.Content = baseJanela;
            var cabecalho = new DockPanel();
            DockPanel.SetDock(cabecalho, Dock.Top);
            baseJanela.Children.Add(cabecalho);
            cabecalho.Children.Add(new TextBlock { Text = "Fila de exportação", FontSize = 23,
                FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            _verLog = Botao(cabecalho, "Ver log", () => Abrir(Log.ArquivoDeHoje));
            DockPanel.SetDock(_verLog, Dock.Right);
            _verLog.Margin = new Thickness(10, 0, 0, 0);
            _verLog.MinHeight = 28;
            _verLog.Padding = new Thickness(9, 3, 9, 3);
            var destino = new TextBlock { Text = pedido.Pasta, ToolTip = pedido.Pasta, TextTrimming = TextTrimming.CharacterEllipsis,
                TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, FontSize = 13, Margin = new Thickness(16, 0, 0, 0) };
            destino.SetResourceReference(TextBlock.ForegroundProperty, "TextoSecundario");
            cabecalho.Children.Add(destino);
            _resumo = new TextBlock { Margin = new Thickness(0,4,0,10), TextWrapping = TextWrapping.Wrap };
            AutomationProperties.SetLiveSetting(_resumo, AutomationLiveSetting.Polite);
            DockPanel.SetDock(_resumo, Dock.Top);
            baseJanela.Children.Add(_resumo);
            var barra = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,7,0,0) };
            DockPanel.SetDock(barra, Dock.Bottom);
            baseJanela.Children.Add(barra);
            _interromper = Botao(barra, "Interromper", () => { _pausada = true; Atualizar(); });
            _retomar = Botao(barra, "Retomar", () => Reiniciar(false));
            _tentar = Botao(barra, "Repetir falhas", () => Reiniciar(true));
            _tentar.ToolTip = "Tentar novamente só as saídas que falharam, com os mesmos nomes e destino.";
            _retomar.SetResourceReference(FrameworkElement.StyleProperty, "Primario");
            _abrirArquivo = Botao(barra, "Abrir arquivo", AbrirSelecionado);
            Botao(barra, "Abrir pasta", () => Abrir(_pedido.Pasta)).ToolTip = pedido.Pasta;
            _novo = Botao(barra, "Nova exportação", () => { NovoLote = true; _janela.Close(); });
            Botao(barra, "Fechar", () => _janela.Close());
            _motivo = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 62, FontSize = 13,
                Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };
            AutomationProperties.SetName(_motivo, "Detalhes da ocorrência selecionada");
            DockPanel.SetDock(_motivo, Dock.Bottom);
            baseJanela.Children.Add(_motivo);
            _grade = new DataGrid { AutoGenerateColumns = false, IsReadOnly = true, CanUserAddRows = false,
                ItemsSource = _entradas, CanUserSortColumns = false };
            AutomationProperties.SetName(_grade, "Arquivos e estados de exportação");
            ConfigurarGrade();
            _grade.SelectionChanged += (s,e) => AtualizarSelecao();
            _grade.MouseDoubleClick += (s,e) => AbrirSelecionado();
            baseJanela.Children.Add(_grade);
            _janela.Closing += (s,e) =>
            {
                if (_processando) { _pausada = true; e.Cancel = true; return; }
                _fechada = true;
            };
            _janela.ContentRendered += (s,e) => Agendar();
            Atualizar();
        }

        private void ConfigurarGrade()
        {
            var estado = new Style(typeof(TextBlock), (Style)_janela.FindResource("TextoCelula"));
            estado.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.SemiBold));
            var espera = new DataTrigger { Binding = new Binding(nameof(Entrada.Estado)), Value = EstadoSaida.Aguardando };
            espera.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.Normal));
            espera.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("TextoSecundario")));
            estado.Triggers.Add(espera);
            var interrompida = new DataTrigger { Binding = new Binding(nameof(Entrada.Estado)), Value = EstadoSaida.Interrompido };
            interrompida.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("Aviso")));
            estado.Triggers.Add(interrompida);
            var aviso = new DataTrigger { Binding = new Binding(nameof(Entrada.ComAviso)), Value = true };
            aviso.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("Aviso")));
            estado.Triggers.Add(aviso);
            foreach (var par in new[] { new[] {"Formato","Formato"}, new[] {"Saída","Saida.Nome"}, new[] {"Estado","MarcaEstado"}, new[] {"Detalhe","Informacao"} })
                _grade.Columns.Add(new DataGridTextColumn { Header = par[0], Binding = new Binding(par[1]),
                    ElementStyle = par[1] == "MarcaEstado" ? estado : (Style)_janela.FindResource("TextoCelula"),
                    Width = par[1] == "Saida.Nome" || par[1] == "Informacao" ? new DataGridLength(1,DataGridLengthUnitType.Star) : DataGridLength.Auto });
            var linhas = new Style(typeof(DataGridRow), _janela.TryFindResource(typeof(DataGridRow)) as Style);
            linhas.Setters.Add(new Setter(FrameworkElement.ToolTipProperty, new Binding(nameof(Entrada.Informacao))));
            CorDaLinha(linhas, EstadoSaida.Concluído, "FundoConcluido", "FundoConcluidoSelecionado");
            CorDaLinha(linhas, EstadoSaida.Falhou, "FundoFalha", "FundoFalhaSelecionada");
            CorDaLinha(linhas, EstadoSaida.Exportando, "FundoExportando", "FundoExportandoSelecionado");
            _grade.RowStyle = linhas;
        }

        private static void CorDaLinha(Style estilo, EstadoSaida estado, string fundo, string selecao)
        {
            var normal = new DataTrigger { Binding = new Binding(nameof(Entrada.Estado)), Value = estado };
            normal.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension(fundo)));
            estilo.Triggers.Add(normal);
            var selecionada = new MultiDataTrigger();
            selecionada.Conditions.Add(new Condition(new Binding(nameof(Entrada.Estado)), estado));
            selecionada.Conditions.Add(new Condition(new Binding(nameof(DataGridRow.IsSelected))
                { RelativeSource = RelativeSource.Self }, true));
            selecionada.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension(selecao)));
            estilo.Triggers.Add(selecionada);
        }

        private static Button Botao(Panel area, string texto, Action executar)
        {
            var botao = new Button { Content = texto, Margin = new Thickness(3), Padding = new Thickness(10,5,10,5) };
            botao.Click += (s,e) => executar();
            area.Children.Add(botao);
            return botao;
        }

        private void AbrirSelecionado()
        {
            if (_grade.SelectedItem is Entrada item && item.Estado == EstadoSaida.Concluído)
                Abrir(Path.Combine(_pedido.Pasta, item.Detalhe));
        }

        private void Abrir(string caminho)
        {
            try { Process.Start(new ProcessStartInfo(caminho) { UseShellExecute = true }); }
            catch (Exception ex) { MessageBox.Show(_janela, ex.Message, "Abrir saída", MessageBoxButton.OK, MessageBoxImage.Information); }
        }

        internal void Mostrar() => _janela.ShowDialog();

        private void AtualizarSelecao()
        {
            var item = _grade.SelectedItem as Entrada;
            _abrirArquivo.IsEnabled = item?.Estado == EstadoSaida.Concluído;
            var mensagem = item?.Estado == EstadoSaida.Falhou ? item.Detalhe : item?.Aviso;
            _motivo.Visibility = string.IsNullOrEmpty(mensagem) ? Visibility.Collapsed : Visibility.Visible;
            if (_motivo.Text != (mensagem ?? ""))
            {
                _motivo.Text = mensagem ?? "";
                _motivo.ScrollToHome();
            }
        }

        private void Atualizar()
        {
            int concluidos = 0, avisos = 0, falhas = 0, pendentes = 0;
            foreach (var item in _entradas)
            {
                switch (item.Estado)
                {
                    case EstadoSaida.Concluído:
                        concluidos++;
                        if (item.Aviso != null) avisos++;
                        break;
                    case EstadoSaida.Falhou: falhas++; break;
                    case EstadoSaida.Aguardando:
                    case EstadoSaida.Interrompido: pendentes++; break;
                }
            }
            bool parado = !_processando && (_pausada || pendentes == 0);
            _interromper.Visibility = !parado ? Visibility.Visible : Visibility.Collapsed;
            _retomar.Visibility = parado && pendentes > 0 ? Visibility.Visible : Visibility.Collapsed;
            _tentar.Visibility = parado && falhas > 0 ? Visibility.Visible : Visibility.Collapsed;
            _verLog.Visibility = falhas + avisos > 0 ? Visibility.Visible : Visibility.Collapsed;
            _novo.Visibility = parado ? Visibility.Visible : Visibility.Collapsed;
            var partes = new List<string>();
            if (_pausada && pendentes > 0) partes.Add("Pausada");
            partes.Add($"{concluidos} de {_entradas.Count} " + (_entradas.Count == 1 ? "arquivo gerado" : "arquivos gerados"));
            if (_processando) partes.Add("1 em andamento");
            if (avisos > 0) partes.Add($"{avisos} com aviso");
            if (falhas > 0) partes.Add(falhas == 1 ? "1 falha" : $"{falhas} falhas");
            if (pendentes > 0) partes.Add(pendentes == 1 ? "1 pendente" : $"{pendentes} pendentes");
            _resumo.Text = string.Join(" · ", partes);
            AtualizarSelecao();
            if (parado) FilaParada?.Invoke();
        }

        private void Reiniciar(bool repetirFalhas)
        {
            _aExecutar = new Queue<Entrada>(_entradas.Where(e => repetirFalhas ? e.Estado == EstadoSaida.Falhou :
                e.Estado == EstadoSaida.Interrompido || e.Estado == EstadoSaida.Aguardando));
            foreach (var entrada in _aExecutar)
            {
                entrada.Detalhe = null;
                entrada.Aviso = null;
                entrada.Estado = EstadoSaida.Aguardando;
            }
            _pausada = false;
            Atualizar();
            Agendar();
        }

        // Cada chamada ao Revit fica na thread do comando. Entre arquivos o WPF processa os controles da fila.
        private void Agendar() => _janela.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Proxima));

        private void Proxima()
        {
            if (_fechada || _pausada || _processando) return;
            if (_aExecutar.Count == 0)
            {
                _pausada = _entradas.Any(e => e.Estado == EstadoSaida.Aguardando || e.Estado == EstadoSaida.Interrompido);
                Atualizar();
                return;
            }
            var entrada = _aExecutar.Dequeue();
            _processando = true;
            entrada.Estado = EstadoSaida.Exportando;
            Atualizar();
            _janela.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                try
                {
                    if (_pausada) entrada.Estado = EstadoSaida.Interrompido;
                    else
                    {
                        entrada.Detalhe = _gerar(entrada.Saida);
                        entrada.Estado = EstadoSaida.Concluído;
                    }
                }
                catch (IfcPublicadoComAvisoException ex)
                {
                    entrada.Detalhe = ex.Arquivo;
                    entrada.Aviso = ex.Message;
                    entrada.Estado = EstadoSaida.Concluído;
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException) { entrada.Estado = EstadoSaida.Interrompido; _pausada = true; }
                catch (Exception ex) { entrada.Detalhe = ex.Message; entrada.Estado = EstadoSaida.Falhou; }
                finally { _processando = false; Atualizar(); }
                if (!_pausada && !_fechada) Agendar();
            }));
        }

        internal ExportarFolhas.Resultado Resultado()
        {
            var resultado = new ExportarFolhas.Resultado();
            foreach (var e in _entradas)
            {
                if (e.Estado == EstadoSaida.Concluído)
                {
                    resultado.Incluir(e.Saida.Formato, e.Detalhe);
                    if (e.Aviso != null) resultado.Detalhes.Add(e.Aviso);
                }
                else if (e.Estado == EstadoSaida.Falhou) resultado.Falhou(e.Saida.Nome + " (" + e.Formato + "): " + e.Detalhe);
                else resultado.Cancelado = true;
            }
            return resultado;
        }
    }
}
