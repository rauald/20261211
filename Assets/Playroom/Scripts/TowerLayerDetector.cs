using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public sealed class TowerLayerDetector : MonoBehaviour
{
    private const float SUPPORT_TOLERANCE = .018f;
    private const float MIN_UP_ALIGNMENT = .94f;
    private const float FALL_DISTANCE = .025f;
    private static readonly float[] _sampleOffsets = { -.38f, 0f, .38f };

    [SerializeField] private Collider _board;
    [SerializeField] private XRGrabInteractable[] _blocks;

    private readonly Dictionary<Collider, int> _layers = new();
    private readonly Dictionary<XRGrabInteractable, float> _upperLayerHeights = new();
    private readonly List<int> _detectedLayers = new();
    private BlockState[] _states;

    public IReadOnlyList<XRGrabInteractable> Blocks => _blocks;

    private void Awake()
    {
        _states = new BlockState[_blocks.Length];
        for (int index = 0; index < _blocks.Length; index++)
        {
            var grab = _blocks[index];
            _states[index] = new BlockState(grab, grab.GetComponent<Rigidbody>(), grab.GetComponent<BoxCollider>());
        }
    }

    private void OnEnable()
    {
        foreach (var block in _blocks)
            block.selectEntered.AddListener(ForgetHeldBlock);
    }

    private void OnDisable()
    {
        foreach (var block in _blocks)
            block.selectEntered.RemoveListener(ForgetHeldBlock);
    }

    public void ResetTracking()
    {
        _upperLayerHeights.Clear();
    }

    public IReadOnlyList<int> DetectLayers(out bool isTowerUnstable, out bool hasCollapsed)
    {
        isTowerUnstable = false;
        hasCollapsed = false;
        _layers.Clear();
        _layers.Add(_board, 0);
        _detectedLayers.Clear();
        Array.Sort(_states, (left, right) => left.Body.position.y.CompareTo(right.Body.position.y));

        foreach (var state in _states)
        {
            if (state.Grab.isSelected)
                continue;

            int layer = DetectLayer(state);
            float height = state.Body.position.y;
            if (_upperLayerHeights.TryGetValue(state.Grab, out float previousHeight))
            {
                bool hasLostSupport = layer < 2 || height < previousHeight - FALL_DISTANCE;
                isTowerUnstable |= hasLostSupport;
                hasCollapsed |= hasLostSupport && height < previousHeight - FALL_DISTANCE;
            }

            if (layer == 0)
                continue;

            if (layer >= 2)
                _upperLayerHeights[state.Grab] = height;

            _layers.Add(state.Collider, layer);
            _detectedLayers.Add(layer);
        }

        return _detectedLayers;
    }

    private void ForgetHeldBlock(SelectEnterEventArgs args)
    {
        if (args.interactableObject is XRGrabInteractable block)
            _upperLayerHeights.Remove(block);
    }

    private int DetectLayer(BlockState state)
    {
        if (state.Body.linearVelocity.sqrMagnitude > .0025f ||
            state.Body.angularVelocity.sqrMagnitude > .04f ||
            Mathf.Abs(Vector3.Dot(state.Collider.transform.up, Vector3.up)) < MIN_UP_ALIGNMENT)
            return 0;

        return FindSupportLayer(state.Collider) + 1;
    }

    private int FindSupportLayer(BoxCollider box)
    {
        int highestLayer = -1;
        var frame = box.transform;
        float bottom = Vector3.Dot(frame.up, Vector3.up) > 0f ? -.5f : .5f;

        // 블록 아랫면을 샘플링해 받침판에서 이어지는 지지만 인정한다.
        foreach (float x in _sampleOffsets)
        foreach (float z in _sampleOffsets)
        {
            Vector3 local = box.center + Vector3.Scale(box.size, new Vector3(x, bottom, z));
            Vector3 underside = frame.TransformPoint(local);
            Vector3 origin = underside + Vector3.up * SUPPORT_TOLERANCE;
            if (Physics.Raycast(origin, Vector3.down, out var hit, SUPPORT_TOLERANCE * 2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                hit.normal.y >= MIN_UP_ALIGNMENT && _layers.TryGetValue(hit.collider, out int layer))
                highestLayer = Mathf.Max(highestLayer, layer);
        }

        return highestLayer;
    }

    private readonly struct BlockState
    {
        public readonly XRGrabInteractable Grab;
        public readonly Rigidbody Body;
        public readonly BoxCollider Collider;

        public BlockState(XRGrabInteractable grab, Rigidbody body, BoxCollider collider)
        {
            Grab = grab;
            Body = body;
            Collider = collider;
        }
    }
}
