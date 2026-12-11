using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;

namespace TrichesDoc.Cad
{
    internal sealed class InsercaoOle
    {
        internal string Imagem;
        internal Rectangle3d Cantos;
        internal bool PaperSpace;
        internal byte[] Hash;
        internal string Camada;
        internal string Dono;
    }

    internal sealed class PosicaoInsercao
    {
        internal ObjectId Bloco;
        internal ObjectId Referencia;
        internal ObjectId Camada;
        internal bool Visivel;
        internal bool Abaixo;
        internal Rectangle3d Cantos;

        internal static List<PosicaoInsercao> DaImagem(Transaction tr, BlockTableRecord bloco, RasterImage raster,
            Rectangle3d cantos)
        {
            var posicao = new PosicaoInsercao
            {
                Bloco = bloco.ObjectId, Referencia = raster.ObjectId, Camada = raster.LayerId,
                Visivel = raster.Visible && raster.ShowImage, Cantos = cantos
            };
            return EmLayouts(tr, bloco, posicao);
        }

        internal static List<PosicaoInsercao> EmLayouts(Transaction tr, BlockTableRecord bloco, PosicaoInsercao posicao)
        {
            var destinos = new List<PosicaoInsercao>();
            Subir(tr, bloco, posicao, new HashSet<ObjectId>(), destinos);
            // A definição não utilizada conserva o conteúdo para uma eventual explosão.
            if (destinos.Count == 0) destinos.Add(posicao);
            return destinos;
        }

        private static void Subir(Transaction tr, BlockTableRecord bloco, PosicaoInsercao atual,
            HashSet<ObjectId> caminho, List<PosicaoInsercao> destinos)
        {
            if (bloco.IsLayout) { destinos.Add(atual); return; }
            if (!caminho.Add(bloco.ObjectId)) throw new InvalidOperationException("Referência circular no bloco " + bloco.Name);
            var ordem = (DrawOrderTable)tr.GetObject(bloco.DrawOrderTableId, OpenMode.ForRead);
            var ids = ordem.GetFullDrawOrder(0).Cast<ObjectId>().ToArray();
            int indice = Array.IndexOf(ids, atual.Referencia);
            var caixa = new Extents3d(atual.Cantos.LowerLeft, atual.Cantos.LowerLeft);
            caixa.AddPoint(atual.Cantos.LowerRight);
            caixa.AddPoint(atual.Cantos.UpperLeft);
            caixa.AddPoint(atual.Cantos.UpperRight);
            bool frente = atual.Abaixo || ids.Skip(indice + 1).Any(id => Sobrepoe(tr, id, caixa));
            bool atras = ids.Take(Math.Max(0, indice)).Any(id => Sobrepoe(tr, id, caixa));
            var referencias = bloco.GetBlockReferenceIds(true, false).Cast<ObjectId>().ToArray();
            var anteriores = ids.Take(Math.Max(0, indice)).ToArray();
            if (referencias.Length > 0 && frente &&
                anteriores.Any(id => FundoOpaco(tr, id, caixa, new HashSet<ObjectId>())))
                SepararFundo(tr, bloco, anteriores, referencias, caixa);
            foreach (ObjectId id in referencias)
            {
                var insercao = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                var dono = (BlockTableRecord)tr.GetObject(insercao.OwnerId, OpenMode.ForRead);
                var layer = (LayerTableRecord)tr.GetObject(atual.Camada, OpenMode.ForRead);
                var layerRef = (LayerTableRecord)tr.GetObject(insercao.LayerId, OpenMode.ForRead);
                var prox = new PosicaoInsercao
                {
                    Bloco = dono.ObjectId, Referencia = id,
                    Camada = layer.Name == "0" ? insercao.LayerId : atual.Camada,
                    Visivel = atual.Visivel && insercao.Visible && !layerRef.IsFrozen && !layerRef.IsOff,
                    Cantos = Transformar(atual.Cantos, insercao.BlockTransform),
                    Abaixo = frente || (!atras && (atual.Abaixo || indice == 0))
                };
                Subir(tr, dono, prox, caminho, destinos);
            }
            caminho.Remove(bloco.ObjectId);
        }

        internal static Rectangle3d Transformar(Rectangle3d pos, Matrix3d m) =>
            new Rectangle3d(pos.UpperLeft.TransformBy(m), pos.UpperRight.TransformBy(m),
                pos.LowerLeft.TransformBy(m), pos.LowerRight.TransformBy(m));

        private static bool Sobrepoe(Transaction tr, ObjectId id, Extents3d caixa)
        {
            var ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
            if (ent == null || !ent.Visible || !ent.Bounds.HasValue) return false;
            var e = ent.Bounds.Value;
            if (e.MaxPoint.X < caixa.MinPoint.X || e.MinPoint.X > caixa.MaxPoint.X ||
                e.MaxPoint.Y < caixa.MinPoint.Y || e.MinPoint.Y > caixa.MaxPoint.Y) return false;
            if (!(ent is Curve curva)) return true;
            // O envelope de uma moldura pode conter o logo inteiro sem haver um único traço na imagem.
            var min = caixa.MinPoint;
            var max = caixa.MaxPoint;
            bool Dentro(Point3d p) => p.X >= min.X && p.X <= max.X && p.Y >= min.Y && p.Y <= max.Y;
            if (Dentro(curva.StartPoint) || Dentro(curva.EndPoint)) return true;
            var canto = new[] { min, new Point3d(max.X, min.Y, min.Z), max, new Point3d(min.X, max.Y, min.Z) };
            using (var pontos = new Point3dCollection())
                for (int i = 0; i < canto.Length; i++)
                    using (var lado = new Line(canto[i], canto[(i + 1) % canto.Length]))
                    {
                        curva.IntersectWith(lado, Intersect.OnBothOperands, pontos, IntPtr.Zero, IntPtr.Zero);
                        if (pontos.Count > 0) return true;
                    }
            return false;
        }

        private static bool FundoOpaco(Transaction tr, ObjectId id, Extents3d caixa, HashSet<ObjectId> vistos)
        {
            if (!Sobrepoe(tr, id, caixa)) return false;
            var ent = tr.GetObject(id, OpenMode.ForRead);
            if (ent is BlockReference referencia)
            {
                var def = (BlockTableRecord)tr.GetObject(referencia.BlockTableRecord, OpenMode.ForRead);
                if (def.IsFromExternalReference || def.IsFromOverlayReference || !vistos.Add(def.ObjectId)) return false;
                try
                {
                    caixa.TransformBy(referencia.BlockTransform.Inverse());
                    return def.Cast<ObjectId>().Any(filho => FundoOpaco(tr, filho, caixa, vistos));
                }
                finally { vistos.Remove(def.ObjectId); }
            }
            return ent is Solid || ent is Wipeout || ent is RasterImage || (ent is Hatch h && h.IsSolidFill) ||
                (ent is MText texto && texto.BackgroundFill);
        }

        // O AutoCAD não plota OLE dentro de um bloco. Se o logo está entre o fundo e um traço,
        // separam-se as entidades de fundo no DWG exportado para obter fundo → OLE → selo.
        private static void SepararFundo(Transaction tr, BlockTableRecord bloco, ObjectId[] anteriores,
            ObjectId[] referencias, Extents3d caixa)
        {
            if (bloco.IsDynamicBlock || referencias.Any(id => ((BlockReference)tr.GetObject(id, OpenMode.ForRead)).IsDynamicBlock))
                throw new InvalidOperationException("O logo do bloco dinâmico " + bloco.Name +
                    " fica entre um fundo opaco e o primeiro plano. Coloque a imagem diretamente na folha.");
            var mover = new ObjectIdCollection();
            foreach (ObjectId id in anteriores)
            {
                if (tr.GetObject(id, OpenMode.ForRead) is AttributeDefinition)
                {
                    if (Sobrepoe(tr, id, caixa))
                        throw new InvalidOperationException("Um atributo do bloco " + bloco.Name +
                            " cruza o logo entre o fundo e o primeiro plano. Coloque a imagem diretamente na folha.");
                }
                else mover.Add(id);
            }
            var tabela = (BlockTable)tr.GetObject(bloco.Database.BlockTableId, OpenMode.ForWrite);
            var fundo = new BlockTableRecord
            {
                Name = "TrichesDoc_Fundo_" + Guid.NewGuid().ToString("N").Substring(0, 12),
                Origin = bloco.Origin, Units = bloco.Units
            };
            tabela.Add(fundo);
            tr.AddNewlyCreatedDBObject(fundo, true);
            tr.GetObject(bloco.ObjectId, OpenMode.ForWrite);
            fundo.AssumeOwnershipOf(mover);
            var ordemFundo = (DrawOrderTable)tr.GetObject(fundo.DrawOrderTableId, OpenMode.ForWrite);
            ordemFundo.SetRelativeDrawOrder(mover);
            foreach (ObjectId id in referencias)
            {
                var selo = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                var pai = (BlockTableRecord)tr.GetObject(selo.OwnerId, OpenMode.ForWrite);
                var nova = new BlockReference(Point3d.Origin, fundo.ObjectId);
                nova.SetPropertiesFrom(selo);
                nova.BlockTransform = selo.BlockTransform;
                pai.AppendEntity(nova);
                tr.AddNewlyCreatedDBObject(nova, true);
                var ordemPai = (DrawOrderTable)tr.GetObject(pai.DrawOrderTableId, OpenMode.ForWrite);
                ordemPai.MoveBelow(new ObjectIdCollection { nova.ObjectId }, selo.ObjectId);
            }
        }
    }
}
