using TrichesDoc.Core.Documentacao;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public class VariantePrumadaTests
    {
        private static readonly (string Nome, bool? Subida, bool? Descida)[] Familia =
        {
            ("ID_PRUMADA (Pol)", false, false),
            ("ID_PRUMADA (Pol) - SUBIDA", true, false),
            ("ID_PRUMADA (Pol) - DESCIDA", false, true),
            ("ID_PRUMADA (mm)", false, false),
            ("ID_PRUMADA (mm) - SUBIDA", true, false),
            ("ID_DN (mm)", null, null),
            ("ID_PRUMADA (Pol) - SUBIDA E DESCIDA", true, true),
        };

        [Theory]
        [InlineData("ID_PRUMADA (Pol) - SUBIDA", null, null, "subida")]
        [InlineData("Coluna Manual - Sobe", null, null, "subida")]
        [InlineData("ID_PRUMADA (Pol) - DESCIDA", null, null, "descida")]
        [InlineData("Circular (Polegadas) desce", null, null, "descida")]
        [InlineData("Circular (Polegadas)", null, null, "neutra")]
        [InlineData("Circular (Polegadas)", false, false, "neutra")]
        [InlineData("Circular (Polegadas)", true, false, "subida")]
        [InlineData("Circular (Polegadas)", null, true, "descida")]
        [InlineData("Circular (Polegadas)", true, true, null)]
        [InlineData("Circular - SUBIDA", true, true, null)]
        [InlineData("Circular - SUBIDA", true, false, "subida")]
        [InlineData("Circular - SUBIDA", false, null, null)]
        [InlineData("Circular - SUBIDA", false, false, null)]
        [InlineData("Circular - SUBIDA", false, true, null)]
        [InlineData("Circular - DESCIDA", true, false, null)]
        [InlineData("Circular - DESCIDA", null, false, null)]
        [InlineData("Circular - SUBIDA E DESCIDA", true, true, "ambas")]
        [InlineData("Circular - SUBIDA E DESCIDA", true, null, "ambas")]
        [InlineData("Circular Subida e Descida", null, null, "ambas")]
        [InlineData("Circular - SUBIDA E DESCIDA", false, true, null)]
        [InlineData("Circular - SUBIDA E DESCIDA", true, false, null)]
        [InlineData("Circular - SUBIDA E DESCIDA", null, false, null)]
        public void Sentido_CombinaNomeEParametros(string nome, bool? subida, bool? descida, string esperado) =>
            Assert.Equal(esperado, VariantePrumada.Sentido(nome, subida, descida));

        [Theory]
        [InlineData(0, "above", 1)]
        [InlineData(0, "below", 2)]
        [InlineData(0, "both", 6)]
        [InlineData(1, "both", 6)]
        [InlineData(4, "both", 3)]
        [InlineData(2, "above", 1)]
        [InlineData(1, "unknown", 1)]
        [InlineData(1, null, 1)]
        public void Escolher_TrocaPelaContinuidade(int escolhido, string continuidade, int esperado) =>
            Assert.Equal(esperado, VariantePrumada.Escolher(Familia, escolhido, continuidade));

        [Fact]
        public void Escolher_SemVarianteMantemNeutraDoMesmoRadical()
        {
            Assert.Equal(5, VariantePrumada.Escolher(Familia, 5, "above"));
            // (mm) não tem DESCIDA, e a de (Pol) não serve.
            Assert.Equal(3, VariantePrumada.Escolher(Familia, 3, "below"));
            Assert.Equal(9, VariantePrumada.Escolher(Familia, 9, "above"));
        }

        [Theory]
        [InlineData("SUBIDA", "below")]
        [InlineData("DESCIDA", "above")]
        [InlineData("SUBIDA E DESCIDA", "below")]
        [InlineData("DESCIDA", "both")]
        public void Escolher_SentidoIncompativelExigeNeutraUnica(string sufixo, string continuidade)
        {
            var familia = new (string, bool?, bool?)[]
            {
                ("Coluna - " + sufixo, null, null), ("Outra coluna", false, false)
            };
            Assert.Equal(-1, VariantePrumada.Escolher(familia, 0, continuidade));
            familia[1] = ("Coluna", false, false);
            Assert.Equal(1, VariantePrumada.Escolher(familia, 0, continuidade));
        }

        [Fact]
        public void Escolher_SemNeutraUnicaNaoArriscaUmaSetaEmSentidoOposto()
        {
            var familia = new (string, bool?, bool?)[]
            {
                ("Coluna - SUBIDA", true, false), ("Coluna", null, null), ("Cóluna", false, false),
                ("Coluna - DESCIDA", true, false)
            };
            Assert.Equal(-1, VariantePrumada.Escolher(familia, 0, "below"));
        }

        [Fact]
        public void Escolher_SentidoAmbiguoSemNeutraFicaPendente() =>
            Assert.Equal(-1, VariantePrumada.Escolher(new (string, bool?, bool?)[]
            {
                ("Coluna - SUBIDA", true, false), ("Coluna - DESCIDA", false, true),
                ("Coluna DESCE", null, null)
            }, 0, "below"));

        [Fact]
        public void Escolher_SemNeutraMantemEscolhaExplicitaCompativelEntreDuasSetas() =>
            Assert.Equal(1, VariantePrumada.Escolher(new (string, bool?, bool?)[]
            {
                ("Coluna - DESCIDA", false, true), ("Coluna DESCE", null, null)
            }, 1, "below"));

        [Fact]
        public void Escolher_GasSoPermiteNeutraNaUnidadeDoHospedeiro()
        {
            Assert.Equal(3, VariantePrumada.Escolher(Familia, 1, "below", gasEmMilimetros: true));
            Assert.Equal(-1, VariantePrumada.Escolher(new (string, bool?, bool?)[]
            {
                ("Coluna (Pol)", false, false), ("Coluna (mm) - SUBIDA", true, false)
            }, 0, "below", gasEmMilimetros: true));
        }

        [Theory]
        [InlineData("Coluna")]
        [InlineData("Coluna (mm) (Pol)")]
        public void Escolher_GasSemUnidadeExplicitaUnicaFicaPendente(string nome) =>
            Assert.Equal(-1, VariantePrumada.Escolher(new (string, bool?, bool?)[]
            {
                (nome, null, null), ("Coluna (mm) - SUBIDA", true, false)
            }, 0, "above", gasEmMilimetros: true));

        [Fact]
        public void Escolher_NaoMisturaUnidades() =>
            Assert.Equal(4, VariantePrumada.Escolher(Familia, 3, "above"));

        [Theory]
        [InlineData("above", 2)]
        [InlineData("both", 3)]
        [InlineData("below", 4)]
        public void Escolher_GasBuscaVarianteNaUnidadeDoHospedeiro(string continuidade, int esperado)
        {
            var familia = new (string, bool?, bool?)[]
            {
                ("ID_PRUMADA (Pol)", false, false),
                ("ID_PRUMADA (mm)", false, false),
                ("ID_PRUMADA (mm) - SUBIDA", true, false),
                ("ID_PRUMADA (mm) - SUBIDA E DESCIDA", true, true),
                ("ID_PRUMADA (mm) - DESCIDA", false, true),
                ("OUTRA_PRUMADA (mm) - SUBIDA E DESCIDA", true, true),
            };
            Assert.Equal(esperado, VariantePrumada.Escolher(familia, 0, continuidade, gasEmMilimetros: true));
        }

        [Fact]
        public void Escolher_GasSemVarianteAmbasNaUnidadeUsaNeutraDaUnidade() =>
            Assert.Equal(3, VariantePrumada.Escolher(Familia, 0, "both", gasEmMilimetros: true));

        [Fact]
        public void Escolher_GasAceitaPolegadasComoVarianteDePol()
        {
            var familia = new (string, bool?, bool?)[]
            {
                ("ID_PRUMADA (mm)", false, false),
                ("ID_PRUMADA (Polegadas) - SUBIDA E DESCIDA", true, true),
            };
            Assert.Equal(1, VariantePrumada.Escolher(familia, 0, "both", gasEmMilimetros: false));
        }

        [Fact]
        public void Escolher_BothIgnoraVarianteComParametroContraditorio()
        {
            var familia = new (string, bool?, bool?)[]
            {
                ("Coluna", false, false), ("Coluna - SUBIDA", true, false),
                ("Coluna - SUBIDA E DESCIDA", true, false),
            };
            Assert.Equal(0, VariantePrumada.Escolher(familia, 1, "both"));
        }

        [Fact]
        public void Escolher_BothComVarianteAmbiguaUsaNeutra()
        {
            var familia = new (string, bool?, bool?)[]
            {
                ("Coluna", false, false), ("Coluna - SUBIDA E DESCIDA", true, true),
                ("Coluna Subida e Descida", true, true),
            };
            Assert.Equal(0, VariantePrumada.Escolher(familia, 1, "both"));
        }

        [Fact]
        public void Escolher_NomeSubidaComParametroFalsoNaoServe() =>
            Assert.Equal(0, VariantePrumada.Escolher(new (string, bool?, bool?)[]
            {
                ("ID_PRUMADA", false, false), ("ID_PRUMADA - SUBIDA", false, false),
            }, 0, "above"));

        [Fact]
        public void Escolher_FamiliaSoComParametrosNaoTroca() =>
            Assert.Equal(0, VariantePrumada.Escolher(new (string, bool?, bool?)[]
            {
                ("Prumada", false, false), ("Prumada sobe e mostra", true, false), ("Seta", false, true),
            }, 0, "above"));

        [Fact]
        public void Escolher_MaisDeUmaVarianteDevolveOEscolhido() =>
            Assert.Equal(0, VariantePrumada.Escolher(new (string, bool?, bool?)[]
            {
                ("Coluna", null, null), ("Coluna - SUBIDA", null, null), ("Coluna SOBE", null, null),
            }, 0, "above"));

        [Fact]
        public void Escolher_AceitaSufixoSemHifen()
        {
            var familia = new (string, bool?, bool?)[]
            {
                ("Coluna Manual", null, null), ("COLUNA MANUAL SUBIDA", null, null), ("Coluna Manual - DESCIDA", null, null),
            };
            Assert.Equal(1, VariantePrumada.Escolher(familia, 0, "above"));
            Assert.Equal(2, VariantePrumada.Escolher(familia, 1, "below"));
            Assert.Equal(0, VariantePrumada.Escolher(familia, 2, "both"));
        }

        [Fact]
        public void Escolher_IgnoraAcentosEEspacos() =>
            Assert.Equal(1, VariantePrumada.Escolher(new (string, bool?, bool?)[]
            {
                ("Conduíte Circular (Polegadas)", null, null), ("CONDUITE  CIRCULAR(Polegadas)-Subida", null, null),
            }, 0, "above"));
    }
}
