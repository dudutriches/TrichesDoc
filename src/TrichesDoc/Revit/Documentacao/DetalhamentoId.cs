using System;
using System.Linq.Expressions;
using Autodesk.Revit.DB;

namespace TrichesDoc.Revit.Documentacao
{
    internal static class DetalhamentoId
    {
        private static readonly Func<ElementId, long> Leitura = CriarLeitura();
        private static readonly Func<long, ElementId> Criacao = CriarConstrutor();

        internal static long Valor(ElementId id) => id == null ? -1 : Leitura(id);

        internal static ElementId DeValor(long valor) => Criacao(valor);

        private static Func<ElementId, long> CriarLeitura()
        {
            var tipo = typeof(ElementId);
            var propriedade = tipo.GetProperty("Value") ?? tipo.GetProperty("IntegerValue");
            var id = Expression.Parameter(tipo);
            var corpo = Expression.Convert(Expression.Property(id, propriedade), typeof(long));
            return Expression.Lambda<Func<ElementId, long>>(corpo, id).Compile();
        }

        private static Func<long, ElementId> CriarConstrutor()
        {
            var tipo = typeof(ElementId);
            var construtor = tipo.GetConstructor(new[] { typeof(long) }) ?? tipo.GetConstructor(new[] { typeof(int) });
            var valor = Expression.Parameter(typeof(long));
            var argumento = Expression.ConvertChecked(valor, construtor.GetParameters()[0].ParameterType);
            return Expression.Lambda<Func<long, ElementId>>(Expression.New(construtor, argumento), valor).Compile();
        }
    }
}
