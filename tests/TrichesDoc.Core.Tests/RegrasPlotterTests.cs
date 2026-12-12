using System;
using System.IO;
using Newtonsoft.Json;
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
                Assert.Null(edicao.AvisoLeitura);
                Assert.Equal(SaidaPdf.Ambos, lidas.Pdf.Modo);
                Assert.True(lidas.Dwg.IncorporarImagens);
                edicao.Dwg.IncorporarImagens = false;
                edicao.Pdf.Modo = SaidaPdf.Combinado;
                Assert.True(lidas.Dwg.IncorporarImagens);
                Assert.Equal(SaidaPdf.Ambos, RegrasPlotter.Carregar(caminho).Pdf.Modo);
            }
            finally { File.Delete(caminho); }
        }

        [Theory]
        [InlineData("")]
        [InlineData("{\"PerfisNome\":{\"Perfis\":[")]
        [InlineData("{\"Pdf\":{\"Resolucao\":-1}}")]
        public void ConfiguracaoInvalidaUsaPadroesESoCriaCopiaAoSalvar(string conteudo)
        {
            string caminho = Path.GetTempFileName();
            string backup = null;
            try
            {
                File.WriteAllText(caminho, conteudo);
                byte[] original = File.ReadAllBytes(caminho);
                var lidas = RegrasPlotter.Carregar(caminho);
                Assert.Contains(caminho, lidas.AvisoLeitura);
                var edicao = lidas.Copiar();
                Assert.Equal(lidas.AvisoLeitura, edicao.AvisoLeitura);
                Assert.Equal(new RegrasPdf().Resolucao, edicao.Pdf.Resolucao);
                Assert.Equal(original, File.ReadAllBytes(caminho));
                Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(caminho), Path.GetFileName(caminho) + ".*.bak"));

                edicao.Pdf.Resolucao = 300;
                backup = edicao.Salvar();
                Assert.EndsWith(".bak", backup);
                Assert.Equal(original, File.ReadAllBytes(backup));
                Assert.Null(edicao.AvisoLeitura);
                Assert.Equal(300, RegrasPlotter.Carregar(caminho).Pdf.Resolucao);
                Assert.DoesNotContain("AvisoLeitura", File.ReadAllText(caminho));
                Assert.Null(edicao.Copiar().Salvar());
                Assert.Throws<InvalidOperationException>(() => lidas.Salvar());
                Assert.Equal(original, File.ReadAllBytes(backup));
            }
            finally
            {
                if (backup != null) File.Delete(backup);
                File.Delete(caminho);
            }
        }

        [Fact]
        public void SalvarDwgComDpiInvalidoMantemPerfilRecuperavelNaCopia()
        {
            string caminho = Path.GetTempFileName();
            string backup = null;
            try
            {
                var original = new RegrasPlotter();
                var perfil = PerfilNome.Novo("PPCI (Bloco B)");
                original.PerfisNome.Perfis.Add(perfil);
                original.PerfisNome.AtivoId = perfil.Id;
                original.Imagem.Dpi = 1;
                File.WriteAllText(caminho, JsonConvert.SerializeObject(original));

                var edicao = RegrasPlotter.Carregar(caminho).Copiar();
                Assert.NotNull(edicao.AvisoLeitura);
                edicao.Dwg.IncorporarImagens = false;
                backup = edicao.Salvar();
                var recuperada = JsonConvert.DeserializeObject<RegrasPlotter>(File.ReadAllText(backup));
                recuperada.Imagem.Dpi = 150;
                recuperada.Validar();
                Assert.Equal(perfil.Id, recuperada.PerfisNome.Ativo.Id);
                Assert.Equal(perfil.Nome, recuperada.PerfisNome.Ativo.Nome);
                Assert.False(RegrasPlotter.Carregar(caminho).Dwg.IncorporarImagens);
            }
            finally
            {
                if (backup != null) File.Delete(backup);
                File.Delete(caminho);
            }
        }

        [Fact]
        public void FalhaDeLeituraImpedeSalvarAteReabrir()
        {
            string caminho = Path.GetTempFileName();
            try
            {
                RegrasPlotter edicao;
                using (File.Open(caminho, FileMode.Open, FileAccess.Read, FileShare.None))
                    edicao = RegrasPlotter.Carregar(caminho).Copiar();
                Assert.Contains(caminho, edicao.AvisoLeitura);
                File.Delete(caminho);
                Assert.Throws<InvalidOperationException>(() => edicao.Salvar());
                Assert.False(File.Exists(caminho));
                Assert.Null(RegrasPlotter.Carregar(caminho).Salvar());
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
            var resolvida = dwg.Resolver(new[] { "Estrutura", "Padrão UnMEP" });
            Assert.False(resolvida.CoresDaVista);
            Assert.Equal(esperado, resolvida.Preset);
            Assert.Equal(OpcaoDwg.Revit, dwg.Resolver(Array.Empty<string>()));
        }

        [Fact]
        public void RgbSoAtuaAoSerEscolhidoENaoDependeDoProjeto()
        {
            var regras = new RegrasPlotter();
            var nomes = new[] { "Padrão UnMEP", "Cores da vista (RGB)" };
            Assert.Equal(OpcaoDwg.Automatica, regras.Dwg.Selecao);
            Assert.Equal("Padrão UnMEP", regras.Dwg.Resolver(nomes).Preset);
            var opcoes = OpcaoDwg.Listar(nomes);
            Assert.Equal(4, opcoes.Length);
            Assert.Equal("Cores da vista (RGB)", opcoes[1].ToString());
            Assert.NotEqual(opcoes[1].ToString(), opcoes[3].ToString());
            regras.Dwg.Selecao = opcoes[1];
            Assert.Equal(OpcaoDwg.Rgb, regras.Copiar().Dwg.Resolver(nomes));
            Assert.Equal(OpcaoDwg.Rgb, regras.Dwg.Resolver(Array.Empty<string>()));
            regras.Dwg.Selecao = opcoes[3];
            Assert.False(regras.Dwg.Resolver(nomes).CoresDaVista);
            Assert.Equal(nomes[1], regras.Dwg.Resolver(nomes).Preset);
            regras.Dwg.Selecao = OpcaoDwg.Automatica;
            Assert.Equal("Padrão UnMEP", regras.Dwg.Resolver(nomes).Preset);
        }

        [Fact]
        public void RgbSalvoNasRegrasNaoAlteraAPreferenciaDeOutraInstancia()
        {
            string caminho = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var anterior = new RegrasPlotter();
                var edicao = anterior.Copiar();
                edicao.Dwg.Selecao = OpcaoDwg.Rgb;
                edicao.Salvar(caminho);
                Assert.Equal(OpcaoDwg.Automatica, anterior.Dwg.Selecao);
                Assert.Equal(OpcaoDwg.Rgb, RegrasPlotter.Carregar(caminho).Dwg.Selecao);
            }
            finally { File.Delete(caminho); }
        }
    }
}
