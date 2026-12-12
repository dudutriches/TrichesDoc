using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrichesDoc.Core.Plotagem;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public class PedidoPlotagemTests
    {
        private static PedidoPlotagem Pedido() => new PedidoPlotagem { Pasta = Path.GetTempPath() };

        [Fact]
        public void RecusaFilaVaziaSemFormatoOuPastaInexistente()
        {
            var p = Pedido();
            p.Pdf = true;
            Assert.Throws<ArgumentException>(() => p.Validar());
            p.Itens.Add(new ItemPlotagem { Arquivo = "Válido" });
            p.Pdf = false;
            Assert.Throws<ArgumentException>(() => p.Validar());
            p.Pdf = true;
            p.Pasta = Path.Combine(p.Pasta, Guid.NewGuid().ToString("N"));
            Assert.Throws<ArgumentException>(() => p.Validar());
        }

        [Theory]
        [InlineData("con")]
        [InlineData("LPT1.txt")]
        [InlineData("pasta/arquivo")]
        [InlineData("inválido?")]
        [InlineData(" ")]
        public void RecusaNomesInvalidosNaFolhaENoPdfCombinado(string nome)
        {
            var p = Pedido();
            p.Pdf = true;
            p.Itens.Add(new ItemPlotagem { Arquivo = nome });
            Assert.Throws<ArgumentException>(() => p.Validar());
            p.Itens[0].Arquivo = "Válido";
            p.CombinarPdf = true;
            p.NomePdf = nome;
            Assert.Throws<ArgumentException>(() => p.Validar());
        }

        [Fact]
        public void CombinadoUsaSoAsLinhasComPdfNaOrdemDaFila()
        {
            var p = Pedido();
            p.Pdf = p.Dwg = p.CombinarPdf = p.PdfIndividualTambem = true;
            p.NomePdf = "Conjunto";
            p.Itens.Add(new ItemPlotagem { Id = 9, Arquivo = "X", Formatos = FormatoPlotagem.Pdf });
            p.Itens.Add(new ItemPlotagem { Id = 3, Arquivo = "X", Formatos = FormatoPlotagem.Dwg });
            p.Itens.Add(new ItemPlotagem { Id = 1, Arquivo = "Y", Formatos = FormatoPlotagem.Pdf });
            p.Validar();
            var saidas = p.Planejar();
            Assert.Equal(new[] { 9, 1 }, saidas[0].Itens.Select(i => i.Id));
            Assert.Equal(new[] { "Conjunto", "X", "X", "Y" }, saidas.Select(s => s.Nome));
            p.NomePdf = "x";
            Assert.Throws<ArgumentException>(() => p.Validar());
        }

        [Fact]
        public void IfcDoProjetoFuncionaSemFolhasEUsaNomeProprio()
        {
            var p = Pedido();
            p.Ifc = p.IfcGlobal = true;
            p.NomeIfc = "Projeto";
            p.Validar();
            Assert.Empty(Assert.Single(p.Planejar()).Itens);
            p.Itens.Add(new ItemPlotagem { Id = 1, Arquivo = "PROJETO", Vista3D = true });
            Assert.Throws<ArgumentException>(() => p.Validar());
        }

        [Fact]
        public void SelecionaImagemEmFolhaIfcEm3DEExcelEmTabela()
        {
            var p = Pedido();
            p.Ifc = p.Imagem = p.Excel = true;
            p.Itens.Add(new ItemPlotagem { Tipo = "Folha", Arquivo = "Folha" });
            p.Itens.Add(new ItemPlotagem { Tipo = "Vista", Arquivo = "Planta", Formatos = FormatoPlotagem.Ifc });
            p.Itens.Add(new ItemPlotagem { Tipo = "Vista", Arquivo = "Coordenação", Vista3D = true, Formatos = FormatoPlotagem.Ifc });
            p.Itens.Add(new ItemPlotagem { Tipo = "Tabela", Arquivo = "Quantitativo", Imprimivel = false });
            p.Validar();
            Assert.Equal(new[] { FormatoPlotagem.Imagem, FormatoPlotagem.Ifc, FormatoPlotagem.Excel },
                p.Planejar().Select(s => s.Formato));
        }

        [Fact]
        public void ExcluirTodosOsFormatosImpedeFilaVazia()
        {
            var p = Pedido();
            p.Dwg = true;
            p.Itens.Add(new ItemPlotagem { Arquivo = "Folha", Formatos = FormatoPlotagem.Nenhum });
            Assert.Throws<ArgumentException>(() => p.Validar());
        }

        [Fact]
        public void DirecionaPdfEDwgParaSubpastasExistentesSemCriarNovas()
        {
            string raiz = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "plotter-sub-" + Guid.NewGuid().ToString("N"))).FullName;
            try
            {
                Directory.CreateDirectory(Path.Combine(raiz, "pdf"));
                File.WriteAllText(Path.Combine(raiz, "DWG"), "arquivo");
                Assert.Equal("pdf", PedidoPlotagem.SubpastaFormato(raiz, FormatoPlotagem.Pdf));
                Assert.Null(PedidoPlotagem.SubpastaFormato(raiz, FormatoPlotagem.Dwg));
                Assert.Null(PedidoPlotagem.SubpastaFormato(raiz, FormatoPlotagem.Ifc));

                File.Delete(Path.Combine(raiz, "DWG"));
                Directory.CreateDirectory(Path.Combine(raiz, "DWG"));
                var pedido = new PedidoPlotagem { Pasta = raiz, UsarSubpastas = true };
                Assert.Equal("pdf", pedido.SubpastaDestino(FormatoPlotagem.Pdf));
                Assert.Equal("DWG", pedido.SubpastaDestino(FormatoPlotagem.Dwg));
                Assert.Null(pedido.SubpastaDestino(FormatoPlotagem.Excel));
                Assert.Null(pedido.SubpastaDestino(FormatoPlotagem.Imagem));

                pedido.UsarSubpastas = false;
                Assert.Null(pedido.SubpastaDestino(FormatoPlotagem.Pdf));
                Assert.Null(pedido.SubpastaDestino(FormatoPlotagem.Dwg));
            }
            finally { Directory.Delete(raiz, true); }
        }
    }
}
