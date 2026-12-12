using System;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using TrichesDoc.Core.Config;
using TrichesDoc.Core.Servicos;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public class RoteadorMensagensTests
    {
        private const string Pedido = "{\"cmd\":\"ler\",\"id\":14}";
        private readonly RoteadorMensagens roteador = new RoteadorMensagens();

        [Theory]
        [InlineData(null, "inválida")]
        [InlineData("{", "inválida")]
        [InlineData("[]", "inválida")]
        [InlineData("{}", "cmd")]
        [InlineData("{\"cmd\":1}", "cmd")]
        [InlineData(Pedido, "desconhecido")]
        public async Task MensagemInvalidaRetornaMesmaFalhaNosDoisModos(string json, string detalhe)
        {
            var resposta = roteador.Despachar(json);
            Assert.False((bool)resposta["ok"]);
            Assert.Equal("resultado", (string)resposta["tipo"]);
            Assert.Contains(detalhe, (string)resposta["mensagem"]);
            Assert.True(JToken.DeepEquals(resposta, await roteador.DespacharAsync(json)));
        }

        [Fact]
        public async Task PrevaleceUltimoRegistroDoComando()
        {
            roteador.Registrar("ler", _ => ResultadoOperacao.Falha("anterior"));
            roteador.RegistrarAsync("ler", m => Task.FromResult(ResultadoOperacao.Sucesso("async", m["id"])));
            var resposta = await roteador.DespacharAsync(Pedido);
            Assert.True((bool)resposta["ok"]);
            Assert.Equal(14, (int)resposta["dados"]);
            roteador.Registrar("ler", _ => ResultadoOperacao.Sucesso("novo"));
            Assert.Equal("novo", (string)(await roteador.DespacharAsync(Pedido))["mensagem"]);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task TrataExcecaoENuloSemDerrubarAPagina(bool assincrono)
        {
            foreach (bool nulo in new[] { true, false })
            {
                if (assincrono)
                    roteador.RegistrarAsync("ler", _ => nulo ? Task.FromResult<ResultadoOperacao>(null)
                        : Task.FromException<ResultadoOperacao>(new Exception("teste")));
                else
                    roteador.Registrar("ler", _ => nulo ? null : throw new Exception("teste"));
                var resposta = await roteador.DespacharAsync(Pedido);
                Assert.False((bool)resposta["ok"]);
                Assert.Equal("ler", (string)resposta["cmd"]);
                Assert.Contains(nulo ? "não devolveu" : "teste", (string)resposta["mensagem"]);
            }
        }

        [Fact]
        public void PreservaErrosEDadosSemCompartilharObjetos()
        {
            var dados = new JObject { ["id"] = 8 };
            var resultado = ResultadoOperacao.Falha("inválido", new[] {
                new ErroCampo { Arquivo = "perfil", Campo = "nome", Mensagem = "vazio" } });
            resultado.Dados = dados;
            roteador.Registrar("ler", _ => resultado);
            var retorno = roteador.Despachar(Pedido);
            Assert.Equal("nome", (string)retorno["erros"][0]["Campo"]);
            Assert.True(JToken.DeepEquals(dados, retorno["dados"]));
            retorno["dados"]["id"] = 9;
            Assert.Equal(8, (int)dados["id"]);
        }
    }
}
