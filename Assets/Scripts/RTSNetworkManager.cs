using UnityEngine;
using UnityEngine.SceneManagement;
#if FUSION2
using Fusion;
#endif

namespace FracturedAlliance.RTS
{
#if FUSION2
    /// <summary>
    /// Bootstraps a Photon Fusion 2 Shared Mode session, spawns 5 units per joined client,
    /// and renders a minimal connection + status overlay for side-by-side multi-window testing.
    /// </summary>
    public class RTSNetworkManager : MonoBehaviour
    {
        [Header("Network Setup")]
        [SerializeField] private NetworkObject unitPrefab;
        [SerializeField] private string defaultSessionName = "FracturedAllianceRTS";
        [SerializeField] private int unitsPerClient = 5;

        [Header("References")]
        [SerializeField] private RTSUnitController unitController;

        private NetworkRunner _runner;
        private string _sessionName;
        private string _statusMessage = "Ready — click Join Shared Room in both windows.";
        private bool _isConnecting;

        private void Awake()
        {
            // Critical for recording two windows side-by-side on one PC:
            // keep the unfocused window updating and receiving network ticks.
            Application.runInBackground = true;
            _sessionName = defaultSessionName;

            if (unitController == null)
                unitController = FindObjectOfType<RTSUnitController>();
        }

        public async void JoinSharedRoom()
        {
            if (_isConnecting || (_runner != null && _runner.IsRunning))
                return;

            if (unitPrefab == null)
            {
                _statusMessage = "Error: Unit Prefab is not assigned! Run Fractured Alliance > Setup Wizard.";
                Debug.LogError(_statusMessage);
                return;
            }

            _isConnecting = true;
            _statusMessage = $"Connecting to room '{_sessionName}'...";

            var runnerObj = new GameObject("FusionNetworkRunner");
            _runner = runnerObj.AddComponent<NetworkRunner>();
            _runner.ProvideInput = true;

            var spawner = runnerObj.AddComponent<RTSPlayerUnitSpawner>();
            spawner.Configure(unitPrefab, unitsPerClient);

            var sceneRef = SceneRef.FromIndex(SceneManager.GetActiveScene().buildIndex);
            var sceneInfo = new NetworkSceneInfo();
            if (sceneRef.IsValid)
            {
                sceneInfo.AddSceneRef(sceneRef, LoadSceneMode.Single);
            }

            var result = await _runner.StartGame(new StartGameArgs
            {
                GameMode = GameMode.Shared,
                SessionName = string.IsNullOrWhiteSpace(_sessionName) ? defaultSessionName : _sessionName.Trim(),
                Scene = sceneInfo,
                SceneManager = runnerObj.AddComponent<NetworkSceneManagerDefault>()
            });

            _isConnecting = false;

            if (result.Ok)
            {
                _statusMessage = $"Connected to '{_sessionName}' as Player #{_runner.LocalPlayer.PlayerId}";
            }
            else
            {
                _statusMessage = $"Connection failed: {result.ShutdownReason}";
                Debug.LogError($"[RTSNetworkManager] StartGame failed: {result.ShutdownReason} ({result.ErrorMessage})");
                if (_runner != null)
                {
                    Destroy(_runner.gameObject);
                    _runner = null;
                }
            }
        }

        public async void Disconnect()
        {
            if (_runner != null)
            {
                await _runner.Shutdown();
                if (_runner != null)
                    Destroy(_runner.gameObject);
                _runner = null;
            }
            _statusMessage = "Disconnected.";
        }

        private void OnGUI()
        {
            GUI.skin.label.fontSize = 13;
            GUI.skin.button.fontSize = 14;
            GUI.skin.textField.fontSize = 14;

            bool connected = _runner != null && _runner.IsRunning;

            if (!connected)
            {
                float panelW = 360f;
                float panelH = 190f;
                Rect box = new Rect((Screen.width - panelW) * 0.5f, 28f, panelW, panelH);

                GUI.Box(box, "");
                GUILayout.BeginArea(new Rect(box.x + 16, box.y + 12, box.width - 32, box.height - 24));

                GUILayout.Label("<b>Fractured Alliance — Network RTS (Fusion 2)</b>");
                GUILayout.Space(6);
                GUILayout.Label("Room Name:");
                _sessionName = GUILayout.TextField(_sessionName ?? defaultSessionName);
                GUILayout.Space(8);

                GUI.enabled = !_isConnecting;
                if (GUILayout.Button(_isConnecting ? "Connecting..." : "Join Shared Room", GUILayout.Height(36)))
                {
                    JoinSharedRoom();
                }
                GUI.enabled = true;

                GUILayout.Space(6);
                GUILayout.Label(_statusMessage);
                GUILayout.EndArea();
            }
            else
            {
                int ownedCount = 0;
                int totalCount = 0;
                for (int i = 0; i < RTSUnit.AllUnits.Count; i++)
                {
                    var u = RTSUnit.AllUnits[i];
                    if (u == null) continue;
                    totalCount++;
                    if (u.IsOwnedByLocalPlayer) ownedCount++;
                }

                int selected = unitController != null ? unitController.SelectedCount : 0;

                GUI.Box(new Rect(12, 12, 430, 62), "");
                GUI.Label(new Rect(22, 18, 320, 22),
                    $"<b>Player #{_runner.LocalPlayer.PlayerId}</b>  |  Room: {_runner.SessionInfo.Name}");
                GUI.Label(new Rect(22, 42, 330, 22),
                    $"Your Units: {ownedCount}  |  Selected: {selected}  |  Total in Arena: {totalCount}");

                if (GUI.Button(new Rect(350, 24, 82, 34), "Leave"))
                {
                    Disconnect();
                }

                GUI.Box(new Rect(12, Screen.height - 38, 520, 26), "");
                GUI.Label(new Rect(20, Screen.height - 35, 510, 22),
                    "LMB / Drag: Select   |   Double-Click: Select All   |   RMB: Move   |   WASD / Scroll: Camera");
            }
        }
    }

    /// <summary>
    /// Attached to the NetworkRunner GameObject. Spawns 5 units for the local player upon joining.
    /// </summary>
    public class RTSPlayerUnitSpawner : SimulationBehaviour, IPlayerJoined
    {
        private NetworkObject _unitPrefab;
        private int _unitsPerClient = 5;
        private bool _hasSpawnedLocalUnits;

        public void Configure(NetworkObject prefab, int count)
        {
            _unitPrefab = prefab;
            _unitsPerClient = Mathf.Max(1, count);
        }

        public void PlayerJoined(PlayerRef player)
        {
            if (_hasSpawnedLocalUnits || player != Runner.LocalPlayer)
                return;

            _hasSpawnedLocalUnits = true;

            // Place each client's squad on a different side of the arena based on PlayerId.
            int slotIndex = Mathf.Max(0, player.PlayerId - 1);
            float angleDeg = slotIndex * 180f + (slotIndex >= 2 ? 90f : 0f);
            float angleRad = angleDeg * Mathf.Deg2Rad;
            Vector3 squadOrigin = new Vector3(Mathf.Cos(angleRad) * 7f, 0.5f, Mathf.Sin(angleRad) * 7f);

            const float spacing = 1.8f;
            for (int i = 0; i < _unitsPerClient; i++)
            {
                float offset = (i - (_unitsPerClient - 1) * 0.5f) * spacing;
                Vector3 spawnPos = squadOrigin + new Vector3(offset * 0.4f, 0f, offset);
                Runner.Spawn(_unitPrefab, spawnPos, Quaternion.identity, player);
            }
        }
    }
#else
    /// <summary>
    /// Placeholder compiled before Photon Fusion 2 SDK is imported.
    /// </summary>
    public class RTSNetworkManager : MonoBehaviour
    {
        private void OnGUI()
        {
            GUI.Box(new Rect(20, 20, 520, 90), "");
            GUI.Label(new Rect(34, 32, 492, 66),
                "Photon Fusion 2 SDK is not imported yet.\n" +
                "Open menu: Fractured Alliance > Setup Wizard for step-by-step setup.");
        }
    }
#endif
}
