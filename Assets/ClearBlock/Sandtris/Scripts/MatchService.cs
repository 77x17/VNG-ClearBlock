using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ClearBlock.Sandtris
{
    public sealed class MatchService : MonoBehaviour
    {
        private static readonly Vector2Int[] Directions =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        [SerializeField] private GridManager grid;
        [SerializeField, Min(0.01f)] private float eatEffectDuration = 0.44f;
        [SerializeField, Min(0f)] private float eatStaggerDelay = 0.035f;
        [SerializeField, Min(0f)] private float maxEatStaggerDelay = 0.18f;
        [SerializeField, Min(1)] private int pointsPerTile = 10;
        [SerializeField, Min(0)] private int clusterBonusPerExtraTile = 5;

        public List<TileInstance> FindEatableTiles(Vector2Int animalPosition, int animalId)
        {
            List<TileInstance> result = new List<TileInstance>();
            HashSet<Vector2Int> visited = new HashSet<Vector2Int>();

            foreach (Vector2Int direction in Directions)
            {
                Vector2Int neighbor = animalPosition + direction;
                TileInstance tile = grid.GetTile(neighbor);
                if (tile == null || tile.TileId != animalId || visited.Contains(neighbor))
                {
                    continue;
                }

                FloodFill(neighbor, animalId, visited, result);
            }

            return result;
        }

        public int CalculateScore(int tileCount)
        {
            if (tileCount <= 0)
            {
                return 0;
            }

            return (tileCount * pointsPerTile) + ((tileCount - 1) * clusterBonusPerExtraTile);
        }

        public IEnumerator RemoveTiles(List<TileInstance> tiles)
        {
            if (tiles == null || tiles.Count == 0)
            {
                yield break;
            }

            float longestDelay = 0f;
            for (int i = 0; i < tiles.Count; i++)
            {
                TileInstance tile = tiles[i];
                if (tile == null)
                {
                    continue;
                }

                grid.ClearTile(tile.Position);
                if (tile.View != null)
                {
                    float delay = Mathf.Min(maxEatStaggerDelay, i * eatStaggerDelay);
                    longestDelay = Mathf.Max(longestDelay, delay);
                    tile.View.PlayEatEffect(eatEffectDuration, delay);
                }
            }

            yield return new WaitForSeconds(eatEffectDuration + longestDelay);
        }

        private void FloodFill(
            Vector2Int start,
            int targetId,
            HashSet<Vector2Int> visited,
            List<TileInstance> result)
        {
            Queue<Vector2Int> queue = new Queue<Vector2Int>();
            queue.Enqueue(start);
            visited.Add(start);

            while (queue.Count > 0)
            {
                Vector2Int position = queue.Dequeue();
                TileInstance tile = grid.GetTile(position);
                if (tile == null || tile.TileId != targetId)
                {
                    continue;
                }

                result.Add(tile);

                foreach (Vector2Int direction in Directions)
                {
                    Vector2Int next = position + direction;
                    if (visited.Contains(next))
                    {
                        continue;
                    }

                    TileInstance nextTile = grid.GetTile(next);
                    if (nextTile == null || nextTile.TileId != targetId)
                    {
                        continue;
                    }

                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
        }
    }
}
