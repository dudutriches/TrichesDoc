using System;
using System.IO;
using TrichesDoc.Core.Plotagem;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public sealed class RegrasPlotterTests
    {
        [Fact]
        public void ConfiguracaoParcialMantemPadroesAoEditarECancelar()
        {
            string caminho = Path.GetTempFileName();
            try
            {
                File.WriteAllText(caminho, "{\"Pdf\":{\"Modo\":\"Ambos\"},\"Dwg\":null}");
                var lidas = RegrasPlotter.Carregar(caminho);
                var edicao = lidas.Copiar();
                Assert.Equal(SaidaPdf.Ambos, lidas.Pdf.Modo);
                Assert.True(lidas.Dwg.IncorporarImagens);
                edicao.Dwg.IncorporarImagens = false;
                edicao.Pdf.Modo = SaidaPdf.Combinado;
                Assert.True(lidas.Dwg.IncorporarImagens);
                Assert.Equal(SaidaPdf.Ambos, RegrasPlotter.Carregar(caminho).Pdf.Modo);
            }
            finally { File.Delete(caminho); }
        }

        [Fact]
        public void SalvarPreservaFormatosERecusaSobrescreverAlteracaoDeOutraSessao()
        {
            string caminho = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var primeira = RegrasPlotter.Carregar(caminho);
                var antiga = primeira.Copiar();
                primeira.Pdf.Resolucao = 300;
                primeira.Dwg.Preset = "";
                primeira.Imagem.Pixels = 1024;
                primeira.Excel.Delimitador = " | ";
                primeira.Salvar(caminho);
                Assert.Throws<InvalidOperationException>(() => antiga.Salvar(caminho));
                var lida = RegrasPlotter.Carregar(caminho);
                Assert.Equal(1024, lida.Imagem.Pixels);
                Assert.Equal(300, lida.Pdf.Resolucao);
                Assert.Equal("", lida.Dwg.Preset);
                Assert.Equal(" | ", lida.Excel.Delimitador);
                var nova = lida.Copiar();
                nova.Pdf.Resolucao = 72;
                nova.Salvar(caminho);
                Assert.Equal(72,RegrasPlotter.Carregar(caminho).Pdf.Resolucao);
                nova.Pdf.Resolucao = -5;
                Assert.Throws<ArgumentException>(() => nova.Salvar(caminho));
                Assert.Equal(72,RegrasPlotter.Carregar(caminho).Pdf.Resolucao);
            }
            finally { File.Delete(caminho); }
        }

        [Theory]
        [InlineData(null,"Padrão UnMEP")]
        [InlineData("perfil antigo","Padrão UnMEP")]
        [InlineData("","")]
        [InlineData("estrutura","Estrutura")]
        public void EscolhePresetDoProjetoOuPadraoDoRevit(string salvo, string esperado)
        {
            var dwg = new RegrasDwg { Preset = salvo };
            Assert.Equal(esperado, dwg.EscolherPreset(new[] { "Estrutura", "Padrão UnMEP" }) ?? "");
            Assert.Null(dwg.EscolherPreset(Array.Empty<string>()));
        }
    }
}
