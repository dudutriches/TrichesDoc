using System;
using System.IO;
using TrichesDoc.Core.Infra;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    [Collection("Log global")]
    public class RetencaoLogTests : IDisposable
    {
        private readonly string pasta = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "TrichesDoc-" + Guid.NewGuid().ToString("N"))).FullName;

        [Theory]
        [InlineData(null, 30)]
        [InlineData("texto", 30)]
        [InlineData("-1", 30)]
        [InlineData("0", 0)]
        [InlineData("90", 90)]
        public void LePrazoEmDias(string valor, int prazo) => Assert.Equal(prazo, Log.DiasRetencao(valor));

        [Fact]
        public void RetencaoSoAfetaNomesDiariosValidosMaisAntigosQueOPrazo()
        {
            var hoje = new DateTime(2026, 12, 12);
            string antigo = Path.Combine(pasta, "2026-11-11.log");
            string subpasta = Directory.CreateDirectory(Path.Combine(pasta, "arquivo")).FullName;
            string[] preservar = { "2026-11-12.log", "2026-12-12.log", "2026-12-13.log",
                "2026-02-30.log", "2026-01-01.log.bak", "2026-01-01.log1", "suporte.log",
                Path.Combine(subpasta, "2026-01-01.log") };
            File.WriteAllText(antigo, "expirado");
            foreach (string nome in preservar) File.WriteAllText(Path.Combine(pasta, nome), "manter");

            Log.LimparAntigos(pasta, hoje, 0);
            Assert.True(File.Exists(antigo));
            Log.LimparAntigos(pasta, hoje, 30);
            Assert.False(File.Exists(antigo));
            foreach (string nome in preservar) Assert.Equal("manter", File.ReadAllText(Path.Combine(pasta, nome)));
        }

        [Fact]
        public void ConfiguracaoPreservaOutrasPastasEEscritaRecriaPastaAusente()
        {
            string antigo = Path.Combine(pasta, "2000-01-01.log");
            File.WriteAllText(antigo, "manter");
            Log.Configurar(pasta);
            Assert.True(File.Exists(antigo));
            string destino = Path.Combine(pasta, "destino");
            Log.Configurar(destino);
            Directory.Delete(destino);
            Log.Info("após limpeza");
            string arquivo = Assert.Single(Directory.GetFiles(destino, "*.log"));
            Assert.Contains("após limpeza", File.ReadAllText(arquivo));
        }

        public void Dispose()
        {
            Log.Configurar(null);
            Directory.Delete(pasta, true);
        }
    }
}
