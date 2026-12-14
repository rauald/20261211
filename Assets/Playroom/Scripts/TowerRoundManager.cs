// Action 이벤트와 배열 초기화 기능을 사용한다.
using System;
// 카운트다운 코루틴의 IEnumerator를 사용한다.
using System.Collections;
// 층별 집계 결과를 읽기 전용 목록으로 제공한다.
using System.Collections.Generic;
// Unity의 컴포넌트와 물리 기능을 사용한다.
using UnityEngine;
// XR 리그의 이동과 방향 정렬 기능을 사용한다.
using Unity.XR.CoreUtils;
// XR 블록의 잡기 선택을 취소할 때 사용하는 타입을 가져온다.
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// 플레이어 이동부터 카운트다운, 점수 집계, 라운드 종료까지 관리한다.
public sealed class TowerRoundManager : MonoBehaviour
{
    // 블록 한 개가 얻는 점수에 곱하는 층당 기본 점수다.
    private const int POINTS_PER_LAYER = 10;
    // 물리 시간 기준으로 점수를 다시 계산하기까지의 간격(초)이다.
    private const float SCORE_INTERVAL = .12f;
    // 카운트다운에 처음 표시할 초 단위 숫자다.
    private const int COUNTDOWN_SECONDS = 5;

    // 블록 목록과 탑의 안정 상태를 제공하는 판정 컴포넌트다.
    [SerializeField] private TowerLayerDetector _layerDetector;
    // 플레이어의 헤드셋 위치와 방향을 조정할 XR 리그다.
    [SerializeField] private XROrigin _xrOrigin;
    // 시작 위치에서 바라보도록 정렬할 쌓기 판이다.
    [SerializeField] private Transform _stackingBoard;
    // 플레이어가 탁자 앞에 설 월드 좌표다.
    [SerializeField] private Vector3 _startPosition;

    // 새 라운드에서 복원할 각 블록의 처음 위치와 회전이다.
    private Pose[] _startingPoses;
    // 카운트다운 직전 각 블록의 잡기 활성 상태다.
    private bool[] _grabWasEnabled;
    // 첫 층부터 순서대로 저장하는 층별 블록 개수다.
    private int[] _blocksPerLayer;
    // 현재 진행 중인 카운트다운 코루틴이며 없으면 null이다.
    private Coroutine _countdownRoutine;
    // Start 문구를 숨길 실제 시간이다.
    private float _startLabelUntil;
    // 다음 층 판정을 실행할 물리 시간이다.
    private float _nextScoreTime;

    // 블록 점수를 집계하는 중인지 나타낸다.
    public bool IsRunning { get; private set; }
    // 탑 붕괴로 이번 라운드가 끝났는지 나타낸다.
    public bool HasEnded { get; private set; }
    // 마지막 안정 판정에서 계산한 라운드 점수다.
    public int Score { get; private set; }
    // 종료한 라운드 중 가장 높은 점수다.
    public int BestScore { get; private set; }
    // 현재 표시할 카운트다운 숫자이며 0이면 카운트다운 표시를 하지 않는다.
    public int Countdown { get; private set; }
    // 카운트다운 직후 Start 문구를 잠시 표시할지 나타낸다.
    public bool ShowStart { get; private set; }
    // 마지막 안정 판정에서 확인한 가장 높은 층 번호다.
    public int Floors { get; private set; }
    // HUD에 아래층부터 블록 개수를 읽기 전용으로 제공한다.
    public IReadOnlyList<int> BlocksPerLayer => _blocksPerLayer;
    // HUD가 버튼 문구와 결과창을 다시 그릴 때 사용하는 알림이다.
    public event Action StateChanged;

    // 씬이 열릴 때 Inspector에 연결된 물리 몸체에서 블록의 초기 배치를 저장한다.
    private void Awake()
    {
        // 판정기와 같은 순서로 블록을 참조해 배열 인덱스를 맞춘다.
        var blocks = _layerDetector.Blocks;
        // 각 블록의 처음 위치와 회전을 기록할 공간을 만든다.
        _startingPoses = new Pose[blocks.Count];
        // 잡기 활성 상태를 블록별로 기록할 공간을 만든다.
        _grabWasEnabled = new bool[blocks.Count];
        // 블록 수를 쌓을 수 있는 최대 층수로 보고 배열을 준비한다.
        _blocksPerLayer = new int[blocks.Count];
        // 등록된 모든 블록의 초기 상태를 한 번씩 읽는다.
        for (int index = 0; index < blocks.Count; index++)
        {
            // Inspector에서 연결한 현재 블록의 Rigidbody를 읽는다.
            var body = _layerDetector.Bodies[index];
            // 블록의 월드 위치와 회전을 초기 배치로 기록한다.
            _startingPoses[index] = new Pose(body.position, body.rotation);
        }
    }

    // 시작 요청을 받아 기존 라운드를 초기화하고 카운트다운을 시작한다.
    public void StartRound()
    {
        // 컴포넌트가 꺼졌거나 카운트다운이 이미 있는지 확인한다.
        if (!isActiveAndEnabled || _countdownRoutine != null)
            // 현재 상태에서는 다시 시작하지 않고 요청을 끝낸다.
            return;

        // 이전 라운드의 집계를 멈추고 결과와 블록 배치를 초기화한 뒤 카운트다운을 시작한다.
        IsRunning = false;
        // 새 라운드의 종료 표시를 해제한다.
        HasEnded = false;
        // 이전에 남은 Start 문구 표시를 해제한다.
        ShowStart = false;
        // 현재 점수를 0으로 되돌린다.
        Score = 0;
        // 새 라운드는 쌓인 층이 없는 상태에서 시작한다.
        Floors = 0;
        // 이전 라운드의 층별 블록 개수를 비운다.
        Array.Clear(_blocksPerLayer, 0, _blocksPerLayer.Length);
        // 플레이어를 먼저 탁자 앞의 시작 위치로 이동시킨다.
        MovePlayerToTable();
        // 블록을 원래 배치로 돌리고 카운트다운 동안 잡기를 막는다.
        ResetBlocks();
        // 이전 탑의 높이 기록을 지워 새 라운드에 영향을 주지 않게 한다.
        _layerDetector.ResetTracking();
        // 카운트다운을 실행하고 중복 요청을 막을 수 있도록 보관한다.
        _countdownRoutine = StartCoroutine(CountDown());
    }

    // 헤드셋 높이를 유지하며 플레이어를 이동시키고 탁자를 향하게 한다.
    private void MovePlayerToTable()
    {
        // 시작 위치에서 쌓기 판을 향하는 수평 방향을 계산한다.
        Vector3 forward = Vector3.ProjectOnPlane(_stackingBoard.position - _startPosition, Vector3.up).normalized;
        // 카메라의 수평 정면을 맞추고 XR 리그의 위쪽을 월드 위쪽에 맞춘다.
        _xrOrigin.MatchOriginUpCameraForward(Vector3.up, forward);
        // 현재 리그 원점 기준의 카메라 높이를 읽는다.
        float headHeight = _xrOrigin.CameraInOriginSpaceHeight;
        // 시작 위치에 기존 카메라 높이를 더해 헤드셋의 월드 위치를 맞춘다.
        _xrOrigin.MoveCameraToWorldLocation(_startPosition + Vector3.up * headHeight);
    }

    // 잡고 있는 블록을 놓게 하고 물리 상태를 처음 배치로 되돌린다.
    private void ResetBlocks()
    {
        // 초기 상태를 저장할 때와 같은 순서로 블록 목록을 가져온다.
        var blocks = _layerDetector.Blocks;
        // 블록과 초기 상태 배열을 동일한 인덱스로 순회한다.
        for (int index = 0; index < blocks.Count; index++)
        {
            // 현재 슬롯의 XR 잡기 컴포넌트를 가져온다.
            var block = blocks[index];
            // 블록이 손이나 컨트롤러에 잡혀 있는지 확인한다.
            if (block.isSelected)
                // 위치를 바꾸기 전에 해당 블록의 선택을 취소한다.
                block.interactionManager.CancelInteractableSelection((IXRSelectInteractable)block);
            // 카운트다운 이후 원래 상태로 복구할 수 있도록 활성 상태를 기록한다.
            _grabWasEnabled[index] = block.enabled;
            // 카운트다운이 끝날 때까지 이 블록의 잡기 입력을 막는다.
            block.enabled = false;

            // 현재 블록에 대응하는 물리 컴포넌트를 가져온다.
            var body = _layerDetector.Bodies[index];
            // 블록을 처음 저장한 위치로 옮긴다.
            body.position = _startingPoses[index].position;
            // 블록의 방향을 처음 저장한 방향으로 돌린다.
            body.rotation = _startingPoses[index].rotation;
            // 블록의 기존 이동 속도를 지운다.
            body.linearVelocity = Vector3.zero;
            // 블록의 기존 회전 속도를 지운다.
            body.angularVelocity = Vector3.zero;
        }
    }

    // 숫자를 초 단위로 표시한 뒤 잡기와 점수 집계를 시작하는 코루틴이다.
    private IEnumerator CountDown()
    {
        // 시작 숫자부터 1까지 한 단계씩 내려간다.
        for (int remaining = COUNTDOWN_SECONDS; remaining > 0; remaining--)
        {
            // 현재 숫자를 HUD가 읽을 수 있도록 저장한다.
            Countdown = remaining;
            // 대기하기 전에 HUD에 새 숫자가 표시되도록 알린다.
            StateChanged?.Invoke();
            // 프레임이 지연되더라도 다음 숫자로 넘어가기 전에 현재 숫자를 1초 동안 유지한다.
            yield return new WaitForSecondsRealtime(1f);
        }

        // 카운트다운이 끝나면 블록 잡기를 복구하고 Start 표시와 점수 집계를 시작한다.
        Countdown = 0;
        // 완료된 코루틴 참조를 비워 다음 시작 요청을 허용한다.
        _countdownRoutine = null;
        // 카운트다운 전에 기록한 잡기 상태를 복구한다.
        RestoreGrabs();
        // 이제 물리 업데이트에서 점수를 집계할 수 있게 한다.
        IsRunning = true;
        // 카운트다운이 끝났음을 알리는 Start 문구를 켠다.
        ShowStart = true;
        // Start 문구를 1초 뒤에 숨기도록 실제 시각을 지정한다.
        _startLabelUntil = Time.unscaledTime + 1f;
        // 첫 점수 판정 시각을 현재 물리 시간에 맞춰 잡는다.
        _nextScoreTime = Time.fixedTime + SCORE_INTERVAL;
        // 글자와 버튼 상태가 함께 갱신되도록 HUD에 알린다.
        StateChanged?.Invoke();
    }

    // 각 블록의 잡기 컴포넌트를 카운트다운 전 활성 상태로 복구한다.
    private void RestoreGrabs()
    {
        // 초기화할 때 사용한 블록 목록을 다시 가져온다.
        var blocks = _layerDetector.Blocks;
        // 블록마다 저장된 활성 상태를 찾아 적용한다.
        for (int index = 0; index < blocks.Count; index++)
            // 카운트다운 전부터 꺼져 있던 블록은 다시 켜지지 않게 한다.
            blocks[index].enabled = _grabWasEnabled[index];
    }

    // 컴포넌트가 비활성화될 때 진행 중인 카운트다운을 정리한다.
    private void OnDisable()
    {
        // 정리할 카운트다운이 있는지 확인한다.
        if (_countdownRoutine == null)
            // 진행 중인 카운트다운이 없으면 그대로 끝낸다.
            return;

        // 예약된 다음 숫자 표시와 라운드 시작을 중단한다.
        StopCoroutine(_countdownRoutine);
        // 중단된 코루틴 참조를 비운다.
        _countdownRoutine = null;
        // HUD에 카운트다운 숫자가 남지 않도록 초기화한다.
        Countdown = 0;
        // 도중에 중단돼도 블록의 잡기 상태를 복구한다.
        RestoreGrabs();
        // 카운트다운이 중단된 상태를 HUD에 알린다.
        StateChanged?.Invoke();
    }

    // 매 프레임 Start 문구의 표시 시간이 지났는지 확인한다.
    private void Update()
    {
        // Start 문구가 꺼져 있거나 아직 표시 중이어야 하는지 확인한다.
        if (!ShowStart || Time.unscaledTime < _startLabelUntil)
            // 표시 상태를 바꿀 필요가 없으면 다음 프레임을 기다린다.
            return;

        // 표시 시간이 끝난 Start 문구를 끈다.
        ShowStart = false;
        // 일반 버튼 문구로 돌아가도록 HUD에 알린다.
        StateChanged?.Invoke();
    }

    // 물리 시간에 맞춰 블록의 층을 판정하고 점수 또는 종료 상태를 갱신한다.
    private void FixedUpdate()
    {
        // 라운드가 실행 중이고 점수를 다시 계산할 시각인지 확인한다.
        if (!IsRunning || Time.fixedTime < _nextScoreTime)
            // 집계 조건이 충족될 때까지 현재 상태를 유지한다.
            return;

        // 다음 판정이 정해진 간격 뒤에 실행되도록 예약한다.
        _nextScoreTime = Time.fixedTime + SCORE_INTERVAL;
        // 블록별 층 번호와 함께 불안정 여부 및 붕괴 여부를 받는다.
        var layers = _layerDetector.DetectLayers(out bool isTowerUnstable, out bool hasCollapsed);
        // 붕괴가 확인됐는지 먼저 검사해 불안정한 점수로 덮어쓰지 않게 한다.
        if (hasCollapsed)
        {
            // 마지막으로 안정됐을 때의 점수와 층별 블록 수를 결과로 남긴다.
            IsRunning = false;
            // 라운드가 끝났음을 표시해 HUD가 결과창을 열 수 있게 한다.
            HasEnded = true;
            // 종료 시 남은 Start 표시를 끈다.
            ShowStart = false;
            // 이번 점수와 기존 최고 점수 중 더 높은 값을 보관한다.
            BestScore = Mathf.Max(BestScore, Score);
            // 종료 상태와 최종 점수를 HUD에 알린다.
            StateChanged?.Invoke();
            // 이번 물리 업데이트의 추가 집계를 끝낸다.
            return;
        }

        // 낙하가 확인되기 전까지 마지막으로 안정된 탑의 점수를 유지한다.
        if (isTowerUnstable)
            // 탑이 불안정한 동안에는 안정 상태의 기록을 유지한다.
            return;

        // 이번 안정 판정에서 계산할 새 점수를 준비한다.
        int score = 0;
        // 가장 높은 층 번호를 다시 계산할 수 있도록 초기화한다.
        Floors = 0;
        // 층별 블록 개수를 이번 판정 결과로 다시 채울 수 있게 비운다.
        Array.Clear(_blocksPerLayer, 0, _blocksPerLayer.Length);
        // 받침판을 기준으로 층이 확인된 블록을 하나씩 집계한다.
        foreach (int layer in layers)
        {
            // 층 번호는 1부터 시작하므로 배열의 0번이 1층이다.
            _blocksPerLayer[layer - 1]++;
            // 지금까지 확인한 가장 높은 층 번호를 저장한다.
            Floors = Mathf.Max(Floors, layer);
            // 블록의 층 번호에 기본 점수를 곱해 합산한다.
            score += layer * POINTS_PER_LAYER;
        }

        // 새로 계산한 점수가 이전 점수와 같은지 확인한다.
        if (Score == score)
            // 점수가 같으면 HUD 점수 갱신 알림을 생략한다.
            return;

        // 새 점수를 현재 라운드 점수로 확정한다.
        Score = score;
        // 점수 표시를 갱신하도록 HUD에 알린다.
        StateChanged?.Invoke();
    }
}
