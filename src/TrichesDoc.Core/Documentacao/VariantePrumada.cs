using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace TrichesDoc.Core.Documentacao
{
    public static class VariantePrumada
    {
        private const string Subida = "subida";
        private const string Descida = "descida";
        private const string Ambas = "ambas";
        internal const string Neutra = "neutra";

        private static readonly (string Sufixo, string Sentido)[] Sufixos =
        {
            ("SUBIDAEDESCIDA", Ambas), ("DESCIDA", Descida), ("DESCE", Descida),
            ("SUBIDA", Subida), ("SOBE", Subida),
        };
        private static readonly Regex UnidadesGas = new Regex(@"\((MM|POL|POLEGADAS)\)");

        public static string Sentido(string nome, bool? subida, bool? descida)
        {
            var peloNome = Partes(nome).Sentido;
            switch (peloNome)
            {
                case Ambas: return subida != false && descida != false ? peloNome : null;
                case Subida: return subida != false && descida != true ? peloNome : null;
                case Descida: return subida != true && descida != false ? peloNome : null;
                default:
                    if (subida == true && descida == true) return null;
                    return subida == true ? Subida : descida == true ? Descida : peloNome;
            }
        }

        public static int Escolher(IReadOnlyList<(string Nome, bool? Subida, bool? Descida)> familia, int escolhido,
            string continuidade, bool? gasEmMilimetros = null)
        {
            var desejado = continuidade == ContinuidadesPrumada.Acima ? Subida
                : continuidade == ContinuidadesPrumada.Abaixo ? Descida
                : continuidade == ContinuidadesPrumada.Ambas ? Ambas : null;
            if (desejado == null || escolhido < 0 || escolhido >= familia.Count) return escolhido;

            var radical = Partes(familia[escolhido].Nome).Radical;
            var candidatos = Enumerable.Range(0, familia.Count)
                .Select(indice => (Indice: indice, Radical: Partes(familia[indice].Nome).Radical));
            if (gasEmMilimetros.HasValue)
            {
                var origem = SepararUnidade(radical);
                if (!origem.Milimetros.HasValue) return -1;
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

            // A escolha manual pode apontar para o sentido oposto ao desta passagem.
            var neutras = porSentido[Neutra].Take(2).ToArray();
            if (neutras.Length == 1) return neutras[0].Indice;
            return porSentido[desejado].Any(item => item.Indice == escolhido) ? escolhido : -1;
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
            return (normalizado, Neutra);
        }
    }
}
