using System.Collections.Generic;
using UnityEngine;
#if FUSION2
using Fusion;
#endif

namespace FracturedAlliance.RTS
{
#if FUSION2
    /// <summary>
    /// Networked RTS unit controlled by the client that holds StateAuthority (Shared Mode).
    /// Movement is simulated in FixedUpdateNetwork and synchronized to all peers via NetworkTransform.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(NetworkTransform))]
    public class RTSUnit : NetworkBehaviour
    {
        public static readonly List<RTSUnit> AllUnits = new List<RTSUnit>();

        private static readonly Color[] TeamColors =
        {
            new Color(0.18f, 0.52f, 0.96f), // Player 1: Blue
            new Color(0.92f, 0.25f, 0.25f), // Player 2: Red
            new Color(0.20f, 0.80f, 0.42f), // Player 3: Green
            new Color(0.96f, 0.76f, 0.16f), // Player 4: Gold
            new Color(0.70f, 0.34f, 0.92f), // Player 5: Purple
            new Color(0.16f, 0.82f, 0.86f), // Player 6: Cyan
        };

        [Header("Movement")]
        [SerializeField] private float moveSpeed = 7.5f;
        [SerializeField] private float turnSpeed = 12f;
        [SerializeField] private float stoppingDistance = 0.2f;
        [SerializeField] private float separationRadius = 1.15f;
        [SerializeField] private float separationStrength = 3.5f;

        [Header("Visuals")]
        [SerializeField] private Renderer bodyRenderer;
        [SerializeField] private GameObject selectionRing;

        [Networked] public Vector3 TargetPosition { get; set; }
        [Networked] public NetworkBool HasMoveOrder { get; set; }
        [Networked] public int ColorIndex { get; set; }

        public bool IsSelected { get; private set; }
        public bool IsOwnedByLocalPlayer => Object != null && HasStateAuthority;

        private int _appliedColorIndex = -1;
        private Material _bodyMaterialInstance;

        public override void Spawned()
        {
            if (!AllUnits.Contains(this))
                AllUnits.Add(this);

            if (HasStateAuthority)
            {
                TargetPosition = transform.position;
                HasMoveOrder = false;
                // Deterministic team color from PlayerId so each client gets a distinct color.
                ColorIndex = Mathf.Abs(Object.StateAuthority.PlayerId - 1) % TeamColors.Length;
            }

            SetSelected(false);
            ApplyTeamColor(ColorIndex);
        }

        public override void Despawned(NetworkRunner runner, bool hasState)
        {
            AllUnits.Remove(this);
            if (_bodyMaterialInstance != null)
                Destroy(_bodyMaterialInstance);
        }

        public override void Render()
        {
            if (_appliedColorIndex != ColorIndex)
            {
                ApplyTeamColor(ColorIndex);
            }
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority)
                return;

            Vector3 currentPos = transform.position;
            Vector3 moveDelta = Vector3.zero;

            if (HasMoveOrder)
            {
                Vector3 toTarget = TargetPosition - currentPos;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;

                if (dist <= stoppingDistance)
                {
                    HasMoveOrder = false;
                }
                else
                {
                    Vector3 desiredDir = toTarget / dist;
                    float step = Mathf.Min(moveSpeed * Runner.DeltaTime, dist);
                    moveDelta += desiredDir * step;

                    Quaternion targetRot = Quaternion.LookRotation(desiredDir, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * Runner.DeltaTime);
                }
            }

            // Soft local separation so units don't clip into each other.
            Vector3 separation = ComputeSeparation(currentPos);
            moveDelta += separation * Runner.DeltaTime;

            if (moveDelta.sqrMagnitude > 0.00001f)
            {
                Vector3 nextPos = currentPos + moveDelta;
                nextPos.y = currentPos.y;
                nextPos.x = Mathf.Clamp(nextPos.x, -28f, 28f);
                nextPos.z = Mathf.Clamp(nextPos.z, -28f, 28f);
                transform.position = nextPos;
            }
        }

        public void CommandMove(Vector3 worldDestination)
        {
            if (!HasStateAuthority)
                return;

            TargetPosition = new Vector3(worldDestination.x, transform.position.y, worldDestination.z);
            HasMoveOrder = true;
        }

        public void SetSelected(bool selected)
        {
            IsSelected = selected;
            if (selectionRing != null)
                selectionRing.SetActive(selected);
        }

        private Vector3 ComputeSeparation(Vector3 myPos)
        {
            Vector3 push = Vector3.zero;
            for (int i = 0; i < AllUnits.Count; i++)
            {
                var other = AllUnits[i];
                if (other == null || other == this)
                    continue;

                Vector3 diff = myPos - other.transform.position;
                diff.y = 0f;
                float sqrDist = diff.sqrMagnitude;
                if (sqrDist > 0.0001f && sqrDist < separationRadius * separationRadius)
                {
                    float dist = Mathf.Sqrt(sqrDist);
                    float weight = (separationRadius - dist) / separationRadius;
                    push += (diff / dist) * (weight * separationStrength);
                }
            }
            return push;
        }

        private void ApplyTeamColor(int index)
        {
            _appliedColorIndex = index;
            if (bodyRenderer == null)
                bodyRenderer = GetComponentInChildren<Renderer>();

            if (bodyRenderer == null)
                return;

            if (_bodyMaterialInstance == null)
            {
                _bodyMaterialInstance = new Material(bodyRenderer.sharedMaterial);
                bodyRenderer.material = _bodyMaterialInstance;
            }

            int safeIndex = ((index % TeamColors.Length) + TeamColors.Length) % TeamColors.Length;
            _bodyMaterialInstance.color = TeamColors[safeIndex];
        }
    }
#else
    /// <summary>
    /// Placeholder compiled before Photon Fusion 2 SDK is imported.
    /// Automatically activates full Photon Fusion 2 NetworkBehaviour once Fusion 2 is imported.
    /// </summary>
    public class RTSUnit : MonoBehaviour
    {
        [SerializeField] private Renderer bodyRenderer;
        [SerializeField] private GameObject selectionRing;
    }
#endif
}
