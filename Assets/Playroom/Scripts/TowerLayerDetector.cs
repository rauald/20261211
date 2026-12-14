// 블록을 높이순으로 정렬하기 위한 배열 기능을 사용한다.
using System;
// 블록별 높이와 층 정보를 저장할 컬렉션을 사용한다.
using System.Collections.Generic;
// 물리 충돌체와 벡터 연산을 사용한다.
using UnityEngine;
// 블록을 잡았을 때 전달받는 XR 이벤트 데이터를 사용한다.
using UnityEngine.XR.Interaction.Toolkit;
// 블록의 잡기 컴포넌트 타입을 사용한다.
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// 블록을 아래부터 검사해 받침판에 연결된 탑의 층과 붕괴 여부를 판정한다.
public sealed class TowerLayerDetector : MonoBehaviour
{
    // 블록 아랫면과 지지 표면 사이에 허용하는 검사 거리(미터)다.
    private const float SUPPORT_TOLERANCE = .018f;
    // 블록과 지지면의 방향이 충분히 수직인지 확인하는 내적 기준이다.
    private const float MIN_UP_ALIGNMENT = .94f;
    // 이전에 확인한 높이에서 이 거리(미터)보다 더 떨어지면 낙하로 판단한다.
    private const float FALL_DISTANCE = .025f;
    // 블록 아랫면의 가로와 세로를 각각 세 지점씩 검사할 위치 비율이다.
    private static readonly float[] _sampleOffsets = { -.38f, 0f, .38f };

    // 모든 층의 바닥으로 사용하는 쌓기 판의 충돌체다.
    [SerializeField] private Collider _board;
    // 씬에서 판정 대상으로 연결한 XR 블록 배열이다.
    [SerializeField] private XRGrabInteractable[] _blocks;
    // 블록 목록과 같은 순서로 연결한 물리 몸체다.
    [SerializeField] private Rigidbody[] _bodies;
    // 블록 목록과 같은 순서로 연결한 박스 충돌체다.
    [SerializeField] private BoxCollider[] _colliders;

    // 이번 검사에서 지지 조건을 충족한 충돌체의 층 번호다.
    private readonly Dictionary<Collider, int> _layers = new();
    // 2층 이상에 있었던 블록별 마지막 높이다.
    private readonly Dictionary<XRGrabInteractable, float> _upperLayerHeights = new();
    // 확인된 블록마다 층 번호 하나를 저장하는 집계용 목록이다.
    private readonly List<int> _detectedLayers = new();
    // 높이순으로 정렬하며 검사할 블록의 컴포넌트 배열이다.
    private BlockState[] _states;

    // 라운드 관리자가 초기화 대상으로 사용할 블록 목록이다.
    public IReadOnlyList<XRGrabInteractable> Blocks => _blocks;
    // 라운드 관리자가 블록 초기화에 사용할 물리 몸체 목록이다.
    public IReadOnlyList<Rigidbody> Bodies => _bodies;

    // 씬이 시작될 때 판정에 필요한 블록 컴포넌트를 모아 둔다.
    private void Awake()
    {
        // 등록된 블록마다 상태 항목을 저장할 배열을 준비한다.
        _states = new BlockState[_blocks.Length];
        // 블록 배열에 등록된 순서대로 필요한 참조를 읽는다.
        for (int index = 0; index < _blocks.Length; index++)
        {
            // 현재 블록의 잡기 컴포넌트를 가져온다.
            var grab = _blocks[index];
            // 잡기 컴포넌트와 물리 몸체, 박스 충돌체를 한 항목으로 저장한다.
            _states[index] = new BlockState(grab, _bodies[index], _colliders[index]);
        }
    }

    // 활성화될 때 플레이어가 블록을 집는 순간을 감지하도록 연결한다.
    private void OnEnable()
    {
        // 등록된 모든 블록에 이벤트를 연결한다.
        foreach (var block in _blocks)
            // 블록을 집으면 해당 블록의 이전 높이를 지우도록 등록한다.
            block.selectEntered.AddListener(ForgetHeldBlock);
    }

    // 비활성화될 때 블록 잡기 이벤트 연결을 해제한다.
    private void OnDisable()
    {
        // 등록된 모든 블록에서 이벤트 연결을 해제한다.
        foreach (var block in _blocks)
            // 이전에 추가한 높이 기록 초기화 콜백을 제거한다.
            block.selectEntered.RemoveListener(ForgetHeldBlock);
    }

    // 새 라운드에서 이전 라운드의 블록 높이를 사용하지 않도록 초기화한다.
    public void ResetTracking()
    {
        // 이전에 추적한 윗층 블록 높이를 모두 지운다.
        _upperLayerHeights.Clear();
    }

    // 이번 검사에서 확인한 층과 탑의 불안정 및 붕괴 여부를 반환한다.
    public IReadOnlyList<int> DetectLayers(out bool isTowerUnstable, out bool hasCollapsed)
    {
        // 현재 검사에서 아직 불안정한 블록이 없다고 가정한다.
        isTowerUnstable = false;
        // 낙하 기준을 충족할 때까지 붕괴 상태를 끈다.
        hasCollapsed = false;
        // 지난 검사에서 계산한 지지 충돌체 목록을 비운다.
        _layers.Clear();
        // 받침판에 바로 얹은 블록이 1층이 되도록 받침판을 지지층으로 등록한다.
        _layers.Add(_board, 0);
        // 이번 검사에서 새로 계산한 층 번호만 목록에 담는다.
        _detectedLayers.Clear();
        // 받침판을 0층으로 두고 낮은 블록부터 검사해 위 블록의 지지층을 판정한다.
        Array.Sort(_states, (left, right) => left.Body.position.y.CompareTo(right.Body.position.y));

        // 아래에서 위 순서대로 각 블록의 지지를 평가한다.
        foreach (var state in _states)
        {
            // 플레이어가 이 블록을 잡고 있는지 확인한다.
            if (state.Grab.isSelected)
                // 잡고 있는 동안에는 점수와 붕괴 판단에서 제외한다.
                continue;

            // 현재 위치와 움직임으로 해당 블록의 층 번호를 구한다.
            int layer = DetectLayer(state);
            // 윗층에 있었을 때의 높이와 비교할 현재 월드 높이를 읽는다.
            float height = state.Body.position.y;
            // 이 블록이 이전에 윗층에서 확인된 적이 있는지 확인한다.
            if (_upperLayerHeights.TryGetValue(state.Grab, out float previousHeight))
            {
                // 윗층 블록이 지지를 잃으면 불안정으로 표시하고, 기록한 높이보다 2.5cm 넘게 떨어지면 붕괴로 판정한다.
                bool hasLostSupport = layer < 2 || height < previousHeight - FALL_DISTANCE;
                // 검사한 블록 중 하나라도 지지를 잃었으면 탑을 불안정 상태로 기록한다.
                isTowerUnstable |= hasLostSupport;
                // 윗층 블록이 낙하 거리까지 충족한 경우에도 이미 감지한 붕괴 상태를 유지한다.
                hasCollapsed |= hasLostSupport && height < previousHeight - FALL_DISTANCE;
            }

            // 유효한 층을 찾지 못한 블록인지 확인한다.
            if (layer == 0)
                // 이 블록을 탑의 구성이나 다른 블록의 지지에 사용하지 않는다.
                continue;

            // 판정된 블록이 낙하를 추적할 대상인 2층 이상인지 확인한다.
            if (layer >= 2)
                // 다음 검사에서 낙하 거리를 비교할 수 있도록 높이를 기록한다.
                _upperLayerHeights[state.Grab] = height;

            // 이 블록을 위에 있는 블록의 지지 후보로 등록한다.
            _layers.Add(state.Collider, layer);
            // 점수 집계기가 블록 하나로 셀 수 있도록 층 번호를 추가한다.
            _detectedLayers.Add(layer);
        }

        // 확인된 블록별 층 번호를 라운드 관리자에게 돌려준다.
        return _detectedLayers;
    }

    // 블록 잡기 이벤트를 받아 직접 집은 블록을 낙하 추적에서 뺀다.
    private void ForgetHeldBlock(SelectEnterEventArgs args)
    {
        // 플레이어가 직접 집어 든 블록의 이전 높이는 붕괴 판단에 사용하지 않는다.
        // 잡힌 상호작용 대상이 XR 블록인지 확인한다.
        if (args.interactableObject is XRGrabInteractable block)
            // 손으로 옮기는 움직임을 붕괴로 판정하지 않도록 높이 기록을 지운다.
            _upperLayerHeights.Remove(block);
    }

    // 한 블록의 움직임과 지지 상태로 유효한 층 번호를 계산한다.
    private int DetectLayer(BlockState state)
    {
        // 빠르게 이동하거나 회전하는 블록과 크게 기울어진 블록은 층에 포함하지 않는다.
        if (state.Body.linearVelocity.sqrMagnitude > .0025f ||
            // 회전 속도가 기준보다 큰 경우도 불안정으로 처리한다.
            state.Body.angularVelocity.sqrMagnitude > .04f ||
            // 블록의 위쪽 축이 수직에서 크게 벗어난 경우도 제외한다.
            Mathf.Abs(Vector3.Dot(state.Collider.transform.up, Vector3.up)) < MIN_UP_ALIGNMENT)
            // 안정적인 층이 없음을 나타내는 0을 반환한다.
            return 0;

        // 바로 아래 지지층에 1을 더해 이 블록의 층을 계산한다.
        return FindSupportLayer(state.Collider) + 1;
    }

    // 블록 아래의 검사 지점 중 가장 높은 유효 지지층을 찾는다.
    private int FindSupportLayer(BoxCollider box)
    {
        // 유효한 받침이 없는 경우를 나타내는 기본값이다.
        int highestLayer = -1;
        // 검사 좌표를 월드 좌표로 바꿀 블록의 Transform이다.
        var frame = box.transform;
        // 블록이 뒤집혔는지에 따라 월드에서 아래를 향하는 면을 선택한다.
        float bottom = Vector3.Dot(frame.up, Vector3.up) > 0f ? -.5f : .5f;

        // 블록 아랫면을 샘플링해 받침판에서 이어지는 지지만 인정한다.
        foreach (float x in _sampleOffsets)
        // 각 가로 위치에서 세로 방향의 검사 지점도 모두 검사한다.
        foreach (float z in _sampleOffsets)
        {
            // 박스 충돌체의 중심과 크기를 반영한 로컬 검사 지점을 구한다.
            Vector3 local = box.center + Vector3.Scale(box.size, new Vector3(x, bottom, z));
            // 충돌 검사에 쓸 아랫면 지점을 월드 좌표로 바꾼다.
            Vector3 underside = frame.TransformPoint(local);
            // 허용 거리만큼 위에서 아래로 쏘기 위해 광선 시작점을 올린다.
            Vector3 origin = underside + Vector3.up * SUPPORT_TOLERANCE;
            // 아랫면 바로 아래의 가까운 충돌체를 찾는다.
            if (Physics.Raycast(origin, Vector3.down, out var hit, SUPPORT_TOLERANCE * 2f,
                    // 일반 물리 레이어를 사용하고 트리거는 제외한다.
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                // 충분히 위를 향하는 표면이면서 이미 층을 확인한 충돌체만 인정한다.
                hit.normal.y >= MIN_UP_ALIGNMENT && _layers.TryGetValue(hit.collider, out int layer))
                // 여러 검사 지점 중 가장 높은 지지층을 선택한다.
                highestLayer = Mathf.Max(highestLayer, layer);
        }

        // 찾은 지지층 또는 지지층이 없음을 나타내는 기본값을 반환한다.
        return highestLayer;
    }

    // 블록 하나를 판정하는 데 필요한 참조를 함께 보관한다.
    private readonly struct BlockState
    {
        // 선택 여부와 블록 식별에 사용하는 XR 잡기 컴포넌트다.
        public readonly XRGrabInteractable Grab;
        // 월드 높이와 선형·각속도를 읽는 물리 컴포넌트다.
        public readonly Rigidbody Body;
        // 아랫면 검사 지점과 지지 관계에 사용하는 박스 충돌체다.
        public readonly BoxCollider Collider;

        // 같은 블록의 잡기 컴포넌트와 물리 컴포넌트를 하나로 묶는다.
        public BlockState(XRGrabInteractable grab, Rigidbody body, BoxCollider collider)
        {
            // 현재 블록의 잡기 참조를 저장한다.
            Grab = grab;
            // 현재 블록의 Rigidbody 참조를 저장한다.
            Body = body;
            // 현재 블록의 박스 충돌체 참조를 저장한다.
            Collider = collider;
        }
    }
}
