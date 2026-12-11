using Autodesk.Revit.UI;
using TrichesDoc.Core.Infra;

namespace TrichesDoc.Janelas
{
    internal static class Dialogos
    {
        internal static void Aviso(string mensagem) => TaskDialog.Show("TrichesDoc", mensagem);

        internal static void Erro(string titulo, string mensagem)
        {
            new TaskDialog(titulo)
            {
                TitleAutoPrefix = false,
                MainInstruction = mensagem,
                MainIcon = TaskDialogIcon.TaskDialogIconWarning,
                FooterText = Log.ArquivoDeHoje
            }.Show();
        }
    }
}
