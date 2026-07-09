using UnityEngine;

namespace ClearBlock.Sandtris
{
    [ExecuteAlways]
    public sealed class BackgroundFitter : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Camera targetCamera;
        [SerializeField, Min(1f)] private float overscan = 1.06f;
        [SerializeField] private Color tint = new Color(0.58f, 0.62f, 0.7f, 0.72f);

        private void Reset()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            targetCamera = Camera.main;
        }

        private void OnEnable()
        {
            Fit();
        }

        private void LateUpdate()
        {
            Fit();
        }

        public void Configure(SpriteRenderer renderer, Camera camera)
        {
            spriteRenderer = renderer;
            targetCamera = camera;
            Fit();
        }

        private void Fit()
        {
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponent<SpriteRenderer>();
            }

            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }

            if (spriteRenderer == null || spriteRenderer.sprite == null || targetCamera == null || !targetCamera.orthographic)
            {
                return;
            }

            spriteRenderer.color = tint;
            spriteRenderer.sortingOrder = -100;

            Vector3 cameraPosition = targetCamera.transform.position;
            transform.position = new Vector3(cameraPosition.x, cameraPosition.y, 0.75f);

            float worldHeight = targetCamera.orthographicSize * 2f;
            float worldWidth = worldHeight * targetCamera.aspect;
            Vector2 spriteSize = spriteRenderer.sprite.bounds.size;
            if (spriteSize.x <= 0f || spriteSize.y <= 0f)
            {
                return;
            }

            float scale = Mathf.Max(worldWidth / spriteSize.x, worldHeight / spriteSize.y) * overscan;
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
