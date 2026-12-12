using System;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using TrichesDoc.Core.Config;
using TrichesDoc.Core.Servicos;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public class JanelaWebTests
    {
        [Fact]
        public async Task JanelasDoMesmoPerfilAguardamUmaLimpezaPorSessao()
        {
            var cache = new LimpezaCacheWeb();
            var concluir = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            int chamadas = 0;
            Task Limpar() { chamadas++; return concluir.Task; }

            Task primeira = cache.ExecutarAsync("perfil", Limpar);
            Task segunda = cache.ExecutarAsync("PERFIL", Limpar);
            Assert.False(segunda.IsCompleted);
            concluir.SetResult(true);
            await Task.WhenAll(primeira, segunda);
            await cache.ExecutarAsync("perfil", Limpar);
            Assert.Equal(1, chamadas);
            await cache.ExecutarAsync("outro", Limpar);
            Assert.Equal(2, chamadas);
        }

        [Fact]
        public async Task NovaJanelaTentaLimparNovamenteAposFalha()
        {
            var cache = new LimpezaCacheWeb();
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                cache.ExecutarAsync("perfil", () => Task.FromException(new InvalidOperationException())));
            bool executou = false;
            await cache.ExecutarAsync("perfil", () => { executou = true; return Task.CompletedTask; });
            Assert.True(executou);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task ManipuladorRecebeOMesmoObjetoLidoPelaJanela(bool assincrono)
        {
            var roteador = new RoteadorMensagens();
            var mensagem = RoteadorMensagens.LerMensagem("{\"cmd\":\"ler\",\"valor\":\"2026-12-12T08:30:00\"}");
            JObject recebido = null;
            ResultadoOperacao Ler(JObject dados)
            {
                recebido = dados;
                return ResultadoOperacao.Sucesso();
            }
            if (assincrono) roteador.RegistrarAsync("ler", dados => Task.FromResult(Ler(dados)));
            else roteador.Registrar("ler", Ler);

            var resposta = await roteador.DespacharLidaAsync(mensagem);
            Assert.True((bool)resposta["ok"]);
            Assert.Same(mensagem.Dados, recebido);
            Assert.Equal(JTokenType.String, recebido["valor"].Type);
        }

        [Fact]
        public async Task ProntoExigeUmaMensagemInteiraValida()
        {
            const string pronto = "{\"cmd\":\"pronto\"}";
            Assert.Equal("pronto", RoteadorMensagens.LerMensagem(pronto).Comando);
            var invalida = RoteadorMensagens.LerMensagem(pronto + "{}");
            Assert.Null(invalida.Comando);
            var resposta = await new RoteadorMensagens().DespacharLidaAsync(invalida);
            Assert.Same(invalida.Erro, resposta);
            Assert.False((bool)resposta["ok"]);
        }
    }
}
