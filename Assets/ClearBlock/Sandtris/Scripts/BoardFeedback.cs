using System;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace ClearBlock.Sandtris
{
    public sealed class BoardFeedback : MonoBehaviour
    {
        [Header("Targets")]
        [SerializeField] private Transform[] boardRoots;
        [SerializeField] private ParticleSystem hardDropParticles;

        [Header("Horizontal Move")]
        [SerializeField, Min(0f)] private float horizontalNudgeDistance = 0.006f;
        [SerializeField, Min(0.01f)] private float horizontalNudgeDuration = 0.09f;
        [SerializeField, Min(0f)] private float horizontalNudgeReboundRatio = 0.08f;

        [Header("Horizontal Blocked")]
        [SerializeField, Min(0f)] private float horizontalPunchDistance = 0.022f;
        [SerializeField, Min(0.01f)] private float horizontalPunchDuration = 0.13f;
        [SerializeField, Min(0f)] private float horizontalReboundRatio = 0.12f;

        [Header("Hard Drop")]
        [SerializeField, Min(0f)] private float hardDropBaseDistance = 0.045f;
        [SerializeField, Min(0f)] private float hardDropDistancePerCell = 0.0022f;
        [SerializeField, Min(0f)] private float hardDropMaxDistance = 0.09f;
        [SerializeField, Min(0f)] private float hardDropReboundDistance = 0.012f;
        [SerializeField, Min(0.01f)] private float hardDropDuration = 0.16f;
        [SerializeField, Min(1)] private int baseParticleBurst = 8;
        [SerializeField, Min(0)] private int particlesPerDroppedCell = 1;

        private readonly List<RootState> rootStates = new List<RootState>();
        private Action onSettled;
        private int settleGeneration;
        private int pendingSettleRoots;

        private void Awake()
        {
            CaptureRootStates();
            EnsureParticleSystem();
        }

        public void Configure(Action settledCallback, params Transform[] roots)
        {
            onSettled = settledCallback;
            Configure(roots);
        }

        public void Configure(params Transform[] roots)
        {
            boardRoots = roots;
            CaptureRootStates();
            EnsureParticleSystem();
        }

        public void PlayHorizontalMove(int direction)
        {
            PlayHorizontalMotion(direction, horizontalNudgeDistance, horizontalNudgeDuration, horizontalNudgeReboundRatio);
        }

        public void PlayHorizontalBlocked(int direction)
        {
            PlayHorizontalMotion(direction, horizontalPunchDistance, horizontalPunchDuration, horizontalReboundRatio);
        }

        public void PlayHardDrop(int droppedCells, Vector3 impactWorldPosition)
        {
            CaptureRootStatesIfNeeded();
            int generation = BeginFeedback();

            float impactDistance = Mathf.Min(
                hardDropMaxDistance,
                hardDropBaseDistance + Mathf.Max(0, droppedCells) * hardDropDistancePerCell);
            float downDuration = hardDropDuration * 0.28f;
            float reboundDuration = hardDropDuration * 0.32f;
            float settleDuration = hardDropDuration - downDuration - reboundDuration;

            for (int i = 0; i < rootStates.Count; i++)
            {
                RootState state = rootStates[i];
                if (state.Transform == null)
                {
                    continue;
                }

                state.Transform.DOKill();
                Vector3 basePosition = state.BaseLocalPosition;

                DOTween.Sequence()
                    .Append(state.Transform.DOLocalMove(basePosition + new Vector3(0f, -impactDistance, 0f), downDuration).SetEase(Ease.OutCubic))
                    .Append(state.Transform.DOLocalMove(basePosition + new Vector3(0f, hardDropReboundDistance, 0f), reboundDuration).SetEase(Ease.OutSine))
                    .Append(state.Transform.DOLocalMove(basePosition, settleDuration).SetEase(Ease.InOutSine))
                    .OnComplete(() =>
                    {
                        if (state.Transform != null)
                        {
                            state.Transform.localPosition = basePosition;
                        }

                        NotifyRootSettled(generation);
                    });
            }

            EmitHardDropParticles(droppedCells, impactWorldPosition);
        }

        private void PlayHorizontalMotion(int direction, float distance, float duration, float reboundRatio)
        {
            if (direction == 0 || distance <= 0f || duration <= 0f)
            {
                return;
            }

            CaptureRootStatesIfNeeded();
            int generation = BeginFeedback();
            if (generation < 0)
            {
                return;
            }

            float signedDistance = Mathf.Sign(direction) * distance;
            float reboundDistance = -signedDistance * reboundRatio;
            float firstStepDuration = duration * 0.34f;
            float secondStepDuration = duration * 0.24f;
            float settleDuration = Mathf.Max(0.01f, duration - firstStepDuration - secondStepDuration);

            for (int i = 0; i < rootStates.Count; i++)
            {
                RootState state = rootStates[i];
                if (state.Transform == null)
                {
                    continue;
                }

                state.Transform.DOKill();
                Vector3 basePosition = state.BaseLocalPosition;

                DOTween.Sequence()
                    .Append(state.Transform.DOLocalMove(basePosition + new Vector3(signedDistance, 0f, 0f), firstStepDuration).SetEase(Ease.OutCubic))
                    .Append(state.Transform.DOLocalMove(basePosition + new Vector3(reboundDistance, 0f, 0f), secondStepDuration).SetEase(Ease.InOutSine))
                    .Append(state.Transform.DOLocalMove(basePosition, settleDuration).SetEase(Ease.OutSine))
                    .OnComplete(() =>
                    {
                        if (state.Transform != null)
                        {
                            state.Transform.localPosition = basePosition;
                        }

                        NotifyRootSettled(generation);
                    });
            }
        }

        private int BeginFeedback()
        {
            int validRootCount = 0;
            for (int i = 0; i < rootStates.Count; i++)
            {
                if (rootStates[i].Transform != null)
                {
                    validRootCount++;
                }
            }

            if (validRootCount == 0)
            {
                return -1;
            }

            settleGeneration++;
            pendingSettleRoots = validRootCount;
            return settleGeneration;
        }

        private void NotifyRootSettled(int generation)
        {
            if (generation != settleGeneration)
            {
                return;
            }

            pendingSettleRoots--;
            if (pendingSettleRoots <= 0)
            {
                pendingSettleRoots = 0;
                onSettled?.Invoke();
            }
        }

        private void CaptureRootStatesIfNeeded()
        {
            if (rootStates.Count == 0)
            {
                CaptureRootStates();
            }
        }

        private void CaptureRootStates()
        {
            rootStates.Clear();
            if (boardRoots == null)
            {
                return;
            }

            HashSet<Transform> seen = new HashSet<Transform>();
            for (int i = 0; i < boardRoots.Length; i++)
            {
                Transform root = boardRoots[i];
                if (root == null || seen.Contains(root))
                {
                    continue;
                }

                seen.Add(root);
                rootStates.Add(new RootState(root, root.localPosition));
            }
        }

        private void EmitHardDropParticles(int droppedCells, Vector3 impactWorldPosition)
        {
            if (hardDropParticles == null)
            {
                return;
            }

            hardDropParticles.transform.position = impactWorldPosition + new Vector3(0f, -0.38f, 0f);
            int particleCount = baseParticleBurst + Mathf.Max(0, droppedCells) * particlesPerDroppedCell;
            hardDropParticles.Emit(Mathf.Clamp(particleCount, 8, 80));
        }

        private void EnsureParticleSystem()
        {
            if (hardDropParticles != null)
            {
                return;
            }

            GameObject particleObject = new GameObject("Hard Drop Particles");
            particleObject.transform.SetParent(transform, false);
            hardDropParticles = particleObject.AddComponent<ParticleSystem>();
            ConfigureParticleSystem(hardDropParticles);
        }

        private static void ConfigureParticleSystem(ParticleSystem particles)
        {
            ParticleSystem.MainModule main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.085f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-35f * Mathf.Deg2Rad, 35f * Mathf.Deg2Rad);
            main.gravityModifier = 0.65f;
            main.maxParticles = 120;

            ParticleSystem.EmissionModule emission = particles.emission;
            emission.enabled = false;

            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.26f;
            shape.arc = 360f;
            shape.randomDirectionAmount = 0.65f;

            ParticleSystem.VelocityOverLifetimeModule velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
            velocity.y = new ParticleSystem.MinMaxCurve(1.4f, 3.8f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
            color.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.96f, 0.62f), 0f),
                    new GradientColorKey(new Color(0.42f, 0.78f, 1f), 0.55f),
                    new GradientColorKey(Color.white, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.8f, 0.38f),
                    new GradientAlphaKey(0f, 1f)
                });
            color.color = gradient;

            ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
            size.enabled = true;
            AnimationCurve curve = new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(0.65f, 0.8f),
                new Keyframe(1f, 0f));
            size.size = new ParticleSystem.MinMaxCurve(1f, curve);

            ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sortingOrder = 50;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
        }

        private readonly struct RootState
        {
            public Transform Transform { get; }
            public Vector3 BaseLocalPosition { get; }

            public RootState(Transform transform, Vector3 baseLocalPosition)
            {
                Transform = transform;
                BaseLocalPosition = baseLocalPosition;
            }
        }
    }
}
