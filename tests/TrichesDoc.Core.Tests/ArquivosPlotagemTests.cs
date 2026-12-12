using System;
using System.Collections.Generic;
using System.IO;
using TrichesDoc.Core.Plotagem;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public sealed class ArquivosPlotagemTests : IDisposable
    {
        private readonly string pasta = Directory.CreateDirectory(Path.Combine(
            Path.GetTempPath(), "plotter-" + Guid.NewGuid().ToString("N"))).FullName;

        public void Dispose() => Directory.Delete(pasta, true);

        [Theory]
        [InlineData("Térreo/B", "Térreo_B")]
        [InlineData("CON.txt", "_CON.txt")]
        [InlineData(" prancha. ", "prancha")]
        [InlineData("..", "Sem nome")]
        public void SugereNomeValido(string entrada, string esperado) =>
            Assert.Equal(esperado, ArquivosPlotagem.NomeSeguro(entrada));

        [Fact]
        public void FalhaParcialDescartaSomenteATentativa()
        {
            Assert.Throws<IOException>(() => ArquivosPlotagem.Exportar(pasta, "A1", ".pdf", temp =>
            {
                File.WriteAllText(Path.Combine(temp, "A1.pdf"), "incompleto");
                return false;
            }));
            Assert.Empty(Directory.GetFileSystemEntries(pasta));
        }

        [Fact]
        public void TemporarioBloqueadoNaoMascaraFalhaNemInvalidaPdfPublicado()
        {
            FileStream bloqueio = null;
            try
            {
                var erro = Assert.Throws<InvalidOperationException>(() => ArquivosPlotagem.Publicar(pasta, "A", temp =>
                {
                    bloqueio = File.Create(Path.Combine(temp, "ocupado"));
                    throw new InvalidOperationException("falha original");
                }));
                Assert.Equal("falha original", erro.Message);
                bloqueio.Dispose();
                var publicado = ArquivosPlotagem.Publicar(pasta, "B", temp =>
                {
                    bloqueio = File.Create(Path.Combine(temp, "ocupado"));
                    File.WriteAllText(Path.Combine(temp, "B.pdf"), "ok");
                    return ".pdf";
                });
                Assert.Equal("ok", File.ReadAllText(Path.Combine(pasta, publicado)));
            }
            finally { bloqueio?.Dispose(); }
        }

        [Fact]
        public void RepeticaoPreservaArquivoExistente()
        {
            string Criar(string texto) => ArquivosPlotagem.Exportar(pasta, "Térreo", ".pdf", temp =>
            {
                File.WriteAllText(Path.Combine(temp, "Térreo.pdf"), texto);
                return true;
            });
            Assert.Equal("Térreo.pdf", Criar("primeiro"));
            Assert.Throws<IOException>(() => Criar("segundo"));
            Assert.Equal("primeiro", File.ReadAllText(Path.Combine(pasta, "Térreo.pdf")));
        }

        [Fact]
        public void ExportacaoDwgPreservaArquivosReferenciados()
        {
            string resultado = ArquivosPlotagem.Exportar(pasta, "A1", ".dwg", temp =>
            {
                File.WriteAllText(Path.Combine(temp, "A1.dwg"), "folha");
                File.WriteAllText(Path.Combine(temp, "A1-planta.dwg"), "xref");
                return true;
            });
            Assert.Equal("A1.dwg", resultado);
            Assert.Equal("xref", File.ReadAllText(Path.Combine(pasta, "A1-planta.dwg")));
            Assert.Empty(Directory.GetDirectories(pasta));
        }

        [Fact]
        public void LoteDwgPublicaAoLadoDosPdfsComImagemCompartilhadaSemPcp()
        {
            foreach (string nome in new[] { "A1", "A2" })
            {
                File.WriteAllText(Path.Combine(pasta, nome + ".pdf"), "PDF");
                var relativo = ArquivosPlotagem.Exportar(pasta, nome, ".dwg", temp =>
                {
                    File.WriteAllText(Path.Combine(temp, nome + ".dwg"), nome);
                    File.WriteAllText(Path.Combine(temp, nome + ".pcp"), "pcp");
                    File.WriteAllText(Path.Combine(temp, "logo.png"), "selo");
                    return true;
                });
                Assert.Equal(nome + ".dwg", relativo);
                Assert.Equal(nome, File.ReadAllText(Path.Combine(pasta, relativo)));
            }
            Assert.Empty(Directory.GetDirectories(pasta));
            Assert.Empty(Directory.GetFiles(pasta, "*.pcp"));
            Assert.Equal(5, Directory.GetFiles(pasta).Length);
            Assert.Equal("selo", File.ReadAllText(Path.Combine(pasta, "logo.png")));
        }

        [Fact]
        public void ConflitoDeAuxiliarPreservaDestinoESuspendeApenasAFolhaAtual()
        {
            File.WriteAllText(Path.Combine(pasta, "logo.png"), "anterior");
            var erro = Assert.Throws<IOException>(() => ArquivosPlotagem.Exportar(pasta, "Folha", ".dwg", temp =>
            {
                File.WriteAllText(Path.Combine(temp, "Folha.dwg"), "novo");
                File.WriteAllText(Path.Combine(temp, "Folha.pcp"), "pcp");
                File.WriteAllText(Path.Combine(temp, "logo.png"), "alterado");
                return true;
            }));
            Assert.Contains("logo.png", erro.Message);
            Assert.Equal("anterior", File.ReadAllText(Assert.Single(Directory.GetFileSystemEntries(pasta))));
        }

        [Fact]
        public void PastaDeExportacaoAntigaNaoImpedePublicacaoNaRaiz()
        {
            var anterior = Directory.CreateDirectory(Path.Combine(pasta, "A1")).FullName;
            File.WriteAllText(Path.Combine(anterior, "A1.dwg"), "antigo");
            ArquivosPlotagem.Exportar(pasta, "A1", ".dwg", temp =>
            {
                File.WriteAllText(Path.Combine(temp, "A1.dwg"), "novo");
                return true;
            });
            Assert.Equal("antigo", File.ReadAllText(Path.Combine(anterior, "A1.dwg")));
            Assert.Equal("novo", File.ReadAllText(Path.Combine(pasta, "A1.dwg")));
        }

        [Fact]
        public void ImagemComExtensaoDefinidaPeloRevitPreservaDestinoExistente()
        {
            File.WriteAllText(Path.Combine(pasta, "Vista.tif"), "anterior");
            Assert.Throws<IOException>(() => ArquivosPlotagem.Publicar(pasta, "Vista", temp =>
            {
                File.WriteAllText(Path.Combine(temp, "Vista.tif"), "nova imagem");
                return ".tif";
            }));
            Assert.Equal("anterior", File.ReadAllText(Path.Combine(pasta, "Vista.tif")));
            Assert.Single(Directory.GetFileSystemEntries(pasta));
        }

        [Fact]
        public void IfcComVinculoUsaPastaPropriaAoLadoDoConjuntoDwg()
        {
            Directory.CreateDirectory(Path.Combine(pasta, "A1"));
            string arquivo = ArquivosPlotagem.Exportar(pasta, "A1", ".ifc", temp =>
            {
                File.WriteAllText(Path.Combine(temp, "A1.ifc"), "modelo");
                File.WriteAllText(Path.Combine(temp, "A1-arquitetura.ifc"), "vínculo");
                return true;
            }, "A1 - IFC");
            Assert.Equal(Path.Combine("A1 - IFC", "A1.ifc"), arquivo);
            Assert.Equal("vínculo", File.ReadAllText(Path.Combine(pasta, "A1 - IFC", "A1-arquitetura.ifc")));
        }

        [Fact]
        public void PdfCombinadoAceitaNomesRepetidosAteHabilitarDwg()
        {
            var pedido = new PedidoPlotagem
            {
                Pasta = pasta, Pdf = true, CombinarPdf = true, NomePdf = "Conjunto",
                Itens = new List<ItemPlotagem>
                {
                    new ItemPlotagem { Arquivo = "Folha" }, new ItemPlotagem { Arquivo = "FOLHA" }
                }
            };
            pedido.Validar();
            pedido.Dwg = true;
            Assert.Throws<ArgumentException>(() => pedido.Validar());
        }

        [Fact]
        public void PastaInicialPriorizaDigitadaOuPastaDoModeloRvt()
        {
            string projeto = Directory.CreateDirectory(Path.Combine(pasta, "projeto")).FullName;
            string destino = Directory.CreateDirectory(Path.Combine(pasta, "saida")).FullName;
            string rvt = Path.Combine(projeto, "Modelo.rvt");

            Assert.Equal(projeto, ArquivosPlotagem.PastaInicial("", rvt));
            Assert.Equal(projeto, ArquivosPlotagem.PastaInicial("relativo", rvt));
            Assert.Equal(projeto, ArquivosPlotagem.PastaInicial(Path.Combine(projeto, "inexistente", "PDF"), null));
            Assert.Equal(destino, ArquivosPlotagem.PastaInicial(destino, rvt));
            Assert.Null(ArquivosPlotagem.PastaInicial("", "Autodesk Docs://Projeto/Modelo.rvt"));
            Assert.Null(ArquivosPlotagem.PastaInicial("   ", "   "));
        }
    }
}
