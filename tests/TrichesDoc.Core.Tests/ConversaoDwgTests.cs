using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using TrichesDoc.Cad;
using TrichesDoc.Core.Plotagem;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public sealed class ConversaoDwgTests : IDisposable
    {
        private readonly string pasta = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),
            "td-recuperacao-" + Guid.NewGuid().ToString("N"))).FullName;
        private string Original => Path.Combine(pasta, "Folha.dwg");

        public void Dispose() => Directory.Delete(pasta, true);

        private static string[] Perda(int codigo) =>
            CanalLoteDwg.Executar(() => throw new COMException("Servidor indisponível", codigo)).ToArray();

        [Theory]
        [InlineData(unchecked((int)0x800706BA))]
        [InlineData(unchecked((int)0x80010108))]
        public void RepeteUmaVezEmOutraSessaoSemPublicarOParcial(int codigo)
        {
            File.WriteAllText(Original, "original");
            int chamadas = 0, encerradas = 0;
            string parcial = null;
            var resultado = ConversaoDwg.Converter(Original, novo =>
            {
                Assert.Equal(pasta, Path.GetDirectoryName(novo));
                Assert.False(File.Exists(novo));
                if (++chamadas == 1)
                {
                    File.WriteAllText(parcial = novo, "parcial");
                    return Perda(codigo);
                }
                Assert.Equal(1, encerradas);
                Assert.NotEqual(parcial, novo);
                Assert.False(File.Exists(parcial));
                File.WriteAllText(novo, "conferido");
                return new[] { "OK", "selo.png" };
            }, () => encerradas++);
            Assert.True(resultado.Recuperado);
            Assert.Equal(2, chamadas);
            Assert.Equal("original", File.ReadAllText(Original));
            Assert.Equal("conferido", File.ReadAllText(resultado.Candidato));
            Assert.Equal("selo.png", Assert.Single(resultado.Imagens));
        }

        [Fact]
        public void PerdaPersistenteMantemFalhaDepoisDaSegundaTentativa()
        {
            int chamadas = 0;
            var erro = Assert.Throws<IOException>(() => ConversaoDwg.Converter(Original, _ =>
            {
                chamadas++;
                return Perda(unchecked((int)0x800706BA));
            }, () => { }));
            Assert.Equal(2, chamadas);
            Assert.Contains("Servidor indisponível", erro.Message);
            Assert.Contains("nova tentativa", erro.Message);
        }

        [Theory]
        [InlineData("ERRO")]
        [InlineData("OK")]
        [InlineData("")]
        public void SemConfirmacaoDePerdaNaoRepete(string estado)
        {
            int chamadas = 0;
            Assert.Throws<IOException>(() => ConversaoDwg.Converter(Original, _ =>
            {
                chamadas++;
                return new[] { estado, "0x800706BA apenas no texto" };
            }, () => throw new Exception("Não deve encerrar")));
            Assert.Equal(1, chamadas);
            Assert.Equal("ERRO", Perda(unchecked((int)0x80004005))[0]);
        }

        [Fact]
        public void ServidorSinalizaReinicioMesmoQuandoDeteccaoDoProcessoAindaNaoFalhou()
        {
            File.WriteAllLines(Path.Combine(pasta, "1.pedido"), new[] { pasta, Original, Path.Combine(pasta, "novo.dwg") });
            CanalLoteDwg.Atender(pasta, null, (_, __, ___) =>
                throw new COMException("RPC", unchecked((int)0x800706BA)), () => false);
            Assert.True(File.Exists(Path.Combine(pasta, "reiniciar")));
            Assert.Equal("SESSAO_PERDIDA", File.ReadAllLines(Path.Combine(pasta, "1.recibo"))[0]);
        }
    }
}
