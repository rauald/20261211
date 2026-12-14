using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public sealed class TowerRoundManager : MonoBehaviour
{
    private const int POINTS_PER_LAYER = 10;
    private const float SCORE_INTERVAL = .12f;
    private const int COUNTDOWN_SECONDS = 5;

    [SerializeField] private TowerLayerDetector _layerDetector;
    [SerializeField] private XROrigin _xrOrigin;
    [SerializeField] private Transform _stackingBoard;
    [SerializeField] private Vector3 _startPosition;

    private Pose[] _startingPoses;
    private Rigidbody[] _bodies;
    private bool[] _grabWasEnabled;
    private int[] _blocksPerLayer;
    private Coroutine _countdownRoutine;
    private float _startLabelUntil;
    private float _nextScoreTime;

    public bool IsRunning { get; private set; }
    public bool HasEnded { get; private set; }
    public int Score { get; private set; }
    public int BestScore { get; private set; }
    public int Countdown { get; private set; }
    public bool ShowStart { get; private set; }
    public int Floors { get; private set; }
    public IReadOnlyList<int> BlocksPerLayer => _blocksPerLayer;
    public event Action StateChanged;

    private void Awake()
    {
        var blocks = _layerDetector.Blocks;
        _startingPoses = new Pose[blocks.Count];
        _bodies = new Rigidbody[blocks.Count];
        _grabWasEnabled = new bool[blocks.Count];
        _blocksPerLayer = new int[blocks.Count];
        for (int index = 0; index < blocks.Count; index++)
        {
            var body = blocks[index].GetComponent<Rigidbody>();
            _bodies[index] = body;
            _startingPoses[index] = new Pose(body.position, body.rotation);
        }
    }

    public void StartRound()
    {
        if (!isActiveAndEnabled || _countdownRoutine != null)
            return;

        IsRunning = false;
        HasEnded = false;
        ShowStart = false;
        Score = 0;
        Floors = 0;
        Array.Clear(_blocksPerLayer, 0, _blocksPerLayer.Length);
        MovePlayerToTable();
        ResetBlocks();
        _layerDetector.ResetTracking();
        _countdownRoutine = StartCoroutine(CountDown());
    }

    private void MovePlayerToTable()
    {
        Vector3 forward = Vector3.ProjectOnPlane(_stackingBoard.position - _startPosition, Vector3.up).normalized;
        _xrOrigin.MatchOriginUpCameraForward(Vector3.up, forward);
        float headHeight = _xrOrigin.CameraInOriginSpaceHeight;
        _xrOrigin.MoveCameraToWorldLocation(_startPosition + Vector3.up * headHeight);
    }

    private void ResetBlocks()
    {
        var blocks = _layerDetector.Blocks;
        for (int index = 0; index < blocks.Count; index++)
        {
            var block = blocks[index];
            if (block.isSelected)
                block.interactionManager.CancelInteractableSelection((IXRSelectInteractable)block);
            _grabWasEnabled[index] = block.enabled;
            block.enabled = false;

            var body = _bodies[index];
            body.position = _startingPoses[index].position;
            body.rotation = _startingPoses[index].rotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
    }

    private IEnumerator CountDown()
    {
        for (int remaining = COUNTDOWN_SECONDS; remaining > 0; remaining--)
        {
            Countdown = remaining;
            StateChanged?.Invoke();
            yield return new WaitForSecondsRealtime(1f);
        }

        Countdown = 0;
        _countdownRoutine = null;
        RestoreGrabs();
        IsRunning = true;
        ShowStart = true;
        _startLabelUntil = Time.unscaledTime + 1f;
        _nextScoreTime = Time.fixedTime + SCORE_INTERVAL;
        StateChanged?.Invoke();
    }

    private void RestoreGrabs()
    {
        var blocks = _layerDetector.Blocks;
        for (int index = 0; index < blocks.Count; index++)
            blocks[index].enabled = _grabWasEnabled[index];
    }

    private void OnDisable()
    {
        if (_countdownRoutine == null)
            return;

        StopCoroutine(_countdownRoutine);
        _countdownRoutine = null;
        Countdown = 0;
        RestoreGrabs();
        StateChanged?.Invoke();
    }

    private void Update()
    {
        if (!ShowStart || Time.unscaledTime < _startLabelUntil)
            return;

        ShowStart = false;
        StateChanged?.Invoke();
    }

    private void FixedUpdate()
    {
        if (!IsRunning || Time.fixedTime < _nextScoreTime)
            return;

        _nextScoreTime = Time.fixedTime + SCORE_INTERVAL;
        var layers = _layerDetector.DetectLayers(out bool isTowerUnstable, out bool hasCollapsed);
        if (hasCollapsed)
        {
            IsRunning = false;
            HasEnded = true;
            ShowStart = false;
            BestScore = Mathf.Max(BestScore, Score);
            StateChanged?.Invoke();
            return;
        }

        // 낙하가 확인되기 전까지 마지막으로 안정된 탑의 점수를 유지한다.
        if (isTowerUnstable)
            return;

        int score = 0;
        Floors = 0;
        Array.Clear(_blocksPerLayer, 0, _blocksPerLayer.Length);
        foreach (int layer in layers)
        {
            _blocksPerLayer[layer - 1]++;
            Floors = Mathf.Max(Floors, layer);
            score += layer * POINTS_PER_LAYER;
        }

        if (Score == score)
            return;

        Score = score;
        StateChanged?.Invoke();
    }
}
