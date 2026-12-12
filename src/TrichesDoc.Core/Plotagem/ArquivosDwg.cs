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
                string caminho = Path.GetFullPath(Path.Combine(pasta, origem));
                string local = Path.GetFullPath(Path.Combine(pasta, Path.GetFileName(origem)));
                if (File.Exists(local))
                {
                    // O recibo precisa identificar a cópia do pacote, inclusive quando a origem já não existe.
                    if (File.Exists(caminho) && !string.Equals(local, caminho, StringComparison.OrdinalIgnoreCase)
                        && !MesmoConteudo(local, caminho))
                        throw new InvalidDataException($"Conflito de imagens em {Path.GetFileName(desenho)}. " +
                            $"A cópia de {Path.GetFileName(local)} junto do DWG difere da origem {origem}.");
                    return local;
                }
                if (File.Exists(caminho)) return caminho;
            }
            string ativo = localizarAtivo();
            if (!string.IsNullOrWhiteSpace(ativo) && Path.IsPathRooted(ativo) && File.Exists(ativo))
                return Path.GetFullPath(ativo);
            throw new FileNotFoundException("Imagem vinculada indisponível: " + origem);
        }

        internal static bool MesmoConteudo(string origem, string destino)
        {
            const FileShare compartilhamento = FileShare.ReadWrite | FileShare.Delete;
            using (var a = new FileStream(origem, FileMode.Open, FileAccess.Read, compartilhamento))
            using (var b = new FileStream(destino, FileMode.Open, FileAccess.Read, compartilhamento))
            using (var sha = SHA256.Create())
                return a.Length == b.Length && sha.ComputeHash(a).SequenceEqual(sha.ComputeHash(b));
        }
    }
}
