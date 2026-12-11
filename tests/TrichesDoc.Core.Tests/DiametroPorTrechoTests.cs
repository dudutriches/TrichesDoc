using TrichesDoc.Core.Documentacao;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public class DiametroPorTrechoTests
    {
        [Fact]
        public void Separar_DivideNoLimiteEOrdenaPorComprimentoDepoisPorId()
        {
            var (proprios, reserva) = DiametroPorTrecho.Separar(new[]
            {
                (Id: 1L, ProjetadoMm: 6.0, ComprimentoM: 1.0),
                (Id: 5L, ProjetadoMm: 12.0, ComprimentoM: 2.0),
                (Id: 7L, ProjetadoMm: 2.0, ComprimentoM: 0.5),
                (Id: 2L, ProjetadoMm: 30.0, ComprimentoM: 2.0),
                (Id: 4L, ProjetadoMm: 5.999, ComprimentoM: 0.5),
                (Id: 9L, ProjetadoMm: 1.0, ComprimentoM: 0.9),
            }, new long[0], 6);

            Assert.Equal(new[] { 2L, 5L, 1L }, proprios);
            Assert.Equal(new[] { 9L, 4L, 7L }, reserva);
        }

        [Fact]
        public void Separar_DeixaOsCobertosForaDosDoisGrupos()
        {
            var (proprios, reserva) = DiametroPorTrecho.Separar(new[]
            {
                (Id: 1L, ProjetadoMm: 20.0, ComprimentoM: 3.0),
                (Id: 2L, ProjetadoMm: 20.0, ComprimentoM: 2.0),
                (Id: 3L, ProjetadoMm: 3.0, ComprimentoM: 0.2),
                (Id: 4L, ProjetadoMm: 3.0, ComprimentoM: 0.1),
            }, new long[] { 1, 4 }, 6);

            Assert.Equal(new[] { 2L }, proprios);
            Assert.Equal(new[] { 3L }, reserva);
        }

        [Fact]
        public void Separar_SemAlvosDevolveGruposVazios()
        {
            var (proprios, reserva) = DiametroPorTrecho.Separar(new (long, double, double)[0], new long[] { 1 }, 6);

            Assert.Empty(proprios);
            Assert.Empty(reserva);
        }
    }
}
