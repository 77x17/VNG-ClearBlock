using System.Collections.Generic;
using UnityEngine;

namespace ClearBlock.Sandtris
{
    public sealed class PieceSpawner : MonoBehaviour
    {
        [SerializeField] private GridManager grid;
        [SerializeField] private PieceController piecePrefab;
        [SerializeField] private TileView tilePrefab;
        [SerializeField] private Transform activePieceRoot;
        [SerializeField] private NextPiecePreview nextPiecePreview;
        [SerializeField, Min(1)] private int idCount = 4;

        [Header("Cover Layers")]
        [SerializeField, Min(1)] private int coverLayerCount = 1;
        [SerializeField, Min(1)] private int minTilesPerLayer = 1;
        [SerializeField, Min(1)] private int maxTilesPerLayer = 3;

        private PieceData nextPiece;
        private bool hasNextPiece;

        public Transform ActivePieceRoot => activePieceRoot != null ? activePieceRoot : transform;

        private void OnValidate()
        {
            idCount = Mathf.Max(1, idCount);
            coverLayerCount = Mathf.Max(1, coverLayerCount);
            minTilesPerLayer = Mathf.Max(1, minTilesPerLayer);
            maxTilesPerLayer = Mathf.Max(minTilesPerLayer, maxTilesPerLayer);
        }

        public void Initialize()
        {
            if (!hasNextPiece)
            {
                nextPiece = CreateRandomPiece();
                hasNextPiece = true;
            }

            UpdatePreview();
        }

        public bool TrySpawn(GameManager gameManager, out PieceController piece)
        {
            Initialize();
            piece = null;

            Vector2Int spawnPosition = grid.GetDefaultSpawnPosition(nextPiece);
            if (!grid.CanOccupyPiece(spawnPosition, nextPiece))
            {
                return false;
            }

            Transform parent = activePieceRoot != null ? activePieceRoot : transform;
            piece = Instantiate(piecePrefab, parent);
            piece.Initialize(nextPiece, spawnPosition, grid, tilePrefab, gameManager);

            nextPiece = CreateRandomPiece();
            hasNextPiece = true;
            UpdatePreview();
            return true;
        }

        public PieceData PeekNext()
        {
            Initialize();
            return nextPiece;
        }

        private PieceData CreateRandomPiece()
        {
            int animalId = Random.Range(0, idCount);
            int maxRowWidth = grid != null
                ? Mathf.Clamp(maxTilesPerLayer, 1, grid.Width)
                : Mathf.Max(1, maxTilesPerLayer);
            int minRowWidth = Mathf.Clamp(minTilesPerLayer, 1, maxRowWidth);

            int leftBound = maxRowWidth / 2;
            int rightBound = maxRowWidth - leftBound - 1;
            List<int> previousLayerXs = new List<int> { 0 };
            List<CoverTileData> coverTiles = new List<CoverTileData>(coverLayerCount * maxRowWidth);

            for (int layer = 1; layer <= coverLayerCount; layer++)
            {
                int tileCount = Random.Range(minRowWidth, maxRowWidth + 1);
                int connectorX = previousLayerXs[Random.Range(0, previousLayerXs.Count)];

                int startMin = Mathf.Max(-leftBound, connectorX - tileCount + 1);
                int startMax = Mathf.Min(rightBound - tileCount + 1, connectorX);
                int startX = startMin <= startMax
                    ? Random.Range(startMin, startMax + 1)
                    : Mathf.Clamp(connectorX - (tileCount / 2), -leftBound, rightBound - tileCount + 1);

                previousLayerXs.Clear();
                for (int i = 0; i < tileCount; i++)
                {
                    int x = startX + i;
                    previousLayerXs.Add(x);
                    coverTiles.Add(new CoverTileData(
                        new Vector2Int(x, layer),
                        Random.Range(0, idCount)));
                }
            }

            string shapeName = $"Layers{coverLayerCount}_{minRowWidth}-{maxRowWidth}";
            return new PieceData(animalId, Vector2Int.zero, coverTiles.ToArray(), shapeName);
        }

        private void UpdatePreview()
        {
            if (nextPiecePreview != null)
            {
                nextPiecePreview.SetPreview(nextPiece, grid, tilePrefab);
            }
        }

    }
}
