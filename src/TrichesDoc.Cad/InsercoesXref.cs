using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;

namespace TrichesDoc.Cad
{
    // Uma instância OLE não aparece dentro de um INSERT de XRef. Repete a apresentação no
    // espaço do hospedeiro, com as transformações do INSERT, sem editar o desenho referenciado.
    internal static class InsercoesXref
    {
        internal sealed class Imagem
        {
            internal PosicaoInsercao Posicao;
            internal string Arquivo;
            internal string Bitmap;
        }

        internal static List<Imagem> Coletar(Transaction tr, BlockTable tabela, string desenho,
            string raiz, string temporaria, HashSet<string> visitados)
        {
            var resultado = new List<Imagem>();
            var layers = (LayerTable)tr.GetObject(tabela.Database.LayerTableId, OpenMode.ForRead);
            foreach (ObjectId id in tabela.Cast<ObjectId>().ToArray())
            {
                var xref = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (!xref.IsFromExternalReference || xref.IsUnloaded || xref.IsDependent) continue;
                string arquivo = CaminhoNoPacote(desenho, xref.PathName, raiz);
                if (arquivo == null || !visitados.Add(arquivo)) continue;
                try
                {
                    using (var db = IncorporarImagens.Abrir(arquivo))
                    using (var leitura = db.TransactionManager.StartTransaction())
                    {
                        var defs = (BlockTable)leitura.GetObject(db.BlockTableId, OpenMode.ForRead);
                        var origens = ImagensLocais(leitura, defs, arquivo, temporaria);
                        origens.AddRange(Coletar(leitura, defs, arquivo, raiz, temporaria, visitados));
                        foreach (var imagem in origens.Where(i => i.Posicao.Bloco == defs[BlockTableRecord.ModelSpace]))
                        {
                            string camada = ((LayerTableRecord)leitura.GetObject(imagem.Posicao.Camada, OpenMode.ForRead)).Name;
                            foreach (ObjectId refId in xref.GetBlockReferenceIds(true, false))
                            {
                                var referencia = (BlockReference)tr.GetObject(refId, OpenMode.ForRead);
                                var pai = (BlockTableRecord)tr.GetObject(referencia.OwnerId, OpenMode.ForRead);
                                string dependencia = xref.Name + "|" + camada;
                                ObjectId camadaEfetiva = camada != "0" && layers.Has(dependencia) ? layers[dependencia] : referencia.LayerId;
                                var camadaRef = (LayerTableRecord)tr.GetObject(referencia.LayerId, OpenMode.ForRead);
                                var posicao = new PosicaoInsercao
                                {
                                    Bloco = pai.ObjectId, Referencia = refId, Camada = camadaEfetiva,
                                    Visivel = imagem.Posicao.Visivel && referencia.Visible && !camadaRef.IsOff && !camadaRef.IsFrozen,
                                    Abaixo = imagem.Posicao.Abaixo,
                                    Cantos = PosicaoInsercao.Transformar(imagem.Posicao.Cantos, referencia.BlockTransform)
                                };
                                foreach (var pos in PosicaoInsercao.EmLayouts(tr, pai, posicao))
                                    resultado.Add(new Imagem { Arquivo = imagem.Arquivo, Bitmap = imagem.Bitmap, Posicao = pos });
                            }
                        }
                    }
                }
                finally { visitados.Remove(arquivo); }
            }
            return resultado;
        }

        private static List<Imagem> ImagensLocais(Transaction tr, BlockTable tabela, string desenho, string pasta)
        {
            var resultado = new List<Imagem>();
            foreach (ObjectId id in tabela.Cast<ObjectId>().ToArray())
            {
                var bloco = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (bloco.IsDependent || bloco.IsFromExternalReference || bloco.IsFromOverlayReference) continue;
                foreach (ObjectId ent in bloco.Cast<ObjectId>().Where(IncorporarImagens.EhImagem))
                {
                    var raster = (RasterImage)tr.GetObject(ent, OpenMode.ForRead);
                    var def = (RasterImageDef)tr.GetObject(raster.ImageDefId, OpenMode.ForRead);
                    if (def.IsEmbedded) continue;
                    string arquivo = IncorporarImagens.Resolver(desenho, def);
                    var cantos = IncorporarImagens.PrepararImagem(raster, arquivo, pasta, out string bitmap);
                    foreach (var pos in PosicaoInsercao.DaImagem(tr, bloco, raster, cantos))
                        resultado.Add(new Imagem { Arquivo = arquivo, Bitmap = bitmap, Posicao = pos });
                }
            }
            return resultado;
        }

        private static string CaminhoNoPacote(string desenho, string nome, string pasta)
        {
            if (string.IsNullOrWhiteSpace(nome)) return null;
            string raiz = Path.GetFullPath(pasta).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string diretorio = Path.GetDirectoryName(desenho);
            string original = Path.GetFullPath(Path.Combine(diretorio, nome));
            string candidato = original.StartsWith(raiz, StringComparison.OrdinalIgnoreCase) ? original :
                Path.Combine(diretorio, Path.GetFileName(nome));
            if (!candidato.StartsWith(raiz, StringComparison.OrdinalIgnoreCase) || !File.Exists(candidato)) return null;
            // O pacote só contém arquivos que o Revit acabou de exportar, nunca siga atalhos de diretório.
            for (string atual = candidato; atual.Length > raiz.Length; atual = Path.GetDirectoryName(atual))
                if ((File.GetAttributes(atual) & FileAttributes.ReparsePoint) != 0) return null;
            return candidato;
        }
    }
}
