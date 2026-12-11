# Referência funcional do Plotter

O Plotter do TrichesDoc usa os exportadores nativos do Revit 2023. A referência funcional foi o assembly gerenciado `UnMEP-Plotter.dll` instalado para essa versão do Revit. A inspeção estática com REA identificou a versão `2027.0.0.0` do assembly e o SHA-256 `73d57e7aade14bb6534981d60cbfc3b90b13f937208681f5791b06fcf55b4493`.

| Evidência na referência | Comportamento implementado no TrichesDoc |
| --- | --- |
| Controles WPF para seleção de formatos, folhas e vistas, edição da nomenclatura e destino | Uma janela permite marcar itens, revisar os nomes e escolher a pasta e os formatos. |
| Referências a `PDFExportOptions.Combine`, `FileName` e à sobrecarga PDF de `Document.Export` | O Revit recebe os IDs na ordem escolhida. O modo combinado usa uma chamada para o conjunto. O individual usa uma chamada por item com o nome escolhido na grade. |
| Referências a `BaseExportOptions.GetPredefinedSetupNames`, `DWGExportOptions.GetPredefinedOptions`, `MergedViews` e à sobrecarga DWG de `Document.Export` | O usuário pode escolher uma configuração do projeto e mesclar as vistas. Cada item gera um DWG principal com eventuais arquivos auxiliares. |

A área temporária de exportação, a preservação de destinos existentes e o relatório por saída são decisões da implementação do TrichesDoc.
