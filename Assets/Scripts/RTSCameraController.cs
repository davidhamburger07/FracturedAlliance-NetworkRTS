using UnityEngine;

namespace FracturedAlliance.RTS
{
    /// <summary>
    /// Simple RTS camera with WASD/arrow panning, middle-mouse drag panning, and scroll-wheel zoom.
    /// </summary>
    public class RTSCameraController : MonoBehaviour
    {
        [Header("Panning")]
        [SerializeField] private float panSpeed = 18f;
        [SerializeField] private float dragPanSpeed = 0.04f;
        [SerializeField] private Vector2 xBounds = new Vector2(-24f, 24f);
        [SerializeField] private Vector2 zBounds = new Vector2(-28f, 18f);

        [Header("Zoom")]
        [SerializeField] private float zoomSpeed = 12f;
        [SerializeField] private float minHeight = 8f;
        [SerializeField] private float maxHeight = 28f;

        private Vector3 _lastMousePos;
        private bool _isDragging;

        private void Update()
        {
            HandleKeyboardPan();
            HandleMiddleMousePan();
            HandleZoom();
            ClampPosition();
        }

        private void HandleKeyboardPan()
        {
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");

            if (Mathf.Abs(h) < 0.01f && Mathf.Abs(v) < 0.01f)
                return;

            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;

            Vector3 move = (right * h + forward * v).normalized * (panSpeed * Time.deltaTime);
            transform.position += move;
        }

        private void HandleMiddleMousePan()
        {
            if (Input.GetMouseButtonDown(2))
            {
                _isDragging = true;
                _lastMousePos = Input.mousePosition;
            }
            else if (Input.GetMouseButtonUp(2))
            {
                _isDragging = false;
            }

            if (!_isDragging)
                return;

            Vector3 delta = Input.mousePosition - _lastMousePos;
            _lastMousePos = Input.mousePosition;

            Vector3 right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;

            transform.position -= (right * delta.x + forward * delta.y) * dragPanSpeed;
        }

        private void HandleZoom()
        {
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) < 0.001f)
                return;

            Vector3 pos = transform.position;
            pos.y = Mathf.Clamp(pos.y - scroll * zoomSpeed, minHeight, maxHeight);
            transform.position = pos;
        }

        private void ClampPosition()
        {
            Vector3 pos = transform.position;
            pos.x = Mathf.Clamp(pos.x, xBounds.x, xBounds.y);
            pos.z = Mathf.Clamp(pos.z, zBounds.x, zBounds.y);
            pos.y = Mathf.Clamp(pos.y, minHeight, maxHeight);
            transform.position = pos;
        }
    }
}
