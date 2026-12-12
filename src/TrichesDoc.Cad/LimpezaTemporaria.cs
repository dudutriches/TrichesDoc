using System;
using System.IO;
using System.Threading;

namespace TrichesDoc.Cad
{
    internal static class LimpezaTemporaria
    {
        // A publicação inclui toda a árvore do DWG. DXFs e recortes ficam fora dela mesmo se a limpeza falhar.
        internal static string CriarPasta(string lote) =>
            Directory.CreateDirectory(Path.Combine(lote ?? Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;

        internal static void Arquivo(string caminho) => Tentar(() => File.Delete(caminho));
        internal static void Pasta(string caminho) => Tentar(() => Directory.Delete(caminho, true));

        // O AutoCAD pode demorar para liberar uma imagem. O diagnóstico da conversão tem prioridade.
        private static void Tentar(Action limpar)
        {
            for (int tentativa = 1; ; tentativa++)
            {
                try { limpar(); return; }
                catch (DirectoryNotFoundException) { return; }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    if (tentativa == 3)
                    {
                        Console.Error.WriteLine("TrichesDoc CAD: falha na limpeza de temporários. " + ex.Message);
                        return;
                    }
                    Thread.Sleep(100);
                }
            }
        }
    }
}
