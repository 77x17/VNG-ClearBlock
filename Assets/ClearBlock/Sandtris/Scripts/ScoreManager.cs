using TMPro;
using UnityEngine;

namespace ClearBlock.Sandtris
{
    public sealed class ScoreManager : MonoBehaviour
    {
        [SerializeField] private TMP_Text scoreText;
        [SerializeField] private TMP_Text speedText;

        public int Score { get; private set; }

        public void ResetScore()
        {
            Score = 0;
            RefreshScore();
        }

        public void AddScore(int amount)
        {
            Score += Mathf.Max(0, amount);
            RefreshScore();
        }

        public void SetSpeedLevel(int level, float fallInterval)
        {
            if (speedText != null)
            {
                speedText.text = $"Level {level}  Fall {fallInterval:0.00}s";
            }
        }

        private void RefreshScore()
        {
            if (scoreText != null)
            {
                scoreText.text = $"Score {Score}";
            }
        }
    }
}
