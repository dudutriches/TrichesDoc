using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrichesDoc.Core.Infra;

namespace TrichesDoc.Core.Plotagem
{
    internal static class ConversaoDwg
    {
        internal static (string Candidato, IEnumerable<string> Imagens, bool Recuperado) Converter(
            string desenho, Func<string, string[]> executar, Action encerrar)
        {
            string nome = Path.GetFileName(desenho);
            for (int tentativa = 1; ; tentativa++)
            {
                // Um candidato por tentativa ao lado do original preserva as referências relativas.
                string novo = Path.Combine(Path.GetDirectoryName(desenho), Guid.NewGuid().ToString("N") + ".dwg");
                string[] recibo = executar(novo);
                if (recibo.FirstOrDefault() == "OK")
                {
                    if (!File.Exists(novo) || new FileInfo(novo).Length == 0)
                        throw new IOException("O AutoCAD não produziu o desenho verificado.");
                    if (tentativa == 2) Log.Info("Plotter: conversão recuperada em nova sessão do AutoCAD para " + nome);
                    return (novo, recibo.Skip(1), tentativa == 2);
                }

                bool perdida = recibo.FirstOrDefault() == "SESSAO_PERDIDA";
                if (perdida) encerrar();
                if (perdida && tentativa == 1)
                {
                    // Um arquivo parcial nunca deve entrar no conjunto publicado, mesmo após a recuperação.
                    File.Delete(novo);
                    Log.Info("Plotter: conexão com AutoCAD perdida em " + nome +
                        ". Repetindo uma vez em nova sessão. " + string.Join(Environment.NewLine, recibo.Skip(1)));
                    continue;
                }

                string motivo = recibo.Length > 1 ? recibo[1] : "O AutoCAD não confirmou a conversão.";
                string contexto = tentativa == 2 ? " após nova tentativa" : "";
                throw new IOException("Falha ao incorporar imagens em " + nome + contexto + ". " + motivo,
                    recibo.Length > 2 ? new InvalidOperationException(string.Join(Environment.NewLine, recibo.Skip(2))) : null);
            }
        }
    }
}
