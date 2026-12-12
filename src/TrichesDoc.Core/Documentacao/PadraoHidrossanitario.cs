using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace TrichesDoc.Core.Documentacao
{
    public static class PadraoHidrossanitario
    {
        private static readonly Regex Coluna = new Regex(@"\b(?:AF|AFP|AQ|AP|APA|CV|TQ|TG|DC|V)\s*[-–]?\s*\d+\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Inclinacao = new Regex(@"\b\d+(?:[.,]\d+)?\s*%", RegexOptions.CultureInvariant);

        public static string Rede(string classificacao, string abreviacao, string nome)
        {
            if (classificacao?.StartsWith("FireProtect", StringComparison.Ordinal) == true) return null;

            var termos = Regex.Split(SemAcentos(nome), @"[^A-Z0-9]+");
            var descricao = string.Join(" ", termos.Where(termo => termo.Length > 0));
            if (termos.Any(termo => termo == "GAS" || termo == "GLP" || termo == "SHP" || termo == "INCENDIO")) return null;
            if (classificacao == "DomesticColdWater") return RedesHidrossanitarias.AguaFria;
            if (classificacao == "DomesticHotWater") return RedesHidrossanitarias.AguaQuente;
            if (termos.Contains("PLUVIAL")) return RedesHidrossanitarias.Pluvial;
            if (termos.Contains("VENTILACAO")) return RedesHidrossanitarias.Ventilacao;
            if (termos.Contains("DRENO") || termos.Contains("DRENOS")) return RedesHidrossanitarias.Dreno;
            if (termos.Contains("GORDURA")) return RedesHidrossanitarias.Gordura;
            if (termos.Contains("ESGOTO")) return RedesHidrossanitarias.Esgoto;
            if (descricao.Contains("AGUA FRIA") || descricao.Contains("AGUA POTAVEL") ||
                descricao.Contains("ALIMENTADOR PREDIAL")) return RedesHidrossanitarias.AguaFria;
            if (descricao.Contains("AGUA QUENTE")) return RedesHidrossanitarias.AguaQuente;

            switch (classificacao)
            {
                case "Sanitary": return RedesHidrossanitarias.Esgoto;
                case "Vent": return RedesHidrossanitarias.Ventilacao;
                case "Storm": return RedesHidrossanitarias.Pluvial;
            }

            switch (SemAcentos(abreviacao).Trim())
            {
                case "AF":
                case "AFP": return RedesHidrossanitarias.AguaFria;
                case "AQ": return RedesHidrossanitarias.AguaQuente;
                case "TQ": return RedesHidrossanitarias.Esgoto;
                case "TG": return RedesHidrossanitarias.Gordura;
                case "CV": return RedesHidrossanitarias.Ventilacao;
                case "AP":
                case "APA": return RedesHidrossanitarias.Pluvial;
                case "DC": return RedesHidrossanitarias.Dreno;
                default: return null;
            }
        }

        public static string PerfilDoTrecho(string rede, double inclinacao) =>
            (rede == RedesHidrossanitarias.Esgoto || rede == RedesHidrossanitarias.Pluvial ||
                rede == RedesHidrossanitarias.Dreno || rede == RedesHidrossanitarias.Gordura ||
                rede == RedesHidrossanitarias.Ventilacao) && Math.Abs(inclinacao) > 1e-6
                ? PerfisEtiqueta.InclinacaoDiametro : PerfisEtiqueta.Diametro;

        public static bool ExibeCodigoDeColuna(string texto) => Coluna.IsMatch(texto ?? string.Empty);

        public static bool ExibeInclinacao(string texto) => Inclinacao.IsMatch(texto ?? string.Empty);

        private static string SemAcentos(string valor) => new string((valor ?? string.Empty).ToUpperInvariant()
            .Normalize(NormalizationForm.FormD).Where(caractere =>
                CharUnicodeInfo.GetUnicodeCategory(caractere) != UnicodeCategory.NonSpacingMark).ToArray());
    }
}
