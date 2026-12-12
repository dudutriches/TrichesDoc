using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace TrichesDoc.Core.Servicos
{
    /// <summary>Compartilha a limpeza entre janelas sem guardar referências a objetos do WebView2.</summary>
    internal sealed class LimpezaCacheWeb
    {
        private readonly SemaphoreSlim _trava = new SemaphoreSlim(1, 1);
        private readonly HashSet<string> _perfisLimpos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal async Task ExecutarAsync(string perfil, Func<Task> limpar)
        {
            await _trava.WaitAsync();
            try
            {
                if (_perfisLimpos.Contains(perfil)) return;
                // Manter o contexto da janela e só marcar o perfil em caso de sucesso.
                await limpar();
                _perfisLimpos.Add(perfil);
            }
            finally { _trava.Release(); }
        }
    }
}
