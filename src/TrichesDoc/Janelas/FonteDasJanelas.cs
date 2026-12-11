using System;
using System.IO;
using System.Windows.Media;
using TrichesDoc.Core.Infra;

namespace TrichesDoc.Janelas
{
    internal static class FonteDasJanelas
    {
        // Nome que o WPF dá a esses TTF estáticos: o "14pt" vem do tamanho óptico gravado na tabela STAT.
        private const string Nome = "Bricolage Grotesque 96pt ExtraBold 14pt";

        internal static readonly FontFamily Familia = Carregar();

        private static FontFamily Carregar()
        {
            try
            {
                var versao = Caminhos.PastaVersao ?? Path.GetDirectoryName(typeof(FonteDasJanelas).Assembly.Location);
                var pasta = Path.Combine(versao ?? "", "ui", "comum", "fontes");
                if (Directory.Exists(pasta))
                    return new FontFamily(new Uri(pasta + Path.DirectorySeparatorChar), "./#" + Nome + ", Segoe UI");
            }
            catch (Exception ex)
            {
                Log.Erro("Fonte das janelas indisponível; usando a Segoe UI.", ex);
            }
            // Sem a pasta das fontes, as janelas continuam legíveis com a fonte do sistema.
            return new FontFamily("Segoe UI");
        }
    }
}
