using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using TrichesDoc.Cad;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public sealed class CanalLoteDwgTests : IDisposable
    {
        private readonly string pasta = Directory.CreateDirectory(Path.Combine(
            Path.GetTempPath(), "plotter-lote-" + Guid.NewGuid().ToString("N"))).FullName;

        public void Dispose() => Directory.Delete(pasta, true);

        private string Arquivo(string nome) => Path.Combine(pasta, nome);

        private void Pedido(int numero, string entrada) =>
            File.WriteAllLines(Arquivo(numero + ".pedido"), new[] { pasta, Arquivo(entrada), Arquivo(numero + ".dwg") });

        [Fact]
        public void FalhaEmUmDesenhoNaoInterrompeOsSeguintes()
        {
            Pedido(1, "Térreo.dwg");
            Pedido(2, "Corrompido.dwg");
            Pedido(3, "Cobertura.dwg");
            using (var pai = Process.GetCurrentProcess())
            {
                string dono = string.Format(CultureInfo.InvariantCulture, "{0}:{1}", pai.Id, pai.StartTime.ToFileTimeUtc());
                CanalLoteDwg.Atender(pasta, dono, (entrada, saida, raiz) =>
                {
                    if (saida == Arquivo("3.dwg")) File.WriteAllText(Arquivo("fim"), "");
                    if (entrada == Arquivo("Corrompido.dwg")) throw new IOException("DWG inválido");
                    return new[] { Path.Combine(raiz, Path.GetFileNameWithoutExtension(entrada) + ".png") };
                }, () => false);
            }
            Assert.Equal(new[] { "OK", Arquivo("Térreo.png") }, File.ReadAllLines(Arquivo("1.recibo")));
            var erro = File.ReadAllLines(Arquivo("2.recibo"));
            Assert.Equal("ERRO", erro[0]);
            Assert.Equal("DWG inválido", erro[1]);
            Assert.Equal(new[] { "OK", Arquivo("Cobertura.png") }, File.ReadAllLines(Arquivo("3.recibo")));
            Assert.False(File.Exists(Arquivo("reiniciar")));
            Assert.Empty(Directory.GetFiles(pasta, "*.tmp"));
        }

        [Fact]
        public void SessaoPerdidaSinalizaReinicioAntesDoProximoPedido()
        {
            Pedido(1, "Térreo.dwg");
            Pedido(2, "Cobertura.dwg");
            CanalLoteDwg.Atender(pasta, null, (entrada, saida, raiz) =>
                throw new IOException("Sessão indisponível"), () => true);
            Assert.True(File.Exists(Arquivo("reiniciar")));
            Assert.Equal("Sessão indisponível", File.ReadAllLines(Arquivo("1.recibo"))[1]);
            Assert.False(File.Exists(Arquivo("2.recibo")));
        }

        [Fact]
        public void CancelamentoImpedeIniciarOutroDesenho()
        {
            Pedido(1, "Térreo.dwg");
            File.WriteAllText(Arquivo("fim"), "");
            CanalLoteDwg.Atender(pasta, null, (entrada, saida, raiz) => Array.Empty<string>(), () => false);
            Assert.False(File.Exists(Arquivo("1.recibo")));
        }

        [Theory]
        [InlineData("..\\fora.dwg")]
        [InlineData("outro\\referencia.dwg")]
        [InlineData("texto.txt")]
        public void RecusaArquivoForaDoPacoteOuCandidatoEmOutraPasta(string desenho)
        {
            Pedido(1, desenho);
            bool chamado = false;
            CanalLoteDwg.Atender(pasta, null, (entrada, saida, raiz) =>
            {
                chamado = true;
                return Array.Empty<string>();
            }, () => true);
            Assert.False(chamado);
            Assert.Equal("ERRO", File.ReadAllLines(Arquivo("1.recibo"))[0]);
        }
    }
}
