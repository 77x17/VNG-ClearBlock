using System.Collections.Generic;
using UnityEngine;

namespace ClearBlock.Sandtris
{
    [ExecuteAlways]
    public sealed class NextPiecePreview : MonoBehaviour
    {
        [Header("Box")]
        [SerializeField] private Sprite boxSprite;
        [SerializeField] private Vector2 boxSize = new Vector2(2.1f, 3f);
        [SerializeField] private Color boxFillColor = new Color(0.035f, 0.04f, 0.05f, 0.72f);
        [SerializeField] private Color boxFrameColor = new Color(0.78f, 0.86f, 1f, 0.9f);
        [SerializeField, Min(0.01f)] private float frameThickness = 0.06f;
        [SerializeField, Min(0f)] private float previewPadding = 0.18f;
        [SerializeField, Min(0.1f)] private float contentScale = 0.72f;

        private readonly List<TileView> spawnedViews = new List<TileView>();
        private Transform boxRoot;
        private SpriteRenderer fillRenderer;
        private readonly SpriteRenderer[] frameRenderers = new SpriteRenderer[4];

        private void OnEnable()
        {
            EnsureBoxVisuals(boxSprite);
        }

        private void OnValidate()
        {
            boxSize = new Vector2(Mathf.Max(0.5f, boxSize.x), Mathf.Max(0.5f, boxSize.y));
            frameThickness = Mathf.Max(0.01f, frameThickness);
            previewPadding = Mathf.Max(0f, previewPadding);
            contentScale = Mathf.Max(0.1f, contentScale);
            EnsureBoxVisuals(boxSprite);
        }

        public void Configure(Sprite frameSprite)
        {
            boxSprite = frameSprite;
            EnsureBoxVisuals(boxSprite);
        }

        public void Configure(Sprite frameSprite, Vector2 previewBoxSize, float previewContentScale, float padding)
        {
            boxSprite = frameSprite;
            boxSize = new Vector2(Mathf.Max(0.5f, previewBoxSize.x), Mathf.Max(0.5f, previewBoxSize.y));
            contentScale = Mathf.Max(0.1f, previewContentScale);
            previewPadding = Mathf.Max(0f, padding);
            EnsureBoxVisuals(boxSprite);
        }

        public void SetPreview(PieceData data, GridManager grid, TileView tilePrefab)
        {
            ClearPreview();

            if (grid == null || tilePrefab == null)
            {
                return;
            }

            if (boxSprite == null)
            {
                boxSprite = grid.BaseSprite;
            }

            EnsureBoxVisuals(boxSprite);
            Vector2 center = GetShapeCenter(data);
            float basePreviewCellSize = grid.CellSize * contentScale;
            float previewCellSize = basePreviewCellSize * GetPreviewScale(data, basePreviewCellSize);

            TileView animal = Instantiate(tilePrefab, transform);
            animal.name = "PreviewAnimal";
            animal.transform.localPosition = OffsetToLocalPosition(data.animalOffset, center, previewCellSize);
            animal.SetTile(data.animalId, TileKind.Animal, grid.GetColorForId(data.animalId), previewCellSize, grid.GetSpriteForId(data.animalId));
            spawnedViews.Add(animal);

            for (int i = 0; i < data.CoverCount; i++)
            {
                CoverTileData cover = data.coverTiles[i];
                TileView coverView = Instantiate(tilePrefab, transform);
                coverView.name = $"PreviewCover_{i}_{cover.tileId}";
                coverView.transform.localPosition = OffsetToLocalPosition(cover.offset, center, previewCellSize);
                coverView.SetTile(cover.tileId, TileKind.Cover, grid.GetColorForId(cover.tileId), previewCellSize, grid.GetSpriteForId(cover.tileId));
                spawnedViews.Add(coverView);
            }
        }

        private static Vector2 GetShapeCenter(PieceData data)
        {
            Vector2Int min = data.GetMinOffset();
            Vector2Int max = data.GetMaxOffset();
            return new Vector2((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f);
        }

        private static Vector3 OffsetToLocalPosition(Vector2Int offset, Vector2 center, float cellSize)
        {
            Vector2 centeredOffset = new Vector2(offset.x, offset.y) - center;
            return new Vector3(centeredOffset.x * cellSize, centeredOffset.y * cellSize, 0f);
        }

        private float GetPreviewScale(PieceData data, float cellSize)
        {
            Vector2Int min = data.GetMinOffset();
            Vector2Int max = data.GetMaxOffset();
            float shapeWidth = Mathf.Max(1, max.x - min.x + 1) * cellSize;
            float shapeHeight = Mathf.Max(1, max.y - min.y + 1) * cellSize;
            float availableWidth = Mathf.Max(cellSize * 0.5f, boxSize.x - previewPadding * 2f);
            float availableHeight = Mathf.Max(cellSize * 0.5f, boxSize.y - previewPadding * 2f);
            return Mathf.Min(1f, availableWidth / shapeWidth, availableHeight / shapeHeight);
        }

        private void ClearPreview()
        {
            for (int i = spawnedViews.Count - 1; i >= 0; i--)
            {
                TileView view = spawnedViews[i];
                if (view == null)
                {
                    continue;
                }

                if (Application.isPlaying)
                {
                    Destroy(view.gameObject);
                }
                else
                {
                    DestroyImmediate(view.gameObject);
                }
            }

            spawnedViews.Clear();
        }

        private void EnsureBoxVisuals(Sprite sprite)
        {
            if (sprite == null)
            {
                return;
            }

            if (boxRoot == null)
            {
                Transform found = transform.Find("Preview Box");
                boxRoot = found != null ? found : new GameObject("Preview Box").transform;
                boxRoot.SetParent(transform, false);
            }

            if (fillRenderer == null)
            {
                Transform fill = boxRoot.Find("Fill");
                fillRenderer = fill != null ? fill.GetComponent<SpriteRenderer>() : null;
                if (fillRenderer == null)
                {
                    GameObject fillObject = new GameObject("Fill");
                    fillObject.transform.SetParent(boxRoot, false);
                    fillRenderer = fillObject.AddComponent<SpriteRenderer>();
                }
            }

            fillRenderer.sprite = sprite;
            fillRenderer.color = boxFillColor;
            fillRenderer.sortingOrder = 4;
            fillRenderer.transform.localPosition = new Vector3(0f, 0f, 0.08f);
            fillRenderer.transform.localScale = new Vector3(boxSize.x, boxSize.y, 1f);

            ConfigureFramePart(0, "Top", sprite, new Vector3(0f, boxSize.y * 0.5f, 0.05f), new Vector3(boxSize.x, frameThickness, 1f));
            ConfigureFramePart(1, "Bottom", sprite, new Vector3(0f, -boxSize.y * 0.5f, 0.05f), new Vector3(boxSize.x, frameThickness, 1f));
            ConfigureFramePart(2, "Left", sprite, new Vector3(-boxSize.x * 0.5f, 0f, 0.05f), new Vector3(frameThickness, boxSize.y, 1f));
            ConfigureFramePart(3, "Right", sprite, new Vector3(boxSize.x * 0.5f, 0f, 0.05f), new Vector3(frameThickness, boxSize.y, 1f));
        }

        private void ConfigureFramePart(int index, string name, Sprite sprite, Vector3 localPosition, Vector3 localScale)
        {
            SpriteRenderer renderer = frameRenderers[index];
            if (renderer == null)
            {
                Transform found = boxRoot.Find(name);
                renderer = found != null ? found.GetComponent<SpriteRenderer>() : null;
                if (renderer == null)
                {
                    GameObject frameObject = new GameObject(name);
                    frameObject.transform.SetParent(boxRoot, false);
                    renderer = frameObject.AddComponent<SpriteRenderer>();
                }

                frameRenderers[index] = renderer;
            }

            renderer.sprite = sprite;
            renderer.color = boxFrameColor;
            renderer.sortingOrder = 6;
            renderer.transform.localPosition = localPosition;
            renderer.transform.localScale = localScale;
        }
    }
}
