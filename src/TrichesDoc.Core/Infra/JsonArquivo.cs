using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TrichesDoc.Core.Infra
{
    internal static class JsonArquivo
    {
        /// <summary>
        /// Converte texto em valor JSON. Textos com formato de data continuam texto (DateParseHandling.None) e
        /// comentários // e /* */ são aceitos e descartados. JsonReaderException (com linha e posição) se o texto
        /// for vazio, inválido ou tiver conteúdo depois do valor. O chamador confere o tipo do valor devolvido.
        /// </summary>
        public static JToken Analisar(string texto)
        {
            using (var leitor = new JsonTextReader(new StringReader(texto ?? string.Empty)) { DateParseHandling = DateParseHandling.None })
            {
                JToken token = JToken.ReadFrom(leitor, new JsonLoadSettings { CommentHandling = CommentHandling.Ignore });
                while (leitor.Read())
                {
                    if (leitor.TokenType != JsonToken.Comment)
                        throw new JsonReaderException("Há conteúdo depois do valor JSON.");
                }
                return token;
            }
        }

    }
}
