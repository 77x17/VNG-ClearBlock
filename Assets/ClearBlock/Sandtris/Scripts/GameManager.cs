using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace ClearBlock.Sandtris
{
    public enum GameState
    {
        Booting,
        Playing,
        Resolving,
        GameOver
    }

    public sealed class GameManager : MonoBehaviour
    {
        [Header("Services")]
        [SerializeField] private GridManager grid;
        [SerializeField] private PieceSpawner pieceSpawner;
        [SerializeField] private MatchService matchService;
        [SerializeField] private GravityService gravityService;
        [SerializeField] private ScoreManager scoreManager;

        [Header("Scene Roots")]
        [SerializeField] private Transform effectsRoot;
        [SerializeField] private BoardFeedback boardFeedback;

        [Header("UI")]
        [SerializeField] private TMP_Text stateText;
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private Button restartButton;

        [Header("Screen")]
        [SerializeField] private bool enforceFixedPortraitResolution = true;
        [SerializeField, Min(1)] private int targetScreenWidth = 1080;
        [SerializeField, Min(1)] private int targetScreenHeight = 1920;

        [Header("Fall Speed")]
        [SerializeField, Min(0.05f)] private float baseFallInterval = 0.85f;
        [SerializeField, Min(0.02f)] private float softDropFallInterval = 0.045f;
        [SerializeField, Min(0.05f)] private float minimumFallInterval = 0.16f;
        [SerializeField, Min(1)] private int scorePerSpeedLevel = 250;
        [SerializeField, Min(0.005f)] private float fallIntervalReductionPerLevel = 0.055f;

        [Header("Resolution Feel")]
        [SerializeField, Min(0.01f)] private float animalDisappearDuration = 0.34f;
        [SerializeField, Min(0f)] private float noEatPauseDuration = 0.2f;

        private PieceController activePiece;
        private readonly List<LockedCoverTile> lockedCoverTiles = new List<LockedCoverTile>();
        private bool boardFeedbackConfigured;
        private bool pendingBoardSnap;

        public GameState State { get; private set; } = GameState.Booting;
        public float SoftDropFallInterval => softDropFallInterval;
        public float CurrentFallInterval => Mathf.Max(
            minimumFallInterval,
            baseFallInterval - (SpeedLevel - 1) * fallIntervalReductionPerLevel);
        public int SpeedLevel => 1 + ((scoreManager != null ? scoreManager.Score : 0) / scorePerSpeedLevel);

        private void Awake()
        {
            ApplyFixedResolution();

            if (restartButton != null)
            {
                restartButton.onClick.AddListener(RestartScene);
            }
        }

        private void Start()
        {
            EnsureBoardFeedback(true);
            StartNewGame();
        }

        private void Update()
        {
            if (State == GameState.Playing && scoreManager != null)
            {
                scoreManager.SetSpeedLevel(SpeedLevel, CurrentFallInterval);
            }
        }

        public bool CanControl(PieceController piece)
        {
            return State == GameState.Playing && activePiece == piece;
        }

        public void NotifyPieceLocked(PieceController piece)
        {
            if (State != GameState.Playing || piece != activePiece)
            {
                return;
            }

            activePiece = null;
            StartCoroutine(ResolveLockedPiece(piece));
        }

        public void NotifyPieceMovedHorizontal(int direction)
        {
            if (State == GameState.Playing)
            {
                EnsureBoardFeedback(false);
                boardFeedback.PlayHorizontalMove(direction);
            }
        }

        public void NotifyPieceBlockedHorizontal(int direction)
        {
            if (State == GameState.Playing)
            {
                EnsureBoardFeedback(false);
                boardFeedback.PlayHorizontalBlocked(direction);
            }
        }

        public void NotifyPieceHardDropped(int droppedCells, Vector3 impactWorldPosition)
        {
            if (State == GameState.Playing)
            {
                EnsureBoardFeedback(false);
                boardFeedback.PlayHardDrop(droppedCells, impactWorldPosition);
            }
        }

        public void StartNewGame()
        {
            StopAllCoroutines();

            if (activePiece != null)
            {
                Destroy(activePiece.gameObject);
                activePiece = null;
            }

            State = GameState.Playing;
            EnsureBoardFeedback(true);
            grid.ClearAllTiles();
            grid.InitializeGrid();
            scoreManager.ResetScore();
            SetStateText(string.Empty);

            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(false);
            }

            pieceSpawner.Initialize();
            SpawnNextPiece();
        }

        private IEnumerator ResolveLockedPiece(PieceController piece)
        {
            State = GameState.Resolving;

            Vector2Int animalPosition = piece.AnimalGridPosition;
            PieceData data = piece.Data;

            Transform animalParent = effectsRoot != null ? effectsRoot : transform;
            piece.ReleaseTileViews(animalParent, grid.TileRoot, out TileView animalView, lockedCoverTiles);
            Destroy(piece.gameObject);

            if (animalView != null)
            {
                animalView.PlayEatEffect(animalDisappearDuration);
            }

            var eatenTiles = matchService.FindEatableTiles(animalPosition, data.animalId);
            if (eatenTiles.Count > 0)
            {
                int gainedScore = matchService.CalculateScore(eatenTiles.Count);
                scoreManager.AddScore(gainedScore);
                SetStateText($"+{gainedScore}");
                yield return matchService.RemoveTiles(eatenTiles);
            }
            else
            {
                SetStateText(string.Empty);
                yield return new WaitForSeconds(noEatPauseDuration);
            }

            for (int i = 0; i < lockedCoverTiles.Count; i++)
            {
                LockedCoverTile cover = lockedCoverTiles[i];
                if (cover.View == null || !grid.IsInside(cover.Position) || !grid.IsEmpty(cover.Position))
                {
                    continue;
                }

                cover.View.SetTile(cover.TileId, TileKind.Cover, grid.GetColorForId(cover.TileId), grid.CellSize, grid.GetSpriteForId(cover.TileId));
                grid.SetTile(new TileInstance(cover.TileId, cover.Position, cover.View));
            }

            lockedCoverTiles.Clear();

            yield return gravityService.CollapseAllColumns();
            if (pendingBoardSnap)
            {
                SnapBoardTilesAfterFeedback();
            }

            State = GameState.Playing;
            SpawnNextPiece();
        }

        private void SpawnNextPiece()
        {
            if (pieceSpawner.TrySpawn(this, out activePiece))
            {
                return;
            }

            TriggerGameOver();
        }

        private void TriggerGameOver()
        {
            State = GameState.GameOver;
            SetStateText("Game Over");

            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(true);
            }
        }

        private void RestartScene()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void SetStateText(string message)
        {
            if (stateText != null)
            {
                stateText.text = message;
            }
        }

        private void ApplyFixedResolution()
        {
            if (!enforceFixedPortraitResolution)
            {
                return;
            }

            Screen.SetResolution(targetScreenWidth, targetScreenHeight, false);
            Application.targetFrameRate = 60;
        }

        private void EnsureBoardFeedback(bool forceConfigure)
        {
            if (boardFeedback == null)
            {
                boardFeedback = FindObjectOfType<BoardFeedback>();
                boardFeedbackConfigured = false;
            }

            if (boardFeedback == null)
            {
                boardFeedback = gameObject.AddComponent<BoardFeedback>();
                boardFeedbackConfigured = false;
            }

            if (boardFeedbackConfigured && !forceConfigure)
            {
                return;
            }

            Transform boardVisualRoot = grid != null ? grid.BoardVisualRoot : null;
            Transform tileRoot = grid != null ? grid.TileRoot : null;
            Transform activePieceRoot = pieceSpawner != null ? pieceSpawner.ActivePieceRoot : null;
            System.Action settledCallback = null;
            if (grid != null)
            {
                settledCallback = HandleBoardFeedbackSettled;
            }

            boardFeedback.Configure(settledCallback, boardVisualRoot, tileRoot, activePieceRoot);
            boardFeedbackConfigured = true;
        }

        private void HandleBoardFeedbackSettled()
        {
            if (State == GameState.Resolving)
            {
                pendingBoardSnap = true;
                return;
            }

            SnapBoardTilesAfterFeedback();
        }

        private void SnapBoardTilesAfterFeedback()
        {
            if (grid == null)
            {
                pendingBoardSnap = false;
                return;
            }

            grid.SnapAllTilesToGrid();
            if (activePiece != null)
            {
                activePiece.SnapVisualsToGrid();
            }

            pendingBoardSnap = false;
        }
    }
}
