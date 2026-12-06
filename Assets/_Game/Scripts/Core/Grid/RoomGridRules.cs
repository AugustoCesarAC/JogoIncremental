using System;
using System.Collections.Generic;

namespace JogoIncremental.Core
{
    public enum GridLayer : byte
    {
        Floor = 0,
        Rug = 1,
        WallMount = 2,
        Ceiling = 3,
    }

    public readonly struct GridCoord : IEquatable<GridCoord>
    {
        public readonly int X;
        public readonly int Z;

        public GridCoord(int x, int z)
        {
            X = x;
            Z = z;
        }

        public int ManhattanDistanceTo(GridCoord other) =>
            Math.Abs(X - other.X) + Math.Abs(Z - other.Z);

        public bool Equals(GridCoord other) => X == other.X && Z == other.Z;
        public override bool Equals(object obj) => obj is GridCoord other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Z);
        public override string ToString() => $"({X},{Z})";
    }

    public struct PlacedFurnitureItem
    {
        public int InstanceId;
        public string ItemId;
        public GridCoord Origin;
        public int BaseWidth;
        public int BaseDepth;
        public int QuarterTurnsClockwise;
        public GridLayer Layer;
        public bool RequiresFrontInteractionCell;
    }

    /// <summary>
    /// Regras puras da matriz estilo The Sims (posicionamento em quadradinhos, rotação em passos de 90°,
    /// separação de camadas Piso/Tapete/Parede/Teto e célula frontal livre para o boneco/operador interagir).
    /// </summary>
    public static class RoomGridRules
    {
        /// <summary>
        /// Esteiras de roletes baixas (altura de tornozelo): o avatar caminha por cima delas,
        /// não exigem célula frontal livre e podem encostar diretamente nas portas IN/OUT das estações.
        /// </summary>
        public static bool IsWalkOverLowConveyor(string itemId)
        {
            return string.Equals(itemId, "conveyor_straight", StringComparison.Ordinal)
                   || string.Equals(itemId, "conveyor_corner", StringComparison.Ordinal);
        }

        public static int NormalizeQuarterTurns(int quarterTurns)
        {
            int mod = quarterTurns % 4;
            return mod < 0 ? mod + 4 : mod;
        }

        public static void ComputeRotatedFootprint(
            int baseWidth,
            int baseDepth,
            int quarterTurnsClockwise,
            out int widthX,
            out int depthZ)
        {
            int w = Math.Max(1, baseWidth);
            int d = Math.Max(1, baseDepth);
            int rot = NormalizeQuarterTurns(quarterTurnsClockwise);
            if ((rot & 1) == 1)
            {
                widthX = d;
                depthZ = w;
            }
            else
            {
                widthX = w;
                depthZ = d;
            }
        }

        /// <summary>
        /// Calcula a célula frontal onde o boneco do jogador ou operador fica em pé/agachado para operar o móvel.
        /// Convenção: 0=+Z (norte), 1=+X (leste), 2=-Z (sul), 3=-X (oeste).
        /// </summary>
        public static GridCoord ComputeInteractionCell(in PlacedFurnitureItem item)
        {
            ComputeRotatedFootprint(item.BaseWidth, item.BaseDepth, item.QuarterTurnsClockwise, out int w, out int d);
            int rot = NormalizeQuarterTurns(item.QuarterTurnsClockwise);
            return rot switch
            {
                0 => new GridCoord(item.Origin.X + w / 2, item.Origin.Z + d),
                1 => new GridCoord(item.Origin.X + w, item.Origin.Z + d / 2),
                2 => new GridCoord(item.Origin.X + w / 2, item.Origin.Z - 1),
                _ => new GridCoord(item.Origin.X - 1, item.Origin.Z + d / 2),
            };
        }

        public static bool TryResolveInteractionCell(int roomWidth, int roomDepth, in PlacedFurnitureItem item, out GridCoord cell)
        {
            GridCoord primary = ComputeInteractionCell(in item);
            if (IsInsideRoom(roomWidth, roomDepth, primary, 1, 1))
            {
                cell = primary;
                return true;
            }

            if (string.Equals(item.ItemId, "bed", StringComparison.Ordinal))
            {
                ComputeRotatedFootprint(item.BaseWidth, item.BaseDepth, item.QuarterTurnsClockwise, out int w, out int d);
                int rot = NormalizeQuarterTurns(item.QuarterTurnsClockwise);
                GridCoord opposite = rot switch
                {
                    0 => new GridCoord(item.Origin.X + w / 2, item.Origin.Z - 1),
                    1 => new GridCoord(item.Origin.X - 1, item.Origin.Z + d / 2),
                    2 => new GridCoord(item.Origin.X + w / 2, item.Origin.Z + d),
                    _ => new GridCoord(item.Origin.X + w, item.Origin.Z + d / 2),
                };

                if (IsInsideRoom(roomWidth, roomDepth, opposite, 1, 1))
                {
                    cell = opposite;
                    return true;
                }
            }

            cell = primary;
            return false;
        }

        public static bool IsInsideRoom(int roomWidth, int roomDepth, GridCoord origin, int widthX, int depthZ)
        {
            if (roomWidth <= 0 || roomDepth <= 0 || widthX <= 0 || depthZ <= 0)
                return false;
            return origin.X >= 0
                   && origin.Z >= 0
                   && origin.X + widthX <= roomWidth
                   && origin.Z + depthZ <= roomDepth;
        }

        public static bool FootprintsOverlap(
            GridCoord aOrigin, int aWidth, int aDepth,
            GridCoord bOrigin, int bWidth, int bDepth)
        {
            return aOrigin.X < bOrigin.X + bWidth
                   && aOrigin.X + aWidth > bOrigin.X
                   && aOrigin.Z < bOrigin.Z + bDepth
                   && aOrigin.Z + aDepth > bOrigin.Z;
        }

        public static bool CanPlaceItem(
            int roomWidth,
            int roomDepth,
            GridCoord roomDoorCell,
            in PlacedFurnitureItem candidate,
            IReadOnlyList<PlacedFurnitureItem> existingItems,
            out string refusalReasonKey)
        {
            ComputeRotatedFootprint(
                candidate.BaseWidth,
                candidate.BaseDepth,
                candidate.QuarterTurnsClockwise,
                out int candW,
                out int candD);

            if (!IsInsideRoom(roomWidth, roomDepth, candidate.Origin, candW, candD))
            {
                refusalReasonKey = "grid.refusal.out_of_bounds";
                return false;
            }

            if (candidate.Layer == GridLayer.Floor
                && FootprintsOverlap(candidate.Origin, candW, candD, roomDoorCell, 1, 1))
            {
                refusalReasonKey = "grid.refusal.blocks_door";
                return false;
            }

            bool candidateIsWalkOverConveyor = IsWalkOverLowConveyor(candidate.ItemId);
            bool candidateRequiresFront = candidate.RequiresFrontInteractionCell && !candidateIsWalkOverConveyor;

            GridCoord candFront = default;
            if (candidateRequiresFront
                && !TryResolveInteractionCell(roomWidth, roomDepth, in candidate, out candFront))
            {
                refusalReasonKey = "grid.refusal.front_blocked_wall";
                return false;
            }

            if (existingItems != null)
            {
                for (int i = 0; i < existingItems.Count; i++)
                {
                    PlacedFurnitureItem other = existingItems[i];
                    if (other.InstanceId == candidate.InstanceId)
                        continue;

                    ComputeRotatedFootprint(
                        other.BaseWidth,
                        other.BaseDepth,
                        other.QuarterTurnsClockwise,
                        out int otherW,
                        out int otherD);

                    if (other.Layer == candidate.Layer
                        && FootprintsOverlap(candidate.Origin, candW, candD, other.Origin, otherW, otherD))
                    {
                        refusalReasonKey = "grid.refusal.cell_occupied";
                        return false;
                    }

                    bool otherIsWalkOverConveyor = IsWalkOverLowConveyor(other.ItemId);

                    if (candidate.Layer == GridLayer.Floor
                        && !candidateIsWalkOverConveyor
                        && other.RequiresFrontInteractionCell
                        && !otherIsWalkOverConveyor
                        && TryResolveInteractionCell(roomWidth, roomDepth, in other, out GridCoord otherFront)
                        && FootprintsOverlap(candidate.Origin, candW, candD, otherFront, 1, 1))
                    {
                        refusalReasonKey = "grid.refusal.blocks_station_access";
                        return false;
                    }

                    if (other.Layer == GridLayer.Floor
                        && !otherIsWalkOverConveyor
                        && candidateRequiresFront
                        && FootprintsOverlap(other.Origin, otherW, otherD, candFront, 1, 1))
                    {
                        refusalReasonKey = "grid.refusal.front_blocked_item";
                        return false;
                    }
                }
            }

            refusalReasonKey = string.Empty;
            return true;
        }
    }
}
