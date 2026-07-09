using UnityEngine;

namespace ClearBlock.Sandtris
{
    public sealed class TileInstance
    {
        public int TileId { get; }
        public Vector2Int Position { get; set; }
        public TileView View { get; }

        public TileInstance(int tileId, Vector2Int position, TileView view)
        {
            TileId = tileId;
            Position = position;
            View = view;
        }
    }
}
