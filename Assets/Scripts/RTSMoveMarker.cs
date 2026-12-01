using UnityEngine;

namespace FracturedAlliance.RTS
{
    /// <summary>
    /// Short-lived visual ring spawned on the ground when the player right-clicks to issue a move command.
    /// </summary>
    public class RTSMoveMarker : MonoBehaviour
    {
        private float _elapsed;
        private const float Duration = 0.45f;
        private Renderer _renderer;
        private Material _materialInstance;

        public static void Spawn(Vector3 worldPos)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "MoveMarker";
            Destroy(go.GetComponent<Collider>());

            go.transform.position = new Vector3(worldPos.x, 0.03f, worldPos.z);
            go.transform.localScale = new Vector3(0.4f, 0.01f, 0.4f);

            var marker = go.AddComponent<RTSMoveMarker>();
            marker.Init();
        }

        private void Init()
        {
            _renderer = GetComponent<Renderer>();
            if (_renderer != null)
            {
                _materialInstance = new Material(Shader.Find("Standard"));
                _materialInstance.color = new Color(0.2f, 1f, 0.35f, 0.9f);
                _materialInstance.EnableKeyword("_EMISSION");
                _materialInstance.SetColor("_EmissionColor", new Color(0.15f, 0.9f, 0.3f));
                _renderer.material = _materialInstance;
            }
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / Duration);

            float scale = Mathf.Lerp(0.35f, 1.35f, t);
            transform.localScale = new Vector3(scale, 0.01f, scale);

            if (_materialInstance != null)
            {
                Color c = Color.Lerp(new Color(0.2f, 1f, 0.35f), new Color(0.05f, 0.3f, 0.1f), t);
                _materialInstance.color = c;
            }

            if (_elapsed >= Duration)
            {
                if (_materialInstance != null)
                    Destroy(_materialInstance);
                Destroy(gameObject);
            }
        }
    }
}
