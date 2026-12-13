using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class TowerHud : MonoBehaviour
{
    [SerializeField] private TowerRoundManager _round;
    [SerializeField] private TMP_Text _scoreText;
    [SerializeField] private Button _startButton;
    [SerializeField] private TMP_Text _startLabel;

    private void OnEnable()
    {
        _scoreText.fontSizeMin = 20f;
        _scoreText.fontSizeMax = 37f;
        _scoreText.enableAutoSizing = true;
        _round.StateChanged += Refresh;
        _startButton.onClick.AddListener(_round.StartRound);
        Refresh();
    }

    private void OnDisable()
    {
        _round.StateChanged -= Refresh;
        _startButton.onClick.RemoveListener(_round.StartRound);
    }

    private void Refresh()
    {
        string scoreLabel = _round.HasEnded ? "Final Score" : "Score";
        _scoreText.text = $"{scoreLabel}  {_round.Score}\nBest  {_round.BestScore}";
        _startLabel.text = _round.IsRunning || _round.HasEnded ? "Restart" : "Start";
    }
}
