using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace TrichesDoc.Core.Infra
{
    /// <summary>
    /// Log diário em &lt;pasta&gt;\aaaa-mm-dd.log, em UTF-8 sem BOM.
    /// Nunca lança exceção. Antes de Configurar (ou depois de Configurar(null)) as mensagens são descartadas.
    /// </summary>
    public static class Log
    {
        private static readonly object Trava = new object();
        private static readonly UTF8Encoding Utf8SemBom = new UTF8Encoding(false);
        private const string FormatoData = "yyyy-MM-dd";
        private static DateTime _ultimaLimpeza;
        private static volatile string _pasta;

        public static void Configurar(string pastaLogs)
        {
            lock (Trava)
            {
                _pasta = string.IsNullOrWhiteSpace(pastaLogs) ? null : pastaLogs;
                if (_pasta == null)
                    return;
                try
                {
                    Directory.CreateDirectory(_pasta);
                    DateTime hoje = DateTime.Today;
                    // Somente o diretório diário do TrichesDoc tem política de retenção.
                    if (_ultimaLimpeza != hoje && string.Equals(_pasta, Caminhos.PastaLogs, StringComparison.OrdinalIgnoreCase))
                    {
                        LimparAntigos(_pasta, hoje, DiasRetencao(Environment.GetEnvironmentVariable("TRICHESDOC_LOG_DIAS")));
                        _ultimaLimpeza = hoje;
                    }
                }
                catch (Exception)
                {
                    // Erros de acesso ou de manutenção nunca bloqueiam o add-in.
                }
            }
        }

        // Zero desativa a retenção automática.
        internal static int DiasRetencao(string valor) =>
            int.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out int dias) ? dias : 30;

        internal static void LimparAntigos(string pasta, DateTime hoje, int dias)
        {
            if (dias <= 0) return;
            var diretorio = new DirectoryInfo(pasta);
            if ((diretorio.Attributes & FileAttributes.ReparsePoint) != 0) return;

            foreach (var arquivo in diretorio.EnumerateFiles("*.log", SearchOption.TopDirectoryOnly))
            {
                if (!DateTime.TryParseExact(arquivo.Name, FormatoData + "'.log'", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTime data) || (hoje.Date - data).Days <= dias) continue;
                try
                {
                    if ((arquivo.Attributes & (FileAttributes.ReparsePoint | FileAttributes.ReadOnly |
                        FileAttributes.System | FileAttributes.Hidden)) == 0)
                        arquivo.Delete();
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        /// <summary>Arquivo do dia corrente; null quando o log não foi configurado ou a pasta configurada é inválida.</summary>
        public static string ArquivoDeHoje => ArquivoDe(_pasta, DateTime.Now);

        public static void Info(string mensagem) => Escrever("INFO", mensagem, null);

        public static void Erro(string mensagem, Exception ex = null) => Escrever("ERRO", mensagem, ex);

        private static string ArquivoDe(string pasta, DateTime momento)
        {
            if (pasta == null)
                return null;
            try
            {
                return Path.Combine(pasta, momento.ToString(FormatoData, CultureInfo.InvariantCulture) + ".log");
            }
            catch (Exception)
            {
                // Caminho com caractere inválido: o log fica sem arquivo, sem lançar.
                return null;
            }
        }

        private static void Escrever(string nivel, string mensagem, Exception ex)
        {
            lock (Trava)
            {
                try
                {
                    DateTime agora = DateTime.Now;
                    string pasta = _pasta;
                    string arquivo = ArquivoDe(pasta, agora);
                    if (arquivo == null)
                        return;

                    var texto = new StringBuilder();
                    texto.Append(agora.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture));
                    texto.Append(" [").Append(nivel).Append("] ");
                    texto.Append(mensagem ?? string.Empty);
                    texto.AppendLine();
                    if (ex != null)
                        texto.Append(ex).AppendLine();

                    string linha = texto.ToString();
                    try { File.AppendAllText(arquivo, linha, Utf8SemBom); }
                    catch (DirectoryNotFoundException)
                    {
                        Directory.CreateDirectory(pasta);
                        File.AppendAllText(arquivo, linha, Utf8SemBom);
                    }
                }
                catch (Exception)
                {
                    // O log nunca derruba o add-in.
                }
            }
        }
    }
}
