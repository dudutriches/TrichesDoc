using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace TrichesDoc.Core.Documentacao
{
    public static class VariantePrumada
    {
        private static readonly (string Sufixo, string Sentido)[] Sufixos =
        {
            ("SUBIDAEDESCIDA", "ambas"), ("DESCIDA", "descida"), ("DESCE", "descida"),
            ("SUBIDA", "subida"), ("SOBE", "subida"),
        };
        private static readonly Regex UnidadesGas = new Regex(@"\((MM|POL|POLEGADAS)\)");

        public static string Sentido(string nome, bool? subida, bool? descida)
        {
            var peloNome = Partes(nome).Sentido;
            switch (peloNome)
            {
                case "ambas": return subida != false && descida != false ? peloNome : null;
                case "subida": return subida != false && descida != true ? peloNome : null;
                case "descida": return subida != true && descida != false ? peloNome : null;
                default:
                    if (subida == true && descida == true) return null;
                    return subida == true ? "subida" : descida == true ? "descida" : peloNome;
            }
        }

        public static int Escolher(IReadOnlyList<(string Nome, bool? Subida, bool? Descida)> familia, int escolhido,
            string continuidade, bool? gasEmMilimetros = null)
        {
            var desejado = continuidade == "above" ? "subida" : continuidade == "below" ? "descida"
                : continuidade == "both" ? "ambas" : null;
            if (desejado == null || escolhido < 0 || escolhido >= familia.Count) return escolhido;

            var radical = Partes(familia[escolhido].Nome).Radical;
            var candidatos = Enumerable.Range(0, familia.Count)
                .Select(indice => (Indice: indice, Radical: Partes(familia[indice].Nome).Radical));
            if (gasEmMilimetros.HasValue)
            {
                var origem = SepararUnidade(radical);
                if (!origem.Milimetros.HasValue) return escolhido;
                candidatos = candidatos.Where(item =>
                {
                    var destino = SepararUnidade(item.Radical);
                    return destino.Milimetros == gasEmMilimetros && destino.Radical == origem.Radical;
                });
            }
            else
            {
                candidatos = candidatos.Where(item => item.Radical == radical);
            }

            var porSentido = candidatos.ToLookup(item =>
            {
                var tipo = familia[item.Indice];
                return Sentido(tipo.Nome, tipo.Subida, tipo.Descida);
            });
            var preferidas = porSentido[desejado].Take(2).ToArray();
            if (preferidas.Length == 1) return preferidas[0].Indice;
            if (desejado != "ambas") return escolhido;

            var neutras = porSentido["neutra"].Take(2).ToArray();
            return neutras.Length == 1 ? neutras[0].Indice : escolhido;
        }

        private static (string Radical, bool? Milimetros) SepararUnidade(string radical)
        {
            var unidades = UnidadesGas.Matches(radical);
            if (unidades.Count != 1) return (radical, null);
            return (UnidadesGas.Replace(radical, "(UNIDADE)"), unidades[0].Groups[1].Value == "MM");
        }

        private static (string Radical, string Sentido) Partes(string nome)
        {
            var normalizado = new string((nome ?? string.Empty).Normalize(NormalizationForm.FormKD)
                .Where(caractere => caractere <= '\u007f' && !char.IsWhiteSpace(caractere)).ToArray()).ToUpperInvariant();
            foreach (var (sufixo, sentido) in Sufixos)
            {
                if (!normalizado.EndsWith(sufixo, System.StringComparison.Ordinal)) continue;
                var radical = normalizado.Substring(0, normalizado.Length - sufixo.Length);
                return (radical.EndsWith("-", System.StringComparison.Ordinal) ? radical.Substring(0, radical.Length - 1) : radical, sentido);
            }
            return (normalizado, "neutra");
        }
    }
}
