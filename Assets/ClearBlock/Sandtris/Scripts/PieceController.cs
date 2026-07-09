using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace ClearBlock.Sandtris
{
    public sealed class PieceController : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float horizontalInitialRepeatDelay = 0.16f;
        [SerializeField, Min(0.01f)] private float horizontalMoveCooldown = 0.055f;
        [SerializeField, Min(0f)] private float horizontalBlockedFeedbackCooldown = 0.13f;

        [Header("Move Feel")]
        [SerializeField, Min(0f)] private float horizontalMoveDuration = 0.07f;
        [SerializeField, Min(0f)] private float normalFallMoveDuration = 0.15f;
        [SerializeField, Min(0f)] private float softDropMoveDuration = 0.055f;
        [SerializeField, Min(0f)] private float hardDropBaseDuration = 0.045f;
        [SerializeField, Min(0f)] private float hardDropDurationPerCell = 0.006f;
        [SerializeField, Min(0f)] private float hardDropMaxDuration = 0.14f;
        [SerializeField, Min(0f)] private float hardDropLockDelay = 0.025f;
        [SerializeField, Range(0f, 0.35f)] private float fallSquashAmount = 0.055f;
        [SerializeField, Range(0f, 0.45f)] private float hardDropSquashAmount = 0.09f;
        [SerializeField, Min(0.01f)] private float squashDuration = 0.12f;

        private readonly List<TileView> coverViews = new List<TileView>();
        private GridManager grid;
        private GameManager gameManager;
        private TileView animalView;
        private float fallTimer;
        private float horizontalTimer;
        private float nextBlockedFeedbackTime;
        private int activeHorizontalDirection;
        private bool locked;
        private bool inputLocked;
        private Tween moveTween;
        private Sequence squashSequence;
        private Coroutine hardDropRoutine;

        public PieceData Data { get; private set; }
        public Vector2Int AnchorGridPosition { get; private set; }
        public Vector2Int AnimalGridPosition => AnchorGridPosition + Data.animalOffset;

        public void Initialize(
            PieceData data,
            Vector2Int spawnAnchorPosition,
            GridManager gridManager,
            TileView tilePrefab,
            GameManager owner)
        {
            Data = data;
            AnchorGridPosition = spawnAnchorPosition;
            grid = gridManager;
            gameManager = owner;
            locked = false;
            inputLocked = false;
            fallTimer = 0f;
            horizontalTimer = 0f;
            nextBlockedFeedbackTime = 0f;
            activeHorizontalDirection = 0;
            coverViews.Clear();

            transform.position = grid.GridToWorld(AnchorGridPosition);
            transform.name = $"Piece_{data.shapeName}_A{data.animalId}";

            animalView = Instantiate(tilePrefab, transform);
            animalView.name = "Animal";
            animalView.transform.localPosition = OffsetToLocalPosition(data.animalOffset);
            animalView.SetTile(data.animalId, TileKind.Animal, grid.GetColorForId(data.animalId), grid.CellSize, grid.GetSpriteForId(data.animalId));

            for (int i = 0; i < data.CoverCount; i++)
            {
                CoverTileData cover = data.coverTiles[i];
                TileView coverView = Instantiate(tilePrefab, transform);
                coverView.name = $"Cover_{i}_{cover.tileId}";
                coverView.transform.localPosition = OffsetToLocalPosition(cover.offset);
                coverView.SetTile(cover.tileId, TileKind.Cover, grid.GetColorForId(cover.tileId), grid.CellSize, grid.GetSpriteForId(cover.tileId));
                coverViews.Add(coverView);
            }
        }

        private void Update()
        {
            if (locked || inputLocked || gameManager == null || !gameManager.CanControl(this))
            {
                return;
            }

            HandleHorizontalInput();
            HandleDropInput();
        }

        public void ReleaseTileViews(
            Transform animalParent,
            Transform coverParent,
            out TileView releasedAnimal,
            List<LockedCoverTile> releasedCovers)
        {
            SnapVisualsToGrid();

            releasedAnimal = animalView;
            releasedCovers.Clear();

            if (releasedAnimal != null)
            {
                releasedAnimal.transform.SetParent(animalParent, true);
                releasedAnimal.SnapTo(grid.GridToWorld(AnimalGridPosition));
            }

            for (int i = 0; i < Data.CoverCount; i++)
            {
                TileView view = i < coverViews.Count ? coverViews[i] : null;
                if (view == null)
                {
                    continue;
                }

                view.transform.SetParent(coverParent, true);
                CoverTileData cover = Data.coverTiles[i];
                Vector2Int coverPosition = AnchorGridPosition + cover.offset;
                view.SnapTo(grid.GridToWorld(coverPosition));
                releasedCovers.Add(new LockedCoverTile(
                    cover.tileId,
                    coverPosition,
                    view));
            }

            animalView = null;
            coverViews.Clear();
        }

        private void HandleHorizontalInput()
        {
            int direction = ReadHorizontalDirection();
            if (direction == 0)
            {
                activeHorizontalDirection = 0;
                horizontalTimer = 0f;
                return;
            }

            if (direction != activeHorizontalDirection)
            {
                activeHorizontalDirection = direction;
                horizontalTimer = horizontalInitialRepeatDelay;
                TryMoveHorizontal(direction);
                return;
            }

            horizontalTimer -= Time.deltaTime;
            if (horizontalTimer <= 0f)
            {
                TryMoveHorizontal(direction);
                horizontalTimer = horizontalMoveCooldown;
            }
        }

        private int ReadHorizontalDirection()
        {
            bool leftPressed = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
            bool rightPressed = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
            if (rightPressed && !leftPressed)
            {
                return 1;
            }

            if (leftPressed && !rightPressed)
            {
                return -1;
            }

            bool leftHeld = Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A);
            bool rightHeld = Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D);
            if (activeHorizontalDirection == -1 && leftHeld)
            {
                return -1;
            }

            if (activeHorizontalDirection == 1 && rightHeld)
            {
                return 1;
            }

            if (leftHeld == rightHeld)
            {
                return 0;
            }

            return rightHeld ? 1 : -1;
        }

        private bool TryMoveHorizontal(int direction)
        {
            Vector2Int target = AnchorGridPosition + new Vector2Int(direction, 0);
            if (grid.CanOccupyPiece(target, Data))
            {
                AnchorGridPosition = target;
                ApplyPosition(horizontalMoveDuration, Ease.OutCubic, 0f);
                gameManager.NotifyPieceMovedHorizontal(direction);
                return true;
            }

            if (WouldCrossHorizontalBounds(target) && Time.time >= nextBlockedFeedbackTime)
            {
                gameManager.NotifyPieceBlockedHorizontal(direction);
                nextBlockedFeedbackTime = Time.time + horizontalBlockedFeedbackCooldown;
            }

            return false;
        }

        private void HandleDropInput()
        {
            if (Input.GetKeyDown(KeyCode.Space))
            {
                HardDrop();
                return;
            }

            bool isSoftDropping = Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S);
            float interval = isSoftDropping
                ? gameManager.SoftDropFallInterval
                : gameManager.CurrentFallInterval;

            fallTimer += Time.deltaTime;
            if (fallTimer >= interval)
            {
                fallTimer = 0f;
                StepDownOrLock(isSoftDropping);
            }
        }

        private void StepDownOrLock(bool isSoftDropping)
        {
            Vector2Int target = AnchorGridPosition + Vector2Int.down;
            if (grid.CanOccupyPiece(target, Data))
            {
                AnchorGridPosition = target;
                float duration = isSoftDropping ? softDropMoveDuration : normalFallMoveDuration;
                ApplyPosition(duration, Ease.OutCubic, fallSquashAmount);
                return;
            }

            Lock();
        }

        private void HardDrop()
        {
            if (locked || inputLocked)
            {
                return;
            }

            inputLocked = true;
            if (hardDropRoutine != null)
            {
                StopCoroutine(hardDropRoutine);
                hardDropRoutine = null;
            }

            int droppedCells = 0;
            while (grid.CanOccupyPiece(AnchorGridPosition + Vector2Int.down, Data))
            {
                AnchorGridPosition += Vector2Int.down;
                droppedCells++;
            }

            float duration = Mathf.Min(
                hardDropMaxDuration,
                hardDropBaseDuration + Mathf.Max(0, droppedCells) * hardDropDurationPerCell);
            Vector3 impactPosition = grid.GridToWorld(AnimalGridPosition);
            ApplyPosition(duration, Ease.InQuad, hardDropSquashAmount);
            hardDropRoutine = StartCoroutine(CompleteHardDrop(droppedCells, impactPosition, duration));
        }

        private void Lock()
        {
            if (locked)
            {
                return;
            }

            locked = true;
            inputLocked = true;
            if (hardDropRoutine != null)
            {
                StopCoroutine(hardDropRoutine);
                hardDropRoutine = null;
            }

            SnapVisualsToGrid();
            gameManager.NotifyPieceLocked(this);
        }

        private IEnumerator CompleteHardDrop(int droppedCells, Vector3 impactWorldPosition, float moveDuration)
        {
            if (moveDuration > 0f)
            {
                yield return new WaitForSeconds(moveDuration);
            }

            if (locked)
            {
                hardDropRoutine = null;
                yield break;
            }

            SnapPieceRootToGrid();
            gameManager.NotifyPieceHardDropped(droppedCells, impactWorldPosition);

            if (hardDropLockDelay > 0f)
            {
                yield return new WaitForSeconds(hardDropLockDelay);
            }

            hardDropRoutine = null;
            Lock();
        }

        private Tween ApplyPosition(float duration, Ease ease, float squashAmount)
        {
            Vector3 target = grid.GridToWorld(AnchorGridPosition);
            moveTween?.Kill();
            transform.DOKill();

            if (duration <= 0f)
            {
                transform.position = target;
                if (squashAmount > 0f)
                {
                    PlaySquash(squashAmount);
                }

                return DOVirtual.DelayedCall(0f, () => { });
            }

            Tween tween = transform.DOMove(target, duration)
                .SetEase(ease)
                .OnComplete(() => transform.position = target);
            moveTween = tween;

            if (squashAmount > 0f)
            {
                PlaySquash(squashAmount);
            }

            return tween;
        }

        public void SnapVisualsToGrid()
        {
            if (grid == null)
            {
                return;
            }

            SnapPieceRootToGrid();

            if (animalView != null)
            {
                animalView.transform.localPosition = OffsetToLocalPosition(Data.animalOffset);
                animalView.SnapTo(grid.GridToWorld(AnimalGridPosition));
                animalView.transform.SetParent(transform, true);
            }

            for (int i = 0; i < coverViews.Count && i < Data.CoverCount; i++)
            {
                TileView coverView = coverViews[i];
                if (coverView == null)
                {
                    continue;
                }

                Vector2Int coverPosition = AnchorGridPosition + Data.coverTiles[i].offset;
                coverView.transform.localPosition = OffsetToLocalPosition(Data.coverTiles[i].offset);
                coverView.SnapTo(grid.GridToWorld(coverPosition));
                coverView.transform.SetParent(transform, true);
            }
        }

        private void SnapPieceRootToGrid()
        {
            moveTween?.Kill();
            squashSequence?.Kill();
            transform.DOKill();
            transform.position = grid.GridToWorld(AnchorGridPosition);
            transform.localScale = Vector3.one;
        }

        private void PlaySquash(float amount)
        {
            squashSequence?.Kill();
            transform.localScale = Vector3.one;

            float clamped = Mathf.Clamp01(amount);
            Vector3 squash = new Vector3(1f + clamped, 1f - clamped, 1f);
            Vector3 stretch = new Vector3(1f - clamped * 0.45f, 1f + clamped * 0.42f, 1f);

            squashSequence = DOTween.Sequence()
                .Append(transform.DOScale(squash, squashDuration * 0.34f).SetEase(Ease.OutQuad))
                .Append(transform.DOScale(stretch, squashDuration * 0.24f).SetEase(Ease.InOutSine))
                .Append(transform.DOScale(Vector3.one, squashDuration * 0.42f).SetEase(Ease.OutBack));
        }

        private bool WouldCrossHorizontalBounds(Vector2Int anchorPosition)
        {
            for (int i = 0; i < Data.OccupiedCount; i++)
            {
                Vector2Int position = anchorPosition + Data.GetOccupiedOffset(i);
                if (position.x < 0 || position.x >= grid.Width)
                {
                    return true;
                }
            }

            return false;
        }

        private Vector3 OffsetToLocalPosition(Vector2Int offset)
        {
            return new Vector3(offset.x * grid.CellSize, offset.y * grid.CellSize, 0f);
        }
    }
}
