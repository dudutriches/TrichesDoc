using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Win32;
using TrichesDoc.Core.Infra;

namespace TrichesDoc.Plotagem
{
    internal static class IncorporarImagensDwg
    {
        private static readonly HashSet<string> ExtensoesRaster = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".png", ".jpg", ".jpeg", ".bmp", ".dib", ".tif", ".tiff", ".gif", ".tga", ".pcx", ".jp2"
        };

        internal static void Processar(string pasta)
        {
            var imagens = new HashSet<string>(Directory.EnumerateFiles(pasta, "*", SearchOption.AllDirectories)
                .Where(f => ExtensoesRaster.Contains(Path.GetExtension(f))).Select(Path.GetFullPath),
                StringComparer.OrdinalIgnoreCase);
            if (imagens.Count == 0) return;

            string console = LocalizarAutoCad();
            string pacote = Path.Combine(Path.GetDirectoryName(typeof(IncorporarImagensDwg).Assembly.Location), "cad");
            string script = Path.Combine(pacote, "incorporar.scr");
            if (!File.Exists(script) || !File.Exists(Path.Combine(pacote, "TrichesDoc.Cad.dll")))
                throw new FileNotFoundException("Componente CAD ausente. Reinstale o pacote completo do TrichesDoc.");

            string trabalho = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "TrichesDoc-" + Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                var incorporadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var candidatos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var desenhos = Directory.GetFiles(pasta, "*.dwg", SearchOption.AllDirectories);
                foreach (string dwg in desenhos)
                {
                    // O novo desenho fica ao lado do original para preservar os caminhos relativos das XRefs.
                    string novo = Path.Combine(Path.GetDirectoryName(dwg), Guid.NewGuid().ToString("N") + ".dwg");
                    string recibo = Path.Combine(trabalho, Guid.NewGuid().ToString("N") + ".txt");
                    Executar(console, pacote, script, trabalho, pasta, dwg, novo, recibo);
                    string[] linhas = File.Exists(recibo) ? File.ReadAllLines(recibo) : Array.Empty<string>();
                    if (linhas.FirstOrDefault() != "OK")
                        throw new IOException("Falha ao incorporar imagens em " + Path.GetFileName(dwg) + ". " +
                            (linhas.Length > 1 ? linhas[1] : "O AutoCAD não confirmou a conversão."),
                            linhas.Length > 2 ? new InvalidOperationException(string.Join(Environment.NewLine, linhas.Skip(2))) : null);
                    if (!File.Exists(novo) || new FileInfo(novo).Length == 0)
                        throw new IOException("O AutoCAD não produziu o desenho verificado.");
                    candidatos.Add(dwg, novo);
                    foreach (string imagem in linhas.Skip(1))
                        if (!string.IsNullOrWhiteSpace(imagem)) incorporadas.Add(Path.GetFullPath(imagem));
                }
                // Uma imagem pode ser compartilhada por vários DWGs ou estar fora da exportação.
                // Remover apenas cópias criadas pelo Revit e apenas após verificar todos os desenhos.
                var pendentes = imagens.Where(imagem => !incorporadas.Contains(imagem)).ToArray();
                if (pendentes.Length > 0)
                    throw new IOException("O AutoCAD não confirmou a incorporação de: " +
                        string.Join(", ", pendentes.Select(Path.GetFileName)));
                // Todos os desenhos leem as XRefs originais. Os candidatos só assumem os
                // nomes definitivos depois que o último desenho do lote passou na verificação.
                foreach (var par in candidatos)
                    File.Replace(par.Value, par.Key, null);
                foreach (string imagem in imagens)
                    File.Delete(imagem);
            }
            finally
            {
                LimparPerfil(trabalho);
            }
        }

        private static void LimparPerfil(string trabalho)
        {
            // O AutoCAD pode liberar o cache de imagens logo depois que seu processo retorna.
            // Uma trava no cache não invalida um DWG que já passou na verificação.
            for (int tentativa = 0; tentativa < 5; tentativa++)
            {
                try
                {
                    if (Directory.Exists(trabalho)) Directory.Delete(trabalho, true);
                    return;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    if (tentativa == 4) Log.Erro("O AutoCAD manteve o diretório temporário " + trabalho, ex);
                    else Thread.Sleep(400);
                }
            }
        }

        private static string LocalizarAutoCad()
        {
            string padrao = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Autodesk", "AutoCAD 2023", "accoreconsole.exe");
            if (File.Exists(padrao)) return padrao;
            using (var versao = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Autodesk\AutoCAD\R24.2"))
            {
                foreach (string nome in versao?.GetSubKeyNames() ?? Array.Empty<string>())
                {
                    using (var produto = versao.OpenSubKey(nome))
                    {
                        string local = produto?.GetValue("AcadLocation") as string;
                        if (string.IsNullOrEmpty(local)) continue;
                        string executavel = Path.Combine(local, "accoreconsole.exe");
                        if (File.Exists(executavel)) return executavel;
                    }
                }
            }
            throw new FileNotFoundException("Para incorporar as imagens deste DWG, instale o AutoCAD 2023 na máquina de exportação.");
        }

        private static void Executar(string console, string pacote, string script, string trabalho,
            string pastaExportada, string entrada, string saida, string recibo)
        {
            var inicio = new ProcessStartInfo
            {
                FileName = console,
                Arguments = $"/i \"{entrada}\" /s \"{script}\" /isolate TrichesDoc \"{trabalho}\" /readonly",
                WorkingDirectory = trabalho,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            };
            inicio.EnvironmentVariables["TRICHESDOC_CAD_PASTA"] = pacote;
            inicio.EnvironmentVariables["TRICHESDOC_CAD_DLL"] = Path.Combine(pacote, "TrichesDoc.Cad.dll");
            inicio.EnvironmentVariables["TRICHESDOC_DWG_SAIDA"] = saida;
            inicio.EnvironmentVariables["TRICHESDOC_DWG_ENTRADA"] = entrada;
            inicio.EnvironmentVariables["TRICHESDOC_DWG_PASTA"] = pastaExportada;
            inicio.EnvironmentVariables["TRICHESDOC_DWG_RECIBO"] = recibo;
            using (var processo = new Process { StartInfo = inicio })
            {
                var diagnostico = new DiagnosticoCad();
                diagnostico.Iniciar(processo);
                try
                {
                    if (!processo.WaitForExit((int)TimeSpan.FromMinutes(5).TotalMilliseconds))
                    {
                        processo.Kill();
                        processo.WaitForExit();
                        throw new TimeoutException("O AutoCAD excedeu o tempo de conversão de " + Path.GetFileName(entrada));
                    }
                    processo.WaitForExit(); // Aguarda a entrega das últimas linhas redirecionadas.
                    if (!File.Exists(recibo))
                        throw new IOException($"O AutoCAD encerrou sem confirmar a incorporação (código {processo.ExitCode}).");
                }
                catch (Exception ex) { diagnostico.Registrar(ex); throw; }
                finally { EncerrarSessaoSemGrupo(recibo + ".cad"); }
            }
        }

        private static void EncerrarSessaoSemGrupo(string sessao)
        {
            if (!File.Exists(sessao)) return;
            try
            {
                var dados = File.ReadAllLines(sessao);
                if (dados.Length != 2 || !int.TryParse(dados[0], NumberStyles.None, CultureInfo.InvariantCulture, out int pid) ||
                    !long.TryParse(dados[1], NumberStyles.None, CultureInfo.InvariantCulture, out long criacao))
                    return;
                using (var processo = Process.GetProcessById(pid))
                {
                    var handle = processo.Handle;
                    if (processo.StartTime.ToFileTimeUtc() != criacao ||
                        !string.Equals(processo.ProcessName, "acad", StringComparison.OrdinalIgnoreCase) ||
                        processo.WaitForExit(3000)) return;
                    processo.Kill();
                    processo.WaitForExit(5000);
                }
            }
            catch (ArgumentException) { } // O processo já encerrou.
            catch (InvalidOperationException) { }
            catch (Exception ex) { Log.Erro("A sessão gráfica do Plotter não pôde ser encerrada.", ex); }
        }
    }
}
