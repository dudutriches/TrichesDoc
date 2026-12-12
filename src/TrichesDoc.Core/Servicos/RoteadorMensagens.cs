using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TrichesDoc.Core.Config;
using TrichesDoc.Core.Infra;

namespace TrichesDoc.Core.Servicos
{
    /// <summary>
    /// Recebe o JSON de cada mensagem da página (um objeto com "cmd" e os campos do comando), chama o manipulador registrado
    /// para o comando e devolve sempre {"tipo":"resultado","cmd","ok","mensagem","erros","dados"}.
    /// JSON inválido, mensagem sem "cmd", comando desconhecido, manipulador que lança exceção ou que
    /// devolve null viram ok = false: nunca uma exceção para quem chamou.
    /// </summary>
    public sealed class RoteadorMensagens
    {
        private readonly Dictionary<string, Func<JObject, ResultadoOperacao>> _manipuladores =
            new Dictionary<string, Func<JObject, ResultadoOperacao>>(StringComparer.Ordinal);
        private readonly Dictionary<string, Func<JObject, Task<ResultadoOperacao>>> _assincronos =
            new Dictionary<string, Func<JObject, Task<ResultadoOperacao>>>(StringComparer.Ordinal);

        /// <summary>Associa um comando a um manipulador; registrar o mesmo comando de novo substitui o anterior.</summary>
        public void Registrar(string cmd, Func<JObject, ResultadoOperacao> manipulador)
        {
            if (string.IsNullOrWhiteSpace(cmd))
                throw new ArgumentException("Informe o nome do comando.", nameof(cmd));
            _manipuladores[cmd] = manipulador ?? throw new ArgumentNullException(nameof(manipulador));
            _assincronos.Remove(cmd);
        }

        /// <summary>Registra operações que aguardam arquivos ou WebView; não bloqueia a thread da janela.</summary>
        public void RegistrarAsync(string cmd, Func<JObject, Task<ResultadoOperacao>> manipulador)
        {
            if (string.IsNullOrWhiteSpace(cmd)) throw new ArgumentException("Informe o nome do comando.", nameof(cmd));
            _assincronos[cmd] = manipulador ?? throw new ArgumentNullException(nameof(manipulador));
            _manipuladores.Remove(cmd);
        }

        public Task<JObject> DespacharAsync(string json) => DespacharLidaAsync(LerMensagem(json));

        public JObject Despachar(string json) => Despachar(LerMensagem(json));

        // A janela também usa o comando para reconhecer "pronto", sem reler o JSON.
        internal readonly struct Mensagem
        {
            internal readonly string Comando;
            internal readonly JObject Dados;
            internal readonly JObject Erro;

            internal Mensagem(string comando, JObject dados, JObject erro) =>
                (Comando, Dados, Erro) = (comando, dados, erro);
        }

        internal static Mensagem LerMensagem(string json)
        {
            try
            {
                if (!(JsonArquivo.Analisar(json) is JObject dados))
                    throw new JsonReaderException("A mensagem não é um objeto JSON.");

                JToken token = dados["cmd"];
                string cmd = token?.Type == JTokenType.String ? (string)token : null;
                if (string.IsNullOrWhiteSpace(cmd))
                    return new Mensagem(null, null, Resposta("", ResultadoOperacao.Falha("Mensagem sem o campo \"cmd\".")));
                return new Mensagem(cmd, dados, null);
            }
            catch (JsonException ex)
            {
                Log.Erro("Mensagem inválida recebida da página.", ex);
                return new Mensagem(null, null, Resposta("", ResultadoOperacao.Falha("Mensagem inválida: " + ex.Message)));
            }
        }

        internal async Task<JObject> DespacharLidaAsync(Mensagem mensagem)
        {
            string cmd = mensagem.Comando;
            if (mensagem.Erro != null || !_assincronos.TryGetValue(cmd, out var manipulador))
                return Despachar(mensagem);
            try
            {
                ResultadoOperacao resultado = await manipulador(mensagem.Dados);
                return Resposta(cmd, resultado ?? ResultadoOperacao.Falha($"O comando {cmd} não devolveu resultado."));
            }
            catch (Exception ex) { return Resposta(cmd, FalhaDoManipulador(cmd, ex)); }
        }

        private JObject Despachar(Mensagem mensagem)
        {
            if (mensagem.Erro != null) return mensagem.Erro;
            string cmd = mensagem.Comando;
            if (!_manipuladores.TryGetValue(cmd, out Func<JObject, ResultadoOperacao> manipulador))
                return Resposta(cmd, ResultadoOperacao.Falha("Comando desconhecido: " + cmd));

            ResultadoOperacao resultado;
            try
            {
                resultado = manipulador(mensagem.Dados)
                    ?? ResultadoOperacao.Falha($"O comando {cmd} não devolveu resultado.");
            }
            catch (Exception ex)
            {
                resultado = FalhaDoManipulador(cmd, ex);
            }
            return Resposta(cmd, resultado);
        }

        private static ResultadoOperacao FalhaDoManipulador(string cmd, Exception ex)
        {
            Log.Erro($"Erro ao executar o comando {cmd}.", ex);
            string log = Log.ArquivoDeHoje;
            return ResultadoOperacao.Falha($"Erro ao executar \"{cmd}\": {ex.Message}"
                + (log == null ? "" : " Detalhes no log: " + log));
        }

        private static JObject Resposta(string cmd, ResultadoOperacao resultado)
        {
            var erros = new JArray();
            foreach (ErroCampo erro in resultado.Erros ?? new List<ErroCampo>())
            {
                erros.Add(new JObject
                {
                    ["Arquivo"] = erro.Arquivo,
                    ["Campo"] = erro.Campo,
                    ["Mensagem"] = erro.Mensagem
                });
            }

            return new JObject
            {
                ["tipo"] = "resultado",
                ["cmd"] = cmd,
                ["ok"] = resultado.Ok,
                ["mensagem"] = resultado.Mensagem ?? "",
                ["erros"] = erros,
                ["dados"] = resultado.Dados?.DeepClone() ?? JValue.CreateNull()
            };
        }
    }
}
