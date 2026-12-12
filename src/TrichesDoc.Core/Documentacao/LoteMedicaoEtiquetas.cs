using System;
using System.Collections.Generic;
using System.Linq;

namespace TrichesDoc.Core.Documentacao
{
    internal sealed class MedidaTintaDetalhamento
    {
        internal MedidaTintaDetalhamento(long hostId, long tipoId, string texto, CaixaPapel nativa, CaixaPapel tinta)
        {
            HostId = hostId;
            TipoId = tipoId;
            Texto = texto;
            Nativa = nativa;
            Tinta = tinta;
        }

        internal long HostId { get; }
        internal long TipoId { get; }
        internal string Texto { get; }
        internal CaixaPapel Nativa { get; }
        internal CaixaPapel Tinta { get; }
    }

    /// <summary>Uma prévia de cada vez, apenas com valores. Os índices mantêm a ordem original dos pedidos.</summary>
    internal sealed class LoteMedicaoEtiquetas
    {
        internal const int Limite = 16;
        private readonly (Guid Documento, string Vista, int Escala) contexto;
        private readonly MedidaTintaDetalhamento[] medidas;

        internal LoteMedicaoEtiquetas((Guid Documento, string Vista, int Escala) contexto,
            IReadOnlyList<(long Host, long Tipo)> pedidos, LoteMedicaoEtiquetas anterior)
        {
            this.contexto = contexto;
            Total = pedidos.Count;
            medidas = new MedidaTintaDetalhamento[Math.Min(Limite, Total)];
            var pendentes = new List<int>();
            for (int i = 0; i < medidas.Length; i++)
            {
                var pedido = pedidos[i];
                if (anterior != null && anterior.contexto == contexto)
                    medidas[i] = anterior.medidas.FirstOrDefault(m => m != null &&
                        m.HostId == pedido.Host && m.TipoId == pedido.Tipo);
                if (medidas[i] == null) pendentes.Add(i);
            }
            Pendentes = pendentes;
        }

        internal Guid Documento => contexto.Documento;
        internal int Total { get; }
        internal int ForaDoLimite => Total - medidas.Length;
        internal int Reutilizadas => medidas.Length - Pendentes.Count;
        internal int Indisponiveis => medidas.Count(m => m == null);
        internal IReadOnlyList<int> Pendentes { get; }
        internal IReadOnlyList<MedidaTintaDetalhamento> Obtidas => medidas.Where(m => m != null).ToArray();
        internal void Registrar(int indice, MedidaTintaDetalhamento medida) => medidas[indice] = medida;
    }
}
