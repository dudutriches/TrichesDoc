using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TrichesDoc.Core.Infra;

namespace TrichesDoc.Plotagem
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

        // O Revit pode produzir XRefs e PCP junto com o DWG.
        // Publicar o diretório inteiro preserva os caminhos relativos dessas referências.
        internal static string Exportar(string pasta, string nome, string extensao, Func<string, bool> gravar, string pastaConjunto = null)
        {
            if (extensao == ".dwg") pastaConjunto = nome;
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

        private static void VerificarDisponivel(string destino)
        {
            if (File.Exists(destino) || Directory.Exists(destino))
                throw new IOException("O destino já existe. Escolha outro nome ou pasta.");
        }
    }
}
