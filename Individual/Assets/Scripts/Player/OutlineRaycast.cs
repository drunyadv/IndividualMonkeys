using UnityEngine;

public class OutlineRaycast : MonoBehaviour
{
    [SerializeField] private Camera _playerCamera;
    [SerializeField] private float _maxRayDistance = 4f;
    [SerializeField] private LayerMask _raycastMask = ~0; // по умолчанию все слои
    [SerializeField] private string _itemTag = "Item";

    private Outline _currentOutline;

    private void Awake()
    {
        if (_playerCamera == null)
            _playerCamera = Camera.main;

        if (_playerCamera == null)
        {
            Debug.LogError($"{nameof(OutlineRaycast)}: камера не назначена.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        if (PauseMenu.isPaused)
        {
            SetOutline(_currentOutline, false);
            _currentOutline = null;
            return;
        }
        Transform camTransform = _playerCamera.transform;

#if UNITY_EDITOR
        Debug.DrawRay(camTransform.position, camTransform.forward * _maxRayDistance, Color.yellow);
#endif

        Outline target = FindOutlineTarget(camTransform);

        // Ничего не меняем, если цель та же самая
        if (target == _currentOutline)
            return;

        SetOutline(_currentOutline, false);
        SetOutline(target, true);
        _currentOutline = target;
    }

    private Outline FindOutlineTarget(Transform camTransform)
    {
        if (!Physics.Raycast(camTransform.position, camTransform.forward, out RaycastHit hit,
                _maxRayDistance, _raycastMask, QueryTriggerInteraction.Ignore))
            return null;

        if (!hit.collider.CompareTag(_itemTag))
            return null;

        // Ищем Outline на объекте или у его родителей (если коллайдер на дочернем объекте)
        return hit.collider.GetComponentInParent<Outline>();
    }

    private static void SetOutline(Outline outline, bool state)
    {
        // Перегруженный != корректно обрабатывает уничтоженные объекты
        if (outline != null)
            outline.enabled = state;
    }

    private void OnDisable()
    {
        SetOutline(_currentOutline, false);
        _currentOutline = null;
    }
}
