using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace TrichesDoc.Core.Plotagem
{
    internal static class ArquivosDwg
    {
        internal static string ResolverImagem(string desenho, string origem, Func<string> localizarAtivo)
        {
            if (!string.IsNullOrWhiteSpace(origem))
            {
                string pasta = Path.GetDirectoryName(desenho);
                if (Path.IsPathRooted(origem))
                {
                    string local = Path.GetFullPath(Path.Combine(pasta, Path.GetFileName(origem)));
                    if (File.Exists(local))
                    {
                        // O recibo precisa identificar a cópia do pacote, inclusive quando a origem já não existe.
                        if (File.Exists(origem) && !string.Equals(local, Path.GetFullPath(origem), StringComparison.OrdinalIgnoreCase)
                            && !MesmoConteudo(local, origem))
                            throw new InvalidDataException($"Conflito de imagens em {Path.GetFileName(desenho)}. " +
                                $"A cópia de {Path.GetFileName(local)} junto do DWG difere da origem {origem}.");
                        return local;
                    }
                }
                string caminho = Path.GetFullPath(Path.Combine(pasta, origem));
                if (File.Exists(caminho)) return caminho;
            }
            string ativo = localizarAtivo();
            if (!string.IsNullOrWhiteSpace(ativo) && Path.IsPathRooted(ativo) && File.Exists(ativo))
                return Path.GetFullPath(ativo);
            throw new FileNotFoundException("Imagem vinculada indisponível: " + origem);
        }

        internal static bool MesmoConteudo(string origem, string destino)
        {
            using (var a = File.OpenRead(origem))
            using (var b = File.OpenRead(destino))
            using (var sha = SHA256.Create())
                return a.Length == b.Length && sha.ComputeHash(a).SequenceEqual(sha.ComputeHash(b));
        }
    }
}
