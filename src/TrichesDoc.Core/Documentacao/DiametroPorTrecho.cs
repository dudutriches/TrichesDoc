using System.Collections.Generic;
using System.Linq;

namespace TrichesDoc.Core.Documentacao
{
    public static class DiametroPorTrecho
    {
        public static (IReadOnlyList<long> Proprios, IReadOnlyList<long> Reserva) Separar(
            IEnumerable<(long Id, double ProjetadoMm, double ComprimentoM)> alvos, ICollection<long> cobertos, double curtoMm)
        {
            var ordenados = alvos.Where(alvo => !cobertos.Contains(alvo.Id))
                .OrderByDescending(alvo => alvo.ComprimentoM).ThenBy(alvo => alvo.Id).ToArray();
            return (ordenados.Where(alvo => alvo.ProjetadoMm >= curtoMm).Select(alvo => alvo.Id).ToArray(),
                ordenados.Where(alvo => alvo.ProjetadoMm < curtoMm).Select(alvo => alvo.Id).ToArray());
        }
    }
}
