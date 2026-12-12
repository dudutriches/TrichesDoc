using System;
using System.Drawing;
using System.Drawing.Imaging;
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
        private string ImagemExterna(string nome) =>
            Path.Combine(Directory.CreateDirectory(Path.Combine(pasta, "imagens")).FullName, nome);

        public void Dispose() => Directory.Delete(pasta, true);

        private static string[] Perda(int codigo) =>
            CanalLoteDwg.Executar(() => throw new COMException("Servidor indisponível", codigo)).ToArray();

        [Fact]
        public void LogosDiferentesComMesmoNomeETamanhoInterrompemAConversao()
        {
            string local = Path.Combine(pasta, "logo.bmp");
            string origem = ImagemExterna("logo.bmp");
            using (var logo = new Bitmap(2, 2))
            {
                logo.SetPixel(0, 0, Color.Red);
                logo.Save(local, ImageFormat.Bmp);
                logo.SetPixel(0, 0, Color.Blue);
                logo.Save(origem, ImageFormat.Bmp);
            }
            Assert.Equal(new FileInfo(local).Length, new FileInfo(origem).Length);
            var erro = Assert.Throws<InvalidDataException>(() => ArquivosDwg.ResolverImagem(Original, origem, () => local));
            Assert.Contains("Folha.dwg", erro.Message);
            Assert.Contains(origem, erro.Message);
            Assert.False(ArquivosDwg.MesmoConteudo(origem, local));
        }

        [Fact]
        public void ImagemIdenticaOuOrigemAntigaMantemACopiaLocalNoRecibo()
        {
            string local = Path.Combine(pasta, "logo.png");
            string origem = ImagemExterna("logo.png");
            File.WriteAllText(origem, "selo");
            File.Copy(origem, local);
            Assert.Equal(local, ArquivosDwg.ResolverImagem(Original, origem, () => null));
            File.Delete(origem);
            Assert.Equal(local, ArquivosDwg.ResolverImagem(Original, origem, () => null));
        }

        [Fact]
        public void MesmoCaminhoComCaixaDiferenteDispensaSegundaLeitura()
        {
            string local = Path.Combine(pasta, "logo.png");
            using (File.Create(local))
                Assert.Equal(local, ArquivosDwg.ResolverImagem(Original, Path.Combine(pasta.ToUpperInvariant(), "logo.png"), () => null));
        }

        [Fact]
        public void AceitaOrigemExternaRelativaOuLocalizadaPeloCad()
        {
            string origem = ImagemExterna("logo.png");
            File.WriteAllText(origem, "selo");
            Assert.Equal(origem, ArquivosDwg.ResolverImagem(Original, origem, () => null));
            Assert.Equal(origem, ArquivosDwg.ResolverImagem(Original, Path.Combine("imagens", "logo.png"), () => null));
            Assert.Equal(origem, ArquivosDwg.ResolverImagem(Original, "ausente.png", () => origem));
            Assert.Throws<FileNotFoundException>(() => ArquivosDwg.ResolverImagem(Original, "ausente.png", () => null));
        }

        [Fact]
        public void ResiduosBloqueadosDasDuasTentativasFicamForaDaEntrega()
        {
            string destino = Directory.CreateDirectory(Path.Combine(pasta, "entrega")).FullName;
            string lote = Directory.CreateDirectory(Path.Combine(pasta, "cad")).FullName;
            int tentativa = 0;
            ArquivosPlotagem.Exportar(destino, "Folha", ".dwg", temp =>
            {
                string desenho = Path.Combine(temp, "Folha.dwg");
                File.WriteAllText(desenho, "original");
                var resultado = ConversaoDwg.Converter(desenho, novo =>
                {
                    string trabalho = LimpezaTemporaria.CriarPasta(lote);
                    string residuo = Path.Combine(trabalho, "conferencia.dxf");
                    using (File.Create(residuo)) LimpezaTemporaria.Pasta(trabalho);
                    Assert.True(File.Exists(residuo));
                    File.WriteAllText(novo, ++tentativa == 1 ? "parcial" : "verificado");
                    return tentativa == 1 ? Perda(unchecked((int)0x800706BA)) : new[] { "OK" };
                }, () => { });
                File.Replace(resultado.Candidato, desenho, null);
                return resultado.Recuperado;
            });
            Assert.Equal(2, Directory.GetDirectories(lote).Length);
            Assert.Equal(Path.Combine(destino, "Folha.dwg"), Assert.Single(Directory.GetFileSystemEntries(destino)));
            Assert.Equal("verificado", File.ReadAllText(Path.Combine(destino, "Folha.dwg")));
        }

        [Fact]
        public void CaminhoRelativoComSubpastaTambemDetectaConflitoComCopiaLocal()
        {
            string local = Path.Combine(pasta, "logo.png");
            string origem = ImagemExterna("logo.png");
            File.WriteAllText(local, "selo local");
            File.WriteAllText(origem, "selo externo");
            var erro = Assert.Throws<InvalidDataException>(() =>
                ArquivosDwg.ResolverImagem(Original, Path.Combine("imagens", "logo.png"), () => null));
            Assert.Contains("Folha.dwg", erro.Message);
            Assert.Contains("logo.png", erro.Message);
        }

        [Fact]
        public void MesmoConteudoPermiteCompararOrigemAbertaParaEscrita()
        {
            string local = Path.Combine(pasta, "logo.png");
            string origem = ImagemExterna("logo.png");
            File.WriteAllText(origem, "selo");
            File.Copy(origem, local);
            using (new FileStream(origem, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
                Assert.True(ArquivosDwg.MesmoConteudo(local, origem));
        }

        [Theory]
        [InlineData(unchecked((int)0x800706BA))]
        [InlineData(unchecked((int)0x800706BE))]
        [InlineData(unchecked((int)0x800706BF))]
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
