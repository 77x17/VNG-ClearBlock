using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Video;

namespace ClearBlock.Sandtris
{
    public sealed class BackgroundVideoFitter : MonoBehaviour
    {
        [SerializeField] private VideoClip backgroundVideo;
        [SerializeField] private string streamingAssetsFileName = "background_video.mp4";
        [SerializeField] private bool preferStreamingAssetsUrl = true;
        [SerializeField] private SpriteRenderer fallbackSpriteRenderer;
        [SerializeField] private Camera targetCamera;
        [SerializeField, Min(1f)] private float overscan = 1.06f;
        [SerializeField] private Color tint = Color.white;
        [SerializeField, Min(16)] private int renderTextureWidth = 1080;
        [SerializeField, Min(16)] private int renderTextureHeight = 1920;
        [SerializeField, Min(0.1f)] private float depthFromCamera = 12f;
        [SerializeField] private int sortingOrder = -120;
        [SerializeField] private bool playInEditMode;
        [SerializeField] private bool loop = true;
        [SerializeField] private bool mute = true;
        [SerializeField] private bool hideFallbackWhenVideoReady = true;

        [Header("Dim Overlay")]
        [SerializeField] private bool useDimOverlay = true;
        [SerializeField] private Sprite overlaySprite;
        [SerializeField] private Color overlayColor = new Color(0f, 0f, 0f, 0.46f);
        [SerializeField] private int overlaySortingOrder = -80;
        [SerializeField, Min(1f)] private float overlayOverscan = 1.02f;

        private const string QuadName = "Background Video Quad";
        private const string OverlayName = "Background Video Overlay";

        private VideoPlayer videoPlayer;
        private Transform quadTransform;
        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;
        private SpriteRenderer overlayRenderer;
        private Material runtimeMaterial;
        private RenderTexture renderTexture;
        private bool createdVideoPlayer;
        private bool createdQuad;
        private bool createdMesh;
        private bool createdOverlay;

        private void Reset()
        {
            fallbackSpriteRenderer = GetComponent<SpriteRenderer>();
            targetCamera = Camera.main;
        }

        private void OnEnable()
        {
            if (ShouldRunVideo())
            {
                EnsureRuntimeObjects();
                ConfigureVideoPlayer();
                Fit();
                PrepareVideo();
            }
        }

        private void LateUpdate()
        {
            if (!ShouldRunVideo())
            {
                return;
            }

            EnsureRuntimeObjects();
            Fit();
            FitOverlay();
            UpdateFallbackVisibility();
        }

        private void OnDisable()
        {
            if (videoPlayer != null)
            {
                videoPlayer.prepareCompleted -= OnPrepared;
                videoPlayer.errorReceived -= OnVideoError;
                videoPlayer.Stop();
            }

            if (fallbackSpriteRenderer != null)
            {
                fallbackSpriteRenderer.enabled = true;
            }

            CleanupRuntimeObjects();
        }

        private void OnValidate()
        {
            overscan = Mathf.Max(1f, overscan);
            renderTextureWidth = Mathf.Max(16, renderTextureWidth);
            renderTextureHeight = Mathf.Max(16, renderTextureHeight);
            depthFromCamera = Mathf.Max(0.1f, depthFromCamera);
            overlayOverscan = Mathf.Max(1f, overlayOverscan);
        }

        public void Configure(VideoClip videoClip, SpriteRenderer fallbackRenderer, Camera camera)
        {
            backgroundVideo = videoClip;
            fallbackSpriteRenderer = fallbackRenderer;
            targetCamera = camera;
        }

        public void Configure(VideoClip videoClip, SpriteRenderer fallbackRenderer, Camera camera, string streamingFileName)
        {
            Configure(videoClip, fallbackRenderer, camera);
            streamingAssetsFileName = streamingFileName;
        }

        public void ConfigureOverlay(Sprite sprite, Color color, int sortingOrder)
        {
            overlaySprite = sprite;
            overlayColor = color;
            overlaySortingOrder = sortingOrder;
        }

        private bool ShouldRunVideo()
        {
            return HasVideoSource() && (Application.isPlaying || playInEditMode);
        }

        private void EnsureRuntimeObjects()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
            }

            if (fallbackSpriteRenderer == null)
            {
                fallbackSpriteRenderer = GetComponent<SpriteRenderer>();
            }

            EnsureVideoPlayer();
            EnsureQuad();
            EnsureDimOverlay();
            EnsureRenderTexture();
            EnsureMaterial();
        }

        private void EnsureVideoPlayer()
        {
            if (videoPlayer != null)
            {
                return;
            }

            videoPlayer = GetComponent<VideoPlayer>();
            if (videoPlayer == null)
            {
                videoPlayer = gameObject.AddComponent<VideoPlayer>();
                createdVideoPlayer = true;
            }

            videoPlayer.playOnAwake = false;
            videoPlayer.waitForFirstFrame = true;
            videoPlayer.skipOnDrop = true;
        }

        private void EnsureQuad()
        {
            if (quadTransform == null)
            {
                Transform parent = transform.parent != null ? transform.parent : transform;
                Transform found = parent.Find(QuadName);
                if (found == null)
                {
                    GameObject quadObject = new GameObject(QuadName);
                    quadObject.transform.SetParent(parent, false);
                    quadTransform = quadObject.transform;
                    createdQuad = true;
                }
                else
                {
                    quadTransform = found;
                }
            }

            if (meshFilter == null)
            {
                meshFilter = quadTransform.GetComponent<MeshFilter>();
                if (meshFilter == null)
                {
                    meshFilter = quadTransform.gameObject.AddComponent<MeshFilter>();
                }
            }

            if (meshRenderer == null)
            {
                meshRenderer = quadTransform.GetComponent<MeshRenderer>();
                if (meshRenderer == null)
                {
                    meshRenderer = quadTransform.gameObject.AddComponent<MeshRenderer>();
                }
            }

            if (meshFilter.sharedMesh == null)
            {
                meshFilter.sharedMesh = CreateQuadMesh();
                createdMesh = true;
            }

            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.sortingOrder = sortingOrder;
        }

        private void EnsureDimOverlay()
        {
            if (!useDimOverlay)
            {
                if (overlayRenderer != null)
                {
                    overlayRenderer.enabled = false;
                }

                return;
            }

            if (overlayRenderer == null)
            {
                Transform parent = transform.parent != null ? transform.parent : transform;
                Transform found = parent.Find(OverlayName);
                if (found == null)
                {
                    GameObject overlayObject = new GameObject(OverlayName);
                    overlayObject.transform.SetParent(parent, false);
                    overlayRenderer = overlayObject.AddComponent<SpriteRenderer>();
                    createdOverlay = true;
                }
                else
                {
                    overlayRenderer = found.GetComponent<SpriteRenderer>();
                    if (overlayRenderer == null)
                    {
                        overlayRenderer = found.gameObject.AddComponent<SpriteRenderer>();
                    }
                }
            }

            if (overlaySprite == null && fallbackSpriteRenderer != null)
            {
                overlaySprite = fallbackSpriteRenderer.sprite;
            }

            if (overlaySprite == null)
            {
                overlayRenderer.enabled = false;
                return;
            }

            overlayRenderer.enabled = true;
            overlayRenderer.sprite = overlaySprite;
            overlayRenderer.color = overlayColor;
            overlayRenderer.sortingOrder = overlaySortingOrder;
            FitOverlay();
        }

        private void EnsureRenderTexture()
        {
            if (renderTexture != null &&
                renderTexture.width == renderTextureWidth &&
                renderTexture.height == renderTextureHeight)
            {
                return;
            }

            if (renderTexture != null)
            {
                renderTexture.Release();
                DestroyObject(renderTexture);
            }

            renderTexture = new RenderTexture(renderTextureWidth, renderTextureHeight, 0, RenderTextureFormat.ARGB32)
            {
                name = "Background Video RT",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            renderTexture.Create();
        }

        private void EnsureMaterial()
        {
            if (runtimeMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader == null)
                {
                    shader = Shader.Find("Sprites/Default");
                }

                if (shader == null)
                {
                    shader = Shader.Find("Unlit/Texture");
                }

                if (shader == null)
                {
                    Debug.LogWarning("No unlit shader found for background video.", this);
                    return;
                }

                runtimeMaterial = new Material(shader)
                {
                    name = "Background Video Material"
                };
            }

            SetMaterialTexture(runtimeMaterial, renderTexture);
            SetMaterialColor(runtimeMaterial, tint);
            meshRenderer.sharedMaterial = runtimeMaterial;
        }

        private void ConfigureVideoPlayer()
        {
            if (videoPlayer == null || renderTexture == null)
            {
                return;
            }

            videoPlayer.prepareCompleted -= OnPrepared;
            videoPlayer.errorReceived -= OnVideoError;
            videoPlayer.prepareCompleted += OnPrepared;
            videoPlayer.errorReceived += OnVideoError;
            string streamingAssetUrl = preferStreamingAssetsUrl ? GetStreamingAssetUrl() : string.Empty;
            if (!string.IsNullOrEmpty(streamingAssetUrl))
            {
                videoPlayer.source = VideoSource.Url;
                videoPlayer.url = streamingAssetUrl;
            }
            else
            {
                videoPlayer.source = VideoSource.VideoClip;
                videoPlayer.clip = backgroundVideo;
            }

            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = renderTexture;
            videoPlayer.isLooping = loop;
            videoPlayer.audioOutputMode = mute ? VideoAudioOutputMode.None : VideoAudioOutputMode.Direct;
        }

        private void PrepareVideo()
        {
            if (videoPlayer == null || !HasVideoSource())
            {
                return;
            }

            if (videoPlayer.isPlaying)
            {
                return;
            }

            videoPlayer.Prepare();
        }

        private void OnPrepared(VideoPlayer preparedPlayer)
        {
            preparedPlayer.Play();
            UpdateFallbackVisibility();
        }

        private void OnVideoError(VideoPlayer source, string message)
        {
            Debug.LogWarning($"Background video failed: {message}", this);
            if (fallbackSpriteRenderer != null)
            {
                fallbackSpriteRenderer.enabled = true;
            }
        }

        private bool HasVideoSource()
        {
            return backgroundVideo != null || !string.IsNullOrWhiteSpace(streamingAssetsFileName);
        }

        private string GetStreamingAssetUrl()
        {
            if (string.IsNullOrWhiteSpace(streamingAssetsFileName))
            {
                return string.Empty;
            }

            string basePath = Application.streamingAssetsPath;
            if (string.IsNullOrEmpty(basePath))
            {
                return string.Empty;
            }

            return $"{basePath.TrimEnd('/', '\\')}/{streamingAssetsFileName.TrimStart('/', '\\')}";
        }

        private void UpdateFallbackVisibility()
        {
            if (fallbackSpriteRenderer == null || videoPlayer == null)
            {
                return;
            }

            bool videoReady = videoPlayer.isPrepared || videoPlayer.frame > 0;
            fallbackSpriteRenderer.enabled = !hideFallbackWhenVideoReady || !videoReady;
        }

        private void Fit()
        {
            if (targetCamera == null || !targetCamera.orthographic || quadTransform == null)
            {
                return;
            }

            Vector3 cameraPosition = targetCamera.transform.position;
            quadTransform.position = new Vector3(cameraPosition.x, cameraPosition.y, cameraPosition.z + depthFromCamera);
            quadTransform.rotation = Quaternion.identity;

            float worldHeight = targetCamera.orthographicSize * 2f;
            float worldWidth = worldHeight * targetCamera.aspect;
            quadTransform.localScale = new Vector3(worldWidth * overscan, worldHeight * overscan, 1f);
        }

        private void FitOverlay()
        {
            if (!useDimOverlay || overlayRenderer == null || overlayRenderer.sprite == null || targetCamera == null || !targetCamera.orthographic)
            {
                return;
            }

            Vector3 cameraPosition = targetCamera.transform.position;
            overlayRenderer.transform.position = new Vector3(cameraPosition.x, cameraPosition.y, 0.7f);

            float worldHeight = targetCamera.orthographicSize * 2f;
            float worldWidth = worldHeight * targetCamera.aspect;
            Vector2 spriteSize = overlayRenderer.sprite.bounds.size;
            if (spriteSize.x <= 0f || spriteSize.y <= 0f)
            {
                return;
            }

            float scale = Mathf.Max(worldWidth / spriteSize.x, worldHeight / spriteSize.y) * overlayOverscan;
            overlayRenderer.transform.localScale = new Vector3(scale, scale, 1f);
        }

        private void CleanupRuntimeObjects()
        {
            if (meshRenderer != null)
            {
                meshRenderer.sharedMaterial = null;
            }

            if (createdMesh && meshFilter != null && meshFilter.sharedMesh != null)
            {
                DestroyObject(meshFilter.sharedMesh);
                meshFilter.sharedMesh = null;
                createdMesh = false;
            }

            if (runtimeMaterial != null)
            {
                DestroyObject(runtimeMaterial);
                runtimeMaterial = null;
            }

            if (renderTexture != null)
            {
                renderTexture.Release();
                DestroyObject(renderTexture);
                renderTexture = null;
            }

            if (createdQuad && quadTransform != null)
            {
                DestroyObject(quadTransform.gameObject);
                createdQuad = false;
            }

            if (createdOverlay && overlayRenderer != null)
            {
                DestroyObject(overlayRenderer.gameObject);
                createdOverlay = false;
            }

            quadTransform = null;
            meshFilter = null;
            meshRenderer = null;
            overlayRenderer = null;

            if (createdVideoPlayer && videoPlayer != null)
            {
                DestroyObject(videoPlayer);
                videoPlayer = null;
                createdVideoPlayer = false;
            }
        }

        private static Mesh CreateQuadMesh()
        {
            Mesh mesh = new Mesh
            {
                name = "Background Video Quad Mesh"
            };

            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f)
            };
            mesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void SetMaterialTexture(Material material, Texture texture)
        {
            if (material.HasProperty("_BaseMap"))
            {
                material.SetTexture("_BaseMap", texture);
            }

            if (material.HasProperty("_MainTex"))
            {
                material.SetTexture("_MainTex", texture);
            }
        }

        private static void SetMaterialColor(Material material, Color color)
        {
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
        }

        private static void DestroyObject(Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }
    }
}
