#nullable enable
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using TrichesDoc.Core.Infra;

namespace TrichesDoc.Core.Servicos
{
    /// <summary>Uma fila por janela. Receber, responder e fechar usam o mesmo Dispatcher.</summary>
    internal sealed class FilaMensagensWeb
    {
        private readonly Queue<string> _pendentes = new Queue<string>();
        private readonly RoteadorMensagens _roteador;
        private readonly JObject _cargaInicial;
        private readonly Action<JObject> _enviar;
        private readonly Action _aposResposta;
        private bool _processando;

        internal FilaMensagensWeb(RoteadorMensagens roteador, JObject cargaInicial,
            Action<JObject> enviar, Action aposResposta)
        {
            _roteador = roteador ?? throw new ArgumentNullException(nameof(roteador));
            _cargaInicial = cargaInicial;
            _enviar = enviar;
            _aposResposta = aposResposta;
        }

        internal bool Fechada { get; private set; }

        internal void Fechar()
        {
            Fechada = true;
            _pendentes.Clear();
        }

        // Só a primeira chamada drena a fila. As demais apenas registram a chegada,
        // inclusive quando um comando abre uma janela modal e o Dispatcher volta a processar eventos.
        internal async Task ReceberAsync(string json)
        {
            if (Fechada) return;
            _pendentes.Enqueue(json);
            if (_processando) return;
            _processando = true;
            try
            {
                while (_pendentes.Count > 0)
                {
                    try
                    {
                        var mensagem = RoteadorMensagens.LerMensagem(_pendentes.Dequeue());
                        if (mensagem.Comando == "pronto")
                        {
                            _enviar(_cargaInicial);
                            continue;
                        }
                        JObject resposta = await _roteador.DespacharLidaAsync(mensagem);
                        if (Fechada) return;
                        _enviar(resposta);
                        if (!Fechada) _aposResposta();
                    }
                    catch (Exception ex)
                    {
                        Log.Erro("Falha ao tratar a mensagem da página.", ex);
                    }
                }
            }
            finally { _processando = false; }
        }
    }
}
