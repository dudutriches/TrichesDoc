using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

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

        // O Revit pode produzir XRefs, imagens e PCP junto com o DWG.
        // Publicar o diretório inteiro preserva os caminhos relativos dessas referências.
        internal static string Exportar(string pasta, string nome, string extensao, Func<string, bool> gravar)
        {
            string arquivo = Path.Combine(pasta, nome + extensao);
            string conjunto = Path.Combine(pasta, nome);
            bool dwg = extensao == ".dwg";
            if (File.Exists(arquivo) || Directory.Exists(arquivo) ||
                (dwg && (Directory.Exists(conjunto) || File.Exists(conjunto))))
                throw new IOException("O destino já existe. Escolha outro nome ou pasta.");

            string temporaria = Path.Combine(pasta, ".trichesdoc-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temporaria);
            try
            {
                if (!gravar(temporaria))
                    throw new IOException("O Revit informou que a exportação falhou.");
                string principal = Path.Combine(temporaria, nome + extensao);
                if (!File.Exists(principal) || new FileInfo(principal).Length == 0)
                    throw new IOException("O Revit não gerou o arquivo esperado: " + Path.GetFileName(principal));

                if (dwg && Directory.EnumerateFileSystemEntries(temporaria).Skip(1).Any())
                {
                    Directory.Move(temporaria, conjunto);
                    return Path.Combine(nome, Path.GetFileName(principal));
                }
                File.Move(principal, arquivo);
                return Path.GetFileName(arquivo);
            }
            finally
            {
                if (Directory.Exists(temporaria))
                    Directory.Delete(temporaria, true);
            }
        }
    }
}
