using System.Collections.Generic;
using UnityEngine;

namespace ClearBlock.Sandtris
{
    public sealed class GridManager : MonoBehaviour
    {
        [Header("Grid")]
        [SerializeField, Min(2)] private int width = 6;
        [SerializeField, Min(4)] private int height = 12;
        [SerializeField, Min(0.2f)] private float cellSize = 1f;

        [Header("Scene Roots")]
        [SerializeField] private Transform tilesRoot;
        [SerializeField] private Transform boardVisualRoot;

        [Header("Visuals")]
        [SerializeField] private Sprite squareSprite;
        [SerializeField] private Sprite[] idSprites;
        [SerializeField] private Color boardCellColor = new Color(0.11f, 0.12f, 0.14f, 0.78f);
        [SerializeField] private Color boardFrameColor = new Color(0.78f, 0.82f, 0.9f, 0.9f);
        [SerializeField]
        private Color[] idColors =
        {
            new Color(0.92f, 0.18f, 0.2f),
            new Color(0.12f, 0.72f, 0.28f),
            new Color(0.96f, 0.82f, 0.18f),
            new Color(0.20f, 0.48f, 0.95f),
            new Color(0.93f, 0.38f, 0.86f),
            new Color(0.14f, 0.78f, 0.84f)
        };

        private Cell[,] cells;

        public int Width => width;
        public int Height => height;
        public float CellSize => cellSize;
        public Transform TileRoot => tilesRoot != null ? tilesRoot : transform;
        public Transform BoardVisualRoot => boardVisualRoot;
        public Sprite BaseSprite => squareSprite;

        private void Awake()
        {
            InitializeGrid();
        }

        private void Start()
        {
            BuildBoardVisuals();
        }

        private void OnValidate()
        {
            width = Mathf.Max(2, width);
            height = Mathf.Max(4, height);
            cellSize = Mathf.Max(0.2f, cellSize);
        }

        public void InitializeGrid()
        {
            cells = new Cell[width, height];
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    cells[x, y] = new Cell();
                }
            }
        }

        public void ClearAllTiles()
        {
            EnsureGrid();

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    TileInstance tile = cells[x, y].Tile;
                    if (tile?.View != null)
                    {
                        Destroy(tile.View.gameObject);
                    }

                    cells[x, y].Tile = null;
                }
            }
        }

        public bool IsInside(Vector2Int position)
        {
            return position.x >= 0 && position.x < width && position.y >= 0 && position.y < height;
        }

        public bool IsEmpty(Vector2Int position)
        {
            return IsInside(position) && GetTile(position) == null;
        }

        public TileInstance GetTile(Vector2Int position)
        {
            EnsureGrid();
            return IsInside(position) ? cells[position.x, position.y].Tile : null;
        }

        public void SetTile(TileInstance tile)
        {
            EnsureGrid();
            if (tile == null || !IsInside(tile.Position))
            {
                return;
            }

            cells[tile.Position.x, tile.Position.y].Tile = tile;
            if (tile.View != null)
            {
                tile.View.transform.SetParent(TileRoot, true);
                tile.View.SnapTo(GridToWorld(tile.Position));
                tile.View.name = $"Tile_{tile.TileId}_{tile.Position.x}_{tile.Position.y}";
            }
        }

        public void ClearTile(Vector2Int position)
        {
            EnsureGrid();
            if (IsInside(position))
            {
                cells[position.x, position.y].Tile = null;
            }
        }

        public void MoveTile(Vector2Int from, Vector2Int to, bool snapView)
        {
            EnsureGrid();
            if (!IsInside(from) || !IsInside(to) || from == to)
            {
                return;
            }

            TileInstance tile = cells[from.x, from.y].Tile;
            cells[from.x, from.y].Tile = null;
            cells[to.x, to.y].Tile = tile;

            if (tile != null)
            {
                tile.Position = to;
                if (tile.View != null)
                {
                    tile.View.name = $"Tile_{tile.TileId}_{to.x}_{to.y}";
                    if (snapView)
                    {
                        tile.View.SnapTo(GridToWorld(to));
                    }
                }
            }
        }

        public void SnapAllTilesToGrid()
        {
            EnsureGrid();
            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    TileInstance tile = cells[x, y].Tile;
                    if (tile?.View == null)
                    {
                        continue;
                    }

                    Vector2Int position = new Vector2Int(x, y);
                    tile.Position = position;
                    tile.View.SnapTo(GridToWorld(position));
                    tile.View.name = $"Tile_{tile.TileId}_{x}_{y}";
                }
            }
        }

        public Vector3 GridToWorld(Vector2Int position)
        {
            float centeredX = (position.x - ((width - 1) * 0.5f)) * cellSize;
            return transform.position + new Vector3(centeredX, position.y * cellSize, 0f);
        }

        public Color GetColorForId(int id)
        {
            if (GetSpriteForId(id) != squareSprite)
            {
                return Color.white;
            }

            if (idColors == null || idColors.Length == 0)
            {
                return Color.white;
            }

            int wrapped = Mathf.Abs(id) % idColors.Length;
            return idColors[wrapped];
        }

        public Sprite GetSpriteForId(int id)
        {
            if (idSprites != null && id >= 0 && id < idSprites.Length && idSprites[id] != null)
            {
                return idSprites[id];
            }

            return squareSprite;
        }

        public Vector2Int GetDefaultSpawnPosition(PieceData pieceData)
        {
            Vector2Int min = pieceData.GetMinOffset();
            Vector2Int max = pieceData.GetMaxOffset();

            int anchorX = Mathf.Clamp(width / 2, -min.x, width - 1 - max.x);
            int anchorY = height - 1 - max.y;
            if (min.y < 0)
            {
                anchorY = Mathf.Max(anchorY, -min.y);
            }

            return new Vector2Int(anchorX, anchorY);
        }

        public bool CanOccupyPiece(Vector2Int anchorPosition, PieceData pieceData)
        {
            HashSet<Vector2Int> checkedPositions = new HashSet<Vector2Int>();
            for (int i = 0; i < pieceData.OccupiedCount; i++)
            {
                Vector2Int position = anchorPosition + pieceData.GetOccupiedOffset(i);
                if (checkedPositions.Contains(position) || !IsInside(position) || !IsEmpty(position))
                {
                    return false;
                }

                checkedPositions.Add(position);
            }

            return true;
        }

        public void BuildBoardVisuals()
        {
            if (boardVisualRoot == null || squareSprite == null)
            {
                return;
            }

            for (int i = boardVisualRoot.childCount - 1; i >= 0; i--)
            {
                GameObject child = boardVisualRoot.GetChild(i).gameObject;
                if (Application.isPlaying)
                {
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }

            for (int x = 0; x < width; x++)
            {
                for (int y = 0; y < height; y++)
                {
                    GameObject cellObject = new GameObject($"Cell_{x}_{y}");
                    cellObject.transform.SetParent(boardVisualRoot, false);
                    cellObject.transform.position = GridToWorld(new Vector2Int(x, y));

                    SpriteRenderer renderer = cellObject.AddComponent<SpriteRenderer>();
                    renderer.sprite = squareSprite;
                    renderer.color = boardCellColor;
                    renderer.sortingOrder = -20;
                    renderer.transform.localScale = Vector3.one * (cellSize * 0.94f);
                }
            }

            CreateFrame("FrameTop", new Vector2(0f, height - 0.5f), new Vector2(width * cellSize, 0.06f));
            CreateFrame("FrameBottom", new Vector2(0f, -0.5f), new Vector2(width * cellSize, 0.06f));
            CreateFrame("FrameLeft", new Vector2((-width * 0.5f) - 0.03f, (height - 1) * 0.5f), new Vector2(0.06f, height * cellSize));
            CreateFrame("FrameRight", new Vector2((width * 0.5f) - 0.03f, (height - 1) * 0.5f), new Vector2(0.06f, height * cellSize));
        }

        private void CreateFrame(string name, Vector2 localCenter, Vector2 size)
        {
            GameObject frame = new GameObject(name);
            frame.transform.SetParent(boardVisualRoot, false);
            frame.transform.position = transform.position + new Vector3(localCenter.x * cellSize, localCenter.y * cellSize, 0.02f);

            SpriteRenderer renderer = frame.AddComponent<SpriteRenderer>();
            renderer.sprite = squareSprite;
            renderer.color = boardFrameColor;
            renderer.sortingOrder = -10;
            renderer.transform.localScale = new Vector3(size.x, size.y, 1f);
        }

        private void EnsureGrid()
        {
            if (cells == null || cells.GetLength(0) != width || cells.GetLength(1) != height)
            {
                InitializeGrid();
            }
        }
    }
}
