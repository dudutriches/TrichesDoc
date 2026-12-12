using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TrichesDoc.Core.Infra;

namespace TrichesDoc.Core.Plotagem
{
    internal static class ArquivosPlotagem
    {
        private static readonly Regex Dispositivo = new Regex(
            @"^(CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³]) *(\.|$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static string NomeSeguro(string valor)
        {
            var proibidos = Path.GetInvalidFileNameChars();
            var nome = new string((valor ?? "").Select(c => Array.IndexOf(proibidos, c) >= 0 ? '_' : c).ToArray())
                .Trim().TrimEnd('.', ' ');
            if (nome.Length == 0) return "Sem nome";
            return Dispositivo.IsMatch(nome) ? "_" + nome : nome;
        }

        internal static string Exportar(string pasta, string nome, string extensao, Func<string, bool> gravar, string pastaConjunto = null)
        {
            VerificarDisponivel(Path.Combine(pasta, nome + extensao));
            if (pastaConjunto != null) VerificarDisponivel(Path.Combine(pasta, pastaConjunto));
            return Publicar(pasta, nome, temporaria =>
            {
                if (!gravar(temporaria)) throw new IOException("O Revit informou que a exportação falhou.");
                return extensao;
            }, pastaConjunto);
        }

        // Em imagens, só o Revit sabe qual formato foi aplicado à vista ou à composição da folha.
        internal static string Publicar(string pasta, string nome, Func<string, string> gerar, string pastaConjunto = null)
        {
            string temporaria = Path.Combine(pasta, ".trichesdoc-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporaria);
            try
            {
                string extensao = gerar(temporaria);
                string principal = Path.Combine(temporaria, nome + extensao);
                if (!File.Exists(principal) || new FileInfo(principal).Length == 0)
                    throw new IOException("O Revit não gerou o arquivo esperado: " + Path.GetFileName(principal));

                string arquivo = Path.Combine(pasta, nome + extensao);
                VerificarDisponivel(arquivo);
                if (string.Equals(extensao, ".dwg", StringComparison.OrdinalIgnoreCase))
                {
                    PublicarDwg(temporaria, pasta, principal, arquivo);
                    return Path.GetFileName(arquivo);
                }
                if (pastaConjunto != null && Directory.EnumerateFileSystemEntries(temporaria).Skip(1).Any())
                {
                    string conjunto = Path.Combine(pasta, pastaConjunto);
                    Directory.Move(temporaria, conjunto);
                    return Path.Combine(pastaConjunto, Path.GetFileName(principal));
                }
                File.Move(principal, arquivo);
                return Path.GetFileName(arquivo);
            }
            finally
            {
                try
                {
                    if (Directory.Exists(temporaria)) Directory.Delete(temporaria, true);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Log.Erro("Plotter não conseguiu limpar a pasta temporária " + temporaria, ex);
                }
            }
        }

        // Manter os caminhos relativos de XRefs e imagens sem criar uma pasta por folha; ignorar o .pcp legado do Revit.
        // Validar o conjunto primeiro. O DWG principal só aparece quando todas as dependências existem.
        private static void PublicarDwg(string temporaria, string pasta, string principal, string arquivo)
        {
            var novos = new List<(string Origem, string Destino, bool Pasta)>();
            foreach (string origem in Directory.EnumerateFileSystemEntries(temporaria))
            {
                if (string.Equals(origem, principal, StringComparison.OrdinalIgnoreCase)) continue;
                if (!Directory.Exists(origem) && string.Equals(Path.GetExtension(origem), ".pcp", StringComparison.OrdinalIgnoreCase)) continue;
                string destino = Path.Combine(pasta, Path.GetFileName(origem));
                // Várias pranchas podem usar a mesma imagem externa. Nunca renomear uma referência.
                if (File.Exists(destino) && File.Exists(origem) && ArquivosDwg.MesmoConteudo(origem, destino)) continue;
                if (File.Exists(destino) || Directory.Exists(destino))
                    throw new IOException($"Já existe um arquivo auxiliar diferente no destino: {Path.GetFileName(origem)}. Escolha outra pasta.");
                novos.Add((origem, destino, Directory.Exists(origem)));
            }

            int publicados = 0;
            try
            {
                foreach (var item in novos)
                {
                    if (item.Pasta) Directory.Move(item.Origem, item.Destino);
                    else File.Move(item.Origem, item.Destino);
                    publicados++;
                }
                File.Move(principal, arquivo);
            }
            catch
            {
                // Outra gravação pode ter ocupado o destino após a verificação inicial.
                while (publicados > 0)
                {
                    var item = novos[--publicados];
                    try
                    {
                        if (item.Pasta) Directory.Move(item.Destino, item.Origem);
                        else File.Move(item.Destino, item.Origem);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        Log.Erro("Plotter não conseguiu reverter a publicação de " + item.Destino, ex);
                    }
                }
                throw;
            }
        }

        internal static string PastaInicial(string digitada, string referencia)
        {
            foreach (string candidata in new[] { digitada, referencia })
            {
                if (string.IsNullOrWhiteSpace(candidata) || candidata.IndexOf("://", StringComparison.Ordinal) >= 0) continue;
                try
                {
                    string atual = candidata.Trim();
                    if (!Path.IsPathRooted(atual)) continue;
                    atual = Path.GetFullPath(atual);
                    while (!string.IsNullOrWhiteSpace(atual))
                    {
                        if (Directory.Exists(atual)) return atual;
                        atual = Path.GetDirectoryName(atual);
                    }
                }
                catch (Exception ex) when (ex is ArgumentException || ex is PathTooLongException || ex is NotSupportedException)
                {
                }
            }
            return null;
        }

        private static void VerificarDisponivel(string destino)
        {
            if (File.Exists(destino) || Directory.Exists(destino))
                throw new IOException("O destino já existe. Escolha outro nome ou pasta.");
        }
    }
}
