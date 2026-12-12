using System;
using System.IO;
using System.Windows.Media.Imaging;
using Autodesk.Revit.UI;
using TrichesDoc.Comandos;
using TrichesDoc.Core.Infra;
using TrichesDoc.Revit.Documentacao;

namespace TrichesDoc
{
    public sealed class App : IExternalApplication
    {
        public Result OnStartup(UIControlledApplication application)
        {
            Log.Configurar(Caminhos.PastaLogs);
            try
            {
                application.CreateRibbonTab("TrichesDoc");
                var detalhes = application.CreateRibbonPanel("TrichesDoc", "Detalhamento");
                var exportacao = application.CreateRibbonPanel("TrichesDoc", "Exportação");
                var comando = new PushButtonData("TrichesDoc.Detalhamento", "Detalhar\nAutomático",
                    typeof(App).Assembly.Location, typeof(DetalhamentoPadrao).FullName)
                {
                    ToolTip = "Identifica tubulações e prumadas de PPCI ou hidrossanitário na planta ativa.",
                    LargeImage = Icone("detalhar-automatico_32.png"),
                    Image = Icone("detalhar-automatico_16.png")
                };
                detalhes.AddItem(comando);
                exportacao.AddItem(new PushButtonData("TrichesDoc.Plotter", "Plotter",
                    typeof(App).Assembly.Location, typeof(Plotagem.ExportarFolhas).FullName)
                {
                    ToolTip = "Exporta folhas, vistas, tabelas e o modelo em PDF, DWG, IFC, imagens e Excel.",
                    LargeImage = Icone("plotter_32.png"),
                    Image = Icone("plotter_16.png")
                });
                application.ControlledApplication.DocumentChanged += MedicaoEtiquetas.AoAlterar;
                application.ControlledApplication.DocumentClosing += MedicaoEtiquetas.AoFechar;
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                Log.Erro("Falha ao criar a aba TrichesDoc.", ex);
                TaskDialog.Show("TrichesDoc", "Não foi possível criar a aba TrichesDoc.\n" + ex.Message);
                return Result.Failed;
            }
        }

        private static BitmapImage Icone(string nome)
        {
            var imagem = new BitmapImage(new Uri(Path.Combine(Caminhos.PastaVersao, "Icons", nome)));
            imagem.Freeze();
            return imagem;
        }

        public Result OnShutdown(UIControlledApplication application)
        {
            application.ControlledApplication.DocumentChanged -= MedicaoEtiquetas.AoAlterar;
            application.ControlledApplication.DocumentClosing -= MedicaoEtiquetas.AoFechar;
            return Result.Succeeded;
        }
    }
}
