using System;
using System.Globalization;
using System.IO;
using System.IO.Packaging;
using System.Linq;
using System.Xml;
using TrichesDoc.Core.Plotagem;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public sealed class PlanilhaPlotterTests
    {
        private const string Relacao = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private const string Planilha = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

        [Fact]
        public void ConverteNumeroLocalEPreservaCodigosEUnidades()
        {
            var anterior = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
                var folha = GravarELer(new[] { "Código", "Vazão", "Diâmetro" }, new[] { "001", "2,5", "50 mm" },
                    new RegrasExcel { Titulo = false, AgruparColunas = true });
                Assert.Equal("Código", Celula(folha, "A1").InnerText);
                Assert.Equal("inlineStr", Celula(folha, "A2").GetAttribute("t"));
                Assert.Equal("001", Celula(folha, "A2").InnerText);
                Assert.Equal("2.5", Celula(folha, "B2")["v", Planilha].InnerText);
                Assert.Equal("50 mm", Celula(folha, "C2").InnerText);
                Assert.Empty(folha.GetElementsByTagName("mergeCell", Planilha));
            }
            finally { CultureInfo.CurrentCulture = anterior; }
        }

        [Fact]
        public void MesclaTituloEApenasGruposContiguosComDelimitadorPersonalizado()
        {
            var folha = GravarELer(new[] { "Rede | DN", "Rede | Vazão", "Tipo", "Rede | Material" },
                new[] { "50", "12", "Água", "Aço" }, new RegrasExcel { AgruparColunas = true, Delimitador = " | " });
            Assert.Equal(new[] { "A1:D1", "A2:B2" }, folha.GetElementsByTagName("mergeCell", Planilha)
                .Cast<XmlElement>().Select(m => m.GetAttribute("ref")));
            Assert.Equal("Rede", Celula(folha, "A2").InnerText);
            Assert.Equal("Rede", Celula(folha, "D2").InnerText);
            Assert.Equal("Vazão", Celula(folha, "B3").InnerText);
            Assert.Equal("Tipo", Celula(folha, "C3").InnerText);
            Assert.Equal("Aço", Celula(folha, "D4").InnerText);
        }

        [Fact]
        public void RemoveSomenteCaracteresInvalidosDoTituloCabecalhoEDados()
        {
            const string valido = " Ø 50 < 60 & Ação\t\r\n\U0001F7E2 ";
            var folha = GravarELer(new[] { "Vaz\u000bão", "Descrição", "Id" },
                new[] { "\u0001\u0008\u000c\u001f", "\ud800" + valido + "\udc00\ufffe\uffff", "00\u00002" },
                new RegrasExcel(), "P\u0000PCI");
            Assert.Equal("PPCI", Celula(folha, "A1").InnerText);
            Assert.Equal("Vazão", Celula(folha, "A2").InnerText);
            Assert.DoesNotContain(folha.GetElementsByTagName("c", Planilha).Cast<XmlElement>(), c => c.GetAttribute("r") == "A3");
            Assert.Equal(valido, Celula(folha, "B3").InnerText);
            Assert.Equal("002", Celula(folha, "C3").InnerText);
        }

        [Fact]
        public void AplicaLimiteDeTextoAposLimpezaEIndicaACelulaQueExcedeu()
        {
            var regras = new RegrasExcel { Cabecalhos = false, Titulo = false };
            string limite = new string('a', 32767);
            var folha = GravarELer(Array.Empty<string>(), new[] { limite + "\u000b" }, regras);
            Assert.Equal(limite, Celula(folha, "A1").InnerText);
            var erro = Assert.Throws<InvalidDataException>(() =>
                GravarELer(Array.Empty<string>(), new[] { null, limite + "b" }, regras));
            Assert.Contains("B1", erro.Message);
        }

        [Fact]
        public void ValidaUltimaLinhaEColunaInclusiveNaMesclagemSemCabecalhos()
        {
            PlanilhaPlotter.ValidarDimensoes(1048576, 16384);
            Assert.Throws<InvalidDataException>(() => PlanilhaPlotter.ValidarDimensoes(1048577, 1));
            var regras = new RegrasExcel { Cabecalhos = false };
            var folha = GravarELer(new string[16384], Array.Empty<string>(), regras);
            Assert.Equal("A1:XFD1", ((XmlElement)folha.GetElementsByTagName("mergeCell", Planilha)[0]).GetAttribute("ref"));
            Assert.Throws<InvalidDataException>(() => GravarELer(new string[16385], Array.Empty<string>(), regras));
            Assert.Throws<InvalidDataException>(() => GravarELer(new[] { "Id" }, new string[16385], regras));
        }

        private static XmlElement Celula(XmlDocument folha, string endereco) =>
            folha.GetElementsByTagName("c", Planilha).Cast<XmlElement>().Single(c => c.GetAttribute("r") == endereco);

        private static XmlDocument GravarELer(string[] cabecalhos, string[] valores, RegrasExcel regras, string titulo = "Tabela")
        {
            string caminho = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xlsx");
            try
            {
                PlanilhaPlotter.Gravar(caminho, titulo, cabecalhos, new[] { valores }, regras);
                using (var pacote = Package.Open(caminho, FileMode.Open, FileAccess.Read))
                {
                    var raiz = Assert.Single(pacote.GetRelationshipsByType(Relacao + "/officeDocument"));
                    var livro = pacote.GetPart(raiz.TargetUri);
                    var aba = (XmlElement)LerXml(livro).GetElementsByTagName("sheet", Planilha)[0];
                    var rel = livro.GetRelationship(aba.GetAttribute("id", Relacao));
                    Assert.Equal(Relacao + "/worksheet", rel.RelationshipType);
                    return LerXml(pacote.GetPart(PackUriHelper.ResolvePartUri(livro.Uri, rel.TargetUri)));
                }
            }
            finally { File.Delete(caminho); }
        }

        private static XmlDocument LerXml(PackagePart parte)
        {
            var doc = new XmlDocument { XmlResolver = null };
            using (var fluxo = parte.GetStream(FileMode.Open, FileAccess.Read)) doc.Load(fluxo);
            return doc;
        }
    }
}
