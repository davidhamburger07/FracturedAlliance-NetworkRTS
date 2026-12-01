using System.Collections.Generic;
using UnityEngine;
#if FUSION2
using Fusion;
#endif

namespace FracturedAlliance.RTS
{
#if FUSION2
    /// <summary>
    /// Handles RTS unit selection (left-click, shift-click, drag selection box, double-click all)
    /// and right-click formation move commands for units owned by the local player.
    /// </summary>
    public class RTSUnitController : MonoBehaviour
    {
        [Header("Selection & Movement")]
        [SerializeField] private LayerMask groundLayerMask = ~0;
        [SerializeField] private float dragThresholdPixels = 8f;
        [SerializeField] private float formationSpacing = 1.6f;

        private readonly List<RTSUnit> _selectedUnits = new List<RTSUnit>();
        private Camera _mainCamera;
        private Vector2 _dragStartScreenPos;
        private Vector2 _dragCurrentScreenPos;
        private bool _isPointerDown;
        private bool _isDraggingBox;
        private float _lastClickTime;

        private Texture2D _boxFillTex;
        private Texture2D _boxBorderTex;

        public int SelectedCount => _selectedUnits.Count;

        private void Awake()
        {
            _mainCamera = Camera.main;
            CreateBoxTextures();
        }

        private void OnDestroy()
        {
            if (_boxFillTex != null) Destroy(_boxFillTex);
            if (_boxBorderTex != null) Destroy(_boxBorderTex);
        }

        private void Update()
        {
            if (_mainCamera == null)
                _mainCamera = Camera.main;

            // Prune any despawned units from selection.
            for (int i = _selectedUnits.Count - 1; i >= 0; i--)
            {
                if (_selectedUnits[i] == null)
                    _selectedUnits.RemoveAt(i);
            }

            HandleSelectionInput();
            HandleMoveCommandInput();
        }

        private void HandleSelectionInput()
        {
            if (Input.GetMouseButtonDown(0))
            {
                _isPointerDown = true;
                _isDraggingBox = false;
                _dragStartScreenPos = Input.mousePosition;
                _dragCurrentScreenPos = _dragStartScreenPos;
            }

            if (_isPointerDown && Input.GetMouseButton(0))
            {
                _dragCurrentScreenPos = Input.mousePosition;
                if (!_isDraggingBox && Vector2.Distance(_dragStartScreenPos, _dragCurrentScreenPos) >= dragThresholdPixels)
                {
                    _isDraggingBox = true;
                }
            }

            if (_isPointerDown && Input.GetMouseButtonUp(0))
            {
                bool additive = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

                if (_isDraggingBox)
                {
                    SelectUnitsInScreenRect(GetScreenRect(_dragStartScreenPos, _dragCurrentScreenPos), additive);
                }
                else
                {
                    bool isDoubleClick = (Time.unscaledTime - _lastClickTime) < 0.32f;
                    _lastClickTime = Time.unscaledTime;
                    HandleSingleClick(Input.mousePosition, additive, isDoubleClick);
                }

                _isPointerDown = false;
                _isDraggingBox = false;
            }
        }

        private void HandleSingleClick(Vector2 screenPos, bool additive, bool isDoubleClick)
        {
            if (_mainCamera == null)
                return;

            Ray ray = _mainCamera.ScreenPointToRay(screenPos);
            RTSUnit clickedUnit = null;

            if (Physics.Raycast(ray, out RaycastHit hit, 200f))
            {
                clickedUnit = hit.collider.GetComponentInParent<RTSUnit>();
            }

            if (clickedUnit != null && clickedUnit.IsOwnedByLocalPlayer)
            {
                if (isDoubleClick)
                {
                    SelectAllOwnedUnits();
                    return;
                }

                if (additive)
                {
                    if (_selectedUnits.Contains(clickedUnit))
                    {
                        clickedUnit.SetSelected(false);
                        _selectedUnits.Remove(clickedUnit);
                    }
                    else
                    {
                        clickedUnit.SetSelected(true);
                        _selectedUnits.Add(clickedUnit);
                    }
                }
                else
                {
                    ClearSelection();
                    clickedUnit.SetSelected(true);
                    _selectedUnits.Add(clickedUnit);
                }
            }
            else if (!additive)
            {
                ClearSelection();
            }
        }

        private void SelectAllOwnedUnits()
        {
            ClearSelection();
            for (int i = 0; i < RTSUnit.AllUnits.Count; i++)
            {
                var unit = RTSUnit.AllUnits[i];
                if (unit != null && unit.IsOwnedByLocalPlayer)
                {
                    unit.SetSelected(true);
                    _selectedUnits.Add(unit);
                }
            }
        }

        private void SelectUnitsInScreenRect(Rect screenRect, bool additive)
        {
            if (_mainCamera == null)
                return;

            if (!additive)
                ClearSelection();

            for (int i = 0; i < RTSUnit.AllUnits.Count; i++)
            {
                var unit = RTSUnit.AllUnits[i];
                if (unit == null || !unit.IsOwnedByLocalPlayer)
                    continue;

                Vector3 screenPoint = _mainCamera.WorldToScreenPoint(unit.transform.position);
                if (screenPoint.z < 0f)
                    continue;

                if (screenRect.Contains(new Vector2(screenPoint.x, screenPoint.y)))
                {
                    if (!_selectedUnits.Contains(unit))
                    {
                        unit.SetSelected(true);
                        _selectedUnits.Add(unit);
                    }
                }
            }
        }

        private void HandleMoveCommandInput()
        {
            if (!Input.GetMouseButtonDown(1) || _selectedUnits.Count == 0 || _mainCamera == null)
                return;

            Ray ray = _mainCamera.ScreenPointToRay(Input.mousePosition);
            if (!Physics.Raycast(ray, out RaycastHit hit, 250f, groundLayerMask))
                return;

            Vector3 center = hit.point;
            RTSMoveMarker.Spawn(center);

            int count = _selectedUnits.Count;
            if (count == 1)
            {
                _selectedUnits[0].CommandMove(center);
                return;
            }

            // Arrange selected units in a clean grid formation centered on the click position.
            int cols = Mathf.CeilToInt(Mathf.Sqrt(count));
            int rows = Mathf.CeilToInt((float)count / cols);

            for (int i = 0; i < count; i++)
            {
                int col = i % cols;
                int row = i / cols;
                float offsetX = (col - (cols - 1) * 0.5f) * formationSpacing;
                float offsetZ = (row - (rows - 1) * 0.5f) * formationSpacing;
                Vector3 slotPos = new Vector3(center.x + offsetX, center.y, center.z + offsetZ);
                _selectedUnits[i].CommandMove(slotPos);
            }
        }

        private void ClearSelection()
        {
            for (int i = 0; i < _selectedUnits.Count; i++)
            {
                if (_selectedUnits[i] != null)
                    _selectedUnits[i].SetSelected(false);
            }
            _selectedUnits.Clear();
        }

        private void OnGUI()
        {
            if (!_isDraggingBox)
                return;

            Rect guiRect = GetGUIRect(_dragStartScreenPos, _dragCurrentScreenPos);
            GUI.DrawTexture(guiRect, _boxFillTex);

            const float border = 2f;
            GUI.DrawTexture(new Rect(guiRect.xMin, guiRect.yMin, guiRect.width, border), _boxBorderTex);
            GUI.DrawTexture(new Rect(guiRect.xMin, guiRect.yMax - border, guiRect.width, border), _boxBorderTex);
            GUI.DrawTexture(new Rect(guiRect.xMin, guiRect.yMin, border, guiRect.height), _boxBorderTex);
            GUI.DrawTexture(new Rect(guiRect.xMax - border, guiRect.yMin, border, guiRect.height), _boxBorderTex);
        }

        private static Rect GetScreenRect(Vector2 p1, Vector2 p2)
        {
            float xMin = Mathf.Min(p1.x, p2.x);
            float yMin = Mathf.Min(p1.y, p2.y);
            float width = Mathf.Abs(p1.x - p2.x);
            float height = Mathf.Abs(p1.y - p2.y);
            return new Rect(xMin, yMin, width, height);
        }

        private static Rect GetGUIRect(Vector2 p1, Vector2 p2)
        {
            // OnGUI has Y=0 at the top; Input.mousePosition has Y=0 at the bottom.
            p1.y = Screen.height - p1.y;
            p2.y = Screen.height - p2.y;
            return GetScreenRect(p1, p2);
        }

        private void CreateBoxTextures()
        {
            _boxFillTex = new Texture2D(1, 1);
            _boxFillTex.SetPixel(0, 0, new Color(0.2f, 0.95f, 0.35f, 0.18f));
            _boxFillTex.Apply();

            _boxBorderTex = new Texture2D(1, 1);
            _boxBorderTex.SetPixel(0, 0, new Color(0.25f, 1f, 0.4f, 0.95f));
            _boxBorderTex.Apply();
        }
    }
#else
    public class RTSUnitController : MonoBehaviour
    {
        [SerializeField] private LayerMask groundLayerMask = ~0;
    }
#endif
}
