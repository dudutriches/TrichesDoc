using System;
using System.Linq;
using System.Windows.Controls;
using Autodesk.Revit.DB;
using TrichesDoc.Core.Plotagem;

namespace TrichesDoc.Plotagem
{
    internal sealed partial class JanelaRegrasPlotter
    {
        private void PainelPdf(FormularioRegras form)
        {
            var pdf = _regras.Pdf;
            form.Titulo("Arquivos PDF");
            form.Escolha("Gerar", pdf.Modo, valor => pdf.Modo = valor,
                (SaidaPdf.Individuais,"PDFs individuais"), (SaidaPdf.Combinado,"PDF combinado"),
                (SaidaPdf.Ambos,"Individuais e combinado"));
            form.Titulo("Papel e escala");
            var papel = form.Escolha("Tamanho do papel", RegrasPdf.FormatosPapel, pdf.Papel, valor => pdf.Papel = valor,
                valor => valor == "Default" ? "Tamanho da prancha" : valor.Replace('_',' '));
            var manual = form.Grupo();
            manual.Escolha("Orientação", pdf.Orientacao, valor => pdf.Orientacao = valor,
                (OrientacaoPdf.Automatica,"Automática"), (OrientacaoPdf.Retrato,"Retrato"), (OrientacaoPdf.Paisagem,"Paisagem"));
            var posicionamento = manual.Escolha("Posição",pdf.Centralizar,valor => pdf.Centralizar = valor,
                (true,"Centro"), (false,"Canto inferior esquerdo"));
            var origem = manual.Grupo();
            origem.Decimal("Deslocamento horizontal (mm)",pdf.DeslocamentoXmm, valor => pdf.DeslocamentoXmm = valor);
            origem.Decimal("Deslocamento vertical (mm)",pdf.DeslocamentoYmm, valor => pdf.DeslocamentoYmm = valor);
            var escala = manual.Escolha("Escala",pdf.AjustarAPagina, valor => pdf.AjustarAPagina = valor,
                (true,"Ajustar à página"), (false,"Zoom percentual"));
            var zoom = manual.Inteiro("Zoom (%)",pdf.Zoom,valor => pdf.Zoom = valor);
            manual.Painel.IsEnabled = pdf.Papel != "Default";
            origem.Painel.IsEnabled = !pdf.Centralizar;
            zoom.IsEnabled = !pdf.AjustarAPagina;
            papel.SelectionChanged += (s,e) => manual.Painel.IsEnabled = pdf.Papel != "Default";
            posicionamento.SelectionChanged += (s,e) => origem.Painel.IsEnabled = !pdf.Centralizar;
            escala.SelectionChanged += (s,e) => zoom.IsEnabled = !pdf.AjustarAPagina;

            form.Titulo("Gráficos e qualidade");
            var padrao = form.Opcao("Usar os padrões gráficos do Revit", pdf.UsarGraficosDoRevit,
                valor => pdf.UsarGraficosDoRevit = valor, AjudaPlotter.Processamento());
            var graficos = form.Grupo();
            graficos.Painel.IsEnabled = !pdf.UsarGraficosDoRevit;
            padrao.Checked += (s,e) => graficos.Painel.IsEnabled = false;
            padrao.Unchecked += (s,e) => graficos.Painel.IsEnabled = true;
            graficos.Escolha("Processamento",pdf.Rasterizar,valor => pdf.Rasterizar = valor,
                (false,"Vetorial quando possível"), (true,"Raster"));
            graficos.Escolha("Cores",pdf.Cor,valor => pdf.Cor = valor,(CorPdf.Colorido,"Colorido"),
                (CorPdf.Cinza,"Escala de cinza"), (CorPdf.PretoEBranco,"Preto e branco"));
            graficos.Escolha("Resolução de saída",RegrasPdf.ResolucoesDisponiveis,pdf.Resolucao,valor => pdf.Resolucao = valor,valor => valor + " DPI");
            graficos.Escolha("Qualidade raster",pdf.QualidadeRaster,valor => pdf.QualidadeRaster = valor,
                (QualidadeRasterPdf.Baixa,"Baixa"), (QualidadeRasterPdf.Media,"Média"),
                (QualidadeRasterPdf.Alta,"Alta"), (QualidadeRasterPdf.Apresentacao,"Apresentação"));
            graficos.Opcao("Exibir vínculos em azul",pdf.LinksEmAzul,valor => pdf.LinksEmAzul = valor);
            graficos.Opcao("Ocultar planos de referência",pdf.OcultarPlanosReferencia,valor => pdf.OcultarPlanosReferencia = valor);
            graficos.Opcao("Ocultar identificadores de vistas sem referência",pdf.OcultarIdentificadores,valor => pdf.OcultarIdentificadores = valor);
            graficos.Opcao("Ocultar caixas de escopo",pdf.OcultarCaixasEscopo,valor => pdf.OcultarCaixasEscopo = valor);
            graficos.Opcao("Ocultar limites de recorte",pdf.OcultarRecortes,valor => pdf.OcultarRecortes = valor);
            graficos.Opcao("Substituir meios-tons por linhas finas",pdf.MeioTomLinhasFinas,valor => pdf.MeioTomLinhasFinas = valor);
            graficos.Opcao("Mascarar linhas coincidentes",pdf.MascararLinhas,valor => pdf.MascararLinhas = valor);
        }

        private void PainelDwg(FormularioRegras form)
        {
            var dwg = _regras.Dwg;
            var opcoes = new[] { OpcaoDwg.Automatica }.Concat(OpcaoDwg.Listar(_presetsDwg)).ToList();
            var selecao = dwg.Selecao;
            var inicial = opcoes.FirstOrDefault(o => o.CoresDaVista == selecao.CoresDaVista &&
                string.Equals(o.Preset, selecao.Preset, StringComparison.OrdinalIgnoreCase));
            bool ausente = !selecao.CoresDaVista && !string.IsNullOrEmpty(selecao.Preset) &&
                !string.Equals(inicial.Preset, selecao.Preset, StringComparison.OrdinalIgnoreCase);
            if (ausente)
            {
                inicial = selecao;
                opcoes.Insert(1, inicial);
            }
            form.Titulo("Exportação DWG");
            form.Escolha("Configuração DWG", opcoes, inicial, valor => dwg.Selecao = valor,
                rotulo: valor => ausente && valor.Equals(inicial) ? valor + " (ausente neste projeto)" : valor.ToString(),
                ajuda: AjudaPlotter.Dwg(new Button()));
            form.Opcao("Mesclar vistas e vínculos no DWG",dwg.MesclarVistas,valor => dwg.MesclarVistas = valor,
                AjudaPlotter.Mesclar(new Button()));
            form.Opcao("Incorporar imagens de pranchas e selos (AutoCAD 2023)",dwg.IncorporarImagens,valor => dwg.IncorporarImagens = valor,
                AjudaPlotter.Incorporar());
        }

        private void PainelImagem(FormularioRegras form)
        {
            var imagem = _regras.Imagem;
            form.Titulo("Dimensões da imagem");
            var modo = form.Escolha("Escala",imagem.AjustarAosPixels,valor => imagem.AjustarAosPixels = valor,
                (true,"Ajustar por pixels"), (false,"Zoom percentual"));
            var pixels = form.Grupo();
            pixels.Painel.IsEnabled = imagem.AjustarAosPixels;
            pixels.Inteiro("Dimensão (px)",imagem.Pixels,valor => imagem.Pixels = valor);
            pixels.Escolha("Eixo de ajuste",imagem.Vertical,valor => imagem.Vertical = valor,(false,"Horizontal"),(true,"Vertical"));
            var zoom = form.Inteiro("Zoom (%)",imagem.Zoom,valor => imagem.Zoom = valor);
            zoom.IsEnabled = !imagem.AjustarAosPixels;
            modo.SelectionChanged += (s,e) =>
            {
                pixels.Painel.IsEnabled = imagem.AjustarAosPixels;
                zoom.IsEnabled = !imagem.AjustarAosPixels;
            };
            form.Titulo("Formato e resolução");
            var formatos = Enum.GetValues(typeof(FormatoImagem)).Cast<FormatoImagem>();
            form.Escolha("Vistas de linhas e arame",formatos,imagem.Linhas,valor => imagem.Linhas = valor,NomeFormatoImagem);
            form.Escolha("Vistas sombreadas",formatos,imagem.Sombreadas,valor => imagem.Sombreadas = valor,NomeFormatoImagem);
            form.Escolha("Resolução",new[] {72,150,300,600},imagem.Dpi,valor => imagem.Dpi = valor,valor => valor + " DPI");
        }

        private static string NomeFormatoImagem(FormatoImagem valor)
        {
            switch (valor)
            {
                case FormatoImagem.JPEGPequeno: return "JPEG · arquivo pequeno";
                case FormatoImagem.JPEGMedio: return "JPEG · qualidade média";
                case FormatoImagem.JPEGAltaQualidade: return "JPEG · alta qualidade";
                default: return valor.ToString();
            }
        }

        private void PainelExcel(FormularioRegras form)
        {
            var excel = _regras.Excel;
            form.Titulo("Tabelas do Revit em Excel");
            form.Opcao("Incluir título da tabela",excel.Titulo,valor => excel.Titulo = valor);
            var cabecalhos = form.Opcao("Incluir cabeçalhos das colunas",excel.Cabecalhos,valor => excel.Cabecalhos = valor);
            var grupo = form.Grupo();
            grupo.Painel.IsEnabled = excel.Cabecalhos;
            cabecalhos.Checked += (s,e) => grupo.Painel.IsEnabled = true;
            cabecalhos.Unchecked += (s,e) => grupo.Painel.IsEnabled = false;
            var agrupar = grupo.Opcao("Agrupar colunas com prefixo comum",excel.AgruparColunas,valor => excel.AgruparColunas = valor);
            var separador = grupo.Grupo();
            separador.Painel.IsEnabled = excel.AgruparColunas;
            agrupar.Checked += (s,e) => separador.Painel.IsEnabled = true;
            agrupar.Unchecked += (s,e) => separador.Painel.IsEnabled = false;
            separador.Texto("Delimitador dos cabeçalhos", excel.Delimitador, valor => excel.Delimitador = valor);
        }

        private void PainelIfc(FormularioRegras form)
        {
            var ifc = _regras.Ifc;
            form.Titulo("Modelo IFC");
            if (_presetsIfc.Count != 0 || !string.IsNullOrWhiteSpace(ifc.NomeConfiguracao))
            {
                var nomes = new string[] { null }.Concat(_presetsIfc.Keys.OrderBy(n => n)).ToList();
                var inicial = _presetsIfc.Keys.FirstOrDefault(nome =>
                    string.Equals(nome, ifc.NomeConfiguracao, StringComparison.OrdinalIgnoreCase));
                if (inicial == null && !string.IsNullOrWhiteSpace(ifc.NomeConfiguracao))
                {
                    inicial = ifc.NomeConfiguracao;
                    nomes.Insert(1, inicial);
                }
                form.Escolha("Configuração de exportação",nomes,inicial,valor =>
                {
                    if (valor == null) { ifc.NomeConfiguracao = null; return; }
                    if (!_presetsIfc.TryGetValue(valor, out var preset)) { ifc.NomeConfiguracao = valor; return; }
                    _regras.Ifc = preset.Copiar();
                    _regras.Ifc.NomeConfiguracao = valor;
                    ConstruirPagina(FormatoPlotagem.Ifc);
                    MostrarFormato(FormatoPlotagem.Ifc);
                },valor => valor == null ? "Personalizada" : _presetsIfc.ContainsKey(valor) ? valor : valor + " (ausente neste projeto)");
            }
            var versao = form.Escolha("Versão",Enum.GetNames(typeof(IFCVersion)),ifc.Versao,valor => ifc.Versao = valor,
                valor => valor == "Default" ? "Padrão do Revit" : valor);
            var intercambio = form.Escolha("Requisito de intercâmbio",ifc.RequisitoIntercambio,valor => ifc.RequisitoIntercambio = valor,
                ("NotDefined","Geral"), ("Architecture","Arquitetura"), ("BuildingService","Instalações"), ("Structural","Estrutura"));
            intercambio.IsEnabled = ifc.Versao == "IFC4RV";
            versao.SelectionChanged += (s,e) => intercambio.IsEnabled = ifc.Versao == "IFC4RV";
            form.Escolha("Tipo de arquivo",ifc.Formato,valor => ifc.Formato = valor,(FormatoIfc.Ifc,"IFC"),
                (FormatoIfc.IfcXML,"IFC XML"), (FormatoIfc.IfcZIP,"IFC ZIP"), (FormatoIfc.IfcXMLZIP,"IFC XML ZIP"));
            form.Escolha("Limites de espaço",ifc.LimitesEspaco,valor => ifc.LimitesEspaco = valor,
                (0,"Nenhum"), (1,"Primeiro nível"), (2,"Segundo nível"));
            form.Opcao("Dividir paredes, colunas e dutos por nível",ifc.DividirPorNivel,valor => ifc.DividirPorNivel = valor);
            form.Titulo("Conteúdo");
            form.Opcao("Incluir elementos de aço",ifc.IncluirAco,valor => ifc.IncluirAco = valor);
            form.Opcao("Incluir elementos 2D",ifc.IncluirElementos2D,valor => ifc.IncluirElementos2D = valor);
            form.Opcao("Exportar modelos vinculados",ifc.IncluirVinculos,valor => ifc.IncluirVinculos = valor);
            form.Opcao("Incluir ambientes na vista",ifc.IncluirAmbientesNaVista,valor => ifc.IncluirAmbientesNaVista = valor);
            form.Titulo("Propriedades");
            form.Opcao("Propriedades do Revit",ifc.PropriedadesRevit,valor => ifc.PropriedadesRevit = valor);
            form.Opcao("Propriedades comuns IFC",ifc.PropriedadesIfc,valor => ifc.PropriedadesIfc = valor);
            form.Opcao("Quantidades base",ifc.Quantidades,valor => ifc.Quantidades = valor);
            form.Opcao("Tabelas como conjuntos de propriedades",ifc.TabelasComoPropriedades,valor => ifc.TabelasComoPropriedades = valor);
            form.Opcao("Limitar às tabelas específicas IFC",ifc.ApenasTabelasIfc,valor => ifc.ApenasTabelasIfc = valor);
            form.Texto("Arquivo de propriedades",ifc.ArquivoPropriedades,valor => ifc.ArquivoPropriedades = valor,true);
            form.Texto("Arquivo de mapeamento",ifc.ArquivoMapeamento,valor => ifc.ArquivoMapeamento = valor,true);
            form.Titulo("Geometria");
            form.Decimal("Nível de detalhe (0 a 1)",ifc.Detalhe,valor => ifc.Detalhe = valor);
            form.Opcao("Exportar partes como elementos",ifc.PartesComoElementos,valor => ifc.PartesComoElementos = valor);
            form.Opcao("Permitir representações sólidas mistas",ifc.SolidosMistos,valor => ifc.SolidosMistos = valor);
            form.Opcao("Usar geometria da vista",ifc.UsarGeometriaDaVista,valor => ifc.UsarGeometriaDaVista = valor);
            form.Opcao("Incluir elevação do terreno",ifc.ElevacaoDoTerreno,valor => ifc.ElevacaoDoTerreno = valor);
            form.Opcao("Exportar caixas delimitadoras",ifc.CaixaDelimitadora,valor => ifc.CaixaDelimitadora = valor);
            form.Opcao("Usar somente triangulação",ifc.ApenasTriangulacao,valor => ifc.ApenasTriangulacao = valor);
            form.Opcao("Usar família e tipo como referência",ifc.NomeFamiliaETipo,valor => ifc.NomeFamiliaETipo = valor);
            form.Opcao("Calcular volumes de ambientes pelos limites 2D",ifc.Limites2DParaVolume,valor => ifc.Limites2DParaVolume = valor);
            form.Opcao("Usar somente o nome do tipo em IFCType",ifc.ApenasNomeTipoIfc,valor => ifc.ApenasNomeTipoIfc = valor);
            form.Opcao("Usar o nome visível no Revit para a entidade IFC",ifc.NomeVisivelComoEntidade,valor => ifc.NomeVisivelComoEntidade = valor);
            form.Opcao("Gravar GUIDs IFC nos elementos do projeto após exportar",ifc.ArmazenarGuidsNoProjeto,valor => ifc.ArmazenarGuidsNoProjeto = valor);

            var cabecalho = form.SecaoRecolhivel("Cabeçalho do arquivo");
            cabecalho.Texto("Autor",ifc.Autor,valor => ifc.Autor = valor);
            cabecalho.Texto("E-mail",ifc.Email,valor => ifc.Email = valor);
            cabecalho.Texto("Organização",ifc.Organizacao,valor => ifc.Organizacao = valor);
            cabecalho.Texto("Autorização",ifc.Autorizacao,valor => ifc.Autorizacao = valor);
            cabecalho.Texto("Descrição do arquivo",ifc.Descricao,valor => ifc.Descricao = valor);

            var endereco = form.SecaoRecolhivel("Endereço do projeto · somente neste lote");
            var finalidadeInicial = string.IsNullOrWhiteSpace(ifc.FinalidadeEndereco) ? null : ifc.FinalidadeEndereco.Trim().ToUpperInvariant();
            var finalidade = endereco.Escolha("Finalidade",finalidadeInicial,valor => ifc.FinalidadeEndereco = valor,
                ((string)null,"Não especificada"),("OFFICE","Escritório"),("SITE","Terreno"),("HOME","Residência"),
                ("DISTRIBUTIONPOINT","Ponto de distribuição"),("USERDEFINED","Personalizada"));
            var personalizada = endereco.Grupo();
            personalizada.Painel.IsEnabled = finalidadeInicial == "USERDEFINED";
            finalidade.SelectionChanged += (s,e) => personalizada.Painel.IsEnabled = ifc.FinalidadeEndereco == "USERDEFINED";
            personalizada.Texto("Finalidade personalizada",ifc.FinalidadePersonalizada,valor => ifc.FinalidadePersonalizada = valor);
            endereco.Texto("Descrição do endereço",ifc.DescricaoEndereco,valor => ifc.DescricaoEndereco = valor);
            endereco.Texto("Endereço",ifc.Endereco,valor => ifc.Endereco = valor);
            endereco.Texto("Complemento",ifc.SegundaLinhaEndereco,valor => ifc.SegundaLinhaEndereco = valor);
            endereco.Texto("Localização interna",ifc.LocalInterno,valor => ifc.LocalInterno = valor);
            endereco.Texto("Caixa postal",ifc.CaixaPostal,valor => ifc.CaixaPostal = valor);
            endereco.Texto("Cidade",ifc.Cidade,valor => ifc.Cidade = valor);
            endereco.Texto("Estado",ifc.Estado,valor => ifc.Estado = valor);
            endereco.Texto("País",ifc.Pais,valor => ifc.Pais = valor);
            endereco.Texto("Código postal",ifc.CodigoPostal,valor => ifc.CodigoPostal = valor);
            endereco.Opcao("Atribuir endereço à edificação no IFC",ifc.EnderecoNoEdificio,valor => ifc.EnderecoNoEdificio = valor);
            endereco.Opcao("Atribuir endereço ao terreno no IFC",ifc.EnderecoNoTerreno,valor => ifc.EnderecoNoTerreno = valor);
            endereco.Opcao("Atualizar o endereço nas informações do projeto Revit após exportar",ifc.AtualizarEnderecoDoProjeto,valor => ifc.AtualizarEnderecoDoProjeto = valor);

            var classificacao = form.SecaoRecolhivel("Classificação");
            classificacao.Texto("Sistema de classificação",ifc.Classificacao,valor => ifc.Classificacao = valor);
            classificacao.Texto("Fonte",ifc.FonteClassificacao,valor => ifc.FonteClassificacao = valor);
            classificacao.Texto("Edição",ifc.EdicaoClassificacao,valor => ifc.EdicaoClassificacao = valor);
            classificacao.Data("Data da edição",ifc.DataEdicaoClassificacao,valor => ifc.DataEdicaoClassificacao = valor);
            classificacao.Texto("Local da documentação",ifc.LocalClassificacao,valor => ifc.LocalClassificacao = valor);
            classificacao.Texto("Parâmetro de classificação",ifc.CampoClassificacao,valor => ifc.CampoClassificacao = valor);
        }
    }
}
