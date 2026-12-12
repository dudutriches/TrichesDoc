#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using TrichesDoc.Core.Config;
using TrichesDoc.Core.Servicos;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public class FilaMensagensWebTests
    {
        private const string Aguardar = "{\"cmd\":\"aguardar\"}";
        private const string Pronto = "{\"cmd\":\"pronto\"}";
        private const string LerUm = "{\"cmd\":\"ler\",\"id\":1}";
        private const string LerDois = "{\"cmd\":\"ler\",\"id\":2}";
        private readonly TaskCompletionSource<ResultadoOperacao> _liberar =
            new TaskCompletionSource<ResultadoOperacao>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly RoteadorMensagens _roteador = new RoteadorMensagens();
        private readonly List<int> _leituras = new List<int>();

        public FilaMensagensWebTests()
        {
            _roteador.RegistrarAsync("aguardar", _ => _liberar.Task);
            _roteador.Registrar("ler", mensagem =>
            {
                int id = mensagem.Value<int>("id");
                _leituras.Add(id);
                return ResultadoOperacao.Sucesso(dados: id);
            });
        }

        [Fact]
        public async Task RajadaRespeitaAOrdemInclusiveDaCargaInicial()
        {
            var eventos = new List<int>();
            var fila = new FilaMensagensWeb(_roteador, new JObject { ["dados"] = 10 },
                resposta => eventos.Add(resposta.Value<int>("dados")), () => eventos.Add(-1));

            Task primeira = fila.ReceberAsync(Aguardar);
            Task segunda = fila.ReceberAsync(LerUm);
            Task carga = fila.ReceberAsync(Pronto);
            Task terceira = fila.ReceberAsync(LerDois);
            Assert.Empty(_leituras);
            Assert.Empty(eventos);

            _liberar.SetResult(ResultadoOperacao.Sucesso(dados: 0));
            await Task.WhenAll(primeira, segunda, carga, terceira);
            Assert.Equal(new[] { 1, 2 }, _leituras);
            Assert.Equal(new[] { 0, -1, 1, -1, 10, 2, -1 }, eventos);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task FecharDuranteOComandoOuAposARespostaDescartaPendencias(bool antesDaResposta)
        {
            int respostas = 0, consultas = 0;
            FilaMensagensWeb? fila = null;
            fila = new FilaMensagensWeb(_roteador, new JObject(), _ => respostas++, () =>
            {
                consultas++;
                fila?.Fechar();
            });

            Task primeira = fila.ReceberAsync(Aguardar);
            Task pendente = fila.ReceberAsync(LerUm);
            if (antesDaResposta) fila.Fechar();
            _liberar.SetResult(ResultadoOperacao.Sucesso());
            await Task.WhenAll(primeira, pendente);
            await fila.ReceberAsync(LerDois);
            await fila.ReceberAsync(Pronto);

            Assert.True(fila.Fechada);
            Assert.Empty(_leituras);
            Assert.Equal(antesDaResposta ? 0 : 1, respostas);
            Assert.Equal(respostas, consultas);
        }

        [Fact]
        public async Task FalhasNoComandoENoEnvioNaoBloqueiamAsProximasMensagens()
        {
            var resultados = new List<bool>();
            var fila = new FilaMensagensWeb(_roteador, new JObject(), resposta =>
            {
                resultados.Add(resposta.Value<bool>("ok"));
                if (resultados.Count == 1) throw new InvalidOperationException("Falha no envio.");
            }, () => { });

            Task primeira = fila.ReceberAsync(Aguardar);
            Task pendente = fila.ReceberAsync(LerUm);
            _liberar.SetException(new InvalidOperationException("Falha no comando."));
            await Task.WhenAll(primeira, pendente);
            await fila.ReceberAsync(LerDois);
            Assert.Equal(new[] { false, true, true }, resultados);
            Assert.Equal(new[] { 1, 2 }, _leituras);
        }
    }
}
