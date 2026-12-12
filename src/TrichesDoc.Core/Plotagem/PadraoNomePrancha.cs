using System;
using System.Text.RegularExpressions;

namespace TrichesDoc.Core.Plotagem
{
    internal static class PadraoNomePrancha
    {
        private static readonly Regex Campos = new Regex(
            @"\{(Nome|N[uú]mero)\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly char[] Chaves = { '{', '}' };

        internal static string Validar(string padrao)
        {
            if (string.IsNullOrWhiteSpace(padrao)) return null;
            string textoLivre = Campos.Replace(padrao, string.Empty);
            return textoLivre.IndexOfAny(Chaves) >= 0
                ? "Confira as chaves do padrão. Os campos aceitos são {Número}, {Numero} e {Nome}."
                : null;
        }

        internal static string Formatar(string padrao, ItemPlotagem folha)
        {
            if (folha == null) throw new ArgumentNullException(nameof(folha));
            if (string.IsNullOrWhiteSpace(padrao)) return ArquivosPlotagem.NomeSeguro(folha.Arquivo);
            var erro = Validar(padrao);
            if (erro != null) throw new ArgumentException(erro, nameof(padrao));

            string nome = Campos.Replace(padrao, campo =>
                string.Equals(campo.Groups[1].Value, "Nome", StringComparison.OrdinalIgnoreCase)
                    ? folha.Nome ?? string.Empty
                    : folha.Numero ?? string.Empty);
            return ArquivosPlotagem.NomeSeguro(nome);
        }
    }
}
