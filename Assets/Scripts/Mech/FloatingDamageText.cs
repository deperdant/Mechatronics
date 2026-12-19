using TMPro;
using UnityEngine;

namespace MechVR
{

    public class FloatingDamageText : MonoBehaviour
    {
        private TextMeshPro _tmp;
        private float _lifetime = 1.1f;
        private float _elapsed;
        private Vector3 _velocity = new Vector3(0f, 3.2f, 0f);
        private Color _startColor;

        public static void Spawn(Vector3 worldPos, int damage, bool isCritical = false)
        {
            var go = new GameObject("DamagePopup");
            go.transform.position = worldPos + Vector3.up * 0.5f + Random.insideUnitSphere * 0.35f;

            var popup = go.AddComponent<FloatingDamageText>();
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = isCritical ? $"-{damage}!" : $"-{damage}";
            tmp.fontSize = isCritical ? 14f : 10f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = isCritical ? new Color(1f, 0.35f, 0.1f) : new Color(1f, 0.92f, 0.25f);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;

            popup._tmp = tmp;
            popup._startColor = tmp.color;
            popup._velocity = new Vector3(Random.Range(-0.8f, 0.8f), isCritical ? 4.0f : 3.0f, Random.Range(-0.5f, 0.5f));
        }

        public static void SpawnText(Vector3 worldPos, string label, Color color)
        {
            var go = new GameObject("StatusPopup");
            go.transform.position = worldPos + Vector3.up * 0.8f;

            var popup = go.AddComponent<FloatingDamageText>();
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = label;
            tmp.fontSize = 12f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;

            popup._tmp = tmp;
            popup._startColor = color;
            popup._velocity = new Vector3(0f, 3.4f, 0f);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            transform.position += _velocity * Time.deltaTime;
            _velocity.y = Mathf.Max(0.5f, _velocity.y - Time.deltaTime * 2.5f);

            if (Camera.main != null)
            {
                transform.rotation = Quaternion.LookRotation(transform.position - Camera.main.transform.position);
            }

            if (_tmp != null)
            {
                float alpha = 1f - Mathf.Clamp01(_elapsed / _lifetime);
                _tmp.color = new Color(_startColor.r, _startColor.g, _startColor.b, alpha);
            }

            if (_elapsed >= _lifetime)
            {
                Destroy(gameObject);
            }
        }
    }
}

