using System.Windows.Controls;
using TrichesDoc.Janelas;

namespace TrichesDoc.Plotagem
{
    internal static class AjudaPlotter
    {
        internal static Button Pdf(Button botao) => AjudaContextual.Vincular(botao, "PDF combinado",
            "Reúne os itens marcados para PDF em um arquivo, na ordem da etapa Exportação.\n" +
            "Com “Gerar também os individuais”, três pranchas geram quatro PDFs. Sem combinar, cada prancha gera seu próprio PDF.", "CorPdf");

        internal static Button Mesclar(Button botao) => AjudaContextual.Vincular(botao, "Mesclar vistas no DWG",
            "Marque para incluir as vistas e os vínculos no próprio desenho. Se desmarcar, envie também as referências externas geradas.\n" +
            "Para incluir o logotipo do selo, ative a incorporação de imagens nas regras de DWG.", "CorDwg");

        internal static Button Dwg(Button botao) => AjudaContextual.Vincular(botao, "Configuração DWG",
            "Em PPCI, use “Cores da vista (RGB)” para manter as cores dos filtros.\n" +
            "No modo automático, a Plotter usa o Padrão UnMEP do projeto. Se ele faltar, usa o Padrão do Revit.", "CorDwg");

        internal static Button Incorporar() => AjudaContextual.Botao("Incorporar imagens",
            "Grava as imagens da prancha e do selo no DWG. O cliente precisa de um visualizador compatível com OLE para vê-las.\n" +
            "A exportação com imagens incorporadas exige o AutoCAD 2023 completo.", "CorDwg");

        internal static Button Processamento() => AjudaContextual.Botao("Processamento do PDF",
            "Desmarque “Usar os padrões gráficos do Revit” para ajustar o processamento, as cores e a resolução.\n" +
            "O modo vetorial mantém as linhas nítidas ao ampliar. Raster transforma a vista em imagem e pode gerar um PDF maior.", "CorPdf");
    }

    internal sealed partial class JanelaPlotter
    {
        private void ConfigurarAjuda()
        {
            AjudaPlotter.Pdf(Controle<Button>("AjudaPdf"));
            AjudaPlotter.Mesclar(Controle<Button>("AjudaMesclar"));
            AjudaPlotter.Dwg(Controle<Button>("AjudaDwg"));
            AjudaContextual.Vincular(Controle<Button>("AjudaFormatos"), "Formatos por item",
                "Marque as colunas de cada linha para escolher o que exportar. Uma folha pode gerar PDF e DWG, outra apenas PDF.\n" +
                "As opções disponíveis dependem do tipo de item e dos formatos escolhidos na etapa anterior.", "Texto");
            AjudaContextual.Vincular(Controle<Button>("AjudaIfc"), "IFC do projeto",
                "Gera um IFC do modelo completo, além dos arquivos das vistas 3D marcadas para IFC.\n" +
                "Com esta opção e duas vistas 3D marcadas, você recebe três arquivos IFC.", "CorIfc");
            AjudaContextual.Vincular(Controle<Button>("AjudaPerfil"), "Perfil de nomenclatura",
                "Para reutilizar um padrão, abra Configurações → Padrões de nome → Novo. Combine textos, separadores e parâmetros do Revit. Confira a prévia e salve.\n" +
                "Para digitar o padrão deste lote, escolha Modelo livre.", "Texto");
            AjudaContextual.Vincular(Controle<Button>("AjudaPadrao"), "Padrão de nome das pranchas",
                "No Modelo livre, {Número} usa o número da folha e {Nome} usa o título. O texto fora das chaves se repete em todas as pranchas.\n" +
                "POS-{Número} - {Nome} gera POS-H01 - Térreo para a folha H01.", "Texto");
            AjudaContextual.Vincular(Controle<Button>("AjudaOrdem"), "Ordem dos itens",
                "Arraste uma linha ou use Subir e Descer. A ordem das linhas define a sequência de páginas do PDF combinado.\n" +
                "Clique em Ordenar para alternar entre ordem crescente, decrescente e original.", "Texto");
        }
    }
}
