using System.IO;
using ClearBlock.Sandtris;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

namespace ClearBlock.Sandtris.Editor
{
    public static class SandtrisSceneBuilder
    {
        private const string RootFolder = "Assets/ClearBlock/Sandtris";
        private const string ArtFolder = RootFolder + "/Art";
        private const string PrefabFolder = RootFolder + "/Prefabs";
        private const string ScenePath = "Assets/Scenes/SandtrisDemo.unity";
        private const string SquarePath = ArtFolder + "/Square.png";
        private const int TileArtCount = 4;
        private const string TilePrefabPath = PrefabFolder + "/TileView.prefab";
        private const string PiecePrefabPath = PrefabFolder + "/FallingPiece.prefab";
        private const string BackgroundPath = ArtFolder + "/background.jpg";
        private const string BackgroundVideoFileName = "background_video.mp4";
        private const string BackgroundVideoPath = ArtFolder + "/background_video.mp4";
        private const string StreamingAssetsFolder = "Assets/StreamingAssets";
        private const string StreamingBackgroundVideoPath = StreamingAssetsFolder + "/background_video.mp4";

        [MenuItem("ClearBlock/Sandtris/Build Demo Scene")]
        public static void BuildDemoScene()
        {
            EnsureFolders();

            Sprite squareSprite = EnsureSquareSprite();
            Sprite[] idSprites = EnsureTileSprites(TileArtCount);
            Sprite backgroundSprite = EnsureBackgroundSprite();
            VideoClip backgroundVideo = EnsureBackgroundVideo();
            TileView tilePrefab = EnsureTilePrefab(squareSprite);
            PieceController piecePrefab = EnsurePiecePrefab();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject gameRoot = new GameObject("Sandtris Game");
            Transform gameRootTransform = gameRoot.transform;

            Transform boardVisualRoot = CreateChild("Board Visuals", gameRootTransform).transform;
            Transform tilesRoot = CreateChild("Locked Tiles", gameRootTransform).transform;
            Transform activePieceRoot = CreateChild("Active Piece", gameRootTransform).transform;
            Transform effectsRoot = CreateChild("Effects", gameRootTransform).transform;

            GameObject gridObject = CreateChild("Grid Manager", gameRootTransform);
            gridObject.transform.position = new Vector3(-1.05f, 0.45f, 0f);
            GridManager grid = gridObject.AddComponent<GridManager>();
            SetSerialized(grid, "width", 6);
            SetSerialized(grid, "height", 12);
            SetSerialized(grid, "cellSize", 0.78f);
            SetSerialized(grid, "tilesRoot", tilesRoot);
            SetSerialized(grid, "boardVisualRoot", boardVisualRoot);
            SetSerialized(grid, "squareSprite", squareSprite);
            SetSerialized(grid, "idSprites", idSprites);
            grid.BuildBoardVisuals();

            GameObject servicesObject = CreateChild("Services", gameRootTransform);
            MatchService matchService = servicesObject.AddComponent<MatchService>();
            GravityService gravityService = servicesObject.AddComponent<GravityService>();
            ScoreManager scoreManager = servicesObject.AddComponent<ScoreManager>();
            PieceSpawner pieceSpawner = servicesObject.AddComponent<PieceSpawner>();

            GameObject feedbackObject = CreateChild("Board Feedback", gameRootTransform);
            BoardFeedback boardFeedback = feedbackObject.AddComponent<BoardFeedback>();
            boardFeedback.Configure(boardVisualRoot, tilesRoot, activePieceRoot);

            SetSerialized(matchService, "grid", grid);
            SetSerialized(gravityService, "grid", grid);

            Transform previewRoot = CreateChild("Next Piece Preview", gameRootTransform).transform;
            previewRoot.position = new Vector3(2.7f, 7.1f, 0f);
            previewRoot.localScale = Vector3.one;
            NextPiecePreview nextPiecePreview = previewRoot.gameObject.AddComponent<NextPiecePreview>();
            nextPiecePreview.Configure(squareSprite, new Vector2(2.1f, 3f), 0.72f, 0.18f);

            SetSerialized(pieceSpawner, "grid", grid);
            SetSerialized(pieceSpawner, "piecePrefab", piecePrefab);
            SetSerialized(pieceSpawner, "tilePrefab", tilePrefab);
            SetSerialized(pieceSpawner, "activePieceRoot", activePieceRoot);
            SetSerialized(pieceSpawner, "nextPiecePreview", nextPiecePreview);
            SetSerialized(pieceSpawner, "idCount", 4);
            SetSerialized(pieceSpawner, "coverLayerCount", 1);
            SetSerialized(pieceSpawner, "minTilesPerLayer", 1);
            SetSerialized(pieceSpawner, "maxTilesPerLayer", 3);

            GameObject canvasObject = CreateCanvas(out TMP_Text scoreText, out TMP_Text speedText, out TMP_Text stateText, out GameObject gameOverPanel, out Button restartButton);
            canvasObject.transform.SetParent(gameRootTransform, false);
            SetSerialized(scoreManager, "scoreText", scoreText);
            SetSerialized(scoreManager, "speedText", speedText);

            GameObject gameManagerObject = CreateChild("Game Manager", gameRootTransform);
            GameManager gameManager = gameManagerObject.AddComponent<GameManager>();
            SetSerialized(gameManager, "grid", grid);
            SetSerialized(gameManager, "pieceSpawner", pieceSpawner);
            SetSerialized(gameManager, "matchService", matchService);
            SetSerialized(gameManager, "gravityService", gravityService);
            SetSerialized(gameManager, "scoreManager", scoreManager);
            SetSerialized(gameManager, "effectsRoot", effectsRoot);
            SetSerialized(gameManager, "boardFeedback", boardFeedback);
            SetSerialized(gameManager, "stateText", stateText);
            SetSerialized(gameManager, "gameOverPanel", gameOverPanel);
            SetSerialized(gameManager, "restartButton", restartButton);
            SetSerialized(gameManager, "targetScreenWidth", 1080);
            SetSerialized(gameManager, "targetScreenHeight", 1920);

            CreateWorldLabel("Next", new Vector3(2.7f, 9.28f, 0f), gameRootTransform, 0.42f);
            Camera camera = CreateCamera();
            if (backgroundSprite != null || backgroundVideo != null)
            {
                CreateBackground(backgroundSprite, backgroundVideo, squareSprite, camera, gameRootTransform);
            }
            CreateGlobalLight();
            EnsureEventSystem(gameRootTransform);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            Debug.Log($"Sandtris demo scene created at {ScenePath}");
        }

        [MenuItem("ClearBlock/Sandtris/Configure WebGL Build Target")]
        public static void ConfigureWebGLBuildTarget()
        {
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.WebGL, ScriptingImplementation.IL2CPP);
            PlayerSettings.defaultScreenWidth = 1080;
            PlayerSettings.defaultScreenHeight = 1920;
            PlayerSettings.defaultWebScreenWidth = 1080;
            PlayerSettings.defaultWebScreenHeight = 1920;
            // PlayerSettings.defaultScreenOrientation = UIOrientation.Portrait;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            Debug.Log("WebGL build target configured for Sandtris demo at 1080x1920 portrait.");
        }

        [MenuItem("ClearBlock/Sandtris/Build WebGL Demo")]
        public static void BuildWebGLDemo()
        {
            BuildDemoScene();
            ConfigureWebGLBuildTarget();

            string outputPath = "Builds/WebGL";
            Directory.CreateDirectory(outputPath);

            BuildReport report = BuildPipeline.BuildPlayer(
                new[] { ScenePath },
                outputPath,
                BuildTarget.WebGL,
                BuildOptions.None);

            Debug.Log($"WebGL build finished with status {report.summary.result}: {outputPath}");
        }

        private static void EnsureFolders()
        {
            EnsureFolder("Assets", "ClearBlock");
            EnsureFolder("Assets/ClearBlock", "Sandtris");
            EnsureFolder(RootFolder, "Art");
            EnsureFolder(RootFolder, "Prefabs");
            EnsureFolder("Assets", "Scenes");
            EnsureFolder("Assets", "StreamingAssets");
        }

        private static void EnsureFolder(string parent, string child)
        {
            string path = $"{parent}/{child}";
            if (!AssetDatabase.IsValidFolder(path))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        private static Sprite EnsureSquareSprite()
        {
            if (!File.Exists(SquarePath))
            {
                Texture2D texture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
                Color[] pixels = new Color[16 * 16];
                for (int i = 0; i < pixels.Length; i++)
                {
                    pixels[i] = Color.white;
                }

                texture.SetPixels(pixels);
                texture.Apply();
                File.WriteAllBytes(SquarePath, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }

            AssetDatabase.ImportAsset(SquarePath);
            TextureImporter importer = AssetImporter.GetAtPath(SquarePath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 16f;
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(SquarePath);
        }

        private static Sprite EnsureBackgroundSprite()
        {
            if (!File.Exists(BackgroundPath))
            {
                return null;
            }

            AssetDatabase.ImportAsset(BackgroundPath);
            TextureImporter importer = AssetImporter.GetAtPath(BackgroundPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 100f;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(BackgroundPath);
        }

        private static VideoClip EnsureBackgroundVideo()
        {
            if (!File.Exists(BackgroundVideoPath))
            {
                return null;
            }

            EnsureStreamingBackgroundVideo();
            AssetDatabase.ImportAsset(BackgroundVideoPath);
            return AssetDatabase.LoadAssetAtPath<VideoClip>(BackgroundVideoPath);
        }

        private static void EnsureStreamingBackgroundVideo()
        {
            Directory.CreateDirectory(StreamingAssetsFolder);
            File.Copy(BackgroundVideoPath, StreamingBackgroundVideoPath, true);
            AssetDatabase.ImportAsset(StreamingBackgroundVideoPath);
        }

        private static Sprite[] EnsureTileSprites(int count)
        {
            Sprite[] sprites = new Sprite[count];
            for (int i = 0; i < sprites.Length; i++)
            {
                sprites[i] = EnsureArtSprite($"{ArtFolder}/tile_{i:00}.png");
            }

            return sprites;
        }

        private static Sprite EnsureArtSprite(string assetPath)
        {
            if (!File.Exists(assetPath))
            {
                return null;
            }

            AssetDatabase.ImportAsset(assetPath);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spritePixelsPerUnit = 100f;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static TileView EnsureTilePrefab(Sprite squareSprite)
        {
            GameObject tileObject = new GameObject("TileView");

            GameObject bodyObject = new GameObject("Body");
            bodyObject.transform.SetParent(tileObject.transform, false);
            SpriteRenderer body = bodyObject.AddComponent<SpriteRenderer>();
            body.sprite = squareSprite;
            body.color = Color.white;
            body.sortingOrder = 10;

            GameObject borderRoot = new GameObject("AnimalBorder");
            borderRoot.transform.SetParent(tileObject.transform, false);
            SpriteRenderer[] borders =
            {
                CreateBorderPart("Top", borderRoot.transform, squareSprite),
                CreateBorderPart("Bottom", borderRoot.transform, squareSprite),
                CreateBorderPart("Left", borderRoot.transform, squareSprite),
                CreateBorderPart("Right", borderRoot.transform, squareSprite)
            };
            borderRoot.SetActive(false);

            TileView tileView = tileObject.AddComponent<TileView>();
            tileView.ConfigureReferences(body, borderRoot, borders);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(tileObject, TilePrefabPath);
            Object.DestroyImmediate(tileObject);
            return prefab.GetComponent<TileView>();
        }

        private static PieceController EnsurePiecePrefab()
        {
            GameObject pieceObject = new GameObject("FallingPiece");
            PieceController pieceController = pieceObject.AddComponent<PieceController>();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(pieceObject, PiecePrefabPath);
            Object.DestroyImmediate(pieceObject);
            return prefab.GetComponent<PieceController>();
        }

        private static SpriteRenderer CreateBorderPart(string name, Transform parent, Sprite squareSprite)
        {
            GameObject part = new GameObject(name);
            part.transform.SetParent(parent, false);
            SpriteRenderer renderer = part.AddComponent<SpriteRenderer>();
            renderer.sprite = squareSprite;
            renderer.color = Color.white;
            renderer.sortingOrder = 22;
            return renderer;
        }

        private static GameObject CreateCanvas(
            out TMP_Text scoreText,
            out TMP_Text speedText,
            out TMP_Text stateText,
            out GameObject gameOverPanel,
            out Button restartButton)
        {
            GameObject canvasObject = new GameObject("Canvas");
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            scoreText = CreateUiText(
                "Score Text",
                canvasObject.transform,
                "Score 0",
                30,
                TextAlignmentOptions.Left,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(28f, -24f),
                new Vector2(320f, 48f));

            speedText = CreateUiText(
                "Speed Text",
                canvasObject.transform,
                "Level 1  Fall 0.85s",
                20,
                TextAlignmentOptions.Left,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(30f, -68f),
                new Vector2(360f, 36f));

            CreateUiText(
                "Next Text",
                canvasObject.transform,
                "Next",
                24,
                TextAlignmentOptions.Right,
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-34f, -28f),
                new Vector2(180f, 40f));

            stateText = CreateUiText(
                "State Text",
                canvasObject.transform,
                string.Empty,
                36,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -32f),
                new Vector2(420f, 54f));

            gameOverPanel = CreateGameOverPanel(canvasObject.transform, out restartButton);
            gameOverPanel.SetActive(false);
            return canvasObject;
        }

        private static TMP_Text CreateUiText(
            string name,
            Transform parent,
            string text,
            float fontSize,
            TextAlignmentOptions alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta)
        {
            GameObject textObject = new GameObject(name);
            textObject.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = textObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = alignment;
            tmp.color = Color.white;
            tmp.raycastTarget = false;

            RectTransform rect = tmp.rectTransform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
            return tmp;
        }

        private static GameObject CreateGameOverPanel(Transform parent, out Button restartButton)
        {
            GameObject panel = new GameObject("Game Over Panel");
            panel.transform.SetParent(parent, false);
            Image panelImage = panel.AddComponent<Image>();
            panelImage.color = new Color(0.02f, 0.025f, 0.03f, 0.84f);

            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = Vector2.zero;
            panelRect.anchorMax = Vector2.one;
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;

            CreateUiText(
                "Game Over Text",
                panel.transform,
                "Game Over",
                64,
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(0f, 86f),
                new Vector2(520f, 92f));

            GameObject buttonObject = new GameObject("Restart Button");
            buttonObject.transform.SetParent(panel.transform, false);
            Image buttonImage = buttonObject.AddComponent<Image>();
            buttonImage.color = new Color(0.95f, 0.95f, 1f, 1f);
            restartButton = buttonObject.AddComponent<Button>();

            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
            buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
            buttonRect.pivot = new Vector2(0.5f, 0.5f);
            buttonRect.anchoredPosition = new Vector2(0f, -18f);
            buttonRect.sizeDelta = new Vector2(220f, 58f);

            TMP_Text buttonText = CreateUiText(
                "Text",
                buttonObject.transform,
                "Restart",
                26,
                TextAlignmentOptions.Center,
                Vector2.zero,
                Vector2.one,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            buttonText.color = new Color(0.05f, 0.06f, 0.08f, 1f);

            RectTransform textRect = buttonText.rectTransform;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            return panel;
        }

        private static void CreateWorldLabel(string text, Vector3 position, Transform parent, float fontSize = 3f)
        {
            GameObject labelObject = new GameObject($"{text} Label");
            labelObject.transform.SetParent(parent, false);
            labelObject.transform.position = position;
            TextMeshPro label = labelObject.AddComponent<TextMeshPro>();
            label.text = text;
            label.alignment = TextAlignmentOptions.Center;
            label.fontSize = fontSize;
            label.rectTransform.sizeDelta = new Vector2(2.4f, 0.8f);
            label.color = Color.white;
            MeshRenderer renderer = label.GetComponent<MeshRenderer>();
            renderer.sortingOrder = 40;
        }

        private static Camera CreateCamera()
        {
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 7.35f;
            camera.backgroundColor = new Color(0.055f, 0.06f, 0.07f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.transform.position = new Vector3(0f, 5.5f, -10f);
            return camera;
        }

        private static void CreateBackground(Sprite backgroundSprite, VideoClip backgroundVideo, Sprite overlaySprite, Camera camera, Transform parent)
        {
            GameObject backgroundObject = new GameObject("Background");
            backgroundObject.transform.SetParent(parent, false);

            SpriteRenderer renderer = null;
            if (backgroundSprite != null)
            {
                renderer = backgroundObject.AddComponent<SpriteRenderer>();
                renderer.sprite = backgroundSprite;
                renderer.sortingOrder = -100;
                renderer.color = new Color(0.58f, 0.62f, 0.7f, 0.72f);

                BackgroundFitter fitter = backgroundObject.AddComponent<BackgroundFitter>();
                fitter.Configure(renderer, camera);
            }

            if (backgroundVideo != null)
            {
                BackgroundVideoFitter videoFitter = backgroundObject.AddComponent<BackgroundVideoFitter>();
                videoFitter.Configure(backgroundVideo, renderer, camera, BackgroundVideoFileName);
                videoFitter.ConfigureOverlay(overlaySprite, new Color(0f, 0f, 0f, 0.46f), -80);
            }
        }

        private static void CreateGlobalLight()
        {
            GameObject lightObject = new GameObject("Global Light 2D");
            Light2D light = lightObject.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;
        }

        private static void EnsureEventSystem(Transform parent)
        {
            GameObject eventSystemObject = new GameObject("EventSystem");
            eventSystemObject.transform.SetParent(parent, false);
            eventSystemObject.AddComponent<EventSystem>();
            eventSystemObject.AddComponent<StandaloneInputModule>();
        }

        private static GameObject CreateChild(string name, Transform parent)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child;
        }

        private static void SetSerialized(Object target, string propertyName, Object value)
        {
            SerializedObject serializedObject = new SerializedObject(target);
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            property.objectReferenceValue = value;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerialized(Object target, string propertyName, int value)
        {
            SerializedObject serializedObject = new SerializedObject(target);
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            property.intValue = value;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerialized(Object target, string propertyName, float value)
        {
            SerializedObject serializedObject = new SerializedObject(target);
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            property.floatValue = value;
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetSerialized(Object target, string propertyName, Sprite[] values)
        {
            SerializedObject serializedObject = new SerializedObject(target);
            SerializedProperty property = serializedObject.FindProperty(propertyName);
            property.arraySize = values != null ? values.Length : 0;
            for (int i = 0; i < property.arraySize; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }

            serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
