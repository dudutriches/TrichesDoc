using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrichesDoc.Core.Plotagem;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public sealed class PerfilNomeTests
    {
        [Fact]
        public void CombinaTextoEParametrosSemInterpretarOValorDeUmParametroComoModelo()
        {
            var perfil = PerfilNome.Novo("POS");
            perfil.Campos.Insert(0, new CampoNome { Tipo = TipoCampoNome.Texto, Valor = "POS-" });
            var item = new ItemPlotagem { Nome = "{Número}: Planta", Numero = "01" };
            Assert.Equal("POS-01 - {Número}_ Planta", perfil.Formatar(item));
        }

        [Fact]
        public void OmiteParametrosAusentesESeparadoresNasPontasOuRepetidos()
        {
            var perfil = new PerfilNome
            {
                Campos = new List<CampoNome>
                {
                    new CampoNome { Tipo = TipoCampoNome.Separador, Valor = "-" },
                    new CampoNome { Tipo = TipoCampoNome.Folha, Valor = "Disciplina" },
                    new CampoNome { Tipo = TipoCampoNome.Separador, Valor = "-" },
                    new CampoNome { Tipo = TipoCampoNome.Projeto, Valor = "Código", Chave = "identificador" },
                    new CampoNome { Tipo = TipoCampoNome.Separador, Valor = "_" },
                    new CampoNome { Tipo = TipoCampoNome.Vista, Valor = "Parâmetro vazio" },
                    new CampoNome { Tipo = TipoCampoNome.Separador, Valor = " - " },
                    new CampoNome { Tipo = TipoCampoNome.Geral, Valor = "Nome" },
                    new CampoNome { Tipo = TipoCampoNome.Separador, Valor = "_" },
                }
            };
            Assert.Equal("TG - Térreo", perfil.Formatar(new ItemPlotagem { Nome = "Térreo" }, new ParametrosTeste()));
        }

        [Fact]
        public void PerfilPadraoComNumeroAusenteProduzApenasONome()
        {
            Assert.Equal("Vista norte", PerfilNome.Novo("Local").Formatar(new ItemPlotagem { Nome = "Vista norte" }));
        }

        [Fact]
        public void BibliotecaRejeitaAtivoInexistenteNomesRepetidosEPerfilSemCampos()
        {
            var perfil = PerfilNome.Novo("Projeto");
            var biblioteca = new BibliotecaPerfisNome { Perfis = new List<PerfilNome> { perfil }, AtivoId = Guid.NewGuid() };
            Assert.Throws<ArgumentException>(() => biblioteca.Validar());
            biblioteca.AtivoId = perfil.Id;
            Assert.Same(perfil, biblioteca.Ativo);
            biblioteca.Validar();
            biblioteca.Perfis.Add(PerfilNome.Novo(" PROJETO "));
            Assert.Throws<ArgumentException>(() => biblioteca.Validar());
            biblioteca.Perfis.RemoveAt(1);
            perfil.Campos.Clear();
            Assert.Throws<ArgumentException>(() => biblioteca.Validar());
        }

        [Theory]
        [InlineData("PPCI (Loja)", 1)]
        [InlineData("PPCI (1)", 1)]
        [InlineData("PPCI (02)", 1)]
        [InlineData("PPCI (2) final", 1)]
        [InlineData("PPCI ()", 1)]
        [InlineData("PPCI (2)", 0)]
        [InlineData("ppci (12)", 0)]
        public void ImportacaoSoReconheceOSufixoNumeradoDaPlotter(string existente, int quantidade)
        {
            var biblioteca = new BibliotecaPerfisNome();
            biblioteca.Perfis.Add(PerfilNome.Novo(existente));
            var lote = new[] { PerfilNome.Novo("PPCI") };
            Assert.Equal(quantidade, biblioteca.Importar(lote));
            Assert.Equal(0, biblioteca.Importar(lote));
            Assert.Equal(existente, biblioteca.Perfis[0].Nome);
            biblioteca.Validar();
        }

        [Fact]
        public void ExportaSelecaoImportaSemSobrescreverEConservaOArquivoAnteriorEmErro()
        {
            var a = PerfilNome.Novo("Edificação");
            string arquivo = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
            try
            {
                BibliotecaPerfisNome.Exportar(arquivo, new[] { a });
                string json = File.ReadAllText(arquivo);
                var lote = BibliotecaPerfisNome.LerArquivo(arquivo);
                Assert.Single(lote);
                Assert.Equal(a.Id, lote[0].Id);
                var biblioteca = new BibliotecaPerfisNome();
                Assert.Equal(1, biblioteca.Importar(lote));
                Assert.Equal(0, biblioteca.Importar(lote));
                lote[0].Campos.Insert(0, new CampoNome { Tipo = TipoCampoNome.Texto, Valor = "ED" });
                Assert.Equal(1, biblioteca.Importar(lote));
                Assert.Equal("Edificação (2)", biblioteca.Perfis[1].Nome);
                Assert.NotEqual(a.Id, biblioteca.Perfis[1].Id);
                Assert.Equal(0, biblioteca.Importar(lote));
                Assert.Throws<ArgumentException>(() => BibliotecaPerfisNome.Exportar(arquivo, Enumerable.Empty<PerfilNome>()));
                Assert.Equal(json, File.ReadAllText(arquivo));
                BibliotecaPerfisNome.Exportar(arquivo, biblioteca.Perfis.Skip(1));
                Assert.Equal(biblioteca.Perfis[1].Id, BibliotecaPerfisNome.LerArquivo(arquivo).Single().Id);
                File.WriteAllText(arquivo, "{}");
                Assert.Throws<ArgumentException>(() => BibliotecaPerfisNome.LerArquivo(arquivo));
            }
            finally { File.Delete(arquivo); }
        }

        private sealed class ParametrosTeste : IParametrosNome
        {
            public string Ler(ItemPlotagem item, CampoNome campo) =>
                campo.Tipo == TipoCampoNome.Projeto && campo.Chave == "identificador" ? "TG" : null;
            public List<CampoNome> Listar(TipoCampoNome origem, IReadOnlyList<ItemPlotagem> itens) =>
                new List<CampoNome>();
        }
    }
}
