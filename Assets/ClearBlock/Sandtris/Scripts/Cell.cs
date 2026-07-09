namespace ClearBlock.Sandtris
{
    public sealed class Cell
    {
        public TileInstance Tile { get; set; }
        public bool IsEmpty => Tile == null;
    }
}
