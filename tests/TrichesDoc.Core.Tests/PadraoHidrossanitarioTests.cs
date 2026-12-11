using TrichesDoc.Core.Documentacao;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public class PadraoHidrossanitarioTests
    {
        [Theory]
        [InlineData("Sanitary", null, "UnMEP Slope - Esgoto", "hidro_esgoto")]
        [InlineData("Sanitary", null, "UnMEP Slope - Gordura", "hidro_gordura")]
        [InlineData("Sanitary", null, "UnMEP Pluv - Pluvial", "hidro_pluvial")]
        [InlineData("Vent", null, "UnMEP Slope - Ventilação", "hidro_ventilacao")]
        [InlineData("OtherPipe", "DC", "Rede do projeto", "hidro_dreno")]
        [InlineData("DomesticColdWater", null, "UnMEP Aqua - Ventilação", "hidro_agua_fria")]
        [InlineData("DomesticHotWater", "AF", "Água fria e quente - Distribuição", "hidro_agua_quente")]
        [InlineData("OtherPipe", null, "UnMEP Aqua - Alimentador Predial", "hidro_agua_fria")]
        [InlineData("FireProtectWet", "AF", "Água fria", null)]
        [InlineData("OtherPipe", "AF", "Gás GLP", null)]
        [InlineData("OtherPipe", null, "Recalque", null)]
        [InlineData(null, null, null, null)]
        public void Rede_DistingueClassificacaoNomeEAbreviacao(string classe, string abreviacao, string nome, string rede)
        {
            Assert.Equal(rede, PadraoHidrossanitario.Rede(classe, abreviacao, nome));
        }

        [Theory]
        [InlineData("hidro_esgoto", 0.01, "slope_diameter")]
        [InlineData("hidro_pluvial", -0.005, "slope_diameter")]
        [InlineData("hidro_gordura", 0.02, "slope_diameter")]
        [InlineData("hidro_ventilacao", 0.01, "slope_diameter")]
        [InlineData("hidro_dreno", 0, "diameter")]
        [InlineData("hidro_agua_fria", 0.01, "diameter")]
        public void PerfilDoTrecho_SeparaRedeGravitariaComInclinacao(string rede, double inclinacao, string perfil)
        {
            Assert.Equal(perfil, PadraoHidrossanitario.PerfilDoTrecho(rede, inclinacao));
        }

        [Theory]
        [InlineData("TQ-01", true, false)]
        [InlineData("CV16\nø50", true, false)]
        [InlineData("2,00% ø50", false, true)]
        [InlineData("i=0.50 % DN100", false, true)]
        [InlineData("UnMEP Slope - Esgoto 11", false, false)]
        [InlineData("DN100", false, false)]
        public void TextoDaEtiqueta_DistingueCodigoDaColunaEInclinacao(string texto, bool codigo, bool inclinacao)
        {
            Assert.Equal(codigo, PadraoHidrossanitario.ExibeCodigoDeColuna(texto));
            Assert.Equal(inclinacao, PadraoHidrossanitario.ExibeInclinacao(texto));
        }
    }
}
