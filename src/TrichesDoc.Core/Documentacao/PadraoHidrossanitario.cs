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
            if (classificacao == "DomesticColdWater") return "hidro_agua_fria";
            if (classificacao == "DomesticHotWater") return "hidro_agua_quente";
            if (termos.Contains("PLUVIAL")) return "hidro_pluvial";
            if (termos.Contains("VENTILACAO")) return "hidro_ventilacao";
            if (termos.Contains("DRENO") || termos.Contains("DRENOS")) return "hidro_dreno";
            if (termos.Contains("GORDURA")) return "hidro_gordura";
            if (termos.Contains("ESGOTO")) return "hidro_esgoto";
            if (descricao.Contains("AGUA FRIA") || descricao.Contains("AGUA POTAVEL") ||
                descricao.Contains("ALIMENTADOR PREDIAL")) return "hidro_agua_fria";
            if (descricao.Contains("AGUA QUENTE")) return "hidro_agua_quente";

            switch (classificacao)
            {
                case "Sanitary": return "hidro_esgoto";
                case "Vent": return "hidro_ventilacao";
                case "Storm": return "hidro_pluvial";
            }

            switch (SemAcentos(abreviacao).Trim())
            {
                case "AF":
                case "AFP": return "hidro_agua_fria";
                case "AQ": return "hidro_agua_quente";
                case "TQ": return "hidro_esgoto";
                case "TG": return "hidro_gordura";
                case "CV": return "hidro_ventilacao";
                case "AP":
                case "APA": return "hidro_pluvial";
                case "DC": return "hidro_dreno";
                default: return null;
            }
        }

        public static string PerfilDoTrecho(string rede, double inclinacao) =>
            (rede == "hidro_esgoto" || rede == "hidro_pluvial" || rede == "hidro_dreno" || rede == "hidro_gordura" ||
                rede == "hidro_ventilacao") && Math.Abs(inclinacao) > 1e-6
                ? "slope_diameter" : "diameter";

        public static bool ExibeCodigoDeColuna(string texto) => Coluna.IsMatch(texto ?? string.Empty);

        public static bool ExibeInclinacao(string texto) => Inclinacao.IsMatch(texto ?? string.Empty);

        private static string SemAcentos(string valor) => new string((valor ?? string.Empty).ToUpperInvariant()
            .Normalize(NormalizationForm.FormD).Where(caractere =>
                CharUnicodeInfo.GetUnicodeCategory(caractere) != UnicodeCategory.NonSpacingMark).ToArray());
    }
}
