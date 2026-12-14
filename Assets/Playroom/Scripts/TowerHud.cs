// 층별 기록을 여러 줄로 조합하기 위해 문자열 빌더를 사용한다.
using System.Text;
// 점수와 버튼 문구를 표시할 TextMesh Pro 타입을 사용한다.
using TMPro;
// 결과창 배치와 위치 계산에 필요한 Unity 타입을 사용한다.
using UnityEngine;
// 시작 버튼에 연결할 Unity UI 타입을 사용한다.
using UnityEngine.UI;

// 라운드 상태에 따라 시작 버튼, 점수판, 결과창을 갱신한다.
public sealed class TowerHud : MonoBehaviour
{
    // 층별 블록 수를 배치할 열의 개수다.
    private const int RESULT_COLUMNS = 3;

    // 카운트다운, 점수, 종료 상태를 제공하는 라운드 관리자다.
    [SerializeField] private TowerRoundManager _round;
    // 현재 점수와 최고 점수를 표시하는 텍스트다.
    [SerializeField] private TMP_Text _scoreText;
    // 시작 및 재시작 명령을 전달하는 버튼이다.
    [SerializeField] private Button _startButton;
    // 시작 버튼 안에서 카운트다운 숫자와 상태 문구를 표시한다.
    [SerializeField] private TMP_Text _startLabel;

    // 씬에 배치한 결과창의 위치와 크기를 제어한다.
    [SerializeField] private RectTransform _resultPanel;
    // 점수 텍스트를 포함하는 진행 점수판의 Transform이다.
    [SerializeField] private RectTransform _scorePanel;
    // 결과창 하단에 자리 잡을 확인 버튼의 Transform이다.
    [SerializeField] private RectTransform _confirmRect;
    // 결과창에서 숫자 위에 표시하는 점수 제목이다.
    [SerializeField] private TMP_Text _resultTitle;
    // 라운드 종료 시 확정된 숫자 점수를 표시한다.
    [SerializeField] private TMP_Text _resultScore;
    // 탑의 전체 층수를 표시하는 텍스트다.
    [SerializeField] private TMP_Text _floorSummary;
    // 층별 블록 수를 나눠 표시하는 열별 텍스트다.
    [SerializeField] private TMP_Text[] _floorColumns;
    // 씬의 확인 버튼에 표시되는 텍스트다.
    [SerializeField] private TMP_Text _confirmLabel;
    // 필요한 한글 글자가 모두 있는 경우 사용하는 시스템 폰트다.
    private TMP_FontAsset _koreanFont;
    // 현재 라운드에서 사용자가 결과창을 닫았는지 나타낸다.
    private bool _resultDismissed;

    // 첫 활성화 전에 결과창에 사용할 글꼴을 설정한다.
    private void Awake()
    {
        // 시스템 글꼴을 확인해 필요한 경우 씬 텍스트에 한글 글꼴을 적용한다.
        ConfigureResultFont();
    }

    // HUD가 켜질 때 표시 설정과 라운드 입력 연결을 초기화한다.
    private void OnEnable()
    {
        // 두 줄의 점수 텍스트가 줄어들 수 있는 최소 글자 크기를 설정한다.
        _scoreText.fontSizeMin = 20f;
        // 점수 텍스트가 커질 수 있는 최대 글자 크기를 설정한다.
        _scoreText.fontSizeMax = 37f;
        // 점수와 최고 점수가 영역에 들어가도록 자동 크기 조절을 켠다.
        _scoreText.enableAutoSizing = true;
        // 라운드 상태가 바뀔 때 진행 UI와 결과창의 표시를 함께 갱신한다.
        _round.StateChanged += Refresh;
        // 시작 버튼을 누르면 라운드 관리자에 시작 요청을 보낸다.
        _startButton.onClick.AddListener(_round.StartRound);
        // 현재 상태를 읽어 HUD에 처음 표시한다.
        Refresh();
    }

    // HUD가 꺼질 때 상태 알림과 버튼 연결을 해제한다.
    private void OnDisable()
    {
        // 비활성화된 HUD가 라운드 알림을 받지 않도록 구독을 해제한다.
        _round.StateChanged -= Refresh;
        // 다시 활성화할 때 시작 클릭 이벤트가 중복되지 않도록 제거한다.
        _startButton.onClick.RemoveListener(_round.StartRound);
    }

    // 라운드의 현재 상태를 버튼 문구와 각 패널의 표시 상태에 반영한다.
    private void Refresh()
    {
        // 종료 상태가 해제되어 결과창 닫기 기록을 초기화할 시점인지 확인한다.
        if (!_round.HasEnded)
            // 이전 라운드에서 확인을 눌렀더라도 다음 결과창을 열 수 있게 한다.
            _resultDismissed = false;

        // 라운드가 끝났는지에 따라 점수 제목을 선택한다.
        string scoreLabel = _round.HasEnded ? "Final Score" : "Score";
        // 현재 점수와 최고 점수를 점수판의 두 줄에 표시한다.
        _scoreText.text = $"{scoreLabel}  {_round.Score}\nBest  {_round.BestScore}";
        // 카운트다운 숫자를 표시해야 하는지 먼저 확인한다.
        if (_round.Countdown > 0)
            // 시작 버튼의 문구를 남은 초 숫자로 바꾼다.
            _startLabel.text = _round.Countdown.ToString();
        // 카운트다운이 끝난 직후의 Start 표시 상태인지 확인한다.
        else if (_round.ShowStart)
            // 플레이를 시작할 수 있음을 알리는 문구를 표시한다.
            _startLabel.text = "Start";
        // 숫자와 일시적인 Start 문구를 모두 표시하지 않는 상태를 처리한다.
        else
            // 첫 라운드 대기 중에는 Start를, 시작했거나 종료한 뒤에는 Restart를 표시한다.
            _startLabel.text = _round.IsRunning || _round.HasEnded ? "Restart" : "Start";

        // 숫자나 일시적인 Start를 표시하는 동안에는 버튼 재입력을 막는다.
        _startButton.interactable = _round.Countdown == 0 && !_round.ShowStart;
        // 라운드가 끝나면 마지막 점수와 층별 기록을 결과창에 채우고 진행 UI를 숨긴다.
        bool showResult = _round.HasEnded && !_resultDismissed;
        // 지금 결과창을 열어야 하는지 확인한다.
        if (showResult)
            // 결과창을 보여 주기 전에 점수와 층별 기록을 채운다.
            UpdateResultPanel();

        // 결과창과 진행 점수판이 동시에 보이지 않도록 점수판을 전환한다.
        _scorePanel.gameObject.SetActive(!showResult);
        // 결과창이 열려 있는 동안 시작 버튼을 숨긴다.
        _startButton.gameObject.SetActive(!showResult);
        // 종료 여부와 확인 버튼 이력에 맞춰 결과창을 켜거나 끈다.
        _resultPanel.gameObject.SetActive(showResult);
    }

    // 시스템에서 사용할 수 있는 한글 글꼴을 찾아 씬에 연결된 결과 텍스트에 적용한다.
    private void ConfigureResultFont()
    {
        // 한글을 지원하는 시스템 폰트가 없는 환경에서는 기존 UI와 같은 영문 폰트를 사용한다.
        foreach (string family in new[] { "Malgun Gothic", "Noto Sans CJK KR", "Noto Sans KR", "Apple SD Gothic Neo" })
        {
            // 현재 후보 글꼴에서 결과창용 TMP 폰트 자산을 생성한다.
            _koreanFont = TMP_FontAsset.CreateFontAsset(family, "Regular");
            // 현재 환경에서 후보 글꼴을 불러왔는지 확인한다.
            if (_koreanFont == null)
                // 글꼴을 불러오지 못했으면 다음 후보를 시험한다.
                continue;
            // 결과창의 한글과 숫자를 모두 표시할 수 있는지 확인한다.
            if (_koreanFont.TryAddCharacters("점수총층개확인 0123456789"))
                // 필요한 글자를 모두 지원하면 이 글꼴을 선택하고 검색을 끝낸다.
                break;
            // 필요한 글자가 빠진 폰트 자산을 제거한다.
            Destroy(_koreanFont);
            // 사용할 수 없는 후보 참조를 비워 다음 후보나 기본 글꼴을 사용할 수 있게 한다.
            _koreanFont = null;
        }

        // 씬에 설정한 영문 문구와 글꼴은 한글 글꼴을 찾지 못했을 때 표시된다.
        if (_koreanFont == null)
            return;

        // 결과창의 각 텍스트에 한글 문자를 지원하는 글꼴을 적용한다.
        _resultTitle.font = _koreanFont;
        _resultTitle.text = "점수";
        _resultScore.font = _koreanFont;
        _floorSummary.font = _koreanFont;
        _confirmLabel.font = _koreanFont;
        _confirmLabel.text = "확인";

        // 층별 기록의 각 열에서도 한글 단위를 표시할 수 있게 한다.
        foreach (var column in _floorColumns)
            column.font = _koreanFont;
    }

    // 확정된 결과를 읽어 결과창의 크기, 문구, 각 항목의 위치를 갱신한다.
    private void UpdateResultPanel()
    {
        // 총 층수에 맞춰 층별 블록 수를 열로 나누고, 확인 버튼이 항상 맨 아래에 오도록 배치한다.
        // 마지막 안정 상태에서 구한 총 층수를 읽는다.
        int floors = _round.Floors;
        // 층을 열에 나눌 때 필요한 행 수를 올림하고, 최소 한 줄을 확보한다.
        int rows = Mathf.Max(1, (floors + RESULT_COLUMNS - 1) / RESULT_COLUMNS);
        // 기록 한 줄의 높이를 기준으로 층별 기록 영역의 높이를 계산한다.
        float countsHeight = rows * 22f;
        // 제목, 점수, 버튼에 필요한 고정 영역을 더해 결과창 전체 높이를 구한다.
        float height = 146f + countsHeight;
        // 결과창 중앙을 기준으로 한 위쪽 가장자리 위치를 계산한다.
        float top = height / 2f;
        // 폭은 고정하고 기록의 행 수에 따라 결과창 높이를 바꾼다.
        _resultPanel.sizeDelta = new Vector2(444f, height);
        // 점수 제목을 결과창 위쪽에 배치한다.
        _resultTitle.rectTransform.anchoredPosition = new Vector2(0f, top - 23f);
        // 제목의 가로 폭과 한 줄 높이를 할당한다.
        _resultTitle.rectTransform.sizeDelta = new Vector2(400f, 32f);
        // 숫자 점수를 제목 바로 아래에 배치한다.
        _resultScore.rectTransform.anchoredPosition = new Vector2(0f, top - 59f);
        // 큰 숫자를 표시할 점수 영역의 크기를 지정한다.
        _resultScore.rectTransform.sizeDelta = new Vector2(400f, 44f);
        // 총 층수 요약을 숫자 점수 아래에 배치한다.
        _floorSummary.rectTransform.anchoredPosition = new Vector2(0f, top - 92f);
        // 총 층수 문구를 담을 한 줄 영역의 크기를 지정한다.
        _floorSummary.rectTransform.sizeDelta = new Vector2(400f, 26f);
        // 확인 버튼의 위치를 결과창 하단 가장자리를 기준으로 계산한다.
        _confirmRect.anchoredPosition = new Vector2(0f, 23f - top);
        // 확정 점수를 텍스트로 변환해 넣는다.
        _resultScore.text = _round.Score.ToString();
        // 글꼴 사용 가능 여부에 맞춰 총 층수 문구를 표시한다.
        _floorSummary.text = _koreanFont != null ? $"총 {floors}층" : $"Floors: {floors}";

        // 각 열에 표시할 층별 기록을 순서대로 조합한다.
        for (int column = 0; column < _floorColumns.Length; column++)
        {
            // 현재 열에서 여러 줄의 기록을 이어 붙일 문자열 빌더를 만든다.
            var counts = new StringBuilder();
            // 이전 열에 배정한 행 수를 건너뛰어 현재 열의 첫 층 인덱스를 구한다.
            int firstFloor = column * rows;
            // 열의 행 수와 전체 층수를 넘지 않는 범위에서 각 층을 순회한다.
            for (int index = firstFloor; index < Mathf.Min(firstFloor + rows, floors); index++)
            {
                // 현재 층의 블록 개수를 라운드 기록에서 가져온다.
                int blockCount = _round.BlocksPerLayer[index];
                // 현재 층의 번호와 블록 개수를 한 줄로 추가한다.
                counts.AppendLine(_koreanFont != null
                    // 한글 글꼴을 사용할 때 표시할 층과 개수 표기다.
                    ? $"{index + 1}층  {blockCount}개"
                    // 한글 글꼴이 없을 때 표시할 영어 표기다.
                    : $"Floor {index + 1}   {blockCount}");
            }

            // 현재 열에 해당하는 텍스트 컴포넌트를 가져온다.
            var text = _floorColumns[column];
            // 마지막 줄바꿈을 빼고 모은 기록을 해당 열에 표시한다.
            text.text = counts.ToString().TrimEnd();
            // 각 열의 폭과 전체 기록 영역 높이를 지정한다.
            text.rectTransform.sizeDelta = new Vector2(137f, countsHeight);
            // 좌우 열 간격을 맞추고 모든 열이 요약 아래에서 시작하도록 배치한다.
            text.rectTransform.anchoredPosition = new Vector2((column - 1) * 142f, top - 107f - countsHeight / 2f);
        }
    }

    // 확인 버튼의 입력을 받아 결과창을 닫고 진행 HUD로 돌아간다.
    public void DismissResult()
    {
        // 확인을 누르면 종료 상태는 유지한 채 결과창을 닫고 점수판과 재시작 버튼을 다시 표시한다.
        // 현재 라운드 결과창을 닫았다는 상태를 기록한다.
        _resultDismissed = true;
        // 닫기 상태를 반영해 각 패널의 표시 상태를 다시 계산한다.
        Refresh();
    }

    // HUD가 제거될 때 실행 중 만들어 둔 폰트 자산을 정리한다.
    private void OnDestroy()
    {
        // 별도로 생성한 한글 폰트가 남아 있는지 확인한다.
        if (_koreanFont != null)
            // HUD가 소유한 한글 폰트 자산을 제거한다.
            Destroy(_koreanFont);
    }
}
