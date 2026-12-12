using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace TrichesDoc.Cad
{
    // Um único produtor (Revit) e um único consumidor (Core Console) por diretório.
    // Cada lado publica por renomeação, sem observar pedidos ou recibos incompletos.
    internal static class CanalLoteDwg
    {
        internal static void Atender(string pasta, string identificacaoPai,
            Func<string, string, string, IReadOnlyCollection<string>> converter, Func<bool> reiniciar)
        {
            using (var pai = AbrirPai(identificacaoPai))
            {
                for (int i = 1; ; i++)
                {
                    string prefixo = Path.Combine(pasta, i.ToString(CultureInfo.InvariantCulture));
                    string pedido = prefixo + ".pedido";
                    if (!Aguardar(pasta, pedido, pai)) return;
                    var linhas = Executar(() =>
                    {
                        string[] dados = File.ReadAllLines(pedido, Encoding.UTF8);
                        if (dados.Length != 3 || dados.Any(d => !Path.IsPathRooted(d)))
                            throw new InvalidDataException("Pedido de incorporação DWG inválido.");
                        string raiz = Path.GetFullPath(dados[0]).TrimEnd(Path.DirectorySeparatorChar)
                            + Path.DirectorySeparatorChar;
                        string entrada = Path.GetFullPath(dados[1]);
                        string saida = Path.GetFullPath(dados[2]);
                        if (!entrada.StartsWith(raiz, StringComparison.OrdinalIgnoreCase) ||
                            !string.Equals(Path.GetDirectoryName(entrada), Path.GetDirectoryName(saida), StringComparison.OrdinalIgnoreCase) ||
                            !string.Equals(Path.GetExtension(entrada), ".dwg", StringComparison.OrdinalIgnoreCase) ||
                            !string.Equals(Path.GetExtension(saida), ".dwg", StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("O DWG e seu candidato devem estar juntos na pasta da exportação.");
                        return converter(entrada, saida, raiz);
                    });
                    // O produtor só pode enviar outro pedido depois de ler o recibo.
                    bool encerrar = reiniciar() || linhas.First() == "SESSAO_PERDIDA";
                    if (encerrar) File.WriteAllText(Path.Combine(pasta, "reiniciar"), "");
                    Publicar(prefixo + ".recibo", linhas);
                    if (encerrar) return;
                }
            }
        }

        private static Process AbrirPai(string identificacao)
        {
            if (string.IsNullOrWhiteSpace(identificacao)) return null;
            string[] dados = identificacao.Split(':');
            if (dados.Length != 2 ||
                !int.TryParse(dados[0], NumberStyles.None, CultureInfo.InvariantCulture, out int pid) ||
                !long.TryParse(dados[1], NumberStyles.None, CultureInfo.InvariantCulture, out long criacao))
                throw new InvalidDataException("Identificação inválida do processo de exportação.");
            var pai = Process.GetProcessById(pid);
            try
            {
                var handle = pai.Handle;
                if (pai.StartTime.ToFileTimeUtc() != criacao)
                    throw new InvalidOperationException("O processo de exportação já encerrou.");
                return pai;
            }
            catch
            {
                pai.Dispose();
                throw;
            }
        }

        private static bool Aguardar(string pasta, string pedido, Process pai)
        {
            string fim = Path.Combine(pasta, "fim");
            var espera = Stopwatch.StartNew();
            while (espera.Elapsed < TimeSpan.FromMinutes(10) && Directory.Exists(pasta) && !File.Exists(fim))
            {
                if (File.Exists(pedido)) return pai == null || !pai.HasExited;
                if (pai == null) Thread.Sleep(75);
                else if (pai.WaitForExit(75)) return false;
            }
            return false;
        }

        internal static IEnumerable<string> Executar(Func<IReadOnlyCollection<string>> converter)
        {
            try
            {
                var linhas = new List<string> { "OK" };
                linhas.AddRange(converter());
                return linhas;
            }
            // O recibo identifica a perda de comunicação sem depender do idioma do Windows.
            catch (COMException ex) when (ex.HResult == unchecked((int)0x800706BA) || // RPC_S_SERVER_UNAVAILABLE
                                          ex.HResult == unchecked((int)0x800706BE) || // RPC_S_CALL_FAILED
                                          ex.HResult == unchecked((int)0x800706BF) || // RPC_S_CALL_FAILED_DNE
                                          ex.HResult == unchecked((int)0x80010108))   // RPC_E_DISCONNECTED
            {
                return new[] { "SESSAO_PERDIDA", ex.Message, ex.ToString() };
            }
            catch (Exception ex) { return new[] { "ERRO", ex.Message, ex.ToString() }; }
        }

        internal static void Publicar(string recibo, IEnumerable<string> linhas)
        {
            string arquivo = recibo + ".tmp";
            using (var stream = new FileStream(arquivo, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                foreach (string linha in linhas) writer.WriteLine(linha);
            File.Move(arquivo, recibo);
        }
    }
}
