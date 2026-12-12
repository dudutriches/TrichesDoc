using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.DB.IFC;
using BIM.IFC.Export.UI;
using Revit.IFC.Common.Enums;
using Revit.IFC.Common.Extensions;
using TrichesDoc.Core.Infra;
using TrichesDoc.Revit;
using TrichesDoc.Core.Plotagem;

namespace TrichesDoc.Plotagem
{
    // A API do configurador IFC 2023 usa o documento corrente para recuperar os presets do RVT.
    internal sealed class ExportadorIfc : IFCCommandOverrideApplication
    {
        internal static IReadOnlyDictionary<string, RegrasIfc> Listar(Document doc)
        {
            return ComDocumento(doc, () =>
            {
                var opcoes = new Dictionary<string, RegrasIfc>(StringComparer.OrdinalIgnoreCase);
                foreach (var configuracao in Configuracoes().Values)
                {
                    if (string.IsNullOrWhiteSpace(configuracao?.Name)) continue;
                    try
                    {
                        opcoes.Add(configuracao.Name, Ler(configuracao));
                    }
                    catch (ArgumentException ex)
                    {
                        Log.Erro("Plotter: configuração IFC incompatível ou duplicada: " + configuracao.Name, ex);
                    }
                }
                return opcoes;
            });
        }

        private static IFCExportConfigurationsMap Configuracoes()
        {
            var mapa = new IFCExportConfigurationsMap();
            mapa.AddBuiltInConfigurations();
            mapa.AddSavedConfigurations();
            return mapa;
        }

        private static T ComDocumento<T>(Document doc, Func<T> acao)
        {
            var anterior = TheDocument;
            try { TheDocument = doc; return acao(); }
            finally { TheDocument = anterior; }
        }

        private static RegrasIfc Ler(IFCExportConfiguration c) => new RegrasIfc
        {
            NomeConfiguracao = c.Name, Versao = c.IFCVersion.ToString(),
            RequisitoIntercambio = c.ExchangeRequirement.ToString(),
            Formato = (FormatoIfc)Enum.Parse(typeof(FormatoIfc), c.IFCFileType.ToString(), true),
            LimitesEspaco = c.SpaceBoundaries, Detalhe = c.TessellationLevelOfDetail,
            DividirPorNivel = c.SplitWallsAndColumns, IncluirAco = c.IncludeSteelElements,
            IncluirElementos2D = c.Export2DElements, IncluirVinculos = c.ExportLinkedFiles,
            IncluirAmbientesNaVista = c.ExportRoomsInView, PropriedadesRevit = c.ExportInternalRevitPropertySets,
            PropriedadesIfc = c.ExportIFCCommonPropertySets, Quantidades = c.ExportBaseQuantities,
            TabelasComoPropriedades = c.ExportSchedulesAsPsets, ApenasTabelasIfc = c.ExportSpecificSchedules == true,
            ArquivoPropriedades = c.ExportUserDefinedPsets ? c.ExportUserDefinedPsetsFileName : null,
            ArquivoMapeamento = c.ExportUserDefinedParameterMapping ? c.ExportUserDefinedParameterMappingFileName : null,
            PartesComoElementos = c.ExportPartsAsBuildingElements, SolidosMistos = c.ExportSolidModelRep,
            UsarGeometriaDaVista = c.UseActiveViewGeometry, ElevacaoDoTerreno = c.IncludeSiteElevation,
            CaixaDelimitadora = c.ExportBoundingBox, ApenasTriangulacao = c.UseOnlyTriangulation,
            NomeFamiliaETipo = c.UseFamilyAndTypeNameForReference,
            Limites2DParaVolume = c.Use2DRoomBoundaryForVolume, ApenasNomeTipoIfc = c.UseTypeNameOnlyForIfcType,
            NomeVisivelComoEntidade = c.UseVisibleRevitNameAsEntityName,
            Endereco = c.ProjectAddress?.AddressLine1, Cidade = c.ProjectAddress?.TownOrCity,
            Estado = c.ProjectAddress?.RegionOrState, Pais = c.ProjectAddress?.Country, CodigoPostal = c.ProjectAddress?.PostalCode,
            FinalidadeEndereco = c.ProjectAddress?.Purpose, FinalidadePersonalizada = c.ProjectAddress?.UserDefinedPurpose,
            DescricaoEndereco = c.ProjectAddress?.Description, SegundaLinhaEndereco = c.ProjectAddress?.AddressLine2,
            CaixaPostal = c.ProjectAddress?.POBox, LocalInterno = c.ProjectAddress?.InternalLocation,
            EnderecoNoEdificio = c.ProjectAddress?.AssignAddressToBuilding ?? true, EnderecoNoTerreno = c.ProjectAddress?.AssignAddressToSite ?? false,
            Classificacao = c.ClassificationSettings?.ClassificationName, FonteClassificacao = c.ClassificationSettings?.ClassificationSource,
            EdicaoClassificacao = c.ClassificationSettings?.ClassificationEdition, LocalClassificacao = c.ClassificationSettings?.ClassificationLocation,
            CampoClassificacao = c.ClassificationSettings?.ClassificationFieldName,
            DataEdicaoClassificacao = c.ClassificationSettings?.ClassificationEditionDate > DateTime.MinValue ? c.ClassificationSettings.ClassificationEditionDate : (DateTime?)null
        };

        private static IFCExportConfiguration Aplicar(RegrasIfc r)
        {
            var c = IFCExportConfiguration.CreateDefaultConfiguration();
            if (!string.IsNullOrWhiteSpace(r.NomeConfiguracao))
            {
                var mapa = Configuracoes();
                if (mapa.HasName(r.NomeConfiguracao)) c = mapa[r.NomeConfiguracao].Clone();
            }
            if (!Enum.TryParse(r.Versao, out IFCVersion versao) || !Enum.IsDefined(typeof(IFCVersion), versao))
                throw new ArgumentException("Versão do IFC indisponível no Revit 2023.");
            if (!Enum.TryParse(r.RequisitoIntercambio, out KnownERNames requisito) || !Enum.IsDefined(typeof(KnownERNames), requisito))
                throw new ArgumentException("Requisito de intercâmbio IFC desconhecido.");
            c.IFCVersion = versao;
            c.ExchangeRequirement = versao == IFCVersion.IFC4RV ? requisito : KnownERNames.NotDefined;
            c.IFCFileType = (IFCFileFormat)Enum.Parse(typeof(IFCFileFormat), r.Formato.ToString());
            c.SpaceBoundaries = r.LimitesEspaco;
            c.TessellationLevelOfDetail = r.Detalhe;
            c.SplitWallsAndColumns = r.DividirPorNivel;
            c.IncludeSteelElements = r.IncluirAco;
            c.Export2DElements = r.IncluirElementos2D;
            c.ExportLinkedFiles = r.IncluirVinculos;
            c.ExportRoomsInView = r.IncluirAmbientesNaVista;
            c.ExportInternalRevitPropertySets = r.PropriedadesRevit;
            c.ExportIFCCommonPropertySets = r.PropriedadesIfc;
            c.ExportBaseQuantities = r.Quantidades;
            c.ExportSchedulesAsPsets = r.TabelasComoPropriedades;
            c.ExportSpecificSchedules = r.ApenasTabelasIfc;
            c.ExportUserDefinedPsets = !string.IsNullOrWhiteSpace(r.ArquivoPropriedades);
            c.ExportUserDefinedPsetsFileName = r.ArquivoPropriedades ?? "";
            c.ExportUserDefinedParameterMapping = !string.IsNullOrWhiteSpace(r.ArquivoMapeamento);
            c.ExportUserDefinedParameterMappingFileName = r.ArquivoMapeamento ?? "";
            c.ExportPartsAsBuildingElements = r.PartesComoElementos;
            c.ExportSolidModelRep = r.SolidosMistos;
            c.UseActiveViewGeometry = r.UsarGeometriaDaVista;
            c.IncludeSiteElevation = r.ElevacaoDoTerreno;
            c.ExportBoundingBox = r.CaixaDelimitadora;
            c.UseOnlyTriangulation = r.ApenasTriangulacao;
            c.UseFamilyAndTypeNameForReference = r.NomeFamiliaETipo;
            c.Use2DRoomBoundaryForVolume = r.Limites2DParaVolume;
            c.UseTypeNameOnlyForIfcType = r.ApenasNomeTipoIfc;
            c.UseVisibleRevitNameAsEntityName = r.NomeVisivelComoEntidade;
            c.StoreIFCGUID = r.ArmazenarGuidsNoProjeto;
            return c;
        }

        internal static bool Gravar(Document doc, int? idVista, string pasta, string nome, RegrasIfc r, out Action atualizarProjeto)
        {
            Action pendente = null;
            var sucesso = ComDocumento(doc, () =>
            {
                var vista = idVista.HasValue ? doc.GetElement(ElementIdCompat.DeValor(idVista.Value)) as View3D : null;
                if (idVista.HasValue && (vista == null || vista.IsTemplate))
                    throw new ArgumentException("Para um IFC por vista, escolha uma vista 3D do projeto.");
                var c = Aplicar(r);
                var id = vista?.Id ?? ElementId.InvalidElementId;
                c.VisibleElementsOfCurrentView = vista != null;
                var vistaGeometria = vista ?? doc.ActiveView;
                if (c.UseActiveViewGeometry && vistaGeometria == null)
                    throw new InvalidOperationException("Abra uma vista para usar sua geometria na exportação IFC.");
                // O exportador IFC do Revit 2023 recebe um identificador de 32 bits.
                c.ActiveViewId = c.UseActiveViewGeometry ? checked((int)ElementIdCompat.Valor(vistaGeometria.Id)) : -1;
                string arquivo = nome + r.Extensao;
                using (var grupo = new TransactionGroup(doc, "TrichesDoc · Preparar exportação IFC"))
                using (var opcoes = new IFCExportOptions())
                {
                    if (grupo.Start() != TransactionStatus.Started) throw new InvalidOperationException("O Revit não iniciou a exportação IFC.");
                    try
                    {
                        AplicarMetadados(doc, r, c);
                        c.UpdateOptions(opcoes, id);
                        var vinculos = new Dictionary<ElementId, string>();
                        var guids = new List<(ElementId elemento, BuiltInParameter parametro, string valor)>();
                        using (var t = new Transaction(doc, "TrichesDoc · Exportar IFC"))
                        {
                            t.Start();
                            if (!doc.Export(pasta, arquivo, opcoes)) return false;
                            if (r.IncluirVinculos) vinculos = IdentificarVinculos(doc, id);
                            if (r.ArmazenarGuidsNoProjeto) guids = CapturarGuids(doc, t);
                            else t.RollBack();
                        }
                        if (vinculos.Count > 0)
                        {
                            c.VisibleElementsOfCurrentView = false;
                            c.ActiveViewId = -1;
                            using (var opcoesVinculos = new IFCExportOptions())
                            {
                                c.UpdateOptions(opcoesVinculos, ElementId.InvalidElementId);
                                opcoesVinculos.FilterViewId = ElementId.InvalidElementId;
                                opcoesVinculos.AddOption("VisibleElementsOfCurrentView", bool.FalseString);
                                opcoesVinculos.AddOption("ActiveViewId", "-1");
                                opcoesVinculos.AddOption("ExportingLinks", bool.TrueString);
                                new ExportadorIfc().ExportLinkedDocuments(doc, Path.Combine(pasta, arquivo), vinculos, opcoesVinculos);
                            }
                            var gerados = new DirectoryInfo(pasta).GetFiles()
                                .Where(f => string.Equals(f.Extension, r.Extensao, StringComparison.OrdinalIgnoreCase)).ToList();
                            if (gerados.Count != vinculos.Count + 1 || gerados.Any(f => f.Length == 0))
                                throw new IOException("O Revit não gerou todos os arquivos IFC dos vínculos carregados.");
                        }
                        var endereco = r.AtualizarEnderecoDoProjeto ? r.EnderecoDoLote : null;
                        if (guids.Count > 0 || !string.IsNullOrEmpty(endereco))
                            pendente = () => AtualizarProjeto(doc, guids, endereco);
                        return true;
                    }
                    finally { if (grupo.GetStatus() == TransactionStatus.Started) grupo.RollBack(); }
                }
            });
            atualizarProjeto = pendente;
            return sucesso;
        }

        private static readonly BuiltInParameter[] ParametrosGuid =
        {
            BuiltInParameter.IFC_GUID, BuiltInParameter.IFC_TYPE_GUID, BuiltInParameter.IFC_PROJECT_GUID,
            BuiltInParameter.IFC_SITE_GUID, BuiltInParameter.IFC_BUILDING_GUID
        };

        private static List<(ElementId, BuiltInParameter, string)> CapturarGuids(Document doc, Transaction exportacao)
        {
            // O evento identifica os elementos que o exportador gravou, inclusive em uma exportação por vista.
            var ids = new HashSet<ElementId>();
            EventHandler<DocumentChangedEventArgs> capturar = (s, e) =>
            {
                if (!e.GetDocument().Equals(doc)) return;
                ids.UnionWith(e.GetModifiedElementIds());
                ids.UnionWith(e.GetAddedElementIds());
            };
            doc.Application.DocumentChanged += capturar;
            try
            {
                if (exportacao.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("O Revit não concluiu a preparação dos GUIDs IFC.");
            }
            finally { doc.Application.DocumentChanged -= capturar; }

            var guids = new List<(ElementId, BuiltInParameter, string)>();
            foreach (var id in ids)
            {
                var elemento = doc.GetElement(id);
                foreach (var parametro in ParametrosGuid)
                {
                    var valor = elemento?.get_Parameter(parametro)?.AsString();
                    if (!string.IsNullOrEmpty(valor)) guids.Add((id, parametro, valor));
                }
            }
            return guids;
        }

        private static void AtualizarProjeto(Document doc, List<(ElementId elemento, BuiltInParameter parametro, string valor)> guids, string endereco)
        {
            using (var t = new Transaction(doc, "TrichesDoc · Atualizar informações IFC do projeto"))
            {
                t.Start();
                foreach (var guid in guids)
                {
                    var p = doc.GetElement(guid.elemento)?.get_Parameter(guid.parametro);
                    if (p?.AsString() == guid.valor) continue;
                    if (p == null || p.IsReadOnly || !p.Set(guid.valor))
                        throw new InvalidOperationException("Não foi possível gravar o GUID IFC no elemento " + guid.elemento + ".");
                }
                if (!string.IsNullOrEmpty(endereco) && doc.ProjectInformation.Address != endereco)
                    doc.ProjectInformation.Address = endereco;
                if (t.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("O Revit recusou a atualização das informações IFC.");
            }
        }

        private static Dictionary<ElementId, string> IdentificarVinculos(Document doc, ElementId vista)
        {
            var ids = new Dictionary<ElementId, string>();
            var usados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var coletor = vista == ElementId.InvalidElementId ? new FilteredElementCollector(doc) : new FilteredElementCollector(doc, vista))
            {
                foreach (RevitLinkInstance v in coletor.OfClass(typeof(RevitLinkInstance)))
                {
                    if (v.GetLinkDocument() == null) continue;
                    var tr = v.GetTransform();
                    if (!tr.IsConformal || tr.HasReflection || Math.Abs(tr.Scale - 1.0) > 1e-6)
                    {
                        Log.Info("Plotter: vínculo IFC ignorado por transformação incompatível: " + v.Name);
                        continue;
                    }
                    string guid = v.get_Parameter(BuiltInParameter.IFC_GUID)?.AsString();
                    if (string.IsNullOrWhiteSpace(guid))
                    {
                        Log.Info("Plotter: vínculo IFC ignorado por não ter sido incluído na exportação principal: " + v.Name);
                        continue;
                    }
                    while (!usados.Add(guid)) guid += "-";
                    ids.Add(v.Id, guid);
                }
            }
            return ids;
        }

        private static void AplicarMetadados(Document doc, RegrasIfc r, IFCExportConfiguration c)
        {
            if (new[] { r.Autor, r.Email, r.Organizacao, r.Autorizacao, r.Descricao }.Any(x => !string.IsNullOrWhiteSpace(x)))
            {
                var dados = new IFCFileHeader();
                if (!dados.GetSavedFileHeader(doc, out IFCFileHeaderItem item)) item = new IFCFileHeaderItem(doc);
                if (!string.IsNullOrWhiteSpace(r.Autor)) item.AuthorName = r.Autor;
                if (!string.IsNullOrWhiteSpace(r.Email)) item.AuthorEmail = r.Email;
                if (!string.IsNullOrWhiteSpace(r.Organizacao)) item.Organization = r.Organizacao;
                if (!string.IsNullOrWhiteSpace(r.Autorizacao)) item.Authorization = r.Autorizacao;
                if (!string.IsNullOrWhiteSpace(r.Descricao)) item.FileDescription = r.Descricao;
                dados.UpdateFileHeader(doc, item);
            }
            var dadosEndereco = new IFCAddress();
            bool temEndereco = dadosEndereco.GetSavedAddress(doc, out IFCAddressItem itemEndereco);
            var endereco = itemEndereco ?? c.ProjectAddress ?? new IFCAddressItem();
            if (r.EnderecoDoLote.Length > 0)
            {
                endereco.AddressLine1 = r.Endereco;
                endereco.AddressLine2 = r.SegundaLinhaEndereco;
                endereco.TownOrCity = r.Cidade;
                endereco.RegionOrState = r.Estado;
                endereco.Country = r.Pais;
                endereco.PostalCode = r.CodigoPostal;
                endereco.InternalLocation = r.LocalInterno;
                endereco.POBox = r.CaixaPostal;
                temEndereco = true;
            }
            if (!string.IsNullOrWhiteSpace(r.FinalidadeEndereco))
            {
                endereco.Purpose = r.FinalidadeEndereco;
                endereco.UserDefinedPurpose = string.Equals(r.FinalidadeEndereco, "USERDEFINED", StringComparison.OrdinalIgnoreCase)
                    ? r.FinalidadePersonalizada : null;
                temEndereco = true;
            }
            if (!string.IsNullOrWhiteSpace(r.DescricaoEndereco))
            {
                endereco.Description = r.DescricaoEndereco;
                temEndereco = true;
            }
            if (temEndereco)
            {
                endereco.AssignAddressToBuilding = r.EnderecoNoEdificio;
                endereco.AssignAddressToSite = r.EnderecoNoTerreno;
                endereco.UpdateProjectInformation = false;
                c.ProjectAddress = endereco;
                dadosEndereco.UpdateAddress(doc, endereco);
            }
            if (!string.IsNullOrWhiteSpace(r.Classificacao))
            {
                var classificacao = c.ClassificationSettings ?? new IFCClassification();
                classificacao.ClassificationName = r.Classificacao;
                classificacao.ClassificationSource = r.FonteClassificacao ?? "";
                classificacao.ClassificationEdition = r.EdicaoClassificacao ?? "";
                classificacao.ClassificationLocation = r.LocalClassificacao ?? "";
                classificacao.ClassificationFieldName = r.CampoClassificacao ?? "";
                classificacao.ClassificationEditionDate = r.DataEdicaoClassificacao ?? default(DateTime);
                c.ClassificationSettings = classificacao;
                IFCClassificationMgr.UpdateClassification(doc, classificacao);
            }
        }
    }
}
