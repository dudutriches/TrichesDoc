using System;
using System.Linq;
using TrichesDoc.Core.Documentacao;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public class LoteMedicaoEtiquetasTests
    {
        private static readonly Guid DocA = Guid.Parse("11111111-1111-1111-1111-111111111111");
        private static readonly Guid DocB = Guid.Parse("22222222-2222-2222-2222-222222222222");
        private static readonly (Guid Documento, string Vista, int Escala) Contexto = (DocA, "planta", 50);

        [Fact]
        public void SeparaAmostrasSemContornoDosPedidosAlemDoLimite()
        {
            var pedidos = Enumerable.Range(1, 61).Select(i => ((long)i, 2L)).ToArray();
            var lote = new LoteMedicaoEtiquetas(Contexto, pedidos, null);
            foreach (int i in lote.Pendentes.Take(14)) lote.Registrar(i, Medida(i + 1, 2));

            Assert.Equal(61, lote.Total);
            Assert.Equal(16, lote.Pendentes.Count);
            Assert.Equal(14, lote.Obtidas.Count);
            Assert.Equal(2, lote.Indisponiveis);
            Assert.Equal(45, lote.ForaDoLimite);
            Assert.Equal(0, lote.Reutilizadas);
        }

        [Fact]
        public void RepetirAMesmaPreviaNaoExigeNovasMedicoes()
        {
            var pedidos = new[] { (1L, 2L) };
            var anterior = new LoteMedicaoEtiquetas(Contexto, pedidos, null);
            var medida = Medida(1, 2);
            anterior.Registrar(0, medida);

            var lote = new LoteMedicaoEtiquetas(Contexto, pedidos, anterior);
            Assert.Empty(lote.Pendentes);
            Assert.Equal(1, lote.Reutilizadas);
            Assert.Equal(0, lote.Indisponiveis);
            Assert.Same(medida, Assert.Single(lote.Obtidas));
        }

        [Fact]
        public void RetentaFalhasEMedeNovosHospedeirosETiposPreservandoOrdem()
        {
            var anterior = new LoteMedicaoEtiquetas(Contexto, new[] { (1L, 2L), (2L, 3L), (3L, 4L) }, null);
            anterior.Registrar(0, Medida(1, 2));
            anterior.Registrar(2, Medida(3, 4));
            var pedidos = new[] { (3L, 4L), (2L, 3L), (1L, 5L), (1L, 2L), (4L, 2L) };
            var lote = new LoteMedicaoEtiquetas(Contexto, pedidos, anterior);

            Assert.Equal(2, lote.Reutilizadas);
            Assert.Equal(new[] { 1, 2, 4 }, lote.Pendentes);
            foreach (int i in lote.Pendentes) lote.Registrar(i, Medida(pedidos[i].Item1, pedidos[i].Item2));
            Assert.Equal(pedidos, lote.Obtidas.Select(m => (m.HostId, m.TipoId)));
        }

        [Theory]
        [InlineData(true, "planta", 50)]
        [InlineData(false, "outra", 50)]
        [InlineData(false, "planta", 100)]
        public void IsolaDocumentoVistaEEscala(bool outroDocumento, string vista, int escala)
        {
            var pedidos = new[] { (1L, 2L) };
            var anterior = new LoteMedicaoEtiquetas(Contexto, pedidos, null);
            anterior.Registrar(0, Medida(1, 2));
            var lote = new LoteMedicaoEtiquetas((outroDocumento ? DocB : DocA, vista, escala), pedidos, anterior);
            Assert.Equal(0, lote.Reutilizadas);
            Assert.Single(lote.Pendentes);
            Assert.Empty(lote.Obtidas);
        }

        private static MedidaTintaDetalhamento Medida(long host, long tipo) =>
            new MedidaTintaDetalhamento(host, tipo, "DN25", new CaixaPapel(0, 0, 8, 4), new CaixaPapel(1, 1, 7, 3));
    }
}
