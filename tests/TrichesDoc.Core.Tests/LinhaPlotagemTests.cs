using System.Collections.Generic;
using System.Linq;
using TrichesDoc.Core.Plotagem;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public sealed class LinhaPlotagemTests
    {
        private static LinhaPlotagem Folha(string numero)
        {
            var linha = new LinhaPlotagem(new ItemPlotagem { Tipo = "Folha", Nome = "Térreo", Numero = numero }, false);
            linha.ExibirFormatos(FormatoPlotagem.Dwg | FormatoPlotagem.Pdf);
            return linha;
        }

        [Fact]
        public void FiltroDeMarcadosRespeitaBuscaETiposOcultos()
        {
            var linha = Folha("01");
            var ocultos = new HashSet<string>();
            Assert.False(linha.Visivel(FiltroPlotagem.Marcados, "", ocultos));
            linha.UsaDwg = true;
            Assert.True(linha.Visivel(FiltroPlotagem.Marcados, " TÉRREO ", ocultos));
            Assert.True(linha.Visivel(FiltroPlotagem.Folhas, "01", ocultos));
            Assert.False(linha.Visivel(FiltroPlotagem.Vistas, "", ocultos));
            Assert.False(linha.Visivel(FiltroPlotagem.Todos, "02", ocultos));
            ocultos.Add("Folha");
            Assert.False(linha.Visivel(FiltroPlotagem.Todos, "", ocultos));
            Assert.True(linha.Marcado);
        }

        [Fact]
        public void DesativarEReativarFormatoMantemEscolhaIndividual()
        {
            var linha = Folha("A1");
            linha.UsaDwg = true;
            Assert.False(linha.UsaPdf);
            linha.ExibirFormatos(FormatoPlotagem.Pdf);
            Assert.False(linha.Marcado);
            linha.ExibirFormatos(FormatoPlotagem.Dwg | FormatoPlotagem.Pdf);
            Assert.True(linha.UsaDwg);
            Assert.False(linha.UsaPdf);
            linha.UsaDwg = false;
            Assert.False(linha.Marcado);
            linha.Marcado = true;
            Assert.True(linha.UsaPdf && linha.UsaDwg);
        }

        [Fact]
        public void OrdenaPorNumeroNaturalSemAlterarOrdemOriginal()
        {
            var itens = new List<LinhaPlotagem> { Folha("10"), Folha("1"), Folha("2") };
            string[] Numeros(int ordem) => LinhaPlotagem.Ordenar(itens, ordem).Select(l => l.Item.Numero).ToArray();
            Assert.Equal(new[] { "1", "2", "10" }, Numeros(1));
            Assert.Equal(new[] { "10", "2", "1" }, Numeros(2));
            Assert.Equal(new[] { "10", "1", "2" }, Numeros(0));
        }
    }
}
