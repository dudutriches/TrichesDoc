using System;
using System.IO;
using System.Linq;
using System.Text;
using TrichesDoc.Core.Infra;
using Xunit;

namespace TrichesDoc.Core.Tests
{
    [CollectionDefinition("Log global", DisableParallelization = true)]
    public class ColecaoLog { }

    [Collection("Log global")]
    public class LogTests
    {
        [Fact]
        public void GravaUtf8SemBomEDesligaComConfiguracaoNula()
        {
            string pasta = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            try
            {
                Log.Configurar(pasta);
                Log.Info("Medição de água");
                Log.Erro("Falha", new IOException("bloqueado"));
                Log.Configurar(null);
                Log.Info("ignorar");
                Assert.Null(Log.ArquivoDeHoje);
                var arquivos = Directory.GetFiles(pasta, "*.log");
                var texto = string.Concat(arquivos.Select(a => new UTF8Encoding(false, true).GetString(File.ReadAllBytes(a))));
                Assert.DoesNotContain("\uFEFF", texto, StringComparison.Ordinal);
                Assert.Contains("[INFO] Medição de água", texto);
                Assert.Contains("[ERRO] Falha", texto);
                Assert.Contains("bloqueado", texto);
                Assert.DoesNotContain("ignorar", texto);
            }
            finally
            {
                Log.Configurar(null);
                if (Directory.Exists(pasta)) Directory.Delete(pasta, true);
            }
        }
    }
}
