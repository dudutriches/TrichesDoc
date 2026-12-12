using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TrichesDoc.Core.Infra;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    public class JsonArquivoTests
    {
        [Fact]
        public void IgnoraComentariosSemConverterDatas()
        {
            const string data = "2026-12-10T11:30:00Z";
            var valor = JsonArquivo.Analisar("/* início */ { // campo\n \"data\": \"" + data + "\" } // fim");
            Assert.Equal(JTokenType.String, valor["data"].Type);
            Assert.Equal(data, (string)valor["data"]);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("/* vazio */")]
        [InlineData("{} []")]
        [InlineData("{} texto")]
        public void ExigeExatamenteUmValor(string texto) =>
            Assert.Throws<JsonReaderException>(() => JsonArquivo.Analisar(texto));
    }
}
