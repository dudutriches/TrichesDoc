using System;
using System.IO;
using TrichesDoc.Core.Plotagem;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public class EnderecoIfcTests
    {
        [Fact]
        public void SalvarMantemEnderecoSoNoLoteECancelarEdicaoPreservaOriginal()
        {
            var arquivo = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var obraA = RegrasPlotter.Carregar(arquivo);
                obraA.Ifc.Endereco = "Rua das Acácias, 20";
                obraA.Ifc.Cidade = "Curitiba";
                obraA.Ifc.SegundaLinhaEndereco = "Sala 1";
                obraA.Ifc.AtualizarEnderecoDoProjeto = true;
                obraA.Ifc.IncluirVinculos = true;
                obraA.Salvar();

                var edicao = obraA.Copiar();
                Assert.True(edicao.Ifc.AtualizarEnderecoDoProjeto);
                Assert.Equal(string.Join(Environment.NewLine, "Rua das Acácias, 20", "Sala 1", "Curitiba"),
                    edicao.Ifc.EnderecoDoLote);
                edicao.Ifc.Cidade = "Outra cidade";
                Assert.Equal("Curitiba", obraA.Ifc.Cidade);
                Assert.DoesNotContain("Curitiba", File.ReadAllText(arquivo));

                var obraB = RegrasPlotter.Carregar(arquivo);
                Assert.Null(obraB.AvisoLeitura);
                Assert.Empty(obraB.Ifc.EnderecoDoLote);
                Assert.False(obraB.Ifc.AtualizarEnderecoDoProjeto);
                Assert.True(obraB.Ifc.IncluirVinculos);
                obraB.Ifc.AtualizarEnderecoDoProjeto = true;
                Assert.Throws<ArgumentException>(() => obraB.Ifc.Validar());
            }
            finally { File.Delete(arquivo); }
        }

        [Fact]
        public void ArquivoAntigoNaoImportaEnderecoNemAutorizacaoParaOutraObra()
        {
            string arquivo = Path.GetTempFileName();
            try
            {
                File.WriteAllText(arquivo, @"{""Ifc"":{""Endereco"":""Obra A"",""Estado"":""SC"",
                    ""FinalidadeEndereco"":""USERDEFINED"",""DescricaoEndereco"":""Privado"",
                    ""AtualizarEnderecoDoProjeto"":true,""IncluirVinculos"":true}}");
                var regras = RegrasPlotter.Carregar(arquivo);
                Assert.Null(regras.AvisoLeitura);
                Assert.Empty(regras.Ifc.EnderecoDoLote);
                Assert.Null(regras.Ifc.FinalidadeEndereco);
                Assert.Null(regras.Ifc.DescricaoEndereco);
                Assert.False(regras.Ifc.AtualizarEnderecoDoProjeto);
                Assert.True(regras.Ifc.IncluirVinculos);
                regras.Salvar();
                Assert.DoesNotContain("Obra A", File.ReadAllText(arquivo));
                Assert.DoesNotContain("AtualizarEnderecoDoProjeto", File.ReadAllText(arquivo));
            }
            finally { File.Delete(arquivo); }
        }

        [Fact]
        public void FinalidadeOuDescricaoSemCamposDeEnderecoSinalizaAlteracaoMasNaoAutorizaGravarNoProjeto()
        {
            var regras = new RegrasIfc
            {
                FinalidadeEndereco = "OFFICE",
                DescricaoEndereco = "Sede"
            };
            Assert.Empty(regras.EnderecoDoLote);
            Assert.True(regras.TemAlteracaoEndereco);
            regras.Validar(conferirArquivos: false);
            regras.AtualizarEnderecoDoProjeto = true;
            Assert.Throws<ArgumentException>(() => regras.Validar(conferirArquivos: false));
        }
    }
}
