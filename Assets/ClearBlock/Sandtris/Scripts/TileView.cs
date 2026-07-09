using DG.Tweening;
using TMPro;
using UnityEngine;

namespace ClearBlock.Sandtris
{
    public sealed class TileView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer bodyRenderer;
        [SerializeField] private Transform bodyRoot;
        [SerializeField] private GameObject borderRoot;
        [SerializeField] private SpriteRenderer[] borderRenderers;
        [SerializeField, Min(0.01f)] private float borderThickness = 0.08f;

        public int Id { get; private set; }
        public TileKind Kind { get; private set; }

        private Color currentColor = Color.white;

        private void Awake()
        {
            EnsureReferences();
        }

        public void SetTile(int id, TileKind kind, Color color, float cellSize, Sprite sprite = null)
        {
            EnsureReferences();
            HideLegacyLabels();

            Id = id;
            Kind = kind;
            currentColor = color;
            transform.localScale = Vector3.one;
            transform.localRotation = Quaternion.identity;

            if (bodyRenderer != null)
            {
                if (sprite != null)
                {
                    bodyRenderer.sprite = sprite;
                }

                bodyRenderer.color = color;
                bodyRenderer.sortingOrder = kind == TileKind.Animal ? 20 : 10;
                FitBodyToCell(cellSize);
            }

            ConfigureBorder(kind == TileKind.Animal, cellSize);
        }

        public Tween MoveTo(Vector3 worldPosition, float duration, Ease ease = Ease.OutQuad)
        {
            transform.DOKill();
            transform.localScale = Vector3.one;

            Sequence sequence = DOTween.Sequence();
            sequence.Append(transform.DOMove(worldPosition, duration).SetEase(ease));
            sequence.Append(transform.DOScale(new Vector3(1.07f, 0.93f, 1f), 0.045f).SetEase(Ease.OutQuad));
            sequence.Append(transform.DOScale(new Vector3(0.97f, 1.04f, 1f), 0.045f).SetEase(Ease.InOutSine));
            sequence.Append(transform.DOScale(Vector3.one, 0.075f).SetEase(Ease.OutBack));
            sequence.OnComplete(() =>
            {
                if (this != null)
                {
                    transform.position = worldPosition;
                    transform.localScale = Vector3.one;
                }
            });
            return sequence;
        }

        public void PlayEatEffect(float duration)
        {
            PlayEatEffect(duration, 0f);
        }

        public void PlayEatEffect(float duration, float delay)
        {
            transform.DOKill();
            transform.localScale = Vector3.one;

            SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                renderer.DOKill();
                Color rendererColor = renderer.color;
                rendererColor.a = 1f;
                renderer.color = renderer == bodyRenderer ? currentColor : rendererColor;
            }

            float popDuration = duration * 0.2f;
            float wobbleDuration = duration * 0.18f;
            float holdDuration = duration * 0.12f;
            float vanishDuration = duration * 0.5f;
            float rotateDirection = (Id % 2 == 0) ? 1f : -1f;

            Sequence sequence = DOTween.Sequence();
            if (delay > 0f)
            {
                sequence.PrependInterval(delay);
            }

            sequence.Append(transform.DOScale(Vector3.one * 1.22f, popDuration).SetEase(Ease.OutBack));
            sequence.Join(transform.DORotate(new Vector3(0f, 0f, rotateDirection * 6f), popDuration).SetEase(Ease.OutSine));
            sequence.Append(transform.DOScale(new Vector3(0.86f, 1.1f, 1f), wobbleDuration).SetEase(Ease.InOutSine));
            sequence.Join(transform.DORotate(new Vector3(0f, 0f, -rotateDirection * 4f), wobbleDuration).SetEase(Ease.InOutSine));
            sequence.Append(transform.DOScale(Vector3.one * 1.08f, holdDuration).SetEase(Ease.OutSine));
            sequence.Append(transform.DOScale(Vector3.zero, vanishDuration).SetEase(Ease.InBack));
            sequence.Join(transform.DORotate(new Vector3(0f, 0f, rotateDirection * 18f), vanishDuration).SetEase(Ease.InSine));

            float fadeDelay = delay + duration * 0.36f;
            float fadeDuration = duration * 0.48f;
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                renderer.DOFade(0f, fadeDuration).SetDelay(fadeDelay).SetEase(Ease.InQuad);
            }

            sequence.OnComplete(() =>
            {
                if (this != null)
                {
                    Destroy(gameObject);
                }
            });
        }

        public void SnapTo(Vector3 worldPosition)
        {
            transform.DOKill();
            transform.position = worldPosition;
            transform.localScale = Vector3.one;
            transform.localRotation = Quaternion.identity;
        }

        public void ConfigureReferences(
            SpriteRenderer body,
            GameObject border,
            SpriteRenderer[] borders)
        {
            bodyRenderer = body;
            bodyRoot = body != null ? body.transform : null;
            borderRoot = border;
            borderRenderers = borders;
        }

        private void EnsureReferences()
        {
            if (bodyRoot == null)
            {
                Transform foundBody = transform.Find("Body");
                if (foundBody != null)
                {
                    bodyRoot = foundBody;
                }
            }

            if (borderRoot == null)
            {
                Transform found = transform.Find("AnimalBorder");
                if (found != null)
                {
                    borderRoot = found.gameObject;
                }
            }

            if (bodyRenderer == null)
            {
                bodyRenderer = FindBodyRenderer();
            }

            if ((borderRenderers == null || borderRenderers.Length == 0) && borderRoot != null)
            {
                borderRenderers = borderRoot.GetComponentsInChildren<SpriteRenderer>(true);
            }

            EnsureDetachedBodyRenderer();
        }

        private void HideLegacyLabels()
        {
            TextMeshPro[] labels = GetComponentsInChildren<TextMeshPro>(true);
            for (int i = 0; i < labels.Length; i++)
            {
                labels[i].text = string.Empty;
                labels[i].gameObject.SetActive(false);
            }
        }

        private void ConfigureBorder(bool visible, float cellSize)
        {
            if (borderRoot == null)
            {
                return;
            }

            borderRoot.SetActive(visible);
            if (!visible || borderRenderers == null)
            {
                return;
            }

            float half = cellSize * 0.5f;
            float thickness = Mathf.Clamp(borderThickness * cellSize, 0.02f, cellSize * 0.25f);

            for (int i = 0; i < borderRenderers.Length; i++)
            {
                SpriteRenderer border = borderRenderers[i];
                if (border == null)
                {
                    continue;
                }

                border.color = Color.white;
                border.sortingOrder = 22;

                string lowerName = border.name.ToLowerInvariant();
                if (lowerName.Contains("top"))
                {
                    border.transform.localPosition = new Vector3(0f, half - thickness * 0.5f, -0.04f);
                    border.transform.localScale = new Vector3(cellSize, thickness, 1f);
                }
                else if (lowerName.Contains("bottom"))
                {
                    border.transform.localPosition = new Vector3(0f, -half + thickness * 0.5f, -0.04f);
                    border.transform.localScale = new Vector3(cellSize, thickness, 1f);
                }
                else if (lowerName.Contains("left"))
                {
                    border.transform.localPosition = new Vector3(-half + thickness * 0.5f, 0f, -0.04f);
                    border.transform.localScale = new Vector3(thickness, cellSize, 1f);
                }
                else
                {
                    border.transform.localPosition = new Vector3(half - thickness * 0.5f, 0f, -0.04f);
                    border.transform.localScale = new Vector3(thickness, cellSize, 1f);
                }
            }
        }

        private void FitBodyToCell(float cellSize)
        {
            if (bodyRenderer == null)
            {
                return;
            }

            float targetSize = cellSize * 0.9f;
            Sprite sprite = bodyRenderer.sprite;
            if (sprite == null)
            {
                SetBodyLocalTransform(Vector3.one * targetSize);
                return;
            }

            Vector2 spriteSize = sprite.bounds.size;
            if (spriteSize.x <= Mathf.Epsilon || spriteSize.y <= Mathf.Epsilon)
            {
                SetBodyLocalTransform(Vector3.one * targetSize);
                return;
            }

            SetBodyLocalTransform(new Vector3(
                targetSize / spriteSize.x,
                targetSize / spriteSize.y,
                1f));
        }

        private void SetBodyLocalTransform(Vector3 localScale)
        {
            Transform target = bodyRoot != null ? bodyRoot : bodyRenderer.transform;
            target.localPosition = Vector3.zero;
            target.localRotation = Quaternion.identity;
            target.localScale = localScale;
        }

        private SpriteRenderer FindBodyRenderer()
        {
            SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer renderer = renderers[i];
                if (renderer == null || IsBorderRenderer(renderer))
                {
                    continue;
                }

                return renderer;
            }

            return null;
        }

        private bool IsBorderRenderer(SpriteRenderer renderer)
        {
            if (renderer == null || borderRoot == null)
            {
                return false;
            }

            return renderer.transform == borderRoot.transform || renderer.transform.IsChildOf(borderRoot.transform);
        }

        private void EnsureDetachedBodyRenderer()
        {
            if (bodyRenderer == null)
            {
                return;
            }

            if (bodyRenderer.transform != transform)
            {
                bodyRoot = bodyRenderer.transform;
                return;
            }

            SpriteRenderer rootRenderer = bodyRenderer;
            Transform existingBody = transform.Find("Body");
            SpriteRenderer childRenderer = existingBody != null ? existingBody.GetComponent<SpriteRenderer>() : null;
            if (childRenderer == null)
            {
                GameObject bodyObject = new GameObject("Body");
                bodyObject.transform.SetParent(transform, false);
                childRenderer = bodyObject.AddComponent<SpriteRenderer>();
            }

            CopyRendererSettings(rootRenderer, childRenderer);
            rootRenderer.enabled = false;
            bodyRenderer = childRenderer;
            bodyRoot = childRenderer.transform;
        }

        private static void CopyRendererSettings(SpriteRenderer source, SpriteRenderer target)
        {
            target.sprite = source.sprite;
            target.color = source.color;
            target.sharedMaterial = source.sharedMaterial;
            target.sortingLayerID = source.sortingLayerID;
            target.sortingOrder = source.sortingOrder;
            target.maskInteraction = source.maskInteraction;
            target.flipX = source.flipX;
            target.flipY = source.flipY;
            target.enabled = true;
        }
    }
}
