using System;
using TrichesDoc.Core.Plotagem;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public sealed class PadraoNomePranchaTests
    {
        [Theory]
        [InlineData("POS-{Número} - {Nome}", "POS-A01 - Mezanino")]
        [InlineData("{nÚmErO}_{NUMERO}_{nOMe}", "A01_A01_Mezanino")]
        [InlineData("{Nome}{Número}", "MezaninoA01")]
        [InlineData("Carimbo", "Carimbo")]
        public void ExpandeCamposMantendoTextoLiteral(string padrao, string esperado)
        {
            var folha = new ItemPlotagem { Numero = "A01", Nome = "Mezanino" };
            Assert.Null(PadraoNomePrancha.Validar(padrao));
            Assert.Equal(esperado, PadraoNomePrancha.Formatar(padrao, folha));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        public void PadraoEmBrancoPreservaNomeDoArquivo(string padrao)
        {
            var folha = new ItemPlotagem { Arquivo = "Nome revisado" };
            Assert.Null(PadraoNomePrancha.Validar(padrao));
            Assert.Equal(folha.Arquivo, PadraoNomePrancha.Formatar(padrao, folha));
        }

        [Theory]
        [InlineData("POS-{Revisão}")]
        [InlineData("POS-{Nome")]
        [InlineData("POS-Nome}")]
        [InlineData("{{Nome}}")]
        [InlineData("{}")]
        public void RejeitaCamposDesconhecidosOuChavesIncompletas(string padrao)
        {
            Assert.False(string.IsNullOrWhiteSpace(PadraoNomePrancha.Validar(padrao)));
            Assert.Throws<ArgumentException>(() => PadraoNomePrancha.Formatar(padrao, new ItemPlotagem()));
        }

        [Fact]
        public void ValoresDasFolhasNaoSaoInterpretadosComoCampos()
        {
            var folha = new ItemPlotagem { Numero = "{Nome}", Nome = "{Numero}" };
            Assert.Equal("{Nome}_{Numero}", PadraoNomePrancha.Formatar("{Número}_{Nome}", folha));
        }

        [Theory]
        [InlineData("POS-{Número} - {Nome}", "01/07", "Térreo: A. ", "POS-01_07 - Térreo_ A")]
        [InlineData("{Número}", "CON", "Térreo", "_CON")]
        [InlineData("{Nome}", null, null, "Sem nome")]
        public void ProduzNomeValidoNoWindows(string padrao, string numero, string nome, string esperado)
        {
            var folha = new ItemPlotagem { Numero = numero, Nome = nome };
            Assert.Equal(esperado, PadraoNomePrancha.Formatar(padrao, folha));
        }
    }
}
