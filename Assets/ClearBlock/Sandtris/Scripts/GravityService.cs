using System.Collections;
using DG.Tweening;
using UnityEngine;

namespace ClearBlock.Sandtris
{
    public sealed class GravityService : MonoBehaviour
    {
        [SerializeField] private GridManager grid;
        [SerializeField, Min(0.01f)] private float baseMoveDuration = 0.13f;
        [SerializeField, Min(0f)] private float durationPerCell = 0.055f;

        public IEnumerator CollapseAllColumns()
        {
            float longestDuration = 0f;

            for (int x = 0; x < grid.Width; x++)
            {
                int writeY = 0;

                for (int readY = 0; readY < grid.Height; readY++)
                {
                    Vector2Int from = new Vector2Int(x, readY);
                    TileInstance tile = grid.GetTile(from);
                    if (tile == null)
                    {
                        continue;
                    }

                    Vector2Int to = new Vector2Int(x, writeY);
                    if (from != to)
                    {
                        int distance = readY - writeY;
                        grid.MoveTile(from, to, false);

                        if (tile.View != null)
                        {
                            float duration = baseMoveDuration + (durationPerCell * distance);
                            Tween tween = tile.View.MoveTo(grid.GridToWorld(to), duration, Ease.OutCubic);
                            longestDuration = Mathf.Max(longestDuration, tween.Duration());
                        }
                    }

                    writeY++;
                }
            }

            if (longestDuration > 0f)
            {
                yield return new WaitForSeconds(longestDuration);
            }
        }
    }
}
