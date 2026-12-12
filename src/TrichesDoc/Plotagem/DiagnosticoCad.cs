using System;
using System.Diagnostics;
using System.Text;
using TrichesDoc.Core.Infra;

namespace TrichesDoc.Plotagem
{
    internal sealed class DiagnosticoCad
    {
        private readonly StringBuilder _fim = new StringBuilder();

        internal void Iniciar(Process processo)
        {
            processo.OutputDataReceived += Incluir;
            processo.ErrorDataReceived += Incluir;
            processo.Start();
            processo.BeginOutputReadLine();
            processo.BeginErrorReadLine();
        }

        private void Incluir(object remetente, DataReceivedEventArgs linha)
        {
            if (string.IsNullOrWhiteSpace(linha.Data)) return;
            lock (_fim)
            {
                _fim.AppendLine(linha.Data.Replace("\0", ""));
                if (_fim.Length > 4096) _fim.Remove(0, _fim.Length - 4096);
            }
        }

        internal void Registrar(Exception erro)
        {
            lock (_fim) Log.Erro("Saída final do AutoCAD Core Console" + Environment.NewLine + _fim, erro);
        }
    }
}
