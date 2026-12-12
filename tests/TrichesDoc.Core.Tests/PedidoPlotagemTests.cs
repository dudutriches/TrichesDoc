using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrichesDoc.Plotagem;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public class PedidoPlotagemTests
    {
        private static PedidoPlotagem Pedido() => new PedidoPlotagem { Pasta = Path.GetTempPath() };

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
    }
}
