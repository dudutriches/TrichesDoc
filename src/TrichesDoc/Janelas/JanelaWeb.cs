using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Web.WebView2.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TrichesDoc.Core.Infra;
using TrichesDoc.Core.Config;
using TrichesDoc.Core.Servicos;

namespace TrichesDoc.Janelas
{
    /// <summary>
    /// Janela WPF com WebView2 que mostra uma página de ui\ (servida em https://trichesdoc.local/) e troca
    /// mensagens JSON com o C#: "pronto" recebe a carga inicial; os demais comandos vão ao RoteadorMensagens
    /// e a resposta volta à página. DeveFechar é consultado depois de cada resposta.
    /// </summary>
    internal sealed class JanelaWeb : Window
    {
        public const string Host = "trichesdoc.local";
        private const string Origem = "https://" + Host + "/";

        private static bool _loaderPreparado;
        private static readonly LimpezaCacheWeb LimpezaCache = new LimpezaCacheWeb();

        private readonly Microsoft.Web.WebView2.Wpf.WebView2 _web;
        private readonly FilaMensagensWeb _mensagens;
        private readonly string _paginaRelativa;
        private readonly string _pastaVersao;
        private readonly string _pastaPerfil;

        private JanelaWeb(string titulo, string paginaRelativa, double largura, double altura,
            RoteadorMensagens roteador, JObject cargaInicial, string pastaPerfil = null,
            double? larguraMinima = null, double? alturaMinima = null)
        {
            cargaInicial ??= new JObject();
            _mensagens = new FilaMensagensWeb(roteador, cargaInicial, Enviar, () =>
            {
                if (DeveFechar?.Invoke() == true) Close();
            });
            _paginaRelativa = (paginaRelativa ?? "").Replace('\\', '/').TrimStart('/');
            _pastaVersao = Caminhos.PastaVersao;
            _pastaPerfil = pastaPerfil ?? Caminhos.PastaWebView2;
            bool escuro = (bool?)cargaInicial.SelectToken("dados.preferencias.IsDarkTheme") ?? true;

            // Cabe na área de trabalho (notebook 1366x768 a 125 %: ~580 DIP de altura); o tamanho pedido vale quando couber.
            largura = Math.Min(largura, SystemParameters.WorkArea.Width);
            altura = Math.Min(altura, SystemParameters.WorkArea.Height);

            Title = titulo;
            Width = largura;
            Height = altura;
            MinWidth = larguraMinima.HasValue ? Math.Min(largura, Math.Max(1, larguraMinima.Value)) : largura;
            MinHeight = alturaMinima.HasValue ? Math.Min(altura, Math.Max(1, alturaMinima.Value)) : altura;
            // Centro da tela: com dono nativo (WindowInteropHelper), CenterOwner aplica a escala do monitor duas vezes
            // ao retângulo do Revit e, a 200 %, abria a janela no canto superior esquerdo. O dono continua valendo.
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Pincel(escuro);

            _web = new Microsoft.Web.WebView2.Wpf.WebView2
            {
                DefaultBackgroundColor = escuro ? System.Drawing.Color.FromArgb(0x14, 0x14, 0x14) : System.Drawing.Color.White
            };
            Content = _web;

            SourceInitialized += (s, e) => AplicarTemaBarra(escuro);
            Loaded += AoCarregar;
            Closed += AoFechar;
        }

        /// <summary>Consultado depois de cada resposta à página; true fecha a janela.</summary>
        public Func<bool> DeveFechar { get; set; }

        // A janela chamadora pode oferecer uma alternativa nativa sem mostrar o aviso do WebView2.
        internal Action AoFalharAoAbrir { private get; set; }

        internal static bool Disponivel()
        {
            try
            {
                PrepararLoader(Caminhos.PastaVersao);
                Directory.CreateDirectory(Caminhos.PastaWebView2);
                return !string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString());
            }
            catch (Exception ex)
            {
                Log.Erro("WebView2 indisponível. Abrindo a janela nativa.", ex);
                return false;
            }
        }

        internal static void Modal(IntPtr dono, string titulo, string pagina, double largura, double altura,
            RoteadorMensagens roteador, JObject dados, Func<bool> deveFechar, Action aoFalharAoAbrir)
        {
            dados["preferencias"] = new JObject { ["IsDarkTheme"] = TemaDasJanelas.Escuro };
            dados["versao"] = "TrichesDoc " + typeof(JanelaWeb).Assembly.GetName().Version.ToString(3);
            var janela = new JanelaWeb(titulo, pagina, largura, altura, roteador,
                new JObject { ["tipo"] = "carregar", ["dados"] = dados })
            {
                DeveFechar = deveFechar,
                AoFalharAoAbrir = aoFalharAoAbrir,
                ShowInTaskbar = false
            };
            roteador.Registrar("tema", mensagem =>
            {
                if (mensagem["escuro"]?.Type != JTokenType.Boolean)
                    return ResultadoOperacao.Falha("Escolha um tema válido.");
                bool escuro = (bool)mensagem["escuro"];
                TemaDasJanelas.Escuro = escuro;
                janela.AplicarTemaBarra(escuro);
                return ResultadoOperacao.Sucesso();
            });
            if (dono != IntPtr.Zero) new WindowInteropHelper(janela).Owner = dono;
            janela.ShowDialog();
        }

        /// <summary>Barra de título escura (#141414, texto #E6E6E6, borda #2A2A2A) ou a do sistema.</summary>
        public void AplicarTemaBarra(bool escuro)
        {
            Background = Pincel(escuro);
            TemaDasJanelas.AplicarNaBarra(this, escuro);
        }

        private async void AoCarregar(object sender, RoutedEventArgs e)
        {
            Loaded -= AoCarregar;
            try
            {
                await IniciarAsync();
            }
            catch (Exception ex)
            {
                AgendarFalhaDeAbertura(ex);
            }
        }

        private async Task IniciarAsync()
        {
            PrepararLoader(_pastaVersao);

            CoreWebView2Environment ambiente = await CoreWebView2Environment.CreateAsync(userDataFolder: _pastaPerfil);
            if (_mensagens.Fechada) return;
            await _web.EnsureCoreWebView2Async(ambiente);
            if (_mensagens.Fechada) return;

            CoreWebView2 core = _web.CoreWebView2;
#if !DEBUG
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            // F5/Ctrl+R recarregariam a página com a carga inicial antiga; impressão, busca e zoom também ficam desligados.
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
#endif
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.SetVirtualHostNameToFolderMapping(Host, Path.Combine(_pastaVersao, "ui"), CoreWebView2HostResourceAccessKind.Allow);
            core.NavigationStarting += (s, e) =>
            {
                // Só as páginas do TrichesDoc: um link externo não substitui o conteúdo da janela.
                if (!e.Uri.StartsWith(Origem, StringComparison.OrdinalIgnoreCase)) e.Cancel = true;
            };
            // Popups bloqueados: target=_blank e window.open não abrem janela fora do bloqueio de navegação.
            core.NewWindowRequested += (s, e) => e.Handled = true;
            core.WebMessageReceived += AoReceberMensagem;
            if (AoFalharAoAbrir != null)
            {
                bool carregada = false;
                core.NavigationCompleted += (s, e) =>
                {
                    if (e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled || carregada) return;
                    if (e.IsSuccess && e.HttpStatusCode < 400)
                    {
                        carregada = true;
                        return;
                    }
                    AgendarFalhaDeAbertura(new InvalidOperationException("Falha ao carregar " + _paginaRelativa +
                        " no WebView2. HTTP " + e.HttpStatusCode + " (" + e.WebErrorStatus + ")."));
                };
            }
            try
            {
                // As versões usam a mesma origem. Limpar uma vez por perfil ao iniciar a sessão.
                await LimpezaCache.ExecutarAsync(Path.GetFullPath(_pastaPerfil),
                    () => core.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.DiskCache));
            }
            catch (Exception ex)
            {
                Log.Erro("Não foi possível limpar o cache do WebView2.", ex);
            }
            if (_mensagens.Fechada) return;
            core.Navigate(Origem + _paginaRelativa);
        }

        private async void AoReceberMensagem(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (_mensagens.Fechada) return;
            try
            {
                string origem = e.Source ?? "";
                if (!origem.StartsWith(Origem, StringComparison.OrdinalIgnoreCase)) return;
                string json = e.WebMessageAsJson;
                // Execute fora do evento do WebView2 para que o comando possa abrir janelas do Revit.
                await Dispatcher.InvokeAsync<Task>(() => _mensagens.ReceberAsync(json)).Task.Unwrap();
            }
            catch (Exception ex)
            {
                Log.Erro("Falha ao receber a mensagem da página.", ex);
            }
        }

        public void Enviar(JObject mensagem)
        {
            _web.CoreWebView2?.PostWebMessageAsJson(mensagem.ToString(Formatting.None));
        }

        private void AoFechar(object sender, EventArgs e)
        {
            _mensagens.Fechar();
            // Closed roda no WndProc do WPF, na linha do Revit: nenhuma exceção pode escapar daqui.
            try
            {
                _web.Dispose();
            }
            catch (Exception ex)
            {
                Log.Erro("Falha ao liberar o WebView2.", ex);
            }
        }

        private void AgendarFalhaDeAbertura(Exception ex)
        {
            if (_mensagens.Fechada) return;
            Log.Erro("Falha ao iniciar o WebView2.", ex);
            // Fecha fora da notificação de abertura ou navegação do WebView.
            _ = Dispatcher.BeginInvoke(new Action(() => FecharComFalha()));
        }

        private void FecharComFalha()
        {
            if (_mensagens.Fechada) return; // o usuário fechou durante a inicialização: nada a mostrar
            try
            {
                Close();
            }
            catch (InvalidOperationException erro)
            {
                Log.Erro("Falha ao fechar a janela depois do erro do WebView2.", erro);
            }
            AoFalharAoAbrir?.Invoke();
        }

        /// <summary>Informa ao SDK onde está o WebView2Loader.dll nativo da versão ativa (uma vez por sessão).</summary>
        private static void PrepararLoader(string pastaVersao)
        {
            if (_loaderPreparado || string.IsNullOrEmpty(pastaVersao)) return;
            _loaderPreparado = true;
            string pastaNativa = Path.Combine(pastaVersao, "runtimes", "win-x64", "native");
            if (!File.Exists(Path.Combine(pastaNativa, "WebView2Loader.dll"))) return;
            try
            {
                CoreWebView2Environment.SetLoaderDllFolderPath(pastaNativa);
            }
            catch (Exception ex)
            {
                // Uma versão anterior já carregou o WebView2Loader.dll nesta sessão do Revit; ele continua valendo.
                Log.Info("WebView2Loader.dll já carregado: " + ex.Message);
            }
        }

        private static SolidColorBrush Pincel(bool escuro) =>
            new SolidColorBrush(escuro ? Color.FromRgb(0x14, 0x14, 0x14) : Colors.White);

    }
}
