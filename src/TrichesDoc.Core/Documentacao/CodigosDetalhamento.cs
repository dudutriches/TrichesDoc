namespace TrichesDoc.Core.Documentacao
{
    // Estes valores fazem parte dos identificadores de grupo e do contrato com a interface.
    // Categoria, papel e perfil são campos distintos, mesmo quando seus códigos coincidem.
    internal static class CategoriasAlvo
    {
        internal const string Tubulacao = "pipe";
        internal const string Eletroduto = "conduit";
    }

    internal static class PapeisAlvo
    {
        internal const string Trecho = "pipe";
        internal const string Prumada = "riser";
        internal const string Ambos = "both";

        internal static bool ModoValido(string modo) => modo == Ambos || modo == Trecho || modo == Prumada;
    }

    internal static class PerfisEtiqueta
    {
        internal const string Diametro = "diameter";
        internal const string InclinacaoDiametro = "slope_diameter";
        internal const string DescricaoDiametro = "description_diameter";
        internal const string Prumada = "riser";
    }

    internal static class ContinuidadesPrumada
    {
        internal const string Acima = "above";
        internal const string Abaixo = "below";
        internal const string Ambas = "both";
        internal const string Desconhecida = "unknown";

        internal static bool Direcional(string valor) => valor == Acima || valor == Abaixo || valor == Ambas;
    }

    internal static class RedesHidrossanitarias
    {
        internal const string Prefixo = "hidro_";
        internal const string AguaFria = Prefixo + "agua_fria";
        internal const string AguaQuente = Prefixo + "agua_quente";
        internal const string Esgoto = Prefixo + "esgoto";
        internal const string Ventilacao = Prefixo + "ventilacao";
        internal const string Pluvial = Prefixo + "pluvial";
        internal const string Dreno = Prefixo + "dreno";
        internal const string Gordura = Prefixo + "gordura";
    }

    internal static class PadroesDetalhamento
    {
        internal const string Gas = "gas";
        internal const string PrefixoGas = Gas + "_";
        internal const string GasMm = PrefixoGas + "mm";
        internal const string GasPol = PrefixoGas + "pol";
        internal const string PrefixoEletroduto = "conduit_";
        internal const string EletrodutoMm = PrefixoEletroduto + "mm";
        internal const string EletrodutoPol = PrefixoEletroduto + "pol";
        internal const string Shp = "shp";
        internal const string GenericoMm = "generic_mm";

        internal static bool VarianteGas(string padrao) => padrao == GasMm || padrao == GasPol;
    }
}
