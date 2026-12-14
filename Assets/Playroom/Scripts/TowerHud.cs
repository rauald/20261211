using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class TowerHud : MonoBehaviour
{
    private const int RESULT_COLUMNS = 3;

    [SerializeField] private TowerRoundManager _round;
    [SerializeField] private TMP_Text _scoreText;
    [SerializeField] private Button _startButton;
    [SerializeField] private TMP_Text _startLabel;

    private RectTransform _resultPanel;
    private RectTransform _scorePanel;
    private RectTransform _confirmRect;
    private TMP_Text _resultTitle;
    private TMP_Text _resultScore;
    private TMP_Text _floorSummary;
    private TMP_Text[] _floorColumns;
    private TMP_FontAsset _koreanFont;
    private bool _resultDismissed;

    private void Awake()
    {
        _scorePanel = (RectTransform)_scoreText.transform.parent;
        BuildResultPanel();
    }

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
        if (!_round.HasEnded)
            _resultDismissed = false;

        string scoreLabel = _round.HasEnded ? "Final Score" : "Score";
        _scoreText.text = $"{scoreLabel}  {_round.Score}\nBest  {_round.BestScore}";
        if (_round.Countdown > 0)
            _startLabel.text = _round.Countdown.ToString();
        else if (_round.ShowStart)
            _startLabel.text = "Start";
        else
            _startLabel.text = _round.IsRunning || _round.HasEnded ? "Restart" : "Start";

        _startButton.interactable = _round.Countdown == 0 && !_round.ShowStart;
        bool showResult = _round.HasEnded && !_resultDismissed;
        if (showResult)
            UpdateResultPanel();

        _scorePanel.gameObject.SetActive(!showResult);
        _startButton.gameObject.SetActive(!showResult);
        _resultPanel.gameObject.SetActive(showResult);
    }

    private void BuildResultPanel()
    {
        // 한글을 지원하는 시스템 폰트가 없는 환경에서는 기존 UI와 같은 영문 폰트를 사용한다.
        foreach (string family in new[] { "Malgun Gothic", "Noto Sans CJK KR", "Noto Sans KR", "Apple SD Gothic Neo" })
        {
            _koreanFont = TMP_FontAsset.CreateFontAsset(family, "Regular");
            if (_koreanFont == null)
                continue;
            if (_koreanFont.TryAddCharacters("점수총층개확인 0123456789"))
                break;
            Destroy(_koreanFont);
            _koreanFont = null;
        }

        var panel = new GameObject("Round results", typeof(RectTransform), typeof(Image));
        _resultPanel = (RectTransform)panel.transform;
        _resultPanel.SetParent(transform, false);
        var background = panel.GetComponent<Image>();
        background.color = new Color(.06f, .14f, .13f, 1f);
        background.raycastTarget = false;

        _resultTitle = CreateResultText("Score heading", _koreanFont != null ? "점수" : "Score", 26f);
        _resultScore = CreateResultText("Final score", "", 38f);
        _floorSummary = CreateResultText("Total floors", "", 20f);
        _floorColumns = new TMP_Text[RESULT_COLUMNS];
        for (int index = 0; index < _floorColumns.Length; index++)
        {
            _floorColumns[index] = CreateResultText($"Floor counts {index + 1}", "", 16f);
            _floorColumns[index].alignment = TextAlignmentOptions.Top;
        }

        var confirm = new GameObject("Confirm", typeof(RectTransform), typeof(Image), typeof(Button));
        _confirmRect = (RectTransform)confirm.transform;
        _confirmRect.SetParent(_resultPanel, false);
        _confirmRect.sizeDelta = new Vector2(136f, 34f);
        var button = confirm.GetComponent<Button>();
        button.targetGraphic = confirm.GetComponent<Image>();
        button.targetGraphic.color = new Color(.21f, .42f, .36f, 1f);
        button.onClick.AddListener(DismissResult);
        var label = CreateResultText("Confirm label", _koreanFont != null ? "확인" : "OK", 20f);
        label.rectTransform.SetParent(_confirmRect, false);
        label.rectTransform.sizeDelta = _confirmRect.sizeDelta;
        panel.SetActive(false);
    }

    private TMP_Text CreateResultText(string name, string content, float size)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI))
            .GetComponent<TextMeshProUGUI>();
        text.rectTransform.SetParent(_resultPanel, false);
        text.font = _koreanFont != null ? _koreanFont : _startLabel.font;
        text.text = content;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    private void UpdateResultPanel()
    {
        int floors = _round.Floors;
        int rows = Mathf.Max(1, (floors + RESULT_COLUMNS - 1) / RESULT_COLUMNS);
        float countsHeight = rows * 22f;
        float height = 146f + countsHeight;
        float top = height / 2f;
        _resultPanel.sizeDelta = new Vector2(444f, height);
        _resultTitle.rectTransform.anchoredPosition = new Vector2(0f, top - 23f);
        _resultTitle.rectTransform.sizeDelta = new Vector2(400f, 32f);
        _resultScore.rectTransform.anchoredPosition = new Vector2(0f, top - 59f);
        _resultScore.rectTransform.sizeDelta = new Vector2(400f, 44f);
        _floorSummary.rectTransform.anchoredPosition = new Vector2(0f, top - 92f);
        _floorSummary.rectTransform.sizeDelta = new Vector2(400f, 26f);
        _confirmRect.anchoredPosition = new Vector2(0f, 23f - top);
        _resultScore.text = _round.Score.ToString();
        _floorSummary.text = _koreanFont != null ? $"총 {floors}층" : $"Floors: {floors}";

        for (int column = 0; column < _floorColumns.Length; column++)
        {
            var counts = new StringBuilder();
            int firstFloor = column * rows;
            for (int index = firstFloor; index < Mathf.Min(firstFloor + rows, floors); index++)
            {
                int blockCount = _round.BlocksPerLayer[index];
                counts.AppendLine(_koreanFont != null
                    ? $"{index + 1}층  {blockCount}개"
                    : $"Floor {index + 1}   {blockCount}");
            }

            var text = _floorColumns[column];
            text.text = counts.ToString().TrimEnd();
            text.rectTransform.sizeDelta = new Vector2(137f, countsHeight);
            text.rectTransform.anchoredPosition = new Vector2((column - 1) * 142f, top - 107f - countsHeight / 2f);
        }
    }

    private void DismissResult()
    {
        _resultDismissed = true;
        Refresh();
    }

    private void OnDestroy()
    {
        if (_koreanFont != null)
            Destroy(_koreanFont);
    }
}
