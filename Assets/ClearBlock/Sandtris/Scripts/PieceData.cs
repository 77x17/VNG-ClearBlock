using System;
using UnityEngine;

namespace ClearBlock.Sandtris
{
    [Serializable]
    public struct CoverTileData
    {
        public Vector2Int offset;
        public int tileId;

        public CoverTileData(Vector2Int offset, int tileId)
        {
            this.offset = offset;
            this.tileId = tileId;
        }
    }

    [Serializable]
    public struct PieceData
    {
        public int animalId;
        public Vector2Int animalOffset;
        public CoverTileData[] coverTiles;
        public string shapeName;

        public PieceData(int animalId, Vector2Int animalOffset, CoverTileData[] coverTiles, string shapeName)
        {
            this.animalId = animalId;
            this.animalOffset = animalOffset;
            this.coverTiles = coverTiles ?? Array.Empty<CoverTileData>();
            this.shapeName = shapeName;
        }

        public int CoverCount => coverTiles?.Length ?? 0;
        public int OccupiedCount => CoverCount + 1;

        public Vector2Int GetOccupiedOffset(int index)
        {
            return index == 0 ? animalOffset : coverTiles[index - 1].offset;
        }

        public Vector2Int GetMinOffset()
        {
            Vector2Int min = animalOffset;
            for (int i = 0; i < CoverCount; i++)
            {
                Vector2Int offset = coverTiles[i].offset;
                min = new Vector2Int(Mathf.Min(min.x, offset.x), Mathf.Min(min.y, offset.y));
            }

            return min;
        }

        public Vector2Int GetMaxOffset()
        {
            Vector2Int max = animalOffset;
            for (int i = 0; i < CoverCount; i++)
            {
                Vector2Int offset = coverTiles[i].offset;
                max = new Vector2Int(Mathf.Max(max.x, offset.x), Mathf.Max(max.y, offset.y));
            }

            return max;
        }

        public override string ToString()
        {
            return $"{shapeName}: Animal {animalId}, Covers {CoverCount}";
        }
    }
}
