using System.Collections.Generic;
using System.Globalization;
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace TribalTrophies;

public class PawnRenderNodeProperties_SewnEmbroidery : PawnRenderNodeProperties
{
    public EmbroiderySlot slot;

    public PawnRenderNodeProperties_SewnEmbroidery()
    {
        nodeClass = typeof(PawnRenderNode_SewnEmbroidery);
        workerClass = typeof(PawnRenderNodeWorker_SewnEmbroidery);
        subworkerClasses = new List<System.Type> { typeof(PawnRenderSubWorker_SewnEmbroidery) };
    }
}

public class PawnRenderNode_SewnEmbroidery : PawnRenderNode_Apparel
{
    private PawnRenderNode garmentNode;
    private bool garmentNodeSearched;

    public PawnRenderNode_SewnEmbroidery(Pawn pawn, PawnRenderNodeProperties props, PawnRenderTree tree)
        : base(pawn, props, tree)
    {
    }

    public EmbroiderySlot Slot => ((PawnRenderNodeProperties_SewnEmbroidery)Props).slot;

    public AwardedTrophy Embroidery => apparel?.TryGetComp<CompSewnEmbroideries>()?.EmbroideryIn(Slot);

    public EmbroiderySlotProperties SlotProps =>
        apparel?.def.GetModExtension<EmbroiderySewnToClothing>()?.PropsFor(Slot, apparel.StyleDef);

    public PawnRenderNode GarmentNode
    {
        get
        {
            if (garmentNodeSearched)
                return garmentNode;
            garmentNodeSearched = true;

            var siblings = parent?.children;
            if (siblings == null)
                return null;
            foreach (var sibling in siblings)
            {
                if (sibling != this && sibling.apparel == apparel && sibling is PawnRenderNode_Apparel and not PawnRenderNode_SewnEmbroidery)
                {
                    garmentNode = sibling;
                    break;
                }
            }
            return garmentNode;
        }
    }

    protected override IEnumerable<Graphic> GraphicsFor(Pawn pawn)
    {
        var embroidery = Embroidery;
        if (embroidery?.def.graphicData == null)
            yield break;

        yield return GraphicDatabase.Get<Graphic_Single>(
            embroidery.def.graphicData.texPath,
            ShaderDatabase.CutoutComplex,
            Vector2.one,
            embroidery.DrawColor,
            embroidery.DrawColorTwo);
    }
}

public class PawnRenderNodeWorker_SewnEmbroidery : PawnRenderNodeWorker
{
    private const float LayersAboveGarment = 0.5f;

    private static readonly Vector2[] Corners = { new(-0.5f, -0.5f), new(-0.5f, 0.5f), new(0.5f, 0.5f), new(0.5f, -0.5f) };

    private static readonly float[] BackLiftLayers = { 0f, 5f, 5f, 2f };

    public override float LayerFor(PawnRenderNode node, PawnDrawParms parms)
    {
        if (node is not PawnRenderNode_SewnEmbroidery { GarmentNode: { } garment })
            return base.LayerFor(node, parms);

        var garmentLayer = garment.Worker.AltitudeFor(garment, parms) / PawnRenderNode.SubInterval;
        return garmentLayer + LayersAboveGarment + DipLayers(node, garment, parms) + node.debugLayerOffset;
    }

    private static float DipLayers(PawnRenderNode node, PawnRenderNode garment, PawnDrawParms parms)
    {
        var mesh = node.GetMesh(parms);
        var garmentMesh = garment.GetMesh(parms);
        if (mesh == null || garmentMesh == null)
            return 0f;

        var size = MeshPool.GetMetaData(mesh).size;
        var garmentSize = MeshPool.GetMetaData(garmentMesh).size;
        // a flipped node draws the flat flip plane, without backLift
        var lifted = !node.FlipGraphic(parms);
        var garmentLifted = !garment.FlipGraphic(parms);

        // both share the parent, so their own transforms are enough
        var matrix = LocalMatrix(node, parms);
        var garmentMatrix = LocalMatrix(garment, parms);
        var garmentInverse = garmentMatrix.inverse;

        var dip = float.MinValue;
        for (var i = 0; i < Corners.Length; i++)
        {
            var lift = lifted ? BackLiftLayers[i] * PawnRenderNode.SubInterval : 0f;
            var corner = matrix.MultiplyPoint3x4(new Vector3(Corners[i].x * size.x, lift, Corners[i].y * size.y));

            // the clothing's surface right under that corner
            var onGarment = garmentInverse.MultiplyPoint3x4(corner);
            onGarment.y = garmentLifted
                ? BackLiftLayersAt(onGarment.x / garmentSize.x + 0.5f, onGarment.z / garmentSize.y + 0.5f) * PawnRenderNode.SubInterval
                : 0f;
            var surface = garmentMatrix.MultiplyPoint3x4(onGarment);

            dip = Mathf.Max(dip, (surface.y - corner.y) / PawnRenderNode.SubInterval);
        }
        return dip;
    }

    private static Matrix4x4 LocalMatrix(PawnRenderNode node, PawnDrawParms parms)
    {
        node.GetTransform(parms, out var offset, out var pivot, out var rotation, out var scale);
        return Matrix4x4.Translate(offset + pivot) * Matrix4x4.TRS(Vector3.zero, rotation, scale) * Matrix4x4.Translate(-pivot);
    }

    private static float BackLiftLayersAt(float x, float z)
    {
        x = Mathf.Clamp01(x);
        z = Mathf.Clamp01(z);
        var l = BackLiftLayers;
        return z >= x
            ? l[0] + (l[2] - l[1]) * x + (l[1] - l[0]) * z
            : l[0] + (l[3] - l[0]) * x + (l[2] - l[3]) * z;
    }
}

public static class SewnEmbroideryDebugTools
{
    public static void LogFor(CompSewnEmbroideries comp, Pawn wearer)
    {
        var bodyType = wearer.story?.bodyType;
        var root = wearer.Drawer?.renderer?.renderTree?.rootNode;
        if (bodyType == null || root == null)
        {
            Log.Warning($"[Tribal Trophies] {wearer.LabelShort} has no body type or render tree, nothing to log.");
            return;
        }

        var sb = new StringBuilder();
        AppendSlots(root, comp.parent, wearer, bodyType, sb);
        if (sb.Length == 0)
            sb.Append($"No sewn embroidery drawn on {comp.parent.LabelShort}.");
        Log.Message($"[Tribal Trophies] Embroidery placement, {wearer.LabelShort}:\n{sb}");
        GUIUtility.systemCopyBuffer = sb.ToString();
    }

    private static void AppendSlots(PawnRenderNode node, Thing apparel, Pawn wearer, BodyTypeDef bodyType,
        StringBuilder sb)
    {
        if (node is PawnRenderNode_SewnEmbroidery sewn && sewn.apparel == apparel && sewn.Embroidery != null &&
            sewn.SlotProps != null)
        {
            var parms = new PawnDrawParms
            {
                pawn = wearer,
                facing = sewn.Slot == EmbroiderySlot.Front ? Rot4.South : Rot4.North,
                rotDrawMode = RotDrawMode.Fresh,
                flags = PawnRenderFlags.Headgear | PawnRenderFlags.Clothes
            };
            sewn.GetTransform(parms, out var nodeOffset, out var pivot, out var rotation, out var nodeScale);

            // where the mesh center ends up (see PawnRenderTree.ComputeMatrix), which is the slot offset without debug changes
            var offset = nodeOffset + pivot - rotation * Vector3.Scale(nodeScale, pivot);
            var scale = nodeScale.x / sewn.Props.drawSize.x;
            var angle = Mathf.DeltaAngle(0f, rotation.eulerAngles.y);
            var slot = sewn.Slot == EmbroiderySlot.Front ? "front" : "back";

            var style = apparel.StyleDef;
            var styleInfo = "";
            if (style != null)
            {
                var ownEntry = apparel.def.GetModExtension<EmbroiderySewnToClothing>().HasOwnStyleSlot(sewn.Slot, style);
                styleInfo = $" style {style.defName} ({(ownEntry ? "own entry" : "default")})";
            }

            sb.AppendLine($"{apparel.def.defName}{styleInfo} <{slot}> <bodyTypes>:");
            sb.AppendLine("<li>");
            sb.AppendLine($"\t<bodyType>{bodyType.defName}</bodyType>");
            sb.AppendLine($"\t<scale>{Format(scale)}</scale>");
            sb.AppendLine($"\t<offset>({Format(offset.x)}, {Format(offset.y)}, {Format(offset.z)})</offset>");
            if (Mathf.Abs(angle) >= 0.0005f)
                sb.AppendLine($"\t<rotation>{Format(angle)}</rotation>");
            sb.AppendLine("</li>");
        }

        if (node.children == null)
            return;
        foreach (var child in node.children)
            AppendSlots(child, apparel, wearer, bodyType, sb);
    }
    
    private static string Format(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}

public class PawnRenderSubWorker_SewnEmbroidery : PawnRenderSubWorker
{
    public override bool CanDrawNowSub(PawnRenderNode node, PawnDrawParms parms)
    {
        if (node is not PawnRenderNode_SewnEmbroidery sewn)
            return false;

        var facing = sewn.Slot == EmbroiderySlot.Front ? Rot4.South : Rot4.North;
        if (parms.facing != facing || sewn.SlotProps == null)
            return false;

        var embroidery = sewn.Embroidery;
        return embroidery != null && (embroidery.Kind?.LayoutWorker.DrawOnPawns ?? false);
    }

    public override void TransformOffset(PawnRenderNode node, PawnDrawParms parms, ref Vector3 offset, ref Vector3 pivot)
    {
        if (node is PawnRenderNode_SewnEmbroidery sewn && sewn.SlotProps != null)
            offset += sewn.SlotProps.OffsetFor(parms.pawn.story?.bodyType);
    }

    public override void TransformScale(PawnRenderNode node, PawnDrawParms parms, ref Vector3 scale)
    {
        if (node is PawnRenderNode_SewnEmbroidery sewn && sewn.SlotProps != null)
            scale *= sewn.SlotProps.ScaleFor(parms.pawn.story?.bodyType);
    }

    public override void TransformRotation(PawnRenderNode node, PawnDrawParms parms, ref Quaternion rotation)
    {
        if (node is not PawnRenderNode_SewnEmbroidery sewn || sewn.SlotProps == null)
            return;

        var angle = sewn.SlotProps.RotationFor(parms.pawn.story?.bodyType);
        if (angle != 0f)
            rotation = Quaternion.AngleAxis(angle, Vector3.up) * rotation;
    }
}
