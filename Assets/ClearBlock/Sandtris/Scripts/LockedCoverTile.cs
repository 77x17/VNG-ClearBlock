using UnityEngine;

namespace ClearBlock.Sandtris
{
    public readonly struct LockedCoverTile
    {
        public int TileId { get; }
        public Vector2Int Position { get; }
        public TileView View { get; }

        public LockedCoverTile(int tileId, Vector2Int position, TileView view)
        {
            TileId = tileId;
            Position = position;
            View = view;
        }
    }
}
