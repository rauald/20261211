using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public sealed class TowerRoundManager : MonoBehaviour
{
    private const int POINTS_PER_LAYER = 10;
    private const float SCORE_INTERVAL = .12f;

    [SerializeField] private TowerLayerDetector _layerDetector;

    private Pose[] _startingPoses;
    private Rigidbody[] _bodies;
    private float _nextScoreTime;

    public bool IsRunning { get; private set; }
    public bool HasEnded { get; private set; }
    public int Score { get; private set; }
    public int BestScore { get; private set; }
    public event Action StateChanged;

    private void Awake()
    {
        var blocks = _layerDetector.Blocks;
        _startingPoses = new Pose[blocks.Count];
        _bodies = new Rigidbody[blocks.Count];
        for (int index = 0; index < blocks.Count; index++)
        {
            var body = blocks[index].GetComponent<Rigidbody>();
            _bodies[index] = body;
            _startingPoses[index] = new Pose(body.position, body.rotation);
        }
    }

    public void StartRound()
    {
        var blocks = _layerDetector.Blocks;
        for (int index = 0; index < blocks.Count; index++)
        {
            var block = blocks[index];
            if (block.isSelected)
                block.interactionManager.CancelInteractableSelection((IXRSelectInteractable)block);

            var body = _bodies[index];
            body.position = _startingPoses[index].position;
            body.rotation = _startingPoses[index].rotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        _layerDetector.ResetTracking();
        Score = 0;
        HasEnded = false;
        IsRunning = true;
        _nextScoreTime = Time.fixedTime + SCORE_INTERVAL;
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
            BestScore = Mathf.Max(BestScore, Score);
            StateChanged?.Invoke();
            return;
        }

        // 낙하가 확인되기 전까지 마지막으로 안정된 탑의 점수를 유지한다.
        if (isTowerUnstable)
            return;

        int score = 0;
        foreach (int layer in layers)
            score += layer * POINTS_PER_LAYER;

        if (Score == score)
            return;

        Score = score;
        StateChanged?.Invoke();
    }
}
