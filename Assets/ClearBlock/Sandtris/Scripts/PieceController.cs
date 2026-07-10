using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace ClearBlock.Sandtris
{
    public sealed class PieceController : MonoBehaviour
    {
        private enum PointerGestureAxis
        {
            None,
            Horizontal,
            Down,
            Ignored
        }

        [SerializeField, Min(0.01f)] private float horizontalInitialRepeatDelay = 0.16f;
        [SerializeField, Min(0.01f)] private float horizontalMoveCooldown = 0.055f;
        [SerializeField, Min(0f)] private float horizontalBlockedFeedbackCooldown = 0.13f;

        [Header("Touch Input")]
        [SerializeField] private bool touchInputEnabled = true;
        [SerializeField, Range(0.005f, 0.2f)] private float minimumSwipeScreenRatio = 0.025f;
        [SerializeField, Min(0.1f)] private float horizontalSwipeSensitivity = 1f;
        [SerializeField, Range(0.1f, 0.6f)] private float doubleTapMaxDelay = 0.32f;
        [SerializeField, Range(0.005f, 0.25f)] private float doubleTapMaxDistanceScreenRatio = 0.08f;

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
        private int trackedFingerId = -1;
        private bool mousePointerTracked;
        private Vector2 pointerStartPosition;
        private float pointerAxisReference;
        private PointerGestureAxis pointerGestureAxis;
        private float previousTapTime = float.NegativeInfinity;
        private Vector2 previousTapPosition;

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
            ResetPointerTracking();
            previousTapTime = float.NegativeInfinity;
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

            HandlePointerInput();
            if (locked || inputLocked)
            {
                return;
            }

            HandleHorizontalInput();
            HandleDropInput();
        }

        private void OnDisable()
        {
            ResetPointerTracking();
            previousTapTime = float.NegativeInfinity;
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

        private void HandlePointerInput()
        {
            if (!touchInputEnabled)
            {
                return;
            }

            if (Input.touchCount > 0 || trackedFingerId >= 0)
            {
                HandleTouchInput();
                return;
            }

            HandleMouseInput();
        }

        private void HandleTouchInput()
        {
            if (trackedFingerId < 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch newTouch = Input.GetTouch(i);
                    if (newTouch.phase != TouchPhase.Began)
                    {
                        continue;
                    }

                    trackedFingerId = newTouch.fingerId;
                    BeginPointerGesture(newTouch.position);
                    break;
                }
            }

            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.fingerId != trackedFingerId)
                {
                    continue;
                }

                if (touch.phase == TouchPhase.Canceled)
                {
                    ResetPointerTracking();
                    previousTapTime = float.NegativeInfinity;
                }
                else if (touch.phase == TouchPhase.Ended)
                {
                    UpdatePointerGesture(touch.position);
                    FinishPointerGesture(touch.position);
                }
                else if (touch.phase == TouchPhase.Moved)
                {
                    UpdatePointerGesture(touch.position);
                }

                return;
            }

            if (trackedFingerId >= 0)
            {
                // The OS can occasionally drop a touch when the app loses focus.
                ResetPointerTracking();
            }
        }

        private void HandleMouseInput()
        {
            Vector2 mousePosition = Input.mousePosition;
            if (Input.GetMouseButtonDown(0))
            {
                mousePointerTracked = true;
                BeginPointerGesture(mousePosition);
            }

            if (!mousePointerTracked)
            {
                return;
            }

            if (Input.GetMouseButton(0))
            {
                UpdatePointerGesture(mousePosition);
            }

            if (Input.GetMouseButtonUp(0))
            {
                UpdatePointerGesture(mousePosition);
                FinishPointerGesture(mousePosition);
            }
        }

        private void BeginPointerGesture(Vector2 position)
        {
            pointerStartPosition = position;
            pointerAxisReference = 0f;
            pointerGestureAxis = PointerGestureAxis.None;
        }

        private void UpdatePointerGesture(Vector2 position)
        {
            if (pointerGestureAxis == PointerGestureAxis.Ignored)
            {
                return;
            }

            Vector2 delta = position - pointerStartPosition;
            float screenWidth = Mathf.Max(1f, Screen.width);
            float minimumSwipeDistance = screenWidth * minimumSwipeScreenRatio;

            if (pointerGestureAxis == PointerGestureAxis.None)
            {
                bool isHorizontal = Mathf.Abs(delta.x) >= minimumSwipeDistance &&
                                    Mathf.Abs(delta.x) >= Mathf.Abs(delta.y);
                bool isDown = -delta.y >= minimumSwipeDistance &&
                              Mathf.Abs(delta.y) > Mathf.Abs(delta.x);

                if (isHorizontal)
                {
                    StartHorizontalDrag(delta.x, minimumSwipeDistance);
                }
                else if (isDown)
                {
                    StartDownDrag(minimumSwipeDistance);
                }
                else if (delta.y >= minimumSwipeDistance && Mathf.Abs(delta.y) > Mathf.Abs(delta.x))
                {
                    pointerGestureAxis = PointerGestureAxis.Ignored;
                    previousTapTime = float.NegativeInfinity;
                }

                if (pointerGestureAxis == PointerGestureAxis.None ||
                    pointerGestureAxis == PointerGestureAxis.Ignored || locked || inputLocked)
                {
                    return;
                }
            }

            float pixelsPerCell = GetGesturePixelsPerCell(screenWidth);
            if (pointerGestureAxis == PointerGestureAxis.Horizontal)
            {
                ContinueHorizontalDrag(position.x, pixelsPerCell);
                return;
            }

            if (pointerGestureAxis == PointerGestureAxis.Down)
            {
                ContinueDownDrag(position.y, pixelsPerCell);
            }
        }

        private void StartHorizontalDrag(float deltaX, float minimumSwipeDistance)
        {
            pointerGestureAxis = PointerGestureAxis.Horizontal;
            previousTapTime = float.NegativeInfinity;

            int direction = deltaX > 0f ? 1 : -1;
            TryMoveHorizontal(direction);
            pointerAxisReference = pointerStartPosition.x + direction * minimumSwipeDistance;
        }

        private void ContinueHorizontalDrag(float currentX, float pixelsPerCell)
        {
            float remainingDistance = currentX - pointerAxisReference;
            while (Mathf.Abs(remainingDistance) >= pixelsPerCell && !locked && !inputLocked)
            {
                int direction = remainingDistance > 0f ? 1 : -1;
                if (!TryMoveHorizontal(direction))
                {
                    // Re-anchor at the wall so reversing the drag remains responsive.
                    pointerAxisReference = currentX;
                    break;
                }

                pointerAxisReference += direction * pixelsPerCell;
                remainingDistance = currentX - pointerAxisReference;
            }
        }

        private void StartDownDrag(float minimumSwipeDistance)
        {
            pointerGestureAxis = PointerGestureAxis.Down;
            previousTapTime = float.NegativeInfinity;
            fallTimer = 0f;
            StepDownOrLock(true);
            pointerAxisReference = pointerStartPosition.y - minimumSwipeDistance;
        }

        private void ContinueDownDrag(float currentY, float pixelsPerCell)
        {
            float remainingDistance = pointerAxisReference - currentY;
            while (remainingDistance >= pixelsPerCell && !locked && !inputLocked)
            {
                fallTimer = 0f;
                StepDownOrLock(true);
                pointerAxisReference -= pixelsPerCell;
                remainingDistance = pointerAxisReference - currentY;
            }
        }

        private float GetGesturePixelsPerCell(float screenWidth)
        {
            float pixelsPerCell = screenWidth / Mathf.Max(1, grid.Width);
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
            {
                Vector3 firstCell = mainCamera.WorldToScreenPoint(grid.GridToWorld(Vector2Int.zero));
                Vector3 nextCell = mainCamera.WorldToScreenPoint(grid.GridToWorld(Vector2Int.right));
                float renderedCellWidth = Mathf.Abs(nextCell.x - firstCell.x);
                if (renderedCellWidth >= 1f)
                {
                    pixelsPerCell = renderedCellWidth;
                }
            }

            return Mathf.Max(1f, pixelsPerCell / Mathf.Max(0.1f, horizontalSwipeSensitivity));
        }

        private void FinishPointerGesture(Vector2 endPosition)
        {
            float screenWidth = Mathf.Max(1f, Screen.width);
            float minimumSwipeDistance = screenWidth * minimumSwipeScreenRatio;
            bool isTap = pointerGestureAxis == PointerGestureAxis.None &&
                         Vector2.Distance(pointerStartPosition, endPosition) < minimumSwipeDistance;

            if (isTap)
            {
                HandleTap(endPosition, screenWidth);
            }
            else if (pointerGestureAxis == PointerGestureAxis.None)
            {
                previousTapTime = float.NegativeInfinity;
            }

            ResetPointerTracking();
        }

        private void HandleTap(Vector2 tapPosition, float screenWidth)
        {
            float elapsed = Time.unscaledTime - previousTapTime;
            float maximumTapDistance = screenWidth * doubleTapMaxDistanceScreenRatio;
            bool isDoubleTap = elapsed <= doubleTapMaxDelay &&
                               Vector2.Distance(previousTapPosition, tapPosition) <= maximumTapDistance;

            if (isDoubleTap)
            {
                previousTapTime = float.NegativeInfinity;
                HardDrop();
                return;
            }

            previousTapTime = Time.unscaledTime;
            previousTapPosition = tapPosition;
        }

        private void ResetPointerTracking()
        {
            trackedFingerId = -1;
            mousePointerTracked = false;
            pointerStartPosition = Vector2.zero;
            pointerAxisReference = 0f;
            pointerGestureAxis = PointerGestureAxis.None;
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

        private bool StepDownOrLock(bool isSoftDropping)
        {
            Vector2Int target = AnchorGridPosition + Vector2Int.down;
            if (grid.CanOccupyPiece(target, Data))
            {
                AnchorGridPosition = target;
                float duration = isSoftDropping ? softDropMoveDuration : normalFallMoveDuration;
                ApplyPosition(duration, Ease.OutCubic, fallSquashAmount);
                return true;
            }

            Lock();
            return false;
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
