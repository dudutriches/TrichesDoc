using TrichesDoc.Core.Documentacao;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public class CodigosDetalhamentoTests
    {
        [Theory]
        [InlineData("both", true, true)]
        [InlineData("riser", true, false)]
        [InlineData("pipe", true, false)]
        [InlineData("above", false, true)]
        [InlineData("below", false, true)]
        [InlineData("unknown", false, false)]
        [InlineData(null, false, false)]
        public void ModoDaJanelaEContinuidadeSaoCamposDistintos(string codigo, bool modo, bool direcional)
        {
            Assert.Equal(modo, PapeisAlvo.ModoValido(codigo));
            Assert.Equal(direcional, ContinuidadesPrumada.Direcional(codigo));
        }

        [Theory]
        [InlineData("gas_mm", true)]
        [InlineData("gas_pol", true)]
        [InlineData("gas", false)]
        [InlineData("generic_mm", false)]
        [InlineData("conduit_mm", false)]
        public void SomenteVariantesDeGasDefinemUnidadeDoGrupo(string codigo, bool variante) =>
            Assert.Equal(variante, PadroesDetalhamento.VarianteGas(codigo));
    }
}
